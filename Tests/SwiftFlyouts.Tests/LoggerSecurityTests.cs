using System;
using System.IO;
using System.Threading.Tasks;
using ModernFlyouts.Core;
using Xunit;

namespace SwiftFlyouts.Tests
{
    public class LoggerSecurityTests
    {
        [Fact]
        public void SanitizeMessage_RedactsAccessToken()
        {
            string json = "HTTP 401 {\"access_token\":\"ya29.fake-access-token-value\",\"status\":\"INVALID\"}";
            string query = "https://oauth2.googleapis.com/token?access_token=ya29.query-token&alt=json";

            string cleanJson = Logger.SanitizeMessage(json);
            string cleanQuery = Logger.SanitizeMessage(query);

            Assert.DoesNotContain("ya29.fake-access-token-value", cleanJson);
            Assert.Contains("HTTP 401", cleanJson);
            Assert.Contains("INVALID", cleanJson);
            Assert.Contains("[REDACTED]", cleanJson);

            Assert.DoesNotContain("ya29.query-token", cleanQuery);
            Assert.Contains("alt=json", cleanQuery);
            Assert.Contains("[REDACTED]", cleanQuery);
        }

        [Fact]
        public void SanitizeMessage_RedactsRefreshToken()
        {
            string raw = "grant_type=refresh_token&refresh_token=1//0gSyntheticRefreshTokenXYZ&client_id=abc";
            string clean = Logger.SanitizeMessage(raw);

            Assert.DoesNotContain("1//0gSyntheticRefreshTokenXYZ", clean);
            Assert.Contains("grant_type=refresh_token", clean);
            Assert.Contains("client_id=abc", clean);
            Assert.Contains("[REDACTED]", clean);
        }

        [Fact]
        public void SanitizeMessage_RedactsBearerAndAuthorizationHeaders()
        {
            string raw = "WebException: Authorization: Bearer eyJhbGciOiJSUzI1NiJ9.synthetic.sig; fallback Bearer tok_98765; Authorization: Basic dXNlcjpwYXNz";
            string clean = Logger.SanitizeMessage(raw);

            Assert.DoesNotContain("eyJhbGciOiJSUzI1NiJ9.synthetic.sig", clean);
            Assert.DoesNotContain("tok_98765", clean);
            Assert.DoesNotContain("dXNlcjpwYXNz", clean);
            Assert.Contains("WebException:", clean);
            Assert.Contains("[REDACTED]", clean);
        }

        [Fact]
        public void SanitizeMessage_RedactsClientSecretOAuthCodePasswordsAndEmails()
        {
            string raw =
                "System.InvalidOperationException: Failed for user.name+tag@example.com " +
                "{\"client_secret\":\"GOCSPX-synthetic-secret\",\"code\":\"4/0AY0e-syntheticCode\",\"password\":\"MyPass123!\"} " +
                "callback?code=4/0SyntheticQueryCode&password=SecretValue99 " +
                "at ModernFlyouts.Core.GoogleAccountSync.SignInInteractiveAsync()";

            string clean = Logger.SanitizeMessage(raw);

            Assert.DoesNotContain("user.name+tag@example.com", clean);
            Assert.DoesNotContain("GOCSPX-synthetic-secret", clean);
            Assert.DoesNotContain("4/0AY0e-syntheticCode", clean);
            Assert.DoesNotContain("MyPass123!", clean);
            Assert.DoesNotContain("4/0SyntheticQueryCode", clean);
            Assert.DoesNotContain("SecretValue99", clean);
            Assert.Contains("[REDACTED_EMAIL]", clean);
            Assert.Contains("[REDACTED]", clean);
            // Diagnostic stack trace and exception type must be preserved
            Assert.Contains("System.InvalidOperationException", clean);
            Assert.Contains("ModernFlyouts.Core.GoogleAccountSync.SignInInteractiveAsync()", clean);
        }

        [Fact]
        public void SanitizeMessage_AndLoggingMethods_HandleNullAndEmptySafely()
        {
            Assert.Equal(string.Empty, Logger.SanitizeMessage(null));
            Assert.Equal(string.Empty, Logger.SanitizeMessage(string.Empty));

            string dir = Path.Combine(Path.GetTempPath(), "sf_log_null_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string logPath = Path.Combine(dir, "null_test.log");
                Logger.WriteToFile(logPath, LogLevel.Info, null, Logger.MaxLogBytes, Logger.MaxArchiveFiles);
                Logger.WriteToFile(logPath, LogLevel.Warning, string.Empty, Logger.MaxLogBytes, Logger.MaxArchiveFiles);
                Logger.WriteToFile(logPath, LogLevel.Error, "Context only", Logger.MaxLogBytes, Logger.MaxArchiveFiles);
                Logger.WriteToFile(logPath, LogLevel.Critical, "Critical event", Logger.MaxLogBytes, Logger.MaxArchiveFiles);

                string content = File.ReadAllText(logPath);
                Assert.Contains("[INFO]", content);
                Assert.Contains("[WARNING]", content);
                Assert.Contains("[ERROR] Context only", content);
                Assert.Contains("[CRITICAL] Critical event", content);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void RotateLogsIfNeeded_RotatesUpToThreeArchives()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sf_log_rot_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string logPath = Path.Combine(dir, "error.log");

                for (int round = 1; round <= 5; round++)
                {
                    File.WriteAllText(logPath, new string((char)('0' + round), 128));
                    Logger.RotateLogsIfNeeded(logPath, maxBytes: 64, maxArchives: 3);
                }

                Assert.False(File.Exists(logPath));
                Assert.True(File.Exists(logPath + ".1"));
                Assert.True(File.Exists(logPath + ".2"));
                Assert.True(File.Exists(logPath + ".3"));
                Assert.False(File.Exists(logPath + ".4"));
                Assert.StartsWith("5", File.ReadAllText(logPath + ".1"));
                Assert.StartsWith("4", File.ReadAllText(logPath + ".2"));
                Assert.StartsWith("3", File.ReadAllText(logPath + ".3"));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public async Task WriteToFile_ConcurrentMultiThreadedWritesWithRotation_ProduceValidSanitizedLogs()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sf_log_mt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string logPath = Path.Combine(dir, "error.log");
                const int threadCount = 8;
                const int writesPerThread = 40;
                Task[] tasks = new Task[threadCount];

                for (int t = 0; t < threadCount; t++)
                {
                    int threadId = t;
                    tasks[t] = Task.Run(() =>
                    {
                        for (int i = 0; i < writesPerThread; i++)
                        {
                            Logger.WriteToFile(
                                logPath,
                                (i % 2 == 0) ? LogLevel.Info : LogLevel.Warning,
                                "T" + threadId + "-M" + i + " Bearer synthetic_tok_" + threadId + "_" + i + " dev@example.com",
                                maxBytes: 4096,
                                maxArchives: 3);
                        }
                    });
                }

                await Task.WhenAll(tasks);

                Assert.True(File.Exists(logPath));
                Assert.True(File.Exists(logPath + ".1"));
                Assert.False(File.Exists(logPath + ".4"));

                // Every generated log file must have zero leaked tokens or emails and well-formed lines
                foreach (string f in Directory.GetFiles(dir, "error.log*"))
                {
                    string text = File.ReadAllText(f);
                    Assert.DoesNotContain("synthetic_tok_", text);
                    Assert.DoesNotContain("dev@example.com", text);
                    Assert.Contains("[REDACTED]", text);
                    Assert.Contains("[REDACTED_EMAIL]", text);
                }
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
