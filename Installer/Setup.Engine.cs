// SwiftFlyouts Setup - install engine (no UI). Strict C# 5 for built-in Windows .NET Framework 4.8 csc.exe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("SwiftFlyouts Setup")]
[assembly: AssemblyDescription("SwiftFlyouts Setup Wizard (Fluent Design OSD)")]
[assembly: AssemblyProduct("SwiftFlyouts Installer")]
[assembly: AssemblyCompany("Nurik228")]
[assembly: AssemblyVersion("1.7.6.0")]
[assembly: AssemblyFileVersion("1.7.6.0")]

namespace SwiftFlyoutsSetup
{
    internal enum SetupStep
    {
        Prepare = 0,
        Close = 1,
        Copy = 2,
        Shortcuts = 3,
        Register = 4,
        Done = 5
    }

    internal sealed class InstallOptions
    {
        public string Dir;
        public string LegacyMigrateFromDir;
        public bool Desktop = true;
        public bool StartMenu = true;
        public bool Autostart = true;
        public bool Launch = true;
    }

    internal static class AppInfo
    {
        public const string Name = "SwiftFlyouts";
        public const string Publisher = "Nurik228";
        public const string AppVersion = "1.7.6";
        public const string RepoUrl = "https://github.com/nnursultans/ModernFlyouts";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SwiftFlyouts";
        public const string LegacyUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunValue = "ModernFlyouts";
        public const string ExeName = "SwiftFlyouts.exe";
        public const string UninstallerName = "Uninstall.exe";
        public const string IconName = "SwiftFlyouts.ico";

