using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ModernFlyouts.Core
{
    public sealed class ReleaseUpdateInfo
    {
        public string TagName { get; set; }
        public Version Version { get; set; }
        public string ReleaseNotes { get; set; }
        public string ReleasePageUrl { get; set; }
        public string SetupDownloadUrl { get; set; }
        public string PortableDownloadUrl { get; set; }
        public string ChecksumsDownloadUrl { get; set; }
        public string ChecksumsSignatureUrl { get; set; }
    }

    public sealed class UpdateVerificationResult
    {
        public bool IsSuccess { get; set; }
        public bool ManifestSignatureVerified { get; set; }
        public bool Sha256Verified { get; set; }
        public bool AuthenticodeVerified { get; set; }
        public string ComputedSha256 { get; set; }
        public string PublisherSubject { get; set; }
        public string FailureReason { get; set; }
    }

    public sealed class UpdateHttpResponse : IDisposable
    {
        public HttpStatusCode StatusCode { get; set; }
        public string LocationHeader { get; set; }
        public long? ContentLength { get; set; }
        public Stream BodyStream { get; set; }

        public void Dispose()
        {
            if (BodyStream != null)
            {
                try { BodyStream.Dispose(); } catch { }
                BodyStream = null;
            }
        }
    }

    public interface IUpdateHttpTransport
    {
        Task<UpdateHttpResponse> SendAsync(string method, string url, string acceptHeader, CancellationToken ct);
    }

    internal sealed class HttpWebRequestUpdateTransport : IUpdateHttpTransport
    {
        public async Task<UpdateHttpResponse> SendAsync(string method, string url, string acceptHeader, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.AllowAutoRedirect = false; // Every redirect MUST be validated explicitly
            req.UserAgent = "SwiftFlyouts/" + UpdateChecker.GetCurrentVersion().ToString();
            if (!string.IsNullOrEmpty(acceptHeader))
            {
                req.Accept = acceptHeader;
            }
            req.Timeout = 10000;
            req.ReadWriteTimeout = 15000;

            using (ct.Register(() => { try { req.Abort(); } catch { } }))
            {
                HttpWebResponse resp = null;
                try
                {
                    resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
                }
                catch (WebException wex)
                {
                    resp = wex.Response as HttpWebResponse;
                    if (resp == null)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                        throw;
                    }
                }

                long? contentLen = resp.ContentLength >= 0 ? (long?)resp.ContentLength : null;
                string location = resp.Headers["Location"];
                Stream stream = resp.GetResponseStream();

                return new UpdateHttpResponse
                {
                    StatusCode = resp.StatusCode,
                    LocationHeader = location,
                    ContentLength = contentLen,
                    BodyStream = new ResponseDisposingStream(resp, stream)
                };
            }
        }

        private sealed class ResponseDisposingStream : Stream
        {
            private readonly HttpWebResponse _response;
            private readonly Stream _inner;

            public ResponseDisposingStream(HttpWebResponse response, Stream inner)
            {
                _response = response;
                _inner = inner;
            }

            public override bool CanRead { get { return _inner != null && _inner.CanRead; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count)
            {
                return _inner == null ? 0 : _inner.Read(buffer, offset, count);
            }
            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return _inner == null ? Task.FromResult(0) : _inner.ReadAsync(buffer, offset, count, cancellationToken);
            }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (_inner != null) { try { _inner.Dispose(); } catch { } }
                    if (_response != null) { try { _response.Dispose(); } catch { } }
                }
                base.Dispose(disposing);
            }
        }
    }

    public static class UpdateChecker
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/nnursultans/ModernFlyouts/releases/latest";
        private const string LatestReleaseWebUrl = "https://github.com/nnursultans/ModernFlyouts/releases/latest";
        private const int MaxRedirects = 5;
        private const int MaxManifestBytes = 65536;
        private const int MaxSignatureBytes = 4096;

        public const long MinInstallerBytes = 51200;
        public const long MaxInstallerBytes = 50 * 1024 * 1024; // 50 MB hard cap

        private static readonly Regex StrictTagRegex = new Regex(
            @"^v?\d+\.\d+\.\d+(?:\.\d+)?$",
            RegexOptions.Compiled);

        private static readonly Regex Sha256HexRegex = new Regex(
            @"^[0-9a-fA-F]{64}$",
            RegexOptions.Compiled);

        private static readonly string[] TrustedReleaseHosts = new[]
        {
            "api.github.com",
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        private static readonly string[] TrustedDownloadHosts = new[]
        {
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        private static readonly string UpdatesStagingDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwiftFlyoutsSync",
            "Updates");

        private static IUpdateHttpTransport _transport = new HttpWebRequestUpdateTransport();

        /// <summary>
        /// Public RSA-2048 key (XML format, Modulus + Exponent only) used to verify SHA256SUMS.txt.sig
        /// detached signatures generated by the release workflow.
        /// </summary>
        public static string TrustedManifestPublicKeyXml =
            "<RSAKeyValue><Modulus>vO887Ob7loHbe26aAhUyGouxQ3u3H5n9fhTH6KGP0M4twk8jxMCyFRrhl5Gs8dF7kCZsDCpc1EofhCnM9U5byuQsa/QGWs1UIhGOG8uM1RSPSJwFw9gZtOYn54TAqM88QlKoZuUmi/04rqtcFHSZQFTq2zCwZevXblhFHAJl9QqOb2Dv6B3dSoWBXDvYJbTuNH+gwx1iECiUPctY6nBnkhFx+DSQhjquoJKw39XvrIVVO7GboTVCrSEcJJfC/bgQQojQk3e3jxlscq9plEA3M4qWPUbUE5YYx7miYvaCJxa3tT/+NFP2E/aHkCTgi0FYQ3Xc16m6tORO2exnN3EHjQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        /// <summary>
        /// Expected Authenticode certificate subject substring once a code-signing certificate is provisioned.
        /// </summary>
        public static string ExpectedPublisherSubject = "CN=7D3BB1CA-4359-4AA0-AFE8-846B00E80C42";

        /// <summary>
        /// When true (default), SHA256SUMS.txt MUST be authenticated by a valid SHA256SUMS.txt.sig signature
        /// verified against TrustedManifestPublicKeyXml before any installer can be executed.
        /// </summary>
        public static bool RequireSignedManifest = true;

        /// <summary>
        /// When true, installers must also carry a valid Windows Authenticode signature matching ExpectedPublisherSubject.
        /// Note: Signed binaries with invalid/tampered/mismatched signatures are ALWAYS rejected even when this is false.
        /// </summary>
        public static bool RequireAuthenticodeSignature = false;

        /// <summary>
        /// Injectable HTTP transport for deterministic unit testing without real network calls.
        /// </summary>
        public static IUpdateHttpTransport HttpTransport
        {
            get { return _transport; }
            set { _transport = value ?? new HttpWebRequestUpdateTransport(); }
        }

        public static string LastVerificationError { get; private set; }

        public static Version GetCurrentVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static bool IsValidReleaseTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return false;
            return StrictTagRegex.IsMatch(tag.Trim());
        }

        public static bool IsTrustedDownloadUrl(string url)
        {
            return IsTrustedUrlInternal(url, TrustedDownloadHosts);
        }

        public static bool IsTrustedReleaseUrl(string url)
        {
            return IsTrustedUrlInternal(url, TrustedReleaseHosts);
        }

        private static bool IsTrustedUrlInternal(string url, string[] allowedHosts)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (url.IndexOf("..", StringComparison.Ordinal) >= 0) return false;

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            if (uri.Port != 443) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
            if (uri.HostNameType != UriHostNameType.Dns) return false; // Blocks IPv4/IPv6 literals
            if (uri.IsLoopback) return false;
            if (uri.AbsolutePath.IndexOf("..", StringComparison.Ordinal) >= 0) return false;

            string host = (uri.Host ?? string.Empty).Trim().TrimEnd('.');
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            IPAddress parsedIp;
            if (IPAddress.TryParse(host, out parsedIp)) return false;

            for (int i = 0; i < allowedHosts.Length; i++)
            {
                if (string.Equals(host, allowedHosts[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static void CleanupOldUpdateInstallers()
        {
            try
            {
                if (Directory.Exists(UpdatesStagingDir))
                {
                    foreach (string file in Directory.GetFiles(UpdatesStagingDir, "*"))
                    {
                        SafeDeleteFile(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Cleaning updates staging directory", ex);
            }

            // Also clean legacy %TEMP% files from pre-v1.7.7 versions
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (string pattern in new[] { "SwiftFlyouts_Setup_*.exe", "ModernFlyouts_Setup_*.exe" })
                {
                    foreach (string file in Directory.GetFiles(tempDir, pattern))
                    {
                        SafeDeleteFile(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Cleaning legacy temp installers", ex);
            }
        }

        public static Task<ReleaseUpdateInfo> CheckForUpdateAsync()
        {
            return CheckForUpdateAsync(isAutomatic: false, ct: CancellationToken.None);
        }

        public static Task<ReleaseUpdateInfo> CheckForUpdateAsync(bool isAutomatic, CancellationToken ct = default(CancellationToken))
        {
            return CheckForUpdateAsync(isAutomatic, GetCurrentVersion(), ct);
        }

        public static async Task<ReleaseUpdateInfo> CheckForUpdateAsync(bool isAutomatic, Version currentVersion, CancellationToken ct)
        {
            if (NativeMethods.IsPackagedMsix)
            {
                return null;
            }

            if (isAutomatic && !AppSettings.Current.AutoCheckUpdatesEnabled)
            {
                return null;
            }

            ct.ThrowIfCancellationRequested();
            Version current = currentVersion ?? GetCurrentVersion();

            ReleaseUpdateInfo apiResult = await TryCheckViaGitHubApiAsync(current, ct).ConfigureAwait(false);
            if (apiResult != null)
            {
                return apiResult;
            }

            ct.ThrowIfCancellationRequested();
            return await TryCheckViaWebRedirectAsync(current, ct).ConfigureAwait(false);
        }

        private static async Task<ReleaseUpdateInfo> TryCheckViaGitHubApiAsync(Version current, CancellationToken ct)
        {
            try
            {
                byte[] jsonBytes = await SendFollowingValidatedRedirectsAsync(
                    "GET",
                    LatestReleaseApiUrl,
                    "application/vnd.github+json",
                    TrustedReleaseHosts,
                    256 * 1024,
                    ct).ConfigureAwait(false);

                if (jsonBytes == null || jsonBytes.Length == 0) return null;
                string json = Encoding.UTF8.GetString(jsonBytes);
                if (string.IsNullOrWhiteSpace(json)) return null;

                Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (!tagMatch.Success) return null;

                string tag = tagMatch.Groups[1].Value.Trim();
                if (!IsValidReleaseTag(tag))
                {
                    Logger.Warning("Rejected untrusted release tag format from GitHub API: " + tag);
                    return null;
                }

                Version latest = ParseTagVersion(tag);
                if (latest == null || latest <= current) return null;

                Match htmlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
                string pageUrl = (htmlMatch.Success && IsTrustedDownloadUrl(htmlMatch.Groups[1].Value))
                    ? htmlMatch.Groups[1].Value
                    : "https://github.com/nnursultans/ModernFlyouts/releases/tag/" + tag;

                string notes = ExtractJsonStringField(json, "body");

                string setupUrl = null;
                string portableUrl = null;
                string checksumsUrl = null;
                string checksumsSigUrl = null;
                MatchCollection assetMatches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+)\"");
                foreach (Match m in assetMatches)
                {
                    string url = m.Groups[1].Value;
                    if (!IsTrustedDownloadUrl(url)) continue;

                    if (url.EndsWith("/SwiftFlyouts_Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = url;
                    }
                    else if (setupUrl == null && url.EndsWith("/ModernFlyouts_Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = url;
                    }
                    else if (url.EndsWith("/SwiftFlyouts.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        portableUrl = url;
                    }
                    else if (portableUrl == null && url.EndsWith("/ModernFlyouts.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        portableUrl = url;
                    }
                    else if (url.EndsWith("/SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        checksumsUrl = url;
                    }
                    else if (url.EndsWith("/SHA256SUMS.txt.sig", StringComparison.OrdinalIgnoreCase))
                    {
                        checksumsSigUrl = url;
                    }
                }

                return new ReleaseUpdateInfo
                {
                    TagName = tag,
                    Version = latest,
                    ReleaseNotes = CleanNotesForDisplay(notes),
                    ReleasePageUrl = pageUrl,
                    SetupDownloadUrl = setupUrl,
                    PortableDownloadUrl = portableUrl,
                    ChecksumsDownloadUrl = checksumsUrl,
                    ChecksumsSignatureUrl = checksumsSigUrl
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warning("GitHub API update check failed; falling back to redirect", ex);
                return null;
            }
        }

        private static async Task<ReleaseUpdateInfo> TryCheckViaWebRedirectAsync(Version current, CancellationToken ct)
        {
            try
            {
                if (!IsTrustedDownloadUrl(LatestReleaseWebUrl)) return null;

                string location = null;
                using (UpdateHttpResponse resp = await _transport.SendAsync("HEAD", LatestReleaseWebUrl, null, ct).ConfigureAwait(false))
                {
                    if (resp == null || !IsRedirectStatus(resp.StatusCode)) return null;
                    location = resp.LocationHeader;
                }

                if (string.IsNullOrWhiteSpace(location)) return null;

                Uri resolved;
                if (!Uri.TryCreate(new Uri(LatestReleaseWebUrl), location, out resolved)) return null;
                string resolvedUrl = resolved.AbsoluteUri;

                if (!IsTrustedDownloadUrl(resolvedUrl))
                {
                    Logger.Warning("Rejected untrusted redirect destination during update check: " + resolvedUrl);
                    return null;
                }

                Match m = Regex.Match(resolved.AbsolutePath, "^/nnursultans/ModernFlyouts/releases/tag/([^/?#]+)$", RegexOptions.IgnoreCase);
                if (!m.Success) return null;

                string tag = m.Groups[1].Value.Trim();
                if (!IsValidReleaseTag(tag))
                {
                    Logger.Warning("Rejected untrusted release tag format from redirect: " + tag);
                    return null;
                }

                Version latest = ParseTagVersion(tag);
                if (latest == null || latest <= current) return null;

                string baseDownload = "https://github.com/nnursultans/ModernFlyouts/releases/download/" + tag;
                return new ReleaseUpdateInfo
                {
                    TagName = tag,
                    Version = latest,
                    ReleaseNotes = string.Empty,
                    ReleasePageUrl = "https://github.com/nnursultans/ModernFlyouts/releases/tag/" + tag,
                    SetupDownloadUrl = baseDownload + "/SwiftFlyouts_Setup.exe",
                    PortableDownloadUrl = baseDownload + "/SwiftFlyouts.exe",
                    ChecksumsDownloadUrl = baseDownload + "/SHA256SUMS.txt",
                    ChecksumsSignatureUrl = baseDownload + "/SHA256SUMS.txt.sig"
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warning("Fallback redirect update check failed", ex);
                return null;
            }
        }

        public static Task<string> DownloadFullInstallerAsync(ReleaseUpdateInfo info, Action<int> onProgressPercent)
        {
            return DownloadFullInstallerAsync(info, onProgressPercent, CancellationToken.None);
        }

        public static async Task<string> DownloadFullInstallerAsync(
            ReleaseUpdateInfo info,
            Action<int> onProgressPercent,
            CancellationToken ct)
        {
            LastVerificationError = null;
            if (info == null || NativeMethods.IsPackagedMsix) return null;

            string url = info.SetupDownloadUrl;
            if (!IsTrustedDownloadUrl(url))
            {
                LastVerificationError = "Untrusted installer download URL.";
                Logger.Error("UpdateChecker rejected untrusted download URL: " + url);
                return null;
            }

            if (RequireSignedManifest && string.IsNullOrWhiteSpace(TrustedManifestPublicKeyXml))
            {
                LastVerificationError = "Release manifest signing key is not configured. Automatic installation is disabled for security; install manually from GitHub Releases.";
                Logger.Warning("UpdateChecker blocked automatic install: " + LastVerificationError);
                return null;
            }

            string partFile = null;
            string finalFile = null;
            try
            {
                ct.ThrowIfCancellationRequested();

                // 1. Download SHA256SUMS.txt manifest (with redirect validation and strict size cap)
                string checksumUrl = info.ChecksumsDownloadUrl;
                if (string.IsNullOrWhiteSpace(checksumUrl) && IsValidReleaseTag(info.TagName))
                {
                    checksumUrl = "https://github.com/nnursultans/ModernFlyouts/releases/download/" + info.TagName.Trim() + "/SHA256SUMS.txt";
                }
                if (!IsTrustedDownloadUrl(checksumUrl))
                {
                    LastVerificationError = "Untrusted or missing SHA-256 manifest URL.";
                    Logger.Error("UpdateChecker aborted: " + LastVerificationError);
                    return null;
                }

                byte[] manifestBytes = await SendFollowingValidatedRedirectsAsync(
                    "GET",
                    checksumUrl,
                    null,
                    TrustedDownloadHosts,
                    MaxManifestBytes,
                    ct).ConfigureAwait(false);

                if (manifestBytes == null || manifestBytes.Length == 0)
                {
                    LastVerificationError = "Release SHA-256 manifest (SHA256SUMS.txt) is missing or empty.";
                    Logger.Error("UpdateChecker aborted: " + LastVerificationError);
                    return null;
                }

                // 2. Authenticate manifest via detached cryptographic signature (SHA256SUMS.txt.sig)
                bool manifestSigOk = false;
                if (RequireSignedManifest)
                {
                    string sigUrl = info.ChecksumsSignatureUrl;
                    if (string.IsNullOrWhiteSpace(sigUrl) && IsValidReleaseTag(info.TagName))
                    {
                        sigUrl = "https://github.com/nnursultans/ModernFlyouts/releases/download/" + info.TagName.Trim() + "/SHA256SUMS.txt.sig";
                    }
                    if (!IsTrustedDownloadUrl(sigUrl))
                    {
                        LastVerificationError = "Untrusted or missing manifest signature URL.";
                        Logger.Critical("UpdateChecker aborted: " + LastVerificationError);
                        return null;
                    }

                    byte[] sigBytes = await SendFollowingValidatedRedirectsAsync(
                        "GET",
                        sigUrl,
                        null,
                        TrustedDownloadHosts,
                        MaxSignatureBytes,
                        ct).ConfigureAwait(false);

                    if (sigBytes == null || sigBytes.Length == 0)
                    {
                        LastVerificationError = "Manifest signature (SHA256SUMS.txt.sig) is missing.";
                        Logger.Critical("UpdateChecker aborted: " + LastVerificationError);
                        return null;
                    }

                    string sigText = Encoding.UTF8.GetString(sigBytes).Trim();
                    if (!VerifyManifestSignature(manifestBytes, sigText, TrustedManifestPublicKeyXml))
                    {
                        LastVerificationError = "Manifest cryptographic signature verification failed.";
                        Logger.Critical("UpdateChecker aborted: " + LastVerificationError);
                        return null;
                    }
                    manifestSigOk = true;
                }

                string manifestText = Encoding.UTF8.GetString(manifestBytes);
                string assetFileName = Path.GetFileName(new Uri(url).AbsolutePath);
                string expectedSha256 = ParseSha256Manifest(manifestText, assetFileName);
                if (string.IsNullOrEmpty(expectedSha256))
                {
                    LastVerificationError = "SHA256SUMS.txt is corrupted or does not contain a valid SHA-256 entry for " + assetFileName + ".";
                    Logger.Error("UpdateChecker aborted: " + LastVerificationError);
                    return null;
                }

                // 3. Download installer into dedicated per-user staging directory with per-redirect validation & size limit
                if (!Directory.Exists(UpdatesStagingDir))
                {
                    Directory.CreateDirectory(UpdatesStagingDir);
                }

                string verToken = (info.Version != null ? info.Version.ToString() : "latest");
                string nonce = Guid.NewGuid().ToString("N");
                partFile = Path.Combine(UpdatesStagingDir, "SwiftFlyouts_Setup_" + verToken + "_" + nonce + ".part");
                finalFile = Path.Combine(UpdatesStagingDir, "SwiftFlyouts_Setup_" + verToken + "_" + nonce + ".exe");

                bool downloaded = await DownloadFileWithValidatedRedirectsAsync(
                    url,
                    partFile,
                    MaxInstallerBytes,
                    onProgressPercent,
                    ct).ConfigureAwait(false);

                if (!downloaded)
                {
                    SafeDeleteFile(partFile);
                    return null;
                }

                // 4. Verify SHA-256 + Authenticode + expected publisher BEFORE renaming to .exe
                UpdateVerificationResult verification = VerifyDownloadedInstaller(
                    partFile,
                    expectedSha256,
                    RequireAuthenticodeSignature,
                    ExpectedPublisherSubject);
                verification.ManifestSignatureVerified = manifestSigOk;

                if (!verification.IsSuccess)
                {
                    LastVerificationError = verification.FailureReason;
                    Logger.Critical("UpdateChecker verification FAILED: " + verification.FailureReason);
                    SafeDeleteFile(partFile);
                    return null;
                }

                File.Move(partFile, finalFile);
                partFile = null;
                Logger.Info("Update installer verified and staged (ManifestSig=" + manifestSigOk + ", SHA256=OK, Authenticode=" + verification.AuthenticodeVerified + ").");
                return finalFile;
            }
            catch (OperationCanceledException)
            {
                LastVerificationError = "Update download was cancelled.";
                Logger.Info("Update download cancelled by user.");
                SafeDeleteFile(partFile);
                SafeDeleteFile(finalFile);
                throw;
            }
            catch (Exception ex)
            {
                if (string.IsNullOrEmpty(LastVerificationError))
                {
                    LastVerificationError = "Download or verification failed (" + ex.GetType().Name + ").";
                }
                Logger.Error("Downloading/verifying full installer", ex);
                SafeDeleteFile(partFile);
                SafeDeleteFile(finalFile);
                return null;
            }
        }

        public static bool VerifyManifestSignature(byte[] manifestBytes, string base64Signature, string rsaPublicKeyXml)
        {
            if (manifestBytes == null || manifestBytes.Length == 0) return false;
            if (string.IsNullOrWhiteSpace(base64Signature) || string.IsNullOrWhiteSpace(rsaPublicKeyXml)) return false;

            try
            {
                byte[] signatureBytes = Convert.FromBase64String(base64Signature.Trim());
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(rsaPublicKeyXml);
                    return rsa.VerifyData(manifestBytes, CryptoConfig.MapNameToOID("SHA256"), signatureBytes);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Manifest signature verification error (" + ex.GetType().Name + ")");
                return false;
            }
        }

        public static UpdateVerificationResult VerifyDownloadedInstaller(
            string installerPath,
            string expectedSha256Hex,
            bool requireAuthenticode,
            string expectedPublisherSubstring)
        {
            var res = new UpdateVerificationResult();

            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
            {
                res.FailureReason = "Installer file does not exist.";
                return res;
            }

            var fi = new FileInfo(installerPath);
            if (fi.Length < MinInstallerBytes || fi.Length > MaxInstallerBytes)
            {
                res.FailureReason = "Installer file size is outside allowed bounds (" + fi.Length + " bytes).";
                return res;
            }

            string actualSha256 = ComputeFileSha256(installerPath);
            res.ComputedSha256 = actualSha256;

            if (string.IsNullOrEmpty(expectedSha256Hex) ||
                !Sha256HexRegex.IsMatch(expectedSha256Hex) ||
                !FixedTimeEqualsAscii(actualSha256, expectedSha256Hex.ToLowerInvariant()))
            {
                res.FailureReason = "SHA-256 checksum mismatch or missing expected hash.";
                return res;
            }
            res.Sha256Verified = true;

            string publisher;
            string authError;
            bool isSignedAndTrusted;
            bool hasSignatureBlock;
            VerifyAuthenticodeInternal(installerPath, expectedPublisherSubstring, out isSignedAndTrusted, out hasSignatureBlock, out publisher, out authError);

            res.PublisherSubject = publisher;
            res.AuthenticodeVerified = isSignedAndTrusted;

            if (hasSignatureBlock && !isSignedAndTrusted)
            {
                res.FailureReason = "Authenticode signature or publisher verification failed: " + authError;
                return res;
            }

            if (requireAuthenticode && !isSignedAndTrusted)
            {
                res.FailureReason = "Authenticode signature is required: " + authError;
                return res;
            }

            res.IsSuccess = true;
            return res;
        }

        private static async Task<byte[]> SendFollowingValidatedRedirectsAsync(
            string method,
            string initialUrl,
            string acceptHeader,
            string[] allowedHosts,
            int maxBytes,
            CancellationToken ct)
        {
            string currentUrl = initialUrl;
            for (int hop = 0; hop <= MaxRedirects; hop++)
            {
                ct.ThrowIfCancellationRequested();
                if (!IsTrustedUrlInternal(currentUrl, allowedHosts))
                {
                    LastVerificationError = "Blocked untrusted URL or redirect: " + currentUrl;
                    Logger.Warning(LastVerificationError);
                    return null;
                }

                using (UpdateHttpResponse resp = await _transport.SendAsync(method, currentUrl, acceptHeader, ct).ConfigureAwait(false))
                {
                    if (resp == null) return null;

                    if (IsRedirectStatus(resp.StatusCode))
                    {
                        if (hop == MaxRedirects || string.IsNullOrWhiteSpace(resp.LocationHeader))
                        {
                            LastVerificationError = "Too many redirects or missing Location header.";
                            return null;
                        }

                        Uri nextUri;
                        if (!Uri.TryCreate(new Uri(currentUrl), resp.LocationHeader, out nextUri))
                        {
                            LastVerificationError = "Malformed redirect Location header.";
                            return null;
                        }
                        currentUrl = nextUri.AbsoluteUri;
                        continue;
                    }

                    if ((int)resp.StatusCode < 200 || (int)resp.StatusCode >= 300)
                    {
                        return null;
                    }

                    if (resp.ContentLength.HasValue && resp.ContentLength.Value > maxBytes)
                    {
                        LastVerificationError = "Response exceeds maximum allowed size.";
                        return null;
                    }

                    if (resp.BodyStream == null) return new byte[0];

                    using (var ms = new MemoryStream())
                    {
                        byte[] buf = new byte[8192];
                        int read;
                        while ((read = await resp.BodyStream.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
                        {
                            if (ms.Length + read > maxBytes)
                            {
                                LastVerificationError = "Response body exceeded maximum allowed size.";
                                return null;
                            }
                            ms.Write(buf, 0, read);
                        }
                        return ms.ToArray();
                    }
                }
            }

            return null;
        }

        private static async Task<bool> DownloadFileWithValidatedRedirectsAsync(
            string initialUrl,
            string destinationPath,
            long maxBytes,
            Action<int> onProgressPercent,
            CancellationToken ct)
        {
            string currentUrl = initialUrl;
            for (int hop = 0; hop <= MaxRedirects; hop++)
            {
                ct.ThrowIfCancellationRequested();
                if (!IsTrustedDownloadUrl(currentUrl))
                {
                    LastVerificationError = "Blocked untrusted download redirect: " + currentUrl;
                    Logger.Critical(LastVerificationError);
                    return false;
                }

                using (UpdateHttpResponse resp = await _transport.SendAsync("GET", currentUrl, null, ct).ConfigureAwait(false))
                {
                    if (resp == null)
                    {
                        LastVerificationError = "No HTTP response received.";
                        return false;
                    }

                    if (IsRedirectStatus(resp.StatusCode))
                    {
                        if (hop == MaxRedirects || string.IsNullOrWhiteSpace(resp.LocationHeader))
                        {
                            LastVerificationError = "Too many redirects while downloading installer.";
                            return false;
                        }

                        Uri nextUri;
                        if (!Uri.TryCreate(new Uri(currentUrl), resp.LocationHeader, out nextUri))
                        {
                            LastVerificationError = "Invalid redirect URL while downloading installer.";
                            return false;
                        }
                        currentUrl = nextUri.AbsoluteUri;
                        continue;
                    }

                    if ((int)resp.StatusCode < 200 || (int)resp.StatusCode >= 300)
                    {
                        LastVerificationError = "Installer download returned HTTP " + (int)resp.StatusCode + ".";
                        return false;
                    }

                    if (resp.ContentLength.HasValue && resp.ContentLength.Value > maxBytes)
                    {
                        LastVerificationError = "Installer Content-Length exceeds maximum allowed size (" + resp.ContentLength.Value + " bytes).";
                        Logger.Error(LastVerificationError);
                        return false;
                    }

                    if (resp.BodyStream == null)
                    {
                        LastVerificationError = "Installer response stream was empty.";
                        return false;
                    }

                    long totalRead = 0;
                    long expectedLen = resp.ContentLength.HasValue && resp.ContentLength.Value > 0 ? resp.ContentLength.Value : -1;
                    int lastPct = -1;

                    using (var fs = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[8192];
                        int read;
                        while ((read = await resp.BodyStream.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
                        {
                            totalRead += read;
                            if (totalRead > maxBytes)
                            {
                                LastVerificationError = "Installer exceeded maximum allowed download size (" + maxBytes + " bytes).";
                                Logger.Error(LastVerificationError);
                                return false;
                            }
                            await fs.WriteAsync(buf, 0, read, ct).ConfigureAwait(false);

                            if (onProgressPercent != null && expectedLen > 0)
                            {
                                int pct = (int)Math.Min(100, (totalRead * 100L) / expectedLen);
                                if (pct != lastPct)
                                {
                                    lastPct = pct;
                                    onProgressPercent(pct);
                                }
                            }
                        }
                        fs.Flush(true);
                    }

                    if (totalRead < MinInstallerBytes)
                    {
                        LastVerificationError = "Downloaded installer is smaller than minimum expected size (" + totalRead + " bytes).";
                        Logger.Error(LastVerificationError);
                        return false;
                    }

                    return true;
                }
            }

            LastVerificationError = "Too many redirects while downloading installer.";
            return false;
        }

        private static bool IsRedirectStatus(HttpStatusCode code)
        {
            int c = (int)code;
            return c == 301 || c == 302 || c == 303 || c == 307 || c == 308;
        }

        public static string ComputeFileSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string ParseSha256Manifest(string manifestContent, string expectedFileName)
        {
            if (string.IsNullOrWhiteSpace(manifestContent) || string.IsNullOrWhiteSpace(expectedFileName))
            {
                return null;
            }

            string targetName = Path.GetFileName(expectedFileName.Trim());
            using (var sr = new StringReader(manifestContent))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Match m = Regex.Match(trimmed, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                    if (!m.Success) continue;

                    string hash = m.Groups[1].Value.ToLowerInvariant();
                    string fileToken = Path.GetFileName(m.Groups[2].Value.Trim());
                    if (string.Equals(fileToken, targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        return hash;
                    }
                }
            }

            return null;
        }

        public static bool FixedTimeEqualsAscii(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        public static bool LaunchFullInstaller(string installerPath)
        {
            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
            {
                return false;
            }

            try
            {
                string fullInstaller = Path.GetFullPath(installerPath);
                string fullStage = Path.GetFullPath(UpdatesStagingDir);
                if (!fullInstaller.StartsWith(fullStage, StringComparison.OrdinalIgnoreCase))
                {
                    Logger.Critical("Blocked launching installer outside updates staging directory.");
                    return false;
                }

                var fi = new FileInfo(fullInstaller);
                if (fi.Length < MinInstallerBytes || fi.Length > MaxInstallerBytes)
                {
                    Logger.Critical("Blocked launching installer with invalid size.");
                    return false;
                }

                string args = "/S /LAUNCH";
                try
                {
                    string curDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    if (!string.IsNullOrEmpty(curDir) && File.Exists(Path.Combine(curDir, "Uninstall.exe")))
                    {
                        args += " /D=\"" + curDir.TrimEnd('\\') + "\"";
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Resolving current install directory for silent update", ex);
                }

                var psi = new ProcessStartInfo(fullInstaller, args)
                {
                    UseShellExecute = true
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("Launching full installer", ex);
                return false;
            }
        }

        private static void SafeDeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static string ExtractJsonStringField(string json, string fieldName)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return string.Empty;

            string raw = m.Groups[1].Value;
            try
            {
                return Regex.Unescape(raw);
            }
            catch
            {
                return raw.Replace("\\r\\n", "\n").Replace("\\n", "\n").Replace("\\\"", "\"");
            }
        }

        private static string CleanNotesForDisplay(string notes)
        {
            if (string.IsNullOrWhiteSpace(notes)) return string.Empty;
            string cleaned = notes.Replace("\r\n", "\n").Trim();
            cleaned = Regex.Replace(cleaned, "^#{1,4}\\s*", "", RegexOptions.Multiline);
            cleaned = cleaned.Replace("**", "");
            if (cleaned.Length > 700)
            {
                cleaned = cleaned.Substring(0, 700).TrimEnd() + "...";
            }
            return cleaned;
        }

        public static Version ParseTagVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string clean = tag.Trim().TrimStart('v', 'V');
            int dashIdx = clean.IndexOf('-');
            if (dashIdx > 0) clean = clean.Substring(0, dashIdx);

            Version parsed;
            if (!Version.TryParse(clean, out parsed)) return null;
            return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        }

        // ---- Win32 Authenticode (WinVerifyTrust) ----

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_WHOLECHAIN = 1;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const uint TRUST_E_NOSIGNATURE = 0x800B0100;
        private const uint TRUST_E_SUBJECT_FORM_UNKNOWN = 0x800B0003;

        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
            new Guid("{00AAC56B-CD44-11d0-8CC2-00C04FC295EE}");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public string pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

        private static void VerifyAuthenticodeInternal(
            string filePath,
            string expectedPublisherSubstring,
            out bool isTrusted,
            out bool hasSignatureBlock,
            out string publisherSubject,
            out string errorDetail)
        {
            isTrusted = false;
            hasSignatureBlock = false;
            publisherSubject = string.Empty;
            errorDetail = string.Empty;

            IntPtr fileInfoPtr = IntPtr.Zero;
            WINTRUST_DATA wtd = new WINTRUST_DATA();
            try
            {
                var fileInfo = new WINTRUST_FILE_INFO
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                    pcwszFilePath = filePath,
                    hFile = IntPtr.Zero,
                    pgKnownSubject = IntPtr.Zero
                };

                fileInfoPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
                Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

                wtd.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA));
                wtd.dwUIChoice = WTD_UI_NONE;
                wtd.fdwRevocationChecks = WTD_REVOKE_WHOLECHAIN;
                wtd.dwUnionChoice = WTD_CHOICE_FILE;
                wtd.pFile = fileInfoPtr;
                wtd.dwStateAction = WTD_STATEACTION_VERIFY;
                wtd.hWVTStateData = IntPtr.Zero;

                uint status = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wtd);
                if (status == TRUST_E_NOSIGNATURE || status == TRUST_E_SUBJECT_FORM_UNKNOWN)
                {
                    hasSignatureBlock = false;
                    errorDetail = "File is not digitally signed (0x" + status.ToString("X8") + ").";
                    return;
                }

                hasSignatureBlock = true;
                if (status != 0)
                {
                    errorDetail = "WinVerifyTrust failed with HRESULT 0x" + status.ToString("X8") + ".";
                    return;
                }

                using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath)))
                {
                    publisherSubject = cert.Subject ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(expectedPublisherSubstring) &&
                        publisherSubject.IndexOf(expectedPublisherSubstring, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        errorDetail = "Unexpected Authenticode publisher: " + publisherSubject;
                        return;
                    }
                }

                isTrusted = true;
            }
            catch (Exception ex)
            {
                errorDetail = ex.Message;
            }
            finally
            {
                if (wtd.hWVTStateData != IntPtr.Zero)
                {
                    wtd.dwStateAction = WTD_STATEACTION_CLOSE;
                    try { WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wtd); } catch { }
                }
                if (fileInfoPtr != IntPtr.Zero)
                {
                    Marshal.DestroyStructure(fileInfoPtr, typeof(WINTRUST_FILE_INFO));
                    Marshal.FreeCoTaskMem(fileInfoPtr);
                }
            }
        }
    }
}
