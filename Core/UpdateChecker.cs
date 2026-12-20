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
        public string ReleasePageUrl { get; set; }
        public string SetupDownloadUrl { get; set; }
        public string PortableDownloadUrl { get; set; }
    }

    public static class UpdateChecker
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/nnursultans/ModernFlyouts/releases/latest";

        public static Version GetCurrentVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static Task<ReleaseUpdateInfo> CheckForUpdateAsync()
        {
            return Task.Run<ReleaseUpdateInfo>(() =>
            {
                try
                {
                    if (NativeMethods.IsPackagedMsix)
                    {
                        return null;
                    }

                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                    var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                    req.Method = "GET";
                    req.UserAgent = "ModernFlyouts/" + GetCurrentVersion().ToString();
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 10000;
                    req.ReadWriteTimeout = 10000;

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
                    if (latest == null) return null;

                    Version current = GetCurrentVersion();
                    if (latest <= current) return null;

                    Match htmlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
                    string pageUrl = htmlMatch.Success
                        ? htmlMatch.Groups[1].Value
                        : "https://github.com/nnursultans/ModernFlyouts/releases/latest";

                    string setupUrl = null;
                    string portableUrl = null;
                    MatchCollection assetMatches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+)\"");
                    foreach (Match m in assetMatches)
                    {
                        string url = m.Groups[1].Value;
                        if (url.EndsWith("/ModernFlyouts_Setup.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            setupUrl = url;
                        }
                        else if (url.EndsWith("/ModernFlyouts.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            portableUrl = url;
                        }
                    }

                    return new ReleaseUpdateInfo
                    {
                        TagName = tag,
                        Version = latest,
                        ReleasePageUrl = pageUrl,
                        SetupDownloadUrl = setupUrl,
                        PortableDownloadUrl = portableUrl
                    };
                }
                catch
                {
                    return null;
                }
            });
        }

        public static Task<bool> DownloadAndApplyUpdateAsync(ReleaseUpdateInfo info, Action requestShutdown)
        {
            return Task.Run<bool>(() =>
            {
                if (info == null || NativeMethods.IsPackagedMsix) return false;

                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                    string currentExe = Assembly.GetExecutingAssembly().Location;
                    string exeDir = Path.GetDirectoryName(currentExe) ?? string.Empty;
                    bool isInstalled = !string.IsNullOrEmpty(exeDir) &&
                                       File.Exists(Path.Combine(exeDir, "Uninstall.exe"));

                    string tempDir = Path.GetTempPath();
                    string verToken = info.Version != null ? info.Version.ToString() : "latest";

                    if (isInstalled && !string.IsNullOrWhiteSpace(info.SetupDownloadUrl))
                    {
                        string tempSetup = Path.Combine(tempDir, "ModernFlyouts_Setup_" + verToken + ".exe");
                        if (!DownloadBinary(info.SetupDownloadUrl, tempSetup))
                        {
                            return false;
                        }

                        string extraFlags = AppSettings.Current.RunAtStartup ? "" : " /NOSTARTUP";
                        string cmdArgs = string.Format(
                            "/C ping 127.0.0.1 -n 2 >nul & \"{0}\" /S{1} \"/D={2}\" & start \"\" \"{3}\" & del /f /q \"{0}\" >nul 2>&1",
                            tempSetup,
                            extraFlags,
                            exeDir,
                            currentExe);

                        StartHiddenCmd(cmdArgs);
                        if (requestShutdown != null) requestShutdown();
                        return true;
                    }

                    if (!string.IsNullOrWhiteSpace(info.PortableDownloadUrl))
                    {
                        string tempExe = Path.Combine(tempDir, "ModernFlyouts_new_" + verToken + ".exe");
                        if (!DownloadBinary(info.PortableDownloadUrl, tempExe))
                        {
                            return false;
                        }

                        string cmdArgs = string.Format(
                            "/C ping 127.0.0.1 -n 2 >nul & move /Y \"{0}\" \"{1}\" >nul 2>&1 & start \"\" \"{1}\"",
                            tempExe,
                            currentExe);

                        StartHiddenCmd(cmdArgs);
                        if (requestShutdown != null) requestShutdown();
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    Logger.Error("Applying update", ex);
                    return false;
                }
            });
        }

        private static bool DownloadBinary(string url, string targetPath)
        {
            if (string.IsNullOrWhiteSpace(url) ||
                !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (File.Exists(targetPath))
            {
                try { File.Delete(targetPath); } catch { }
            }

            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "ModernFlyouts/" + GetCurrentVersion().ToString();
                client.DownloadFile(url, targetPath);
            }

            var fi = new FileInfo(targetPath);
            if (!fi.Exists || fi.Length < 51200)
            {
                try { File.Delete(targetPath); } catch { }
                return false;
            }

            return true;
        }

        private static void StartHiddenCmd(string cmdArgs)
        {
            var psi = new ProcessStartInfo("cmd.exe", cmdArgs)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);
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
