using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Xml.Serialization;

namespace ModernFlyouts.Core
{
    /// <summary>
    /// Native Google Account OAuth 2.0 (RFC 8252 Loopback + PKCE S256) &amp; Google Drive appDataFolder
    /// cloud backup/restore engine. Keeps DPAPI-encrypted credentials in %LOCALAPPDATA%\SwiftFlyoutsSync
    /// (separate from the application install directory and %APPDATA% settings folder) so accidental
    /// uninstallation automatically restores the user's exact configuration.
    /// </summary>
    public static class GoogleAccountSync
    {
        private const string CloudFileName = "swiftflyouts_settings_v1.xml";
        private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
        private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
        private const string UserInfoEndpoint = "https://www.googleapis.com/oauth2/v3/userinfo";
        private const string DriveFilesEndpoint = "https://www.googleapis.com/drive/v3/files";
        private const string DriveUploadEndpoint = "https://www.googleapis.com/upload/drive/v3/files";
        private const string OAuthScopes = "openid email https://www.googleapis.com/auth/drive.appdata";

        // Persistent folder independent of app install folder and %APPDATA%\ModernFlyoutsClone
        private static readonly string SyncVaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwiftFlyoutsSync");

        private static readonly string AccountDatPath = Path.Combine(SyncVaultDir, "google_account.dat");
        private static readonly string ClientDatPath = Path.Combine(SyncVaultDir, "google_client.dat");
        private static readonly string MirrorXmlPath = Path.Combine(SyncVaultDir, "cloud_mirror.xml");

        private static Timer _uploadDebounceTimer;
        private static string _pendingSettingsPath;
        private static bool _suppressNextUpload;

        public static string ConnectedEmail { get; private set; }
        public static DateTime? LastSyncedLocalTime { get; private set; }
        public static string LastErrorDetail { get; private set; }
        public static event EventHandler SyncStateChanged;

        public static bool IsConnected
        {
            get { return !string.IsNullOrEmpty(ConnectedEmail) && !string.IsNullOrEmpty(LoadRefreshToken()); }
        }

        static GoogleAccountSync()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
            LoadSavedAccountSummary();
        }

        public static bool HasOAuthClientConfigured()
        {
            string cid, sec;
            return TryLoadOAuthClient(out cid, out sec) && !string.IsNullOrWhiteSpace(cid);
        }

        public static void SaveOAuthClient(string clientId, string clientSecret)
        {
            string payload = (clientId ?? string.Empty).Trim() + "\n" + (clientSecret ?? string.Empty).Trim();
            WriteDpapiFile(ClientDatPath, payload);
        }

        public static bool TryLoadOAuthClient(out string clientId, out string clientSecret)
        {
            clientId = string.Empty;
            clientSecret = string.Empty;

            // Optional environment override for developers
            string envId = Environment.GetEnvironmentVariable("SWIFTFLYOUTS_GOOGLE_CLIENT_ID");
            if (!string.IsNullOrWhiteSpace(envId))
            {
                clientId = envId.Trim();
                clientSecret = (Environment.GetEnvironmentVariable("SWIFTFLYOUTS_GOOGLE_CLIENT_SECRET") ?? string.Empty).Trim();
                return true;
            }

            string raw = ReadDpapiFile(ClientDatPath);
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string[] parts = raw.Split('\n');
            clientId = parts.Length > 0 ? parts[0].Trim() : string.Empty;
            clientSecret = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            return !string.IsNullOrEmpty(clientId);
        }

        private static void LoadSavedAccountSummary()
        {
            string raw = ReadDpapiFile(AccountDatPath);
            if (string.IsNullOrEmpty(raw)) return;

            string[] lines = raw.Split('\n');
            if (lines.Length >= 2 && !string.IsNullOrWhiteSpace(lines[0]) && !string.IsNullOrWhiteSpace(lines[1]))
            {
                ConnectedEmail = lines[0].Trim();
                long ticks;
                if (lines.Length >= 3 && long.TryParse(lines[2].Trim(), out ticks) && ticks > 0)
                {
                    LastSyncedLocalTime = new DateTime(ticks, DateTimeKind.Local);
                }
            }
        }

