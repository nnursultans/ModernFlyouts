using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ModernFlyouts.Core;
using Xunit;

namespace SwiftFlyouts.Tests
{
    [CollectionDefinition("UpdateCheckerSerial", DisableParallelization = true)]
    public class UpdateCheckerSerialCollection { }

    [Collection("UpdateCheckerSerial")]
    public class UpdateCheckerSecurityTests : IDisposable
    {
        private readonly IUpdateHttpTransport _origTransport;
        private readonly string _origPubKey;
        private readonly bool _origRequireSignedManifest;
        private readonly bool _origRequireAuthenticode;
        private readonly bool _origAutoCheck;

        public UpdateCheckerSecurityTests()
        {
            _origTransport = UpdateChecker.HttpTransport;
            _origPubKey = UpdateChecker.TrustedManifestPublicKeyXml;
            _origRequireSignedManifest = UpdateChecker.RequireSignedManifest;
            _origRequireAuthenticode = UpdateChecker.RequireAuthenticodeSignature;
            _origAutoCheck = AppSettings.Current.AutoCheckUpdatesEnabled;
        }

        public void Dispose()
        {
            UpdateChecker.HttpTransport = _origTransport;
            UpdateChecker.TrustedManifestPublicKeyXml = _origPubKey;
            UpdateChecker.RequireSignedManifest = _origRequireSignedManifest;
            UpdateChecker.RequireAuthenticodeSignature = _origRequireAuthenticode;
            AppSettings.Current.AutoCheckUpdatesEnabled = _origAutoCheck;
        }

        private sealed class FakeTransport : IUpdateHttpTransport
        {
            private readonly Func<string, string, CancellationToken, Task<UpdateHttpResponse>> _handler;
            public int RequestCount { get; private set; }
            public List<string> RequestedUrls { get; } = new List<string>();

            public FakeTransport(Func<string, string, CancellationToken, Task<UpdateHttpResponse>> handler)
            {
                _handler = handler;
            }

            public Task<UpdateHttpResponse> SendAsync(string method, string url, string acceptHeader, CancellationToken ct)
            {
                RequestCount++;
                RequestedUrls.Add(method + " " + url);
                return _handler(method, url, ct);
            }
        }

        private static UpdateHttpResponse OkBytes(byte[] bytes, long? overrideContentLength = null)
        {
            return new UpdateHttpResponse
            {
                StatusCode = HttpStatusCode.OK,
                ContentLength = overrideContentLength ?? bytes.Length,
                BodyStream = new MemoryStream(bytes)
            };
        }

        private static UpdateHttpResponse Redirect(string location)
        {
            return new UpdateHttpResponse
            {
                StatusCode = HttpStatusCode.Found,
                LocationHeader = location,
                BodyStream = new MemoryStream()
            };
        }

        private static UpdateHttpResponse NotFound()
        {
            return new UpdateHttpResponse
            {
                StatusCode = HttpStatusCode.NotFound,
                BodyStream = new MemoryStream()
            };
        }

        private static byte[] MakeValidPayload(int size = 65536)
        {
            byte[] data = new byte[size];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i % 251);
            return data;
        }

