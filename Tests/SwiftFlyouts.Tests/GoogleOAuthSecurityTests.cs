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
    [CollectionDefinition("GoogleSyncSerial", DisableParallelization = true)]
    public class GoogleSyncSerialCollection { }

    [Collection("GoogleSyncSerial")]
    public class GoogleOAuthSecurityTests : IDisposable
    {
        private readonly string _tempVault;
        private readonly bool _origAutoSync;

        public GoogleOAuthSecurityTests()
        {
            _tempVault = Path.Combine(Path.GetTempPath(), "sf_google_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempVault);
            _origAutoSync = AppSettings.Current.GoogleAutoSyncEnabled;
            GoogleAccountSync.ConfigureForTesting(_tempVault, null);
        }

        public void Dispose()
        {
            GoogleAccountSync.Shutdown();
            GoogleAccountSync.ConfigureForTesting(null, null);
            AppSettings.Current.GoogleAutoSyncEnabled = _origAutoSync;
            try
            {
                if (Directory.Exists(_tempVault)) Directory.Delete(_tempVault, true);
            }
            catch { }
        }

        private sealed class FakeGoogleTransport : IGoogleHttpTransport
        {
            public Func<string, string, CancellationToken, Task<GoogleHttpResult>> OnPostForm;
            public Func<string, string, CancellationToken, Task<GoogleHttpResult>> OnGet;
            public Func<string, string, string, byte[], CancellationToken, Task<GoogleHttpResult>> OnSendBytes;
            public int CallCount { get; private set; }

            public Task<GoogleHttpResult> PostFormAsync(string url, string formBody, CancellationToken ct)
            {
                CallCount++;
                ct.ThrowIfCancellationRequested();
                return OnPostForm != null
                    ? OnPostForm(url, formBody, ct)
                    : Task.FromResult(new GoogleHttpResult { StatusCode = 500 });
            }

            public Task<GoogleHttpResult> GetAsync(string url, string bearerToken, CancellationToken ct)
            {
                CallCount++;
                ct.ThrowIfCancellationRequested();
                return OnGet != null
                    ? OnGet(url, bearerToken, ct)
                    : Task.FromResult(new GoogleHttpResult { StatusCode = 500 });
            }

            public Task<GoogleHttpResult> SendBytesAsync(string method, string url, string bearerToken, string contentType, byte[] payload, CancellationToken ct)
            {
                CallCount++;
                ct.ThrowIfCancellationRequested();
                return OnSendBytes != null
                    ? OnSendBytes(method, url, contentType, payload, ct)
                    : Task.FromResult(new GoogleHttpResult { StatusCode = 500 });
            }
        }

        // ---- 1. PKCE & State ----

        [Fact]
        public void ComputePkceCodeChallenge_MatchesRfc7636TestVector()
        {
            const string verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
            const string expectedChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
            Assert.Equal(expectedChallenge, GoogleAccountSync.ComputePkceCodeChallenge(verifier));
        }

        [Fact]
        public void ValidateOAuthCallbackRequest_AcceptsGetAndRejectsOtherMethods()
        {
            int consumed = 0;
            int status;
            string reason;

            bool postOk = GoogleAccountSync.ValidateOAuthCallbackRequest("POST", "/callback/", "st1", "st1", "code1", null, ref consumed, out status, out reason);
            Assert.False(postOk);
            Assert.Equal(405, status);
            Assert.Equal(0, consumed); // Non-GET probe must not consume state

            bool putOk = GoogleAccountSync.ValidateOAuthCallbackRequest("PUT", "/callback/", "st1", "st1", "code1", null, ref consumed, out status, out reason);
            Assert.False(putOk);
            Assert.Equal(405, status);

            bool getOk = GoogleAccountSync.ValidateOAuthCallbackRequest("GET", "/callback/", "st1", "st1", "code1", null, ref consumed, out status, out reason);
            Assert.True(getOk);
            Assert.Equal(200, status);
            Assert.Equal(1, consumed);
        }

        [Fact]
        public void ValidateOAuthCallbackRequest_RejectsWrongOrMissingState()
        {
            int consumed1 = 0;
            int status;
            string reason;
            Assert.False(GoogleAccountSync.ValidateOAuthCallbackRequest("GET", "/callback/", "expected-state", "wrong-state", "code1", null, ref consumed1, out status, out reason));
            Assert.Equal(400, status);

            int consumed2 = 0;
            Assert.False(GoogleAccountSync.ValidateOAuthCallbackRequest("GET", "/callback/", "expected-state", null, "code1", null, ref consumed2, out status, out reason));
            Assert.Equal(400, status);
        }

        [Fact]
        public void ValidateOAuthCallbackRequest_RejectsDuplicateReplayCallback()
        {
            int consumed = 0;
            int status;
            string reason;

            Assert.True(GoogleAccountSync.ValidateOAuthCallbackRequest("GET", "/callback/", "s1", "s1", "c1", null, ref consumed, out status, out reason));
            Assert.False(GoogleAccountSync.ValidateOAuthCallbackRequest("GET", "/callback/", "s1", "s1", "c1", null, ref consumed, out status, out reason));
            Assert.Equal(409, status);
        }

        // ---- 2. Real Loopback HttpListener Timeout & Cancellation ----

        [Fact]
        public async Task SignInInteractiveInternalAsync_TimesOutCleanlyAndStopsListener()
        {
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");

            await Assert.ThrowsAsync<TimeoutException>(() =>
                GoogleAccountSync.SignInInteractiveInternalAsync(
                    CancellationToken.None,
                    TimeSpan.FromMilliseconds(150),
                    launchBrowserAction: url => { /* do not open browser in test */ }));
        }

        [Fact]
        public async Task SignInInteractiveInternalAsync_CancellationReleasesHttpListenerImmediately()
        {
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");

            using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(120)))
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    GoogleAccountSync.SignInInteractiveInternalAsync(
                        cts.Token,
                        TimeSpan.FromMinutes(1),
                        launchBrowserAction: url => { }));
            }
        }

        // ---- 3. invalid_grant vs Transient Network Error ----

        [Fact]
        public async Task UploadCurrentSettingsAsync_InvalidGrant_ClearsCredentialsAndRequiresReauth()
        {
            var transport = new FakeGoogleTransport
            {
                OnPostForm = (url, body, ct) => Task.FromResult(new GoogleHttpResult
                {
                    StatusCode = 400,
                    Body = "{\"error\":\"invalid_grant\",\"error_description\":\"Token has been expired or revoked.\"}"
                })
            };

            GoogleAccountSync.ConfigureForTesting(_tempVault, transport);
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");
            GoogleAccountSync.SaveAccountTokenForTesting("synthetic@example.com", "synthetic-revoked-refresh-token");
            Assert.True(GoogleAccountSync.IsConnected);

            bool ok = await GoogleAccountSync.UploadCurrentSettingsAsync();

            Assert.False(ok);
            Assert.False(GoogleAccountSync.IsConnected);
            Assert.True(GoogleAccountSync.ReauthRequired);
            Assert.False(File.Exists(Path.Combine(_tempVault, "google_account.dat")));
        }

        [Fact]
        public async Task UploadCurrentSettingsAsync_TransientNetworkError_PreservesValidRefreshToken()
        {
            var transport = new FakeGoogleTransport
            {
                OnPostForm = (url, body, ct) => Task.FromResult(new GoogleHttpResult
                {
                    StatusCode = 0,
                    IsNetworkError = true,
                    ErrorType = "NameResolutionFailure"
                })
            };

            GoogleAccountSync.ConfigureForTesting(_tempVault, transport);
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");
            GoogleAccountSync.SaveAccountTokenForTesting("synthetic@example.com", "synthetic-valid-refresh-token");
            Assert.True(GoogleAccountSync.IsConnected);

            bool ok = await GoogleAccountSync.UploadCurrentSettingsAsync();

            Assert.False(ok);
            Assert.True(GoogleAccountSync.IsConnected);
            Assert.False(GoogleAccountSync.ReauthRequired);
            Assert.True(File.Exists(Path.Combine(_tempVault, "google_account.dat")));
        }

        // ---- 4. GoogleAutoSyncEnabled=false vs Manual Sync ----

        [Fact]
        public async Task GoogleAutoSyncDisabled_BlocksAutoUpload_WhileManualSyncStillWorks()
        {
            var transport = new FakeGoogleTransport
            {
                OnPostForm = (url, body, ct) => Task.FromResult(new GoogleHttpResult
                {
                    StatusCode = 200,
                    Body = "{\"access_token\":\"synthetic-access-tok\"}"
                }),
                OnGet = (url, bearer, ct) => Task.FromResult(new GoogleHttpResult
                {
                    StatusCode = 200,
                    Body = "{\"files\":[{\"id\":\"file123\"}]}"
                }),
                OnSendBytes = (method, url, ctType, data, ct) => Task.FromResult(new GoogleHttpResult
                {
                    StatusCode = 200,
                    Body = "{}"
                })
            };

            GoogleAccountSync.ConfigureForTesting(_tempVault, transport);
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");
            GoogleAccountSync.SaveAccountTokenForTesting("synthetic@example.com", "synthetic-refresh-token");

            AppSettings.Current.GoogleAutoSyncEnabled = false;
            GoogleAccountSync.NotifySettingsSaved(string.Empty);

            // No debounce timer should be scheduled and zero HTTP calls made
            Assert.False(GoogleAccountSync.HasPendingDebounceTimer);
            Assert.Equal(0, transport.CallCount);

            // Manual sync MUST still work even when GoogleAutoSyncEnabled is false
            bool manualOk = await GoogleAccountSync.UploadCurrentSettingsAsync();
            Assert.True(manualOk);
            Assert.True(transport.CallCount >= 3);
        }

        // ---- 5. Shutdown ----

        [Fact]
        public async Task Shutdown_DisposesDebounceTimerAndBlocksSubsequentBackgroundOps()
        {
            var transport = new FakeGoogleTransport();
            GoogleAccountSync.ConfigureForTesting(_tempVault, transport);
            GoogleAccountSync.SaveOAuthClient("synthetic-client.apps.googleusercontent.com", "synthetic-secret");
            GoogleAccountSync.SaveAccountTokenForTesting("synthetic@example.com", "synthetic-refresh-token");
            AppSettings.Current.GoogleAutoSyncEnabled = true;

            GoogleAccountSync.NotifySettingsSaved(string.Empty);
            Assert.True(GoogleAccountSync.HasPendingDebounceTimer);

            GoogleAccountSync.Shutdown();

            Assert.True(GoogleAccountSync.IsShuttingDown);
            Assert.False(GoogleAccountSync.HasPendingDebounceTimer);

            // After Shutdown, new uploads and notifications must be ignored
            GoogleAccountSync.NotifySettingsSaved(string.Empty);
            Assert.False(GoogleAccountSync.HasPendingDebounceTimer);
            Assert.False(await GoogleAccountSync.UploadCurrentSettingsAsync());
            Assert.Equal(0, transport.CallCount);
        }

        // ---- 6. DPAPI Protection & Legacy Plaintext Migration ----

        [Fact]
        public void DpapiTokenProtection_RoundTripsAndRejectsTamperedCiphertext()
        {
            const string syntheticToken = "synthetic-refresh-token-for-unit-test-only";
            string cipher = GoogleAccountSync.ProtectTokenDpapi(syntheticToken);
            Assert.False(string.IsNullOrEmpty(cipher));
            Assert.NotEqual(syntheticToken, cipher);
            Assert.Equal(syntheticToken, GoogleAccountSync.UnprotectTokenDpapi(cipher));

            byte[] bytes = Convert.FromBase64String(cipher);
            bytes[bytes.Length / 2] ^= 0xFF;
            Assert.Throws<CryptographicException>(() => GoogleAccountSync.UnprotectTokenDpapi(Convert.ToBase64String(bytes)));
        }

        [Fact]
        public void LegacyPlaintextTokenFile_AutomaticallyMigratesToDpapi()
        {
            string accountPath = Path.Combine(_tempVault, "google_account.dat");
            const string legacyPlain = "legacy.user@example.com\nsynthetic-legacy-refresh-token\n0";
            File.WriteAllText(accountPath, legacyPlain, Encoding.UTF8);

            // Reload triggers ReadDpapiFileWithMigration
            GoogleAccountSync.ReloadAccountSummary();

            Assert.True(GoogleAccountSync.IsConnected);
            Assert.Equal("legacy.user@example.com", GoogleAccountSync.ConnectedEmail);

            // File on disk MUST now be DPAPI-encrypted (not plaintext)
            byte[] onDisk = File.ReadAllBytes(accountPath);
            string asText = Encoding.UTF8.GetString(onDisk);
            Assert.DoesNotContain("synthetic-legacy-refresh-token", asText);

            byte[] decrypted = ProtectedData.Unprotect(onDisk, null, DataProtectionScope.CurrentUser);
            Assert.Contains("synthetic-legacy-refresh-token", Encoding.UTF8.GetString(decrypted));
        }

        // ---- 7. No Token Leakage in Logs ----

        [Fact]
        public void TokensAndEmails_AreNeverWrittenToDiagnosticLogs()
        {
            string tempLog = Path.Combine(_tempVault, "diag.log");
            const string sensitive = "GoogleSync error access_token=ya29.synthetic_at refresh_token=1//0gSyntheticRT client_secret=GOCSPX-synth user@example.com";

            Logger.WriteToFile(tempLog, LogLevel.Warning, sensitive, Logger.MaxLogBytes, Logger.MaxArchiveFiles);

            string logged = File.ReadAllText(tempLog);
            Assert.DoesNotContain("ya29.synthetic_at", logged);
            Assert.DoesNotContain("1//0gSyntheticRT", logged);
            Assert.DoesNotContain("GOCSPX-synth", logged);
            Assert.DoesNotContain("user@example.com", logged);
        }
    }
}