        public static string DefaultDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    Name);
            }
        }

        public static string LegacyDefaultDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    "ModernFlyouts");
            }
        }
    }

    internal static class Payload
    {
        public static readonly string[] Names = new string[]
        {
            "SwiftFlyouts.exe",
            "Uninstall.exe",
            "SwiftFlyouts.ico"
        };

        private static string cachedVersion;

        private static string FindResourceKey(Assembly asm, string name, out bool isGzip)
        {
            string[] gzCandidates = new string[]
            {
                "payload." + name + ".gz",
                "Payload." + name + ".gz"
            };
            foreach (string k in gzCandidates)
            {
                if (asm.GetManifestResourceInfo(k) != null)
                {
                    isGzip = true;
                    return k;
                }
            }

            string[] rawCandidates = new string[]
            {
                "payload." + name,
                "Payload." + name
            };
            foreach (string k in rawCandidates)
            {
                if (asm.GetManifestResourceInfo(k) != null)
                {
                    isGzip = false;
                    return k;
                }
            }

            isGzip = false;
            return null;
        }

        public static Stream Open(string name)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            bool isGz;
            string key = FindResourceKey(asm, name, out isGz);
            if (key == null) return null;

            Stream raw = asm.GetManifestResourceStream(key);
            if (raw == null) return null;
            return isGz ? (Stream)new GZipStream(raw, CompressionMode.Decompress) : raw;
        }

        public static bool IsComplete()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            foreach (string n in Names)
            {
                bool isGz;
                if (FindResourceKey(asm, n, out isGz) == null) return false;
            }
            return true;
        }

        public static double EstimatedMegabytes()
        {
            try
            {
                long total = 0;
                foreach (string n in Names)
                {
                    using (Stream s = Open(n))
                    {
                        if (s == null) continue;
                        byte[] buf = new byte[32768];
                        int r;
                        while ((r = s.Read(buf, 0, buf.Length)) > 0) total += r;
                    }
                }
                if (total > 0) return Math.Max(0.4, Math.Round((total * 1.15) / 1048576.0, 1));
            }
            catch { }
            return 0.5;
        }

        public static string Version()
        {
            if (!string.IsNullOrEmpty(cachedVersion)) return cachedVersion;
            try
            {
                using (Stream s = Open(AppInfo.ExeName))
                {
                    if (s != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            Version v = Assembly.ReflectionOnlyLoad(ms.ToArray()).GetName().Version;
                            if (v != null)
                            {
                                cachedVersion = v.ToString(3);
                                return cachedVersion;
                            }
                        }
                    }
                }
            }
            catch { }
            cachedVersion = AppInfo.AppVersion;
            return cachedVersion;
        }
    }

    internal sealed class ExistingInstall
    {
        public string CurrentDir;
        public string RecommendedDir;
        public string LegacyMigrateDir;
        public string Version;

        public static ExistingInstall Detect()
        {
            string[] keys = new string[] { AppInfo.UninstallKey, AppInfo.LegacyUninstallKey };
            foreach (string path in keys)
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path, false))
                    {
                        if (k == null) continue;
                        string loc = k.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                        {
                            string cleanLoc = loc.TrimEnd('\\', '/');
                            ExistingInstall e = new ExistingInstall();
                            e.CurrentDir = cleanLoc;
                            e.Version = (k.GetValue("DisplayVersion") as string) ?? "";

                            // Automatically migrate pre-rebrand Local\Programs\ModernFlyouts -> Local\Programs\SwiftFlyouts
                            if (string.Equals(cleanLoc, AppInfo.LegacyDefaultDir, StringComparison.OrdinalIgnoreCase))
                            {
                                e.RecommendedDir = AppInfo.DefaultDir;
                                e.LegacyMigrateDir = cleanLoc;
                            }
                            else
                            {
                                e.RecommendedDir = cleanLoc;
                            }
                            return e;
                        }
                    }
                }
                catch { }
            }

            if (Directory.Exists(AppInfo.LegacyDefaultDir))
            {
                ExistingInstall legacy = new ExistingInstall();
                legacy.CurrentDir = AppInfo.LegacyDefaultDir;
                legacy.RecommendedDir = AppInfo.DefaultDir;
                legacy.LegacyMigrateDir = AppInfo.LegacyDefaultDir;
                legacy.Version = "";
                return legacy;
            }

            return null;
        }

        public static bool AutostartEnabled(bool defaultIfNew)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(AppInfo.RunKey, false))
                {
                    if (k != null && k.GetValue(AppInfo.RunValue) != null) return true;
                }
            }
            catch { }
            return defaultIfNew;
        }
    }

    internal sealed class SetupEngine
    {
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        private readonly InstallOptions opt;
        private readonly List<string> created = new List<string>();
        private readonly Dictionary<string, string> backups = new Dictionary<string, string>();
        private bool dirCreated;
        private string targetDir;

        public Action<SetupStep, int, string> Report;
        public int PaceMs;
        public string ExePath;
        public string InstalledVersion = "";

        public SetupEngine(InstallOptions options)
        {
            opt = options;
        }

        public static string LogPath
        {
            get { return Path.Combine(Path.GetTempPath(), "SwiftFlyouts_Setup.log"); }
        }

        private static readonly object LogLock = new object();

        public static void WriteLog(string line)
        {
            try
            {
                lock (LogLock)
                {
                    File.AppendAllText(
                        LogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch { }
        }

        private void Say(SetupStep step, int pct, string msg)
        {
            WriteLog(msg);
            Action<SetupStep, int, string> r = Report;
            if (r != null) r(step, pct, msg);
        }

        private void Pace()
        {
            if (PaceMs > 0) Thread.Sleep(PaceMs);
        }

        public void Run()
        {
            try
            {
                RunCore();
                CommitBackups();
            }
            catch (Exception ex)
            {
                WriteLog("FAILED: " + ex);
                Rollback();
                throw;
            }
        }

        private void RunCore()
        {
            WriteLog("==== SwiftFlyouts Setup started ====");
            targetDir = Path.GetFullPath(opt.Dir);

            // 1. Prepare & check write permissions
            Say(SetupStep.Prepare, 5, "Target folder: " + targetDir);
            if (!Payload.IsComplete()) throw new InvalidOperationException("Installer payload is incomplete.");
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
                dirCreated = true;
            }
            string probe = Path.Combine(targetDir, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            Say(SetupStep.Prepare, 12, "Destination verified & writable");
            Pace();

            // 2. Close running instances
            Say(SetupStep.Close, 18, "Checking for running SwiftFlyouts processes...");
            int killed = CloseRunning();
            Say(SetupStep.Close, 26, killed > 0 ? ("Closed " + killed + " running process(es)") : "No running instances found");
            Pace();

            // 3. Extract files with atomic .old backup
            ExePath = Path.Combine(targetDir, AppInfo.ExeName);
            string uninstallerPath = Path.Combine(targetDir, AppInfo.UninstallerName);
            string iconPath = Path.Combine(targetDir, AppInfo.IconName);

            Say(SetupStep.Copy, 36, "Extracting " + AppInfo.ExeName + "...");
            WriteResource(AppInfo.ExeName, ExePath);

            Say(SetupStep.Copy, 52, "Extracting " + AppInfo.UninstallerName + "...");
            WriteResource(AppInfo.UninstallerName, uninstallerPath);

            Say(SetupStep.Copy, 62, "Extracting application icon...");
            WriteResource(AppInfo.IconName, iconPath);

            CleanupLegacyFilesAndFolder(targetDir, opt.LegacyMigrateFromDir);

            try
            {
                string fv = FileVersionInfo.GetVersionInfo(ExePath).FileVersion;
                if (!string.IsNullOrEmpty(fv))
                {
                    string[] parts = fv.Split('.');
                    InstalledVersion = parts.Length >= 3 ? (parts[0] + "." + parts[1] + "." + parts[2]) : fv;
                }
            }
            catch { }
            if (string.IsNullOrEmpty(InstalledVersion)) InstalledVersion = AppInfo.AppVersion;

            Say(SetupStep.Copy, 68, "Core files installed (v" + InstalledVersion + ")");
            Pace();

            // 4. Shortcuts
            Say(SetupStep.Shortcuts, 74, "Configuring shortcuts...");
            CleanupLegacyShortcuts();

            string desktopLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                AppInfo.Name + ".lnk");
            ApplyShortcut(desktopLnk, ExePath, targetDir, iconPath, "SwiftFlyouts — Fluent Design System Flyouts", opt.Desktop, "Desktop shortcut");

            string startMenuDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppInfo.Name);
            string startMenuSingle = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppInfo.Name + ".lnk");

            try
            {
                if (File.Exists(startMenuSingle)) File.Delete(startMenuSingle);
                if (opt.StartMenu)
                {
                    if (!Directory.Exists(startMenuDir)) Directory.CreateDirectory(startMenuDir);
                    CreateShortcut(
                        Path.Combine(startMenuDir, AppInfo.Name + ".lnk"),
                        ExePath,
                        targetDir,
                        iconPath,
                        "SwiftFlyouts — Fluent Design System Flyouts");
                    CreateShortcut(
                        Path.Combine(startMenuDir, "Uninstall SwiftFlyouts.lnk"),
                        uninstallerPath,
                        targetDir,
                        uninstallerPath,
                        "Uninstall SwiftFlyouts from your computer");
                    Say(SetupStep.Shortcuts, 82, "Start Menu shortcuts created");
                }
                else if (Directory.Exists(startMenuDir))
                {
                    Directory.Delete(startMenuDir, true);
                    Say(SetupStep.Shortcuts, 82, "Start Menu shortcuts removed");
                }
            }
            catch (Exception ex)
            {
                Say(SetupStep.Shortcuts, 82, "Warning: Start Menu shortcut failed (" + ex.Message + ")");
            }
            Pace();

            // 5. Windows Registry (Installed Apps, Default Apps, .mflyout, modernflyouts://, Autostart)
            Say(SetupStep.Register, 88, "Registering in Windows Installed Apps & Default Apps...");
            try
            {
                RegisterUninstallEntry(uninstallerPath, iconPath);
            }
            catch (Exception ex)
            {
                Say(SetupStep.Register, 90, "Warning: Uninstall registry failed (" + ex.Message + ")");
            }

            try
            {
                RegisterDefaultAppsAndAssociations(ExePath, iconPath);
            }
            catch (Exception ex)
            {
                Say(SetupStep.Register, 93, "Warning: File/protocol association warning (" + ex.Message + ")");
            }

            try
            {
                ApplyAutostart();
                Say(SetupStep.Register, 96, opt.Autostart ? "Windows startup enabled" : "Windows startup disabled");
            }
            catch (Exception ex)
            {
                Say(SetupStep.Register, 96, "Warning: Autostart not updated (" + ex.Message + ")");
            }
            Pace();

            Say(SetupStep.Done, 100, "Setup completed successfully!");
            WriteLog("==== SwiftFlyouts Setup finished OK ====");
            Pace();
        }

        private void CleanupLegacyFilesAndFolder(string currentDir, string migrateFromDir)
        {
            foreach (string oldFile in new string[] { "ModernFlyouts.exe", "ModernFlyouts.ico", "ModernFlyouts.pdb" })
            {
                string p = Path.Combine(currentDir, oldFile);
                if (File.Exists(p))
                {
                    try { File.Delete(p); } catch { }
                }
            }

            if (!string.IsNullOrEmpty(migrateFromDir) &&
                !string.Equals(Path.GetFullPath(migrateFromDir).TrimEnd('\\'), currentDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(migrateFromDir))
            {
                try
                {
                    string[] known = new string[]
                    {
                        "SwiftFlyouts.exe", "SwiftFlyouts.ico", "SwiftFlyouts.pdb",
                        "ModernFlyouts.exe", "ModernFlyouts.ico", "ModernFlyouts.pdb",
                        "Uninstall.exe"
                    };
                    foreach (string f in known)
                    {
                        string fp = Path.Combine(migrateFromDir, f);
                        if (File.Exists(fp)) { try { File.Delete(fp); } catch { } }
                    }
                    if (Directory.GetFileSystemEntries(migrateFromDir).Length == 0)
                    {
                        Directory.Delete(migrateFromDir, false);
                        WriteLog("Migrated and removed legacy folder: " + migrateFromDir);
                    }
                }
                catch { }
            }
        }

        private static void CleanupLegacyShortcuts()
        {
            try
            {
                string oldDesktop = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "ModernFlyouts.lnk");
                if (File.Exists(oldDesktop)) File.Delete(oldDesktop);

                string oldStartDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts");
                if (Directory.Exists(oldStartDir)) Directory.Delete(oldStartDir, true);

                string oldStartLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts.lnk");
                if (File.Exists(oldStartLnk)) File.Delete(oldStartLnk);
            }
            catch { }
        }

        private static int CloseRunning()
        {
            int count = 0;
            int self = Process.GetCurrentProcess().Id;
            foreach (string n in new string[] { "SwiftFlyouts", "ModernFlyouts" })
            {
                Process[] list;
                try { list = Process.GetProcessesByName(n); } catch { continue; }
                foreach (Process p in list)
                {
                    try
                    {
                        if (p.Id == self) continue;
                        p.Kill();
                        p.WaitForExit(3000);
                        count++;
                    }
                    catch { }
                }
            }
            return count;
        }

        private void WriteResource(string resName, string dest)
        {
            if (File.Exists(dest))
            {
                string bak = dest + ".old";
                RetryIO(delegate
                {
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Move(dest, bak);
                });
                backups[dest] = bak;
            }
            RetryIO(delegate
            {
                using (Stream src = Payload.Open(resName))
                {
                    if (src == null) throw new InvalidOperationException("Missing embedded resource: " + resName);
                    using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[81920];
                        int n;
                        while ((n = src.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                    }
                }
            });
            created.Add(dest);
        }

        private static void RetryIO(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException)
                {
                    if (attempt >= 6) throw;
                    Thread.Sleep(350);
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt >= 6) throw;
                    Thread.Sleep(350);
                }
            }
        }

        private void ApplyShortcut(string lnk, string target, string workDir, string icon, string desc, bool wanted, string label)
        {
            try
            {
                if (wanted)
                {
                    CreateShortcut(lnk, target, workDir, icon, desc);
                    Say(SetupStep.Shortcuts, 78, label + " created");
                }
                else if (File.Exists(lnk))
                {
                    File.Delete(lnk);
                    Say(SetupStep.Shortcuts, 78, label + " removed");
                }
            }
            catch (Exception ex)
            {
                Say(SetupStep.Shortcuts, 78, "Warning: " + label + " failed (" + ex.Message + ")");
            }
        }

        private static void CreateShortcut(string lnkPath, string target, string workDir, string icon, string description)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) throw new InvalidOperationException("WScript.Shell is not available");
            object shell = Activator.CreateInstance(t);
            object sc = null;
            try
            {
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { icon + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            finally
            {
                if (sc != null) Marshal.ReleaseComObject(sc);
                Marshal.ReleaseComObject(shell);
            }
        }

        private void RegisterUninstallEntry(string uninstaller, string iconPath)
        {
            long bytes = 0;
            foreach (string f in Directory.GetFiles(targetDir))
            {
                try { bytes += new FileInfo(f).Length; } catch { }
            }
            int sizeKb = Math.Max(150, (int)(bytes / 1024));
            string displayIcon = File.Exists(iconPath) ? iconPath : (ExePath + ",0");

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppInfo.UninstallKey))
            {
                if (k == null) throw new InvalidOperationException("Cannot create Uninstall registry key");
                k.SetValue("DisplayName", AppInfo.Name);
                k.SetValue("DisplayVersion", string.IsNullOrEmpty(InstalledVersion) ? Payload.Version() : InstalledVersion);
                k.SetValue("Publisher", AppInfo.Publisher);
                k.SetValue("URLInfoAbout", AppInfo.RepoUrl);
                k.SetValue("InstallLocation", targetDir);
                k.SetValue("DisplayIcon", displayIcon);
                k.SetValue("UninstallString", "\"" + uninstaller + "\"");
                k.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /S");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            try { Registry.CurrentUser.DeleteSubKeyTree(AppInfo.LegacyUninstallKey, false); } catch { }
            Say(SetupStep.Register, 91, "Registered in Windows Installed Apps");
        }

        private static void RegisterDefaultAppsAndAssociations(string appExePath, string iconPath)
        {
            string effectiveIcon = File.Exists(iconPath) ? iconPath : (appExePath + ",0");
            string openCmd = "\"" + appExePath + "\" \"%1\"";

            using (RegistryKey capKey = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities"))
            {
                if (capKey != null)
                {
                    capKey.SetValue("ApplicationName", AppInfo.Name);
                    capKey.SetValue("ApplicationDescription", "Modern Fluent Design System Flyouts (OSD) for Windows");
                    capKey.SetValue("ApplicationIcon", effectiveIcon);
                }
            }
            using (RegistryKey fa = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\FileAssociations"))
            {
                if (fa != null) fa.SetValue(".mflyout", "ModernFlyouts.Preset");
            }
            using (RegistryKey ua = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\URLAssociations"))
            {
                if (ua != null) ua.SetValue("modernflyouts", "ModernFlyouts.Protocol");
            }
            using (RegistryKey ra = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            {
                if (ra != null) ra.SetValue("ModernFlyouts", @"Software\ModernFlyouts\Capabilities");
            }

            using (RegistryKey ext = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout"))
            {
                if (ext != null) ext.SetValue("", "ModernFlyouts.Preset");
            }
            using (RegistryKey owp = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout\OpenWithProgids"))
            {
                if (owp != null) owp.SetValue("ModernFlyouts.Preset", "");
            }

            CreateProgId(@"Software\Classes\ModernFlyouts.Preset", "SwiftFlyouts Theme & Layout Preset", effectiveIcon, openCmd, false);
            CreateProgId(@"Software\Classes\ModernFlyouts.Protocol", "URL:SwiftFlyouts Protocol", effectiveIcon, openCmd, true);
            CreateProgId(@"Software\Classes\modernflyouts", "URL:SwiftFlyouts Protocol", effectiveIcon, openCmd, true);

            using (RegistryKey appK = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe"))
            {
                if (appK != null) appK.SetValue("FriendlyAppName", AppInfo.Name);
            }
            using (RegistryKey appIco = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\DefaultIcon"))
            {
                if (appIco != null) appIco.SetValue("", effectiveIcon);
            }
            using (RegistryKey sup = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\SupportedTypes"))
            {
                if (sup != null) sup.SetValue(".mflyout", "");
            }
            using (RegistryKey appCmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\shell\open\command"))
            {
                if (appCmd != null) appCmd.SetValue("", openCmd);
            }

            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\ModernFlyouts.exe", false); } catch { }
            SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
        }

        private static void CreateProgId(string subKey, string desc, string icon, string cmd, bool isProto)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(subKey))
            {
                if (k == null) return;
                k.SetValue("", desc);
                if (isProto) k.SetValue("URL Protocol", "");
            }
            using (RegistryKey ik = Registry.CurrentUser.CreateSubKey(subKey + @"\DefaultIcon"))
            {
                if (ik != null) ik.SetValue("", icon);
            }
            using (RegistryKey ck = Registry.CurrentUser.CreateSubKey(subKey + @"\shell\open\command"))
            {
                if (ck != null) ck.SetValue("", cmd);
            }
        }

        private void ApplyAutostart()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppInfo.RunKey))
            {
                if (k == null) return;
                if (opt.Autostart)
                {
                    k.SetValue(AppInfo.RunValue, "\"" + ExePath + "\" --minimized");
                }
                else if (k.GetValue(AppInfo.RunValue) != null)
                {
                    k.DeleteValue(AppInfo.RunValue, false);
                }
            }
        }

        private void CommitBackups()
        {
            foreach (string bak in backups.Values)
            {
                try { if (File.Exists(bak)) File.Delete(bak); } catch { }
            }
        }

        private void Rollback()
        {
            WriteLog("Rolling back changes...");
            foreach (string f in created)
            {
                try { if (File.Exists(f)) File.Delete(f); } catch { }
            }
            foreach (KeyValuePair<string, string> kv in backups)
            {
                try
                {
                    if (File.Exists(kv.Value))
                    {
                        if (File.Exists(kv.Key)) File.Delete(kv.Key);
                        File.Move(kv.Value, kv.Key);
                    }
                }
                catch { }
            }
            if (dirCreated)
            {
                try
                {
                    if (Directory.Exists(targetDir) && Directory.GetFileSystemEntries(targetDir).Length == 0)
                    {
                        Directory.Delete(targetDir);
                    }
                }
                catch { }
            }
        }
    }
}
