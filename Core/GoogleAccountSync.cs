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
    public sealed class GoogleHttpResult
    {
        public int StatusCode { get; set; }
        public string Body { get; set; }
        public bool IsNetworkError { get; set; }
        public string ErrorType { get; set; }
    }

    public interface IGoogleHttpTransport
    {
        Task<GoogleHttpResult> PostFormAsync(string url, string formBody, CancellationToken ct);
        Task<GoogleHttpResult> GetAsync(string url, string bearerToken, CancellationToken ct);
        Task<GoogleHttpResult> SendBytesAsync(string method, string url, string bearerToken, string contentType, byte[] payload, CancellationToken ct);
    }

    internal sealed class HttpWebRequestGoogleTransport : IGoogleHttpTransport
    {
        public Task<GoogleHttpResult> PostFormAsync(string url, string formBody, CancellationToken ct)
        {
            byte[] data = Encoding.UTF8.GetBytes(formBody ?? string.Empty);
            return ExecuteAsync("POST", url, null, "application/x-www-form-urlencoded", data, 15000, ct);
        }

        public Task<GoogleHttpResult> GetAsync(string url, string bearerToken, CancellationToken ct)
        {
            return ExecuteAsync("GET", url, bearerToken, null, null, 15000, ct);
        }

        public Task<GoogleHttpResult> SendBytesAsync(string method, string url, string bearerToken, string contentType, byte[] payload, CancellationToken ct)
        {
            return ExecuteAsync(method, url, bearerToken, contentType, payload, 20000, ct);
        }

        private static async Task<GoogleHttpResult> ExecuteAsync(
            string method,
            string url,
            string bearerToken,
            string contentType,
            byte[] payload,
            int timeoutMs,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            if (!string.IsNullOrEmpty(bearerToken))
            {
                req.Headers["Authorization"] = "Bearer " + bearerToken;
            }
            if (!string.IsNullOrEmpty(contentType))
            {
                req.ContentType = contentType;
            }
            if (payload != null)
            {
                req.ContentLength = payload.Length;
            }

            using (ct.Register(() => { try { req.Abort(); } catch { } }))
            {
                try
                {
                    if (payload != null)
                    {
                        using (Stream rs = await req.GetRequestStreamAsync().ConfigureAwait(false))
                        {
                            await rs.WriteAsync(payload, 0, payload.Length, ct).ConfigureAwait(false);
                        }
                    }

                    using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                    using (Stream s = resp.GetResponseStream())
                    using (StreamReader sr = s != null ? new StreamReader(s, Encoding.UTF8) : null)
                    {
                        string body = sr != null ? await sr.ReadToEndAsync().ConfigureAwait(false) : string.Empty;
                        return new GoogleHttpResult
                        {
                            StatusCode = (int)resp.StatusCode,
                            Body = body ?? string.Empty
                        };
                    }
                }
                catch (WebException wex)
                {
                    if (ct.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(ct);
                    }

                    var errResp = wex.Response as HttpWebResponse;
                    if (errResp != null)
                    {
                        string body = string.Empty;
                        try
                        {
                            using (errResp)
                            using (Stream s = errResp.GetResponseStream())
                            using (StreamReader sr = s != null ? new StreamReader(s, Encoding.UTF8) : null)
                            {
                                body = sr != null ? sr.ReadToEnd() : string.Empty;
                            }
                        }
                        catch { }

                        return new GoogleHttpResult
                        {
                            StatusCode = (int)errResp.StatusCode,
                            Body = body ?? string.Empty,
                            ErrorType = wex.Status.ToString()
                        };
                    }

                    return new GoogleHttpResult
                    {
                        StatusCode = 0,
                        IsNetworkError = true,
                        ErrorType = wex.Status.ToString()
                    };
                }
            }
        }
    }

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
        private const string CallbackPath = "/callback/";
        private const int DefaultDebounceMs = 2500;

        private static readonly string DefaultSyncVaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwiftFlyoutsSync");

        private static string _vaultDir = DefaultSyncVaultDir;
        private static readonly object LifecycleGate = new object();
        private static readonly SemaphoreSlim SyncSemaphore = new SemaphoreSlim(1, 1);

        private static Timer _uploadDebounceTimer;
        private static CancellationTokenSource _shutdownCts = new CancellationTokenSource();
        private static IGoogleHttpTransport _httpTransport = new HttpWebRequestGoogleTransport();
        private static volatile bool _suppressNextUpload;
        private static volatile bool _shuttingDown;

        public static TimeSpan DefaultAuthTimeout = TimeSpan.FromMinutes(3);

        public static string ConnectedEmail { get; private set; }
        public static DateTime? LastSyncedLocalTime { get; private set; }
        public static string LastErrorDetail { get; private set; }
        public static bool ReauthRequired { get; private set; }
        public static event EventHandler SyncStateChanged;

        public static IGoogleHttpTransport HttpTransport
        {
            get { return _httpTransport; }
            set { _httpTransport = value ?? new HttpWebRequestGoogleTransport(); }
        }

        private static string AccountDatPath { get { return Path.Combine(_vaultDir, "google_account.dat"); } }
        private static string ClientDatPath { get { return Path.Combine(_vaultDir, "google_client.dat"); } }
        private static string MirrorXmlPath { get { return Path.Combine(_vaultDir, "cloud_mirror.xml"); } }

        public static bool IsConnected
        {
            get { return !ReauthRequired && !string.IsNullOrEmpty(ConnectedEmail) && !string.IsNullOrEmpty(LoadRefreshToken()); }
        }

        public static bool IsShuttingDown
        {
            get { return _shuttingDown; }
        }

        public static bool HasPendingDebounceTimer
        {
            get
            {
                lock (LifecycleGate)
                {
                    return _uploadDebounceTimer != null;
                }
            }
        }

        static GoogleAccountSync()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.StaticInit TLS error (" + ex.GetType().Name + ")");
            }
            LoadSavedAccountSummary();
        }

        /// <summary>
        /// Isolates vault storage and resets lifecycle state for deterministic unit testing.
        /// </summary>
        public static void ConfigureForTesting(string vaultDirectory, IGoogleHttpTransport transport)
        {
            lock (LifecycleGate)
            {
                DisposeTimerLocked();
                try { _shutdownCts.Cancel(); } catch { }
                try { _shutdownCts.Dispose(); } catch { }
                _shutdownCts = new CancellationTokenSource();
                _shuttingDown = false;
                _suppressNextUpload = false;
                _vaultDir = string.IsNullOrWhiteSpace(vaultDirectory) ? DefaultSyncVaultDir : vaultDirectory;
                _httpTransport = transport ?? new HttpWebRequestGoogleTransport();
                ConnectedEmail = string.Empty;
                LastSyncedLocalTime = null;
                LastErrorDetail = string.Empty;
                ReauthRequired = false;
            }
            LoadSavedAccountSummary();
        }

        public static void Shutdown()
        {
            lock (LifecycleGate)
            {
                _shuttingDown = true;
                DisposeTimerLocked();
                try { _shutdownCts.Cancel(); } catch { }
            }
        }

        private static void DisposeTimerLocked()
        {
            if (_uploadDebounceTimer != null)
            {
                try { _uploadDebounceTimer.Dispose(); } catch { }
                _uploadDebounceTimer = null;
            }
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

            string envId = Environment.GetEnvironmentVariable("SWIFTFLYOUTS_GOOGLE_CLIENT_ID");
            if (!string.IsNullOrWhiteSpace(envId))
            {
                clientId = envId.Trim();
                clientSecret = (Environment.GetEnvironmentVariable("SWIFTFLYOUTS_GOOGLE_CLIENT_SECRET") ?? string.Empty).Trim();
                return true;
            }

            string raw = ReadDpapiFileWithMigration(ClientDatPath, isAccountFile: false);
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string[] parts = raw.Split('\n');
            clientId = parts.Length > 0 ? parts[0].Trim() : string.Empty;
            clientSecret = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            return !string.IsNullOrEmpty(clientId);
        }

        public static void ReloadAccountSummary()
        {
            ConnectedEmail = string.Empty;
            LastSyncedLocalTime = null;
            LoadSavedAccountSummary();
        }

        private static void LoadSavedAccountSummary()
        {
            string raw = ReadDpapiFileWithMigration(AccountDatPath, isAccountFile: true);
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
            string raw = ReadDpapiFileWithMigration(AccountDatPath, isAccountFile: true);
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string[] lines = raw.Split('\n');
            return lines.Length >= 2 ? lines[1].Trim() : string.Empty;
        }

        public static void SaveAccountTokenForTesting(string email, string refreshToken)
        {
            SaveAccountToken(email, refreshToken, DateTime.Now);
        }

        private static void SaveAccountToken(string email, string refreshToken, DateTime? syncTime)
        {
            ConnectedEmail = email ?? string.Empty;
            LastSyncedLocalTime = syncTime;
            ReauthRequired = false;
            long ticks = syncTime.HasValue ? syncTime.Value.Ticks : 0L;
            WriteDpapiFile(AccountDatPath, ConnectedEmail + "\n" + (refreshToken ?? string.Empty) + "\n" + ticks);
            RaiseSyncStateChanged();
        }

        public static void SignOut()
        {
            ClearStoredCredentials(reauthRequired: false, reasonDetail: string.Empty);
        }

        private static void ClearStoredCredentials(bool reauthRequired, string reasonDetail)
        {
            ConnectedEmail = string.Empty;
            LastSyncedLocalTime = null;
            ReauthRequired = reauthRequired;
            LastErrorDetail = reasonDetail ?? string.Empty;

            lock (LifecycleGate)
            {
                DisposeTimerLocked();
            }

            try
            {
                if (File.Exists(AccountDatPath))
                {
                    File.Delete(AccountDatPath);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.ClearStoredCredentials delete failed (" + ex.GetType().Name + ")");
            }
            RaiseSyncStateChanged();
        }

        /// <summary>
        /// Validates an incoming OAuth loopback callback request:
        /// enforces HTTP GET, exact callback path, single-use consumption (rejects replay),
        /// constant-time state match, no OAuth error, and non-empty authorization code.
        /// </summary>
        public static bool ValidateOAuthCallbackRequest(
            string httpMethod,
            string requestPath,
            string expectedState,
            string returnedState,
            string code,
            string error,
            ref int consumedFlag,
            out int httpStatusCode,
            out string failureReason)
        {
            httpStatusCode = 200;
            failureReason = string.Empty;

            if (!string.Equals(httpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                httpStatusCode = 405;
                failureReason = "OAuth callback rejected: HTTP GET required.";
                return false;
            }

            string normalizedPath = (requestPath ?? string.Empty).Trim();
            if (!string.Equals(normalizedPath, "/callback/", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(normalizedPath, "/callback", StringComparison.OrdinalIgnoreCase))
            {
                httpStatusCode = 404;
                failureReason = "OAuth callback rejected: unexpected callback path.";
                return false;
            }

            if (Interlocked.CompareExchange(ref consumedFlag, 1, 0) != 0)
            {
                httpStatusCode = 409;
                failureReason = "OAuth callback already completed.";
                return false;
            }

            if (!string.IsNullOrEmpty(error))
            {
                httpStatusCode = 400;
                failureReason = "OAuth authorization denied by provider.";
                return false;
            }

            if (!ValidateOAuthCallbackState(expectedState, returnedState))
            {
                httpStatusCode = 400;
                failureReason = "OAuth state mismatch or missing state.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                httpStatusCode = 400;
                failureReason = "OAuth authorization code missing.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Launches the browser OAuth 2.0 PKCE flow, connects the user's Google Account,
        /// and either restores existing cloud settings or uploads current settings immediately.
        /// </summary>
        public static Task<string> SignInInteractiveAsync(CancellationToken ct)
        {
            return SignInInteractiveInternalAsync(ct, DefaultAuthTimeout, launchBrowserAction: null);
        }

        /// <summary>
        /// Testable OAuth interactive sign-in flow allowing custom timeout and browser launcher hook.
        /// </summary>
        public static async Task<string> SignInInteractiveInternalAsync(
            CancellationToken ct,
            TimeSpan authTimeout,
            Action<string> launchBrowserAction)
        {
            if (_shuttingDown)
            {
                throw new OperationCanceledException("Application is shutting down.");
            }

            LastErrorDetail = string.Empty;
            string clientId, clientSecret;
            if (!TryLoadOAuthClient(out clientId, out clientSecret) || string.IsNullOrWhiteSpace(clientId))
            {
                throw new InvalidOperationException("CLIENT_NOT_CONFIGURED");
            }

            int port = GetFreeLoopbackPort();
            string redirectUri = "http://127.0.0.1:" + port + CallbackPath;
            string verifier = GenerateRandomBase64Url(32);
            string challenge = ComputePkceCodeChallenge(verifier);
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

            using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _shutdownCts.Token))
            {
                if (authTimeout > TimeSpan.Zero && authTimeout != Timeout.InfiniteTimeSpan)
                {
                    linkedCts.CancelAfter(authTimeout);
                }

                CancellationToken token = linkedCts.Token;
                string code = null;
                int callbackConsumed = 0;

                using (var listener = new HttpListener())
                {
                    listener.Prefixes.Add(redirectUri);
                    listener.Start();
                    try
                    {
                        if (launchBrowserAction != null)
                        {
                            launchBrowserAction(authUrl);
                        }
                        else
                        {
                            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
                        }

                        // Wait for a valid single-use GET callback; reject invalid methods without hanging
                        while (true)
                        {
                            HttpListenerContext ctx = await WaitForCallbackAsync(listener, token).ConfigureAwait(false);
                            string reqMethod = ctx.Request.HttpMethod;
                            string reqPath = ctx.Request.Url != null ? ctx.Request.Url.AbsolutePath : string.Empty;
                            string returnedState = ctx.Request.QueryString["state"];
                            string returnedCode = ctx.Request.QueryString["code"];
                            string returnedErr = ctx.Request.QueryString["error"];

                            int statusCode;
                            string failReason;
                            bool valid = ValidateOAuthCallbackRequest(
                                reqMethod,
                                reqPath,
                                state,
                                returnedState,
                                returnedCode,
                                returnedErr,
                                ref callbackConsumed,
                                out statusCode,
                                out failReason);

                            SendBrowserCompletionHtml(ctx.Response, valid, statusCode);

                            if (!valid)
                            {
                                // Non-GET probes (e.g. favicon/OPTIONS/POST) do not consume the OAuth state;
                                // once consumed or invalid state/error on GET, abort authorization immediately.
                                if (statusCode == 405 || statusCode == 404)
                                {
                                    Logger.Warning("GoogleAccountSync.OAuthCallback rejected (" + statusCode + ")");
                                    continue;
                                }
                                Logger.Warning("GoogleAccountSync.OAuthCallback failed: " + failReason);
                                throw new InvalidOperationException(failReason);
                            }

                            code = returnedCode;
                            break;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        if (!ct.IsCancellationRequested && !_shuttingDown)
                        {
                            Logger.Warning("GoogleAccountSync.SignIn timed out waiting for OAuth callback.");
                            throw new TimeoutException("OAuth authorization timed out.");
                        }
                        throw;
                    }
                    finally
                    {
                        try { listener.Stop(); } catch { }
                        try { listener.Close(); } catch { }
                    }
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

                GoogleHttpResult tokenResp = await _httpTransport.PostFormAsync(TokenEndpoint, body, token).ConfigureAwait(false);
                if (tokenResp == null || tokenResp.IsNetworkError || tokenResp.StatusCode < 200 || tokenResp.StatusCode >= 300)
                {
                    int status = tokenResp != null ? tokenResp.StatusCode : 0;
                    Logger.Warning("GoogleAccountSync.TokenExchange failed (HTTP " + status + ")");
                    throw new InvalidOperationException("Failed to exchange Google OAuth authorization code.");
                }

                string accessToken = ExtractJsonString(tokenResp.Body, "access_token");
                string refreshToken = ExtractJsonString(tokenResp.Body, "refresh_token");
                string grantedScope = ExtractJsonString(tokenResp.Body, "scope");
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new InvalidOperationException("Failed to obtain Google OAuth access token.");
                }
                if (!string.IsNullOrEmpty(grantedScope) &&
                    grantedScope.IndexOf("drive.appdata", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    string scopeErr = LocalizationManager.Get("GoogleScopeMissing");
                    ClearStoredCredentials(reauthRequired: true, reasonDetail: scopeErr);
                    Logger.Warning("GoogleAccountSync.SignIn missing drive.appdata scope; re-authorization required.");
                    throw new InvalidOperationException(scopeErr);
                }
                if (string.IsNullOrEmpty(refreshToken))
                {
                    refreshToken = LoadRefreshToken();
                }

                GoogleHttpResult userResp = await _httpTransport.GetAsync(UserInfoEndpoint, accessToken, token).ConfigureAwait(false);
                string email = (userResp != null && userResp.StatusCode >= 200 && userResp.StatusCode < 300)
                    ? ExtractJsonString(userResp.Body, "email")
                    : string.Empty;
                if (string.IsNullOrEmpty(email)) email = "Google Account";

                string existingCloudXml = await DownloadCloudXmlWithTokenAsync(accessToken, token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(existingCloudXml))
                {
                    byte[] xmlBytes = Encoding.UTF8.GetBytes(existingCloudXml);
                    if (xmlBytes.Length <= AppSettings.MaxSettingsFileBytes)
                    {
                        using (var ms = new MemoryStream(xmlBytes))
                        {
                            AppSettings.DeserializeSafe(ms);
                        }
                        SaveLocalMirrorRaw(existingCloudXml);
                    }
                }
                else
                {
                    await UploadCurrentSettingsWithTokenAsync(accessToken, token).ConfigureAwait(false);
                }

                SaveAccountToken(email, refreshToken, DateTime.Now);
                Logger.Info("GoogleAccountSync.SignIn completed successfully.");
                return email;
            }
        }

        public static async Task<bool> UploadCurrentSettingsAsync()
        {
            if (!IsConnected || _shuttingDown) return false;
            LastErrorDetail = string.Empty;

            CancellationToken ct = _shutdownCts.Token;
            bool lockTaken = false;
            try
            {
                await SyncSemaphore.WaitAsync(ct).ConfigureAwait(false);
                lockTaken = true;
                if (!IsConnected || _shuttingDown) return false;

                string accessToken = await RefreshAccessTokenAsync(ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(accessToken))
                {
                    if (string.IsNullOrEmpty(LastErrorDetail))
                        LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                    return false;
                }

                bool ok = await UploadCurrentSettingsWithTokenAsync(accessToken, ct).ConfigureAwait(false);
                if (ok)
                {
                    SaveAccountToken(ConnectedEmail, LoadRefreshToken(), DateTime.Now);
                }
                return ok;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception ex)
            {
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                Logger.Error("GoogleSync.Upload failed (" + ex.GetType().Name + ")");
                return false;
            }
            finally
            {
                if (lockTaken)
                {
                    try { SyncSemaphore.Release(); } catch { }
                }
            }
        }

        public static async Task<bool> RestoreSettingsFromCloudAsync()
        {
            if (!IsConnected || _shuttingDown) return false;
            LastErrorDetail = string.Empty;

            CancellationToken ct = _shutdownCts.Token;
            bool lockTaken = false;
            try
            {
                await SyncSemaphore.WaitAsync(ct).ConfigureAwait(false);
                lockTaken = true;
                if (!IsConnected || _shuttingDown) return false;

                string accessToken = await RefreshAccessTokenAsync(ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(accessToken))
                {
                    if (string.IsNullOrEmpty(LastErrorDetail))
                        LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                    return false;
                }

                string xml = await DownloadCloudXmlWithTokenAsync(accessToken, ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(xml))
                {
                    if (string.IsNullOrEmpty(LastErrorDetail))
                        LastErrorDetail = LocalizationManager.Get("GoogleNoBackupYet");
                    return false;
                }

                byte[] xmlBytes = Encoding.UTF8.GetBytes(xml);
                if (xmlBytes.Length == 0 || xmlBytes.Length > AppSettings.MaxSettingsFileBytes)
                {
                    Logger.Warning("GoogleSync.Restore rejected oversized cloud XML (" + xmlBytes.Length + " bytes).");
                    LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                    return false;
                }

                try
                {
                    using (var validateMs = new MemoryStream(xmlBytes))
                    {
                        AppSettings.DeserializeSafe(validateMs);
                    }
                }
                catch (Exception xmlEx)
                {
                    string errType = xmlEx.GetType().Name + (xmlEx.InnerException != null ? " -> " + xmlEx.InnerException.GetType().Name : string.Empty);
                    Logger.Warning("GoogleSync.Restore rejected invalid cloud XML (" + errType + ")");
                    LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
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
                            using (var ms = new MemoryStream(xmlBytes))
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
                else
                {
                    _suppressNextUpload = true;
                    try
                    {
                        using (var ms = new MemoryStream(xmlBytes))
                        {
                            applied = AppSettings.ApplyXmlStream(ms, preserveStartup: false, saveToDisk: false);
                        }
                    }
                    finally
                    {
                        _suppressNextUpload = false;
                    }
                }
                return applied;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception ex)
            {
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                Logger.Error("GoogleSync.Restore failed (" + ex.GetType().Name + ")");
                return false;
            }
            finally
            {
                if (lockTaken)
                {
                    try { SyncSemaphore.Release(); } catch { }
                }
            }
        }

        public static void TryRestoreFromCloudOnFreshInstallAsync()
        {
            if (!IsConnected || _shuttingDown) return;
            Task.Run(async () =>
            {
                if (_shuttingDown) return;
                try
                {
                    await RestoreSettingsFromCloudAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.Warning("GoogleSync.FreshInstallRestore failed (" + ex.GetType().Name + ")");
                }
            });
        }

        public static AppSettings TryRestoreLocalMirror()
        {
            return TryRestoreLocalMirrorFromPath(MirrorXmlPath);
        }

        public static AppSettings TryRestoreLocalMirrorFromPath(string mirrorPath)
        {
            try
            {
                return AppSettings.LoadFromFileSafe(mirrorPath);
            }
            catch (Exception ex)
            {
                string errType = ex.GetType().Name + (ex.InnerException != null ? " -> " + ex.InnerException.GetType().Name : string.Empty);
                Logger.Warning("GoogleAccountSync.TryRestoreLocalMirror failed (" + errType + ")");
                return null;
            }
        }

        public static void NotifySettingsSaved(string settingsFilePath)
        {
            if (_suppressNextUpload || _shuttingDown) return;

            try
            {
                if (!string.IsNullOrWhiteSpace(settingsFilePath) && File.Exists(settingsFilePath))
                {
                    EnsureVaultDir();
                    WriteFileAtomic(MirrorXmlPath, File.ReadAllBytes(settingsFilePath));
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.UpdateLocalMirror failed (" + ex.GetType().Name + ")");
            }

            if (!IsConnected || !AppSettings.Current.GoogleAutoSyncEnabled) return;

            lock (LifecycleGate)
            {
                if (_shuttingDown) return;
                if (_uploadDebounceTimer == null)
                {
                    _uploadDebounceTimer = new Timer(OnUploadTimerFired, null, DefaultDebounceMs, Timeout.Infinite);
                }
                else
                {
                    _uploadDebounceTimer.Change(DefaultDebounceMs, Timeout.Infinite);
                }
            }
        }

        private static void OnUploadTimerFired(object state)
        {
            if (_shuttingDown || !AppSettings.Current.GoogleAutoSyncEnabled) return;
            Task.Run(async () =>
            {
                if (_shuttingDown || !AppSettings.Current.GoogleAutoSyncEnabled) return;
                try { await UploadCurrentSettingsAsync().ConfigureAwait(false); }
                catch (Exception ex) { Logger.Warning("GoogleSync.DebouncedUpload failed (" + ex.GetType().Name + ")"); }
            });
        }

        public static string ComputePkceCodeChallenge(string codeVerifier)
        {
            if (string.IsNullOrEmpty(codeVerifier))
            {
                throw new ArgumentException("Code verifier cannot be empty.", "codeVerifier");
            }
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
                return Base64UrlEncode(hash);
            }
        }

        public static bool ValidateOAuthCallbackState(string expectedState, string returnedState)
        {
            if (string.IsNullOrEmpty(expectedState) || string.IsNullOrEmpty(returnedState))
            {
                return false;
            }
            return UpdateChecker.FixedTimeEqualsAscii(expectedState, returnedState);
        }

        public static string ProtectTokenDpapi(string plainText)
        {
            if (plainText == null) return string.Empty;
            byte[] raw = Encoding.UTF8.GetBytes(plainText);
            byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(enc);
        }

        public static string UnprotectTokenDpapi(string base64Cipher)
        {
            if (string.IsNullOrEmpty(base64Cipher)) return string.Empty;
            byte[] enc = Convert.FromBase64String(base64Cipher);
            byte[] raw = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(raw);
        }

        private static async Task<bool> UploadCurrentSettingsWithTokenAsync(string accessToken, CancellationToken ct)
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

            string existingFileId = await FindCloudFileIdAsync(accessToken, ct).ConfigureAwait(false);
            GoogleHttpResult resp;
            if (!string.IsNullOrEmpty(existingFileId))
            {
                string patchUrl = DriveUploadEndpoint + "/" + Uri.EscapeDataString(existingFileId) + "?uploadType=media";
                resp = await _httpTransport.SendBytesAsync("PATCH", patchUrl, accessToken, "application/xml; charset=utf-8", xmlBytes, ct).ConfigureAwait(false);
            }
            else
            {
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
                resp = await _httpTransport.SendBytesAsync("POST", createUrl, accessToken, "multipart/related; boundary=" + boundary, mpBytes, ct).ConfigureAwait(false);
            }

            return HandleDriveResponseStatus("GoogleSync.Upload", resp);
        }

        private static async Task<string> DownloadCloudXmlWithTokenAsync(string accessToken, CancellationToken ct)
        {
            string fileId = await FindCloudFileIdAsync(accessToken, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(fileId)) return null;

            string dlUrl = DriveFilesEndpoint + "/" + Uri.EscapeDataString(fileId) + "?alt=media";
            GoogleHttpResult resp = await _httpTransport.GetAsync(dlUrl, accessToken, ct).ConfigureAwait(false);
            if (!HandleDriveResponseStatus("GoogleSync.Download", resp)) return null;
            return resp.Body;
        }

        private static async Task<string> FindCloudFileIdAsync(string accessToken, CancellationToken ct)
        {
            string listUrl = DriveFilesEndpoint
                + "?spaces=appDataFolder&pageSize=5&fields=files(id,name,modifiedTime)&q="
                + Uri.EscapeDataString("name='" + CloudFileName + "' and trashed=false");
            GoogleHttpResult resp = await _httpTransport.GetAsync(listUrl, accessToken, ct).ConfigureAwait(false);
            if (!HandleDriveResponseStatus("GoogleSync.ListFiles", resp)) return null;
            if (string.IsNullOrEmpty(resp.Body)) return null;

            Match filesMatch = Regex.Match(resp.Body, "\"files\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!filesMatch.Success) return null;
            return ExtractJsonString(filesMatch.Groups[1].Value, "id");
        }

        private static async Task<string> RefreshAccessTokenAsync(CancellationToken ct)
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

            GoogleHttpResult resp = await _httpTransport.PostFormAsync(TokenEndpoint, body, ct).ConfigureAwait(false);
            if (resp == null || resp.IsNetworkError)
            {
                // Transient network error: MUST keep existing valid refresh token intact!
                string errKind = resp != null && !string.IsNullOrEmpty(resp.ErrorType) ? resp.ErrorType : "NetworkError";
                Logger.Warning("GoogleSync.RefreshToken transient network failure (" + errKind + "); keeping stored credentials.");
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                return null;
            }

            if (resp.StatusCode >= 200 && resp.StatusCode < 300)
            {
                string newRefresh = ExtractJsonString(resp.Body, "refresh_token");
                if (!string.IsNullOrEmpty(newRefresh))
                {
                    SaveAccountToken(ConnectedEmail, newRefresh, LastSyncedLocalTime);
                }
                return ExtractJsonString(resp.Body, "access_token");
            }

            // Check for revoked / invalid refresh token (invalid_grant)
            string errBody = resp.Body ?? string.Empty;
            if ((resp.StatusCode == 400 || resp.StatusCode == 401) &&
                errBody.IndexOf("invalid_grant", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Logger.Warning("GoogleSync.RefreshToken received HTTP " + resp.StatusCode + " invalid_grant; clearing invalid credentials, re-authorization required.");
                ClearStoredCredentials(reauthRequired: true, reasonDetail: "Google account access was revoked. Please sign in again.");
                return null;
            }

            // Server 5xx or temporary error: do NOT delete valid refresh token
            Logger.Warning("GoogleSync.RefreshToken failed with HTTP " + resp.StatusCode + "; preserving stored credentials.");
            LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
            return null;
        }

        private static bool HandleDriveResponseStatus(string operation, GoogleHttpResult resp)
        {
            if (resp == null || resp.IsNetworkError)
            {
                string errKind = resp != null && !string.IsNullOrEmpty(resp.ErrorType) ? resp.ErrorType : "NetworkError";
                Logger.Warning(operation + " transient network error (" + errKind + ")");
                LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
                return false;
            }

            if (resp.StatusCode >= 200 && resp.StatusCode < 300)
            {
                return true;
            }

            string errBody = resp.Body ?? string.Empty;
            if (errBody.IndexOf("ACCESS_TOKEN_SCOPE_INSUFFICIENT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                errBody.IndexOf("insufficientPermissions", StringComparison.OrdinalIgnoreCase) >= 0 ||
                errBody.IndexOf("Insufficient Permission", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Logger.Warning(operation + " failed with HTTP " + resp.StatusCode + " (insufficient scope); clearing credentials, re-authorization required.");
                ClearStoredCredentials(reauthRequired: true, reasonDetail: LocalizationManager.Get("GoogleScopeMissing"));
                return false;
            }

            if (errBody.IndexOf("accessNotConfigured", StringComparison.OrdinalIgnoreCase) >= 0 ||
                errBody.IndexOf("SERVICE_DISABLED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Logger.Warning(operation + " failed with HTTP " + resp.StatusCode + " (Drive API disabled).");
                LastErrorDetail = LocalizationManager.Get("GoogleDriveApiDisabled");
                return false;
            }

            Logger.Warning(operation + " failed with HTTP " + resp.StatusCode);
            LastErrorDetail = LocalizationManager.Get("GoogleSyncErrGeneric");
            return false;
        }

        private static void SaveLocalMirrorRaw(string xml)
        {
            try
            {
                EnsureVaultDir();
                WriteFileAtomic(MirrorXmlPath, Encoding.UTF8.GetBytes(xml ?? string.Empty));
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.SaveLocalMirror failed (" + ex.GetType().Name + ")");
            }
        }

        private static async Task<HttpListenerContext> WaitForCallbackAsync(HttpListener listener, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using (ct.Register(() => { try { listener.Stop(); } catch { } }))
            {
                try
                {
                    return await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (HttpListenerException)
                {
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    throw;
                }
                catch (ObjectDisposedException)
                {
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    throw;
                }
            }
        }

        private static void SendBrowserCompletionHtml(HttpListenerResponse resp, bool ok, int statusCode)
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
                resp.StatusCode = statusCode;
                resp.ContentType = "text/html; charset=utf-8";
                resp.ContentLength64 = buf.Length;
                resp.OutputStream.Write(buf, 0, buf.Length);
                resp.OutputStream.Close();
            }
            catch { }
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

        private static string Base64UrlEncode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static void EnsureVaultDir()
        {
            if (!Directory.Exists(_vaultDir))
            {
                Directory.CreateDirectory(_vaultDir);
            }
        }

        private static void WriteFileAtomic(string path, byte[] bytes)
        {
            EnsureVaultDir();
            string tmp = path + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(tmp, path, null, true);
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                }
            }
        }

        private static void WriteDpapiFile(string path, string plainText)
        {
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(plainText ?? string.Empty);
                byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                WriteFileAtomic(path, enc);
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.WriteDpapiFile failed (" + ex.GetType().Name + ")");
            }
        }

        /// <summary>
        /// Reads a DPAPI-protected credential file. If a legacy plaintext credential file is detected,
        /// transparently migrates it in-place to Windows DPAPI (CurrentUser) protection.
        /// </summary>
        private static string ReadDpapiFileWithMigration(string path, bool isAccountFile)
        {
            if (!File.Exists(path)) return string.Empty;

            byte[] fileBytes;
            try
            {
                fileBytes = File.ReadAllBytes(path);
                if (fileBytes.Length == 0 || fileBytes.Length > 65536) return string.Empty;
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.ReadCredentialFile failed (" + ex.GetType().Name + ")");
                return string.Empty;
            }

            try
            {
                byte[] raw = ProtectedData.Unprotect(fileBytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch (CryptographicException)
            {
                // Safe legacy plaintext fallback + automatic DPAPI migration
                string candidate = TryParseLegacyPlaintext(fileBytes, isAccountFile);
                if (!string.IsNullOrEmpty(candidate))
                {
                    Logger.Info("GoogleAccountSync migrated legacy plaintext credential file to Windows DPAPI.");
                    WriteDpapiFile(path, candidate);
                    return candidate;
                }

                Logger.Warning("GoogleAccountSync.ReadDpapiFile failed (CryptographicException: unreadable or corrupted data).");
                return string.Empty;
            }
            catch (Exception ex)
            {
                Logger.Warning("GoogleAccountSync.ReadDpapiFile failed (" + ex.GetType().Name + ")");
                return string.Empty;
            }
        }

        private static string TryParseLegacyPlaintext(byte[] bytes, bool isAccountFile)
        {
            try
            {
                // Reject binary/control garbage
                for (int i = 0; i < bytes.Length; i++)
                {
                    byte b = bytes[i];
                    if (b == 0 || (b < 9 && b != 0) || (b > 13 && b < 32)) return null;
                }

                string text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                string[] lines = text.Split('\n');
                if (lines.Length < 2) return null;

                string line0 = lines[0].Trim();
                string line1 = lines[1].Trim();
                if (string.IsNullOrEmpty(line0)) return null;

                if (isAccountFile)
                {
                    // Legacy account format: line0 = email (or label), line1 = non-empty refresh_token
                    if (line0.IndexOf('@') > 0 && !string.IsNullOrEmpty(line1))
                    {
                        return text;
                    }
                    return null;
                }

                // Legacy client format: line0 = client_id (.apps.googleusercontent.com)
                if (line0.IndexOf(".apps.googleusercontent.com", StringComparison.OrdinalIgnoreCase) > 0)
                {
                    return text;
                }
                return null;
            }
            catch
            {
                return null;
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