        private static string ComputeSha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(data);
                var sb = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void GenerateEphemeralRsaKeys(out string publicXml, out string privateXml)
        {
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                rsa.PersistKeyInCsp = false;
                publicXml = rsa.ToXmlString(false);
                privateXml = rsa.ToXmlString(true);
            }
        }

        private static string SignManifestBase64(byte[] manifestBytes, string privateXml)
        {
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(privateXml);
                byte[] sig = rsa.SignData(manifestBytes, CryptoConfig.MapNameToOID("SHA256"));
                return Convert.ToBase64String(sig);
            }
        }

        private static ReleaseUpdateInfo CreateSampleReleaseInfo(string tag = "v1.8.0")
        {
            string baseUrl = "https://github.com/nnursultans/ModernFlyouts/releases/download/" + tag;
            return new ReleaseUpdateInfo
            {
                TagName = tag,
                Version = new Version(1, 8, 0),
                ReleasePageUrl = "https://github.com/nnursultans/ModernFlyouts/releases/tag/" + tag,
                SetupDownloadUrl = baseUrl + "/SwiftFlyouts_Setup.exe",
                ChecksumsDownloadUrl = baseUrl + "/SHA256SUMS.txt",
                ChecksumsSignatureUrl = baseUrl + "/SHA256SUMS.txt.sig"
            };
        }

        // ---- 1. Version & URL validation ----

        [Theory]
        [InlineData("v1.7.6", true)]
        [InlineData("1.8.0", true)]
        [InlineData("v2.0.1.3", true)]
        [InlineData("../evil", false)]
        [InlineData("v1.7.6/../../x", false)]
        [InlineData("v1.7.6?foo=bar", false)]
        [InlineData("v1.7.6-alpha", false)]
        [InlineData("latest", false)]
        [InlineData("", false)]
        public void IsValidReleaseTag_EnforcesStrictSemverFormat(string tag, bool expected)
        {
            Assert.Equal(expected, UpdateChecker.IsValidReleaseTag(tag));
        }

        [Theory]
        [InlineData("https://github.com/nnursultans/ModernFlyouts/releases/download/v1.7.6/SwiftFlyouts_Setup.exe", true)]
        [InlineData("https://objects.githubusercontent.com/some-asset", true)]
        [InlineData("https://release-assets.githubusercontent.com/some-asset", true)]
        [InlineData("http://github.com/nnursultans/ModernFlyouts/releases/download/v1.7.6/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://github.com:8443/nnursultans/ModernFlyouts/releases/download/v1.7.6/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://user:pass@github.com/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://localhost/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://127.0.0.1/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://[::1]/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://169.254.169.254/latest/meta-data/", false)]
        [InlineData("https://github.com.evil.com/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://evil.example/SwiftFlyouts_Setup.exe", false)]
        [InlineData("https://github.com/nnursultans/ModernFlyouts/../../evil.exe", false)]
        [InlineData("", false)]
        public void IsTrustedDownloadUrl_RejectsHttpLocalhostIpAndUntrustedHosts(string url, bool expected)
        {
            Assert.Equal(expected, UpdateChecker.IsTrustedDownloadUrl(url));
        }

        // ---- 2. Redirect security (unknown domain, localhost, IP, HTTP downgrade) ----

        [Theory]
        [InlineData("https://evil.example/SwiftFlyouts_Setup.exe")]
        [InlineData("https://localhost/SwiftFlyouts_Setup.exe")]
        [InlineData("https://127.0.0.1/SwiftFlyouts_Setup.exe")]
        [InlineData("https://[::1]/SwiftFlyouts_Setup.exe")]
        [InlineData("http://objects.githubusercontent.com/SwiftFlyouts_Setup.exe")]
        public async Task DownloadFullInstallerAsync_BlocksMaliciousRedirectDestinations(string badRedirectTarget)
        {
            string pubXml, privXml;
            GenerateEphemeralRsaKeys(out pubXml, out privXml);
            UpdateChecker.TrustedManifestPublicKeyXml = pubXml;
            UpdateChecker.RequireSignedManifest = true;

            byte[] payload = MakeValidPayload();
            byte[] manifest = Encoding.UTF8.GetBytes(ComputeSha256Hex(payload) + "  SwiftFlyouts_Setup.exe\n");
            byte[] sig = Encoding.UTF8.GetBytes(SignManifestBase64(manifest, privXml));

            UpdateChecker.HttpTransport = new FakeTransport((method, url, ct) =>
            {
                if (url.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(manifest));
                if (url.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(sig));
                if (url.EndsWith("SwiftFlyouts_Setup.exe")) return Task.FromResult(Redirect(badRedirectTarget));
                return Task.FromResult(NotFound());
            });

            string path = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(path);
            Assert.Contains("Blocked untrusted", UpdateChecker.LastVerificationError ?? string.Empty);
        }

        [Fact]
        public async Task CheckForUpdateAsync_FallbackRedirect_RejectsUntrustedHostOrLocalhost()
        {
            UpdateChecker.HttpTransport = new FakeTransport((method, url, ct) =>
            {
                if (url.Contains("api.github.com")) return Task.FromResult(NotFound());
                return Task.FromResult(Redirect("https://127.0.0.1/nnursultans/ModernFlyouts/releases/tag/v9.9.9"));
            });

            var info = await UpdateChecker.CheckForUpdateAsync(isAutomatic: false, currentVersion: new Version(1, 7, 6), ct: CancellationToken.None);
            Assert.Null(info);
        }

        // ---- 3. Manifest, signature, SHA-256, oversized, cancellation ----

        [Fact]
        public async Task DownloadFullInstallerAsync_FailsClosedWhenManifestMissingOrCorrupted()
        {
            string pubXml, privXml;
            GenerateEphemeralRsaKeys(out pubXml, out privXml);
            UpdateChecker.TrustedManifestPublicKeyXml = pubXml;
            UpdateChecker.RequireSignedManifest = true;

            // Missing manifest (404)
            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) => Task.FromResult(NotFound()));
            string resMissing = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(resMissing);

            // Corrupted manifest (valid signature, but garbage content without valid SHA-256 line)
            byte[] badManifest = Encoding.UTF8.GetBytes("not-a-valid-sha256  SwiftFlyouts_Setup.exe\n");
            byte[] badSig = Encoding.UTF8.GetBytes(SignManifestBase64(badManifest, privXml));
            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
            {
                if (u.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(badManifest));
                if (u.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(badSig));
                return Task.FromResult(NotFound());
            });
            string resCorrupt = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(resCorrupt);
            Assert.Contains("corrupted", UpdateChecker.LastVerificationError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task DownloadFullInstallerAsync_FailsClosedOnInvalidOrMissingSignatureOrWrongSha256()
        {
            string pubXml, privXml;
            GenerateEphemeralRsaKeys(out pubXml, out privXml);
            UpdateChecker.TrustedManifestPublicKeyXml = pubXml;
            UpdateChecker.RequireSignedManifest = true;
            UpdateChecker.RequireAuthenticodeSignature = false;

            byte[] payload = MakeValidPayload();
            byte[] manifest = Encoding.UTF8.GetBytes(ComputeSha256Hex(payload) + "  SwiftFlyouts_Setup.exe\n");

            // 1. Forged/invalid signature -> MUST fail before downloading installer
            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
            {
                if (u.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(manifest));
                if (u.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(Encoding.UTF8.GetBytes(Convert.ToBase64String(new byte[256]))));
                return Task.FromResult(OkBytes(payload));
            });
            string forged = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(forged);
            Assert.Contains("signature", UpdateChecker.LastVerificationError ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            // 2. Valid signature, but tampered installer bytes (wrong SHA-256) -> MUST fail & delete temp file
            byte[] tamperedPayload = MakeValidPayload();
            tamperedPayload[100] ^= 0xFF;
            byte[] validSig = Encoding.UTF8.GetBytes(SignManifestBase64(manifest, privXml));

            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
            {
                if (u.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(manifest));
                if (u.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(validSig));
                if (u.EndsWith("SwiftFlyouts_Setup.exe")) return Task.FromResult(OkBytes(tamperedPayload));
                return Task.FromResult(NotFound());
            });
            string wrongSha = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(wrongSha);
            Assert.Contains("SHA-256", UpdateChecker.LastVerificationError ?? string.Empty);

            // 3. Valid signature + valid SHA-256 + trusted redirect -> SUCCEEDS and stages file
            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
            {
                if (u.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(manifest));
                if (u.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(validSig));
                if (u.Contains("github.com") && u.EndsWith("SwiftFlyouts_Setup.exe"))
                    return Task.FromResult(Redirect("https://objects.githubusercontent.com/verified-asset/SwiftFlyouts_Setup.exe"));
                if (u.Contains("objects.githubusercontent.com"))
                    return Task.FromResult(OkBytes(payload));
                return Task.FromResult(NotFound());
            });
            string okPath = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            try
            {
                Assert.False(string.IsNullOrEmpty(okPath));
                Assert.True(File.Exists(okPath));
            }
            finally
            {
                if (!string.IsNullOrEmpty(okPath) && File.Exists(okPath)) File.Delete(okPath);
            }
        }

        [Fact]
        public async Task DownloadFullInstallerAsync_RejectsOversizedInstaller()
        {
            string pubXml, privXml;
            GenerateEphemeralRsaKeys(out pubXml, out privXml);
            UpdateChecker.TrustedManifestPublicKeyXml = pubXml;
            UpdateChecker.RequireSignedManifest = true;

            byte[] dummy = MakeValidPayload();
            byte[] manifest = Encoding.UTF8.GetBytes(ComputeSha256Hex(dummy) + "  SwiftFlyouts_Setup.exe\n");
            byte[] validSig = Encoding.UTF8.GetBytes(SignManifestBase64(manifest, privXml));

            UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
            {
                if (u.EndsWith("SHA256SUMS.txt")) return Task.FromResult(OkBytes(manifest));
                if (u.EndsWith("SHA256SUMS.txt.sig")) return Task.FromResult(OkBytes(validSig));
                // Advertise Content-Length > 50 MB cap
                return Task.FromResult(OkBytes(dummy, overrideContentLength: UpdateChecker.MaxInstallerBytes + 1024));
            });

            string path = await UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, CancellationToken.None);
            Assert.Null(path);
            Assert.Contains("maximum allowed size", UpdateChecker.LastVerificationError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task DownloadFullInstallerAsync_HandlesCancellationCleanly()
        {
            string pubXml, privXml;
            GenerateEphemeralRsaKeys(out pubXml, out privXml);
            UpdateChecker.TrustedManifestPublicKeyXml = pubXml;
            UpdateChecker.RequireSignedManifest = true;

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                UpdateChecker.HttpTransport = new FakeTransport((m, u, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    return Task.FromResult(NotFound());
                });

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    UpdateChecker.DownloadFullInstallerAsync(CreateSampleReleaseInfo(), null, cts.Token));
            }
        }

        // ---- 4. Automatic vs Manual update check ----

        [Fact]
        public async Task CheckForUpdateAsync_RespectsAutoCheckDisabled_WhileManualStillWorks()
        {
            const string fakeApiJson =
                "{\"tag_name\":\"v1.8.0\",\"html_url\":\"https://github.com/nnursultans/ModernFlyouts/releases/tag/v1.8.0\"," +
                "\"body\":\"Security release\",\"assets\":[{\"browser_download_url\":\"https://github.com/nnursultans/ModernFlyouts/releases/download/v1.8.0/SwiftFlyouts_Setup.exe\"}]}";

            var transport = new FakeTransport((m, u, ct) =>
            {
                if (u.Contains("api.github.com")) return Task.FromResult(OkBytes(Encoding.UTF8.GetBytes(fakeApiJson)));
                return Task.FromResult(NotFound());
            });
            UpdateChecker.HttpTransport = transport;

            AppSettings.Current.AutoCheckUpdatesEnabled = false;

            // Automatic check MUST NOT perform any HTTP request when disabled
            var autoResult = await UpdateChecker.CheckForUpdateAsync(isAutomatic: true, currentVersion: new Version(1, 7, 6), ct: CancellationToken.None);
            Assert.Null(autoResult);
            Assert.Equal(0, transport.RequestCount);

            // Manual check MUST still work even when AutoCheckUpdatesEnabled == false
            var manualResult = await UpdateChecker.CheckForUpdateAsync(isAutomatic: false, currentVersion: new Version(1, 7, 6), ct: CancellationToken.None);
            Assert.NotNull(manualResult);
            Assert.Equal("v1.8.0", manualResult.TagName);
            Assert.Equal(1, transport.RequestCount);
        }

        // ---- 5. Authenticode & Publisher verification ----

        [Fact]
        public void VerifyDownloadedInstaller_ValidatesAuthenticodeAndPublisherOnSignedWindowsBinary()
        {
            string signedBinary = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "dotnet",
                "dotnet.exe");
            if (!File.Exists(signedBinary)) return;

            string sha = UpdateChecker.ComputeFileSha256(signedBinary);

            var ok = UpdateChecker.VerifyDownloadedInstaller(signedBinary, sha, requireAuthenticode: true, expectedPublisherSubstring: "Microsoft");
            Assert.True(ok.IsSuccess, ok.FailureReason);
            Assert.True(ok.Sha256Verified);
            Assert.True(ok.AuthenticodeVerified);
            Assert.Contains("Microsoft", ok.PublisherSubject, StringComparison.OrdinalIgnoreCase);

            var wrongPub = UpdateChecker.VerifyDownloadedInstaller(signedBinary, sha, requireAuthenticode: false, expectedPublisherSubstring: "CN=UntrustedPublisher");
            Assert.False(wrongPub.IsSuccess);
            Assert.False(wrongPub.AuthenticodeVerified);
        }
    }
}
