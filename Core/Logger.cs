using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ModernFlyouts.Core
{
    public enum LogLevel
    {
        Info,
        Warning,
        Error,
        Critical
    }

    public static class Logger
    {
        public const long MaxLogBytes = 256 * 1024;
        public const int MaxArchiveFiles = 3;

        private static readonly object Gate = new object();
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly string LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ModernFlyoutsClone");

        // Matches "Authorization: Bearer <tok>", "Authorization: Basic <tok>", "Authorization=<tok>", or standalone "Bearer <tok>"
        private static readonly Regex AuthorizationHeaderRegex = new Regex(
            @"(Authorization\s*[:=]\s*(?:Bearer|Basic|Token)\s+|Authorization\s*[:=]\s*|Bearer\s+)[A-Za-z0-9\-._~+/]+=*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Matches JSON string fields containing secrets or OAuth codes
        private static readonly Regex JsonSecretRegex = new Regex(
            @"(""(?:access_token|refresh_token|id_token|client_secret|password|passwd|pwd|secret|token|code|code_verifier)""\s*:\s*"")([^""]*)("")",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Matches URL query / form-encoded / key=value / key: value secrets
        private static readonly Regex KeyValueSecretRegex = new Regex(
            @"(\b(?:access_token|refresh_token|id_token|client_secret|code_verifier|code|password|passwd|pwd|secret)\s*(?:=|:\s*))([^&\s""',;\r\n]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Matches email addresses while preserving surrounding diagnostics
        private static readonly Regex EmailRegex = new Regex(
            @"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled);

        public static string LogDirectory
        {
            get { return LogDir; }
        }

        public static string LogPath
        {
            get { return Path.Combine(LogDir, "error.log"); }
        }

        public static void Info(string message)
        {
            Write(LogLevel.Info, message);
        }

        public static void Warning(string message)
        {
            Write(LogLevel.Warning, message);
        }

        public static void Warning(string context, Exception ex)
        {
            Write(LogLevel.Warning, FormatContext(context, ex));
        }

        public static void Error(string message)
        {
            Write(LogLevel.Error, message);
        }

        public static void Error(string context, Exception ex)
        {
            Write(LogLevel.Error, FormatContext(context, ex));
        }

        public static void Critical(string message)
        {
            Write(LogLevel.Critical, message);
        }

        public static void Critical(string context, Exception ex)
        {
            Write(LogLevel.Critical, FormatContext(context, ex));
        }

        /// <summary>
        /// Redacts sensitive credentials (OAuth tokens, client_secret, Authorization/Bearer headers,
        /// authorization codes, passwords, and email addresses) while preserving diagnostic details
        /// such as exception types, status codes, and stack traces.
        /// </summary>
        public static string SanitizeMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return string.Empty;
            }

            string result = AuthorizationHeaderRegex.Replace(message, "$1[REDACTED]");
            result = JsonSecretRegex.Replace(result, "$1[REDACTED]$3");
            result = KeyValueSecretRegex.Replace(result, "$1[REDACTED]");
            result = EmailRegex.Replace(result, "[REDACTED_EMAIL]");
            return result;
        }

        /// <summary>
        /// Backward-compatible alias for SanitizeMessage.
        /// </summary>
        public static string Sanitize(string input)
        {
            return SanitizeMessage(input);
        }

        public static void OpenLogDirectory()
        {
            try
            {
                if (!Directory.Exists(LogDir))
                {
                    Directory.CreateDirectory(LogDir);
                }
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + LogDir + "\"")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Warning("OpenLogDirectory", ex);
            }
        }

        public static void RotateLogsIfNeeded(string logFilePath, long maxBytes, int maxArchives)
        {
            if (string.IsNullOrWhiteSpace(logFilePath)) return;
            var fi = new FileInfo(logFilePath);
            if (!fi.Exists || fi.Length < maxBytes) return;

            int archives = Math.Max(1, maxArchives);
            string oldest = logFilePath + "." + archives;
            if (File.Exists(oldest))
            {
                File.Delete(oldest);
            }

            for (int i = archives - 1; i >= 1; i--)
            {
                string src = logFilePath + "." + i;
                string dst = logFilePath + "." + (i + 1);
                if (File.Exists(src))
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(src, dst);
                }
            }

            string firstArchive = logFilePath + ".1";
            if (File.Exists(firstArchive)) File.Delete(firstArchive);
            File.Move(logFilePath, firstArchive);
        }

        /// <summary>
        /// Thread-safe write with sanitization, rotation, and immediate OS buffer flush
        /// to prevent truncated/corrupted log entries on unexpected process termination.
        /// </summary>
        public static void WriteToFile(string logFilePath, LogLevel level, string message, long maxBytes, int maxArchives)
        {
            if (string.IsNullOrWhiteSpace(logFilePath)) return;

            try
            {
                string clean = SanitizeMessage(message);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")
                    + " [" + LevelToTag(level) + "] "
                    + clean
                    + Environment.NewLine;
                byte[] bytes = Utf8NoBom.GetBytes(line);

                lock (Gate)
                {
                    string dir = Path.GetDirectoryName(logFilePath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    RotateLogsIfNeeded(logFilePath, maxBytes, maxArchives);

                    using (var fs = new FileStream(logFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }
                }
            }
            catch (Exception ex)
            {
                // Logging must never crash the application; surface to debugger if attached
                Debug.WriteLine("[Logger internal failure] " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static string FormatContext(string context, Exception ex)
        {
            string prefix = context ?? string.Empty;
            if (ex == null) return prefix;
            return string.IsNullOrEmpty(prefix) ? ex.ToString() : prefix + ": " + ex.ToString();
        }

        private static string LevelToTag(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Warning: return "WARNING";
                case LogLevel.Error: return "ERROR";
                case LogLevel.Critical: return "CRITICAL";
                default: return "INFO";
            }
        }

        private static void Write(LogLevel level, string message)
        {
            WriteToFile(LogPath, level, message, MaxLogBytes, MaxArchiveFiles);
        }
    }
}
