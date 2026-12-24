using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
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
    }

    public static class UpdateChecker
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/nnursultans/ModernFlyouts/releases/latest";
        private const string LatestReleaseWebUrl = "https://github.com/nnursultans/ModernFlyouts/releases/latest";

        public static Version GetCurrentVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static void CleanupOldUpdateInstallers()
        {
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (string pattern in new[] { "SwiftFlyouts_Setup_*.exe", "ModernFlyouts_Setup_*.exe" })
                {
                    foreach (string file in Directory.GetFiles(tempDir, pattern))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch { }
        }

        public static Task<ReleaseUpdateInfo> CheckForUpdateAsync()
        {
            return Task.Run<ReleaseUpdateInfo>(() =>
            {
                if (NativeMethods.IsPackagedMsix)
                {
                    return null;
                }

                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                Version current = GetCurrentVersion();

                ReleaseUpdateInfo apiResult = TryCheckViaGitHubApi(current);
                if (apiResult != null)
                {
                    return apiResult;
                }

                // Fallback when api.github.com hits the 60 req/hr unauthenticated IP rate limit (HTTP 403):
                // github.com/releases/latest returns a 302 Location header with zero API rate limit.
                return TryCheckViaWebRedirect(current);
            });
        }

        private static ReleaseUpdateInfo TryCheckViaGitHubApi(Version current)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.UserAgent = "SwiftFlyouts/" + current.ToString();
                req.Accept = "application/vnd.github+json";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                string json;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }

                if (string.IsNullOrWhiteSpace(json)) return null;

                Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (!tagMatch.Success) return null;

                string tag = tagMatch.Groups[1].Value.Trim();
                Version latest = ParseTagVersion(tag);
                if (latest == null || latest <= current) return null;

                Match htmlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
                string pageUrl = htmlMatch.Success
                    ? htmlMatch.Groups[1].Value
                    : "https://github.com/nnursultans/ModernFlyouts/releases/tag/" + tag;

                string notes = ExtractJsonStringField(json, "body");

                string setupUrl = null;
                string portableUrl = null;
                MatchCollection assetMatches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+)\"");
                foreach (Match m in assetMatches)
                {
                    string url = m.Groups[1].Value;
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
                }

                return new ReleaseUpdateInfo
                {
                    TagName = tag,
                    Version = latest,
                    ReleaseNotes = CleanNotesForDisplay(notes),
                    ReleasePageUrl = pageUrl,
                    SetupDownloadUrl = setupUrl,
                    PortableDownloadUrl = portableUrl
                };
            }
            catch
            {
                return null;
            }
        }

        private static ReleaseUpdateInfo TryCheckViaWebRedirect(Version current)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseWebUrl);
                req.Method = "HEAD";
                req.AllowAutoRedirect = false;
                req.UserAgent = "SwiftFlyouts/" + current.ToString();
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                string location = null;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    location = resp.Headers["Location"];
                }

                if (string.IsNullOrWhiteSpace(location)) return null;

                Match m = Regex.Match(location, "/releases/tag/([^/?#]+)", RegexOptions.IgnoreCase);
                if (!m.Success) return null;

                string tag = m.Groups[1].Value.Trim();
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
                    PortableDownloadUrl = baseDownload + "/SwiftFlyouts.exe"
                };
            }
            catch
            {
                return null;
            }
        }

        public static async Task<string> DownloadFullInstallerAsync(ReleaseUpdateInfo info, Action<int> onProgressPercent)
        {
            if (info == null || NativeMethods.IsPackagedMsix) return null;
            string url = info.SetupDownloadUrl;
            if (string.IsNullOrWhiteSpace(url) ||
                !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                string verToken = info.Version != null ? info.Version.ToString() : "latest";
                string tempSetup = Path.Combine(Path.GetTempPath(), "SwiftFlyouts_Setup_" + verToken + ".exe");

                if (File.Exists(tempSetup))
                {
                    try { File.Delete(tempSetup); } catch { }
                }

                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "ModernFlyouts/" + GetCurrentVersion().ToString();
                    client.DownloadProgressChanged += (s, e) =>
                    {
                        if (onProgressPercent != null)
                        {
                            onProgressPercent(e.ProgressPercentage);
                        }
                    };
                    await client.DownloadFileTaskAsync(new Uri(url), tempSetup).ConfigureAwait(false);
                }

                var fi = new FileInfo(tempSetup);
                if (!fi.Exists || fi.Length < 51200)
                {
                    try { File.Delete(tempSetup); } catch { }
                    return null;
                }

                return tempSetup;
            }
            catch (Exception ex)
            {
                Logger.Error("Downloading full installer", ex);
                return null;
            }
        }

        public static bool LaunchFullInstaller(string installerPath)
        {
            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
            {
                return false;
            }

            try
            {
                string args = "/S /LAUNCH";
                try
                {
                    string curDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                    if (!string.IsNullOrEmpty(curDir) && File.Exists(Path.Combine(curDir, "Uninstall.exe")))
                    {
                        args += " /D=\"" + curDir.TrimEnd('\\') + "\"";
                    }
                }
                catch { }

                var psi = new ProcessStartInfo(installerPath, args)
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

        private static Version ParseTagVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string clean = tag.Trim().TrimStart('v', 'V');
            int dashIdx = clean.IndexOf('-');
            if (dashIdx > 0) clean = clean.Substring(0, dashIdx);

            Version parsed;
            if (!Version.TryParse(clean, out parsed)) return null;
            return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        }
    }
}