        private static string LoadRefreshToken()
        {
            string raw = ReadDpapiFile(AccountDatPath);
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string[] lines = raw.Split('\n');
            return lines.Length >= 2 ? lines[1].Trim() : string.Empty;
        }

        private static void SaveAccountToken(string email, string refreshToken, DateTime? syncTime)
        {
            ConnectedEmail = email ?? string.Empty;
            LastSyncedLocalTime = syncTime;
            long ticks = syncTime.HasValue ? syncTime.Value.Ticks : 0L;
            WriteDpapiFile(AccountDatPath, ConnectedEmail + "\n" + (refreshToken ?? string.Empty) + "\n" + ticks);
            RaiseSyncStateChanged();
        }

        public static void SignOut()
        {
            ConnectedEmail = string.Empty;
            LastSyncedLocalTime = null;
            LastErrorDetail = string.Empty;
            try
            {
                if (File.Exists(AccountDatPath)) File.Delete(AccountDatPath);
            }
            catch { }
            RaiseSyncStateChanged();
        }

        /// <summary>
        /// Launches the browser OAuth 2.0 PKCE flow, connects the user's Google Account,
        /// and either restores existing cloud settings (if cloud backup exists and user prefers/fresh install)
        /// or uploads current settings immediately.
        /// </summary>
        public static async Task<string> SignInInteractiveAsync(CancellationToken ct)
        {
            LastErrorDetail = string.Empty;
            string clientId, clientSecret;
            if (!TryLoadOAuthClient(out clientId, out clientSecret) || string.IsNullOrWhiteSpace(clientId))
            {
                throw new InvalidOperationException("CLIENT_NOT_CONFIGURED");
            }

            int port = GetFreeLoopbackPort();
            string redirectUri = "http://127.0.0.1:" + port + "/callback/";
            string verifier = GenerateRandomBase64Url(32);
            string challenge = ComputeSha256Base64Url(verifier);
            string state = GenerateRandomBase64Url(16);

            string authUrl = AuthEndpoint
                + "?client_id=" + Uri.EscapeDataString(clientId)
                + "&redirect_uri=" + Uri.EscapeDataString(redirectUri)
                + "&response_type=code"
                + "&scope=" + Uri.EscapeDataString(OAuthScopes)
                + "&code_challenge=" + Uri.EscapeDataString(challenge)
                + "&code_challenge_method=S256"
                + "&access_type=offline"
                + "&prompt=consent"
                + "&state=" + Uri.EscapeDataString(state);

            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(redirectUri);
                listener.Start();

                Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });

                HttpListenerContext ctx = await WaitForCallbackAsync(listener, ct).ConfigureAwait(false);
                string returnedState = ctx.Request.QueryString["state"];
                string code = ctx.Request.QueryString["code"];
                string err = ctx.Request.QueryString["error"];

                bool ok = string.IsNullOrEmpty(err) && !string.IsNullOrEmpty(code) && string.Equals(state, returnedState, StringComparison.Ordinal);
                SendBrowserCompletionHtml(ctx.Response, ok);
                listener.Stop();

                if (!ok)
                {
                    throw new InvalidOperationException(string.IsNullOrEmpty(err) ? "OAuth authorization cancelled." : err);
                }

                // Exchange authorization code for access_token & refresh_token
                string body = "code=" + Uri.EscapeDataString(code)
                    + "&client_id=" + Uri.EscapeDataString(clientId)
                    + "&redirect_uri=" + Uri.EscapeDataString(redirectUri)
                    + "&grant_type=authorization_code"
                    + "&code_verifier=" + Uri.EscapeDataString(verifier);
                if (!string.IsNullOrEmpty(clientSecret))
                {
                    body += "&client_secret=" + Uri.EscapeDataString(clientSecret);
                }

                string tokenJson = await HttpPostFormAsync(TokenEndpoint, body).ConfigureAwait(false);
                string accessToken = ExtractJsonString(tokenJson, "access_token");
                string refreshToken = ExtractJsonString(tokenJson, "refresh_token");
                string grantedScope = ExtractJsonString(tokenJson, "scope");
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new InvalidOperationException("Failed to obtain Google OAuth access token.");
                }
                if (!string.IsNullOrEmpty(grantedScope) &&
                    grantedScope.IndexOf("drive.appdata", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    SignOut();
                    string scopeErr = LocalizationManager.Get("GoogleScopeMissing");
                    LastErrorDetail = scopeErr;
                    throw new InvalidOperationException(scopeErr);
                }
                if (string.IsNullOrEmpty(refreshToken))
                {
                    refreshToken = LoadRefreshToken();
                }

                string userJson = await HttpGetJsonAsync(UserInfoEndpoint, accessToken).ConfigureAwait(false);
                string email = ExtractJsonString(userJson, "email");
                if (string.IsNullOrEmpty(email)) email = "Google Account";

                try
                {
                    // Check if cloud already has saved SwiftFlyouts settings; if not, upload current right away
                    string existingCloudXml = await DownloadCloudXmlWithTokenAsync(accessToken).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(existingCloudXml))
                    {
                        SaveLocalMirrorRaw(existingCloudXml);
                    }
                    else
                    {
                        await UploadCurrentSettingsWithTokenAsync(accessToken).ConfigureAwait(false);
                    }
                }
                catch (WebException wex)
                {
                    bool scopeMissing;
                    string detail = DescribeGoogleWebError(wex, out scopeMissing);
                    LastErrorDetail = detail;
                    if (scopeMissing)
                    {
                        SignOut();
                        throw new InvalidOperationException(detail, wex);
                    }
                    SaveAccountToken(email, refreshToken, null);
                    throw new InvalidOperationException(detail, wex);
                }

                SaveAccountToken(email, refreshToken, DateTime.Now);
                return email;
            }
        }

        public static async Task<bool> UploadCurrentSettingsAsync()
        {
            if (!IsConnected) return false;
            LastErrorDetail = string.Empty;
            try
            {
                string accessToken = await RefreshAccessTokenAsync().ConfigureAwait(false);
                if (string.IsNullOrEmpty(accessToken))
                {
                    LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                    return false;
                }

                bool ok = await UploadCurrentSettingsWithTokenAsync(accessToken).ConfigureAwait(false);
                if (ok)
                {
                    SaveAccountToken(ConnectedEmail, LoadRefreshToken(), DateTime.Now);
                }
                return ok;
            }
            catch (WebException wex)
            {
                bool scopeMissing;
                LastErrorDetail = DescribeGoogleWebError(wex, out scopeMissing);
                Logger.Error("GoogleSync.Upload", wex);
                return false;
            }
            catch (Exception ex)
            {
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                Logger.Error("GoogleSync.Upload", ex);
                return false;
            }
        }

        public static async Task<bool> RestoreSettingsFromCloudAsync()
        {
            if (!IsConnected) return false;
            LastErrorDetail = string.Empty;
            try
            {
                string accessToken = await RefreshAccessTokenAsync().ConfigureAwait(false);
                if (string.IsNullOrEmpty(accessToken))
                {
                    LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                    return false;
                }

                string xml = await DownloadCloudXmlWithTokenAsync(accessToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(xml))
                {
                    LastErrorDetail = LocalizationManager.Get("GoogleNoBackupYet");
                    return false;
                }

                SaveLocalMirrorRaw(xml);
                SaveAccountToken(ConnectedEmail, LoadRefreshToken(), DateTime.Now);

                bool applied = false;
                var app = Application.Current;
                if (app != null)
                {
                    await app.Dispatcher.InvokeAsync(new Action(() =>
                    {
                        _suppressNextUpload = true;
                        try
                        {
                            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
                            {
                                applied = AppSettings.ApplyXmlStream(ms, preserveStartup: false, saveToDisk: true);
                            }
                        }
                        finally
                        {
                            _suppressNextUpload = false;
                        }
                    }));
                }
                return applied;
            }
            catch (WebException wex)
            {
                bool scopeMissing;
                LastErrorDetail = DescribeGoogleWebError(wex, out scopeMissing);
                Logger.Error("GoogleSync.Restore", wex);
                return false;
            }
            catch (Exception ex)
            {
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                Logger.Error("GoogleSync.Restore", ex);
                return false;
            }
        }

        public static void TryRestoreFromCloudOnFreshInstallAsync()
        {
            if (!IsConnected) return;
            Task.Run(async () =>
            {
                try
                {
                    await RestoreSettingsFromCloudAsync().ConfigureAwait(false);
                }
                catch { }
            });
        }

        public static AppSettings TryRestoreLocalMirror()
        {
            try
            {
                if (!File.Exists(MirrorXmlPath)) return null;
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (var fs = File.OpenRead(MirrorXmlPath))
                {
                    return serializer.Deserialize(fs) as AppSettings;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void NotifySettingsSaved(string settingsFilePath)
        {
            if (_suppressNextUpload) return;

            try
            {
                if (File.Exists(settingsFilePath))
                {
                    EnsureVaultDir();
                    File.Copy(settingsFilePath, MirrorXmlPath, true);
                }
            }
            catch { }

            if (!IsConnected) return;

            _pendingSettingsPath = settingsFilePath;
            if (_uploadDebounceTimer == null)
            {
                _uploadDebounceTimer = new Timer(OnUploadTimerFired, null, 2500, Timeout.Infinite);
            }
            else
            {
                _uploadDebounceTimer.Change(2500, Timeout.Infinite);
            }
        }

        private static void OnUploadTimerFired(object state)
        {
            Task.Run(async () =>
            {
                try { await UploadCurrentSettingsAsync().ConfigureAwait(false); }
                catch { }
            });
        }

        private static async Task<bool> UploadCurrentSettingsWithTokenAsync(string accessToken)
        {
            string xmlContent;
            using (var ms = new MemoryStream())
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                serializer.Serialize(ms, AppSettings.Current);
                xmlContent = Encoding.UTF8.GetString(ms.ToArray());
            }

            SaveLocalMirrorRaw(xmlContent);
            byte[] xmlBytes = Encoding.UTF8.GetBytes(xmlContent);

            string existingFileId = await FindCloudFileIdAsync(accessToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(existingFileId))
            {
                string patchUrl = DriveUploadEndpoint + "/" + Uri.EscapeDataString(existingFileId) + "?uploadType=media";
                await HttpSendBytesAsync("PATCH", patchUrl, accessToken, "application/xml; charset=utf-8", xmlBytes).ConfigureAwait(false);
                return true;
            }

            string boundary = "swiftflyouts_" + Guid.NewGuid().ToString("N");
            string metaJson = "{\"name\":\"" + CloudFileName + "\",\"parents\":[\"appDataFolder\"]}";
            StringBuilder mp = new StringBuilder();
            mp.Append("--").Append(boundary).Append("\r\n");
            mp.Append("Content-Type: application/json; charset=UTF-8\r\n\r\n");
            mp.Append(metaJson).Append("\r\n");
            mp.Append("--").Append(boundary).Append("\r\n");
            mp.Append("Content-Type: application/xml; charset=UTF-8\r\n\r\n");
            mp.Append(xmlContent).Append("\r\n");
            mp.Append("--").Append(boundary).Append("--\r\n");

            byte[] mpBytes = Encoding.UTF8.GetBytes(mp.ToString());
            string createUrl = DriveUploadEndpoint + "?uploadType=multipart";
            await HttpSendBytesAsync("POST", createUrl, accessToken, "multipart/related; boundary=" + boundary, mpBytes).ConfigureAwait(false);
            return true;
        }

        private static async Task<string> DownloadCloudXmlWithTokenAsync(string accessToken)
        {
            string fileId = await FindCloudFileIdAsync(accessToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(fileId)) return null;

            string dlUrl = DriveFilesEndpoint + "/" + Uri.EscapeDataString(fileId) + "?alt=media";
            return await HttpGetJsonAsync(dlUrl, accessToken).ConfigureAwait(false);
        }

        private static async Task<string> FindCloudFileIdAsync(string accessToken)
        {
            string listUrl = DriveFilesEndpoint
                + "?spaces=appDataFolder&pageSize=5&fields=files(id,name,modifiedTime)&q="
                + Uri.EscapeDataString("name='" + CloudFileName + "' and trashed=false");
            string json = await HttpGetJsonAsync(listUrl, accessToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return null;

            Match filesMatch = Regex.Match(json, "\"files\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!filesMatch.Success) return null;
            return ExtractJsonString(filesMatch.Groups[1].Value, "id");
        }

        private static async Task<string> RefreshAccessTokenAsync()
        {
            string refresh = LoadRefreshToken();
            string clientId, clientSecret;
            if (string.IsNullOrEmpty(refresh) || !TryLoadOAuthClient(out clientId, out clientSecret) || string.IsNullOrEmpty(clientId))
                return null;

            string body = "client_id=" + Uri.EscapeDataString(clientId)
                + "&refresh_token=" + Uri.EscapeDataString(refresh)
                + "&grant_type=refresh_token";
            if (!string.IsNullOrEmpty(clientSecret))
            {
                body += "&client_secret=" + Uri.EscapeDataString(clientSecret);
            }

            string json = await HttpPostFormAsync(TokenEndpoint, body).ConfigureAwait(false);
            return ExtractJsonString(json, "access_token");
        }

        private static void SaveLocalMirrorRaw(string xml)
        {
            try
            {
                EnsureVaultDir();
                File.WriteAllText(MirrorXmlPath, xml, Encoding.UTF8);
            }
            catch { }
        }

        private static async Task<HttpListenerContext> WaitForCallbackAsync(HttpListener listener, CancellationToken ct)
        {
            using (ct.Register(() => { try { listener.Stop(); } catch { } }))
            {
                return await listener.GetContextAsync().ConfigureAwait(false);
            }
        }

        private static void SendBrowserCompletionHtml(HttpListenerResponse resp, bool ok)
        {
            try
            {
                string title = ok ? "Google Account Connected" : "Authorization Failed";
                string msg = ok
                    ? "SwiftFlyouts cloud settings sync is now active. You may close this browser tab."
                    : "Could not complete sign-in. Please return to SwiftFlyouts and try again.";
                string color = ok ? "#10B981" : "#EF4444";
                string html = "<!DOCTYPE html><html><head><meta charset='utf-8'><title>" + title + "</title></head>"
                    + "<body style='background:#15171E;color:#F6F8FC;font-family:Segoe UI,sans-serif;display:flex;align-items:center;justify-content:center;height:90vh;margin:0'>"
                    + "<div style='background:#1F222C;border:1px solid #2A2F3D;border-radius:14px;padding:32px 40px;max-width:420px;text-align:center'>"
                    + "<div style='font-size:36px;color:" + color + ";margin-bottom:12px'>" + (ok ? "&#10003;" : "&#10005;") + "</div>"
                    + "<h2 style='margin:0 0 8px 0;font-size:20px'>" + title + "</h2>"
                    + "<p style='margin:0;color:#A3ADC2;font-size:14px;line-height:1.5'>" + msg + "</p>"
                    + "</div></body></html>";
                byte[] buf = Encoding.UTF8.GetBytes(html);
                resp.StatusCode = 200;
                resp.ContentType = "text/html; charset=utf-8";
                resp.ContentLength64 = buf.Length;
                resp.OutputStream.Write(buf, 0, buf.Length);
                resp.OutputStream.Close();
            }
            catch { }
        }

        private static async Task<string> HttpPostFormAsync(string url, string formBody)
        {
            byte[] data = Encoding.UTF8.GetBytes(formBody);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/x-www-form-urlencoded";
            req.ContentLength = data.Length;
            req.Timeout = 15000;

            using (Stream rs = await req.GetRequestStreamAsync().ConfigureAwait(false))
            {
                await rs.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
            }
            using (WebResponse resp = await req.GetResponseAsync().ConfigureAwait(false))
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                return await sr.ReadToEndAsync().ConfigureAwait(false);
            }
        }

        private static async Task<string> HttpGetJsonAsync(string url, string bearerToken)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Headers["Authorization"] = "Bearer " + bearerToken;
            req.Timeout = 15000;

            using (WebResponse resp = await req.GetResponseAsync().ConfigureAwait(false))
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                return await sr.ReadToEndAsync().ConfigureAwait(false);
            }
        }

        private static async Task<string> HttpSendBytesAsync(string method, string url, string bearerToken, string contentType, byte[] payload)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Headers["Authorization"] = "Bearer " + bearerToken;
            req.ContentType = contentType;
            req.ContentLength = payload.Length;
            req.Timeout = 20000;

            using (Stream rs = await req.GetRequestStreamAsync().ConfigureAwait(false))
            {
                await rs.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
            }
            using (WebResponse resp = await req.GetResponseAsync().ConfigureAwait(false))
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                return await sr.ReadToEndAsync().ConfigureAwait(false);
            }
        }

        private static string DescribeGoogleWebError(WebException wex, out bool scopeMissing)
        {
            scopeMissing = false;
            if (wex != null && wex.Response != null)
            {
                try
                {
                    using (Stream s = wex.Response.GetResponseStream())
                    {
                        if (s != null)
                        {
                            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                            {
                                string body = sr.ReadToEnd() ?? string.Empty;
                                if (body.IndexOf("ACCESS_TOKEN_SCOPE_INSUFFICIENT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("insufficientPermissions", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("Insufficient Permission", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    scopeMissing = true;
                                    return LocalizationManager.Get("GoogleScopeMissing");
                                }
                                if (body.IndexOf("accessNotConfigured", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    body.IndexOf("SERVICE_DISABLED", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    return LocalizationManager.Get("GoogleDriveApiDisabled");
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            return LocalizationManager.Get("GoogleSyncErrGeneric");
        }

        private static string ExtractJsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private static int GetFreeLoopbackPort()
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private static string GenerateRandomBase64Url(int byteLen)
        {
            byte[] bytes = new byte[byteLen];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            return Base64UrlEncode(bytes);
        }

        private static string ComputeSha256Base64Url(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.ASCII.GetBytes(input));
                return Base64UrlEncode(hash);
            }
        }

        private static string Base64UrlEncode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static void EnsureVaultDir()
        {
            if (!Directory.Exists(SyncVaultDir))
            {
                Directory.CreateDirectory(SyncVaultDir);
            }
        }

        private static void WriteDpapiFile(string path, string plainText)
        {
            try
            {
                EnsureVaultDir();
                byte[] raw = Encoding.UTF8.GetBytes(plainText);
                byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(path, enc);
            }
            catch { }
        }

        private static string ReadDpapiFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return string.Empty;
                byte[] enc = File.ReadAllBytes(path);
                byte[] raw = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void RaiseSyncStateChanged()
        {
            var app = Application.Current;
            if (app != null)
            {
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var h = SyncStateChanged;
                    if (h != null) h(null, EventArgs.Empty);
                }));
            }
        }
    }
}
