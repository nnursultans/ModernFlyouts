using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ModernFlyouts.Core
{
    public static class ShellRegistration
    {
        private const int SHCNE_ASSOCCHANGED = 0x08000000;
        private const int SHCNF_IDLIST = 0x0000;

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static void RegisterDefaultAppCapabilities(string exePath, string iconPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    exePath = Assembly.GetExecutingAssembly().Location;
                }
                if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
                {
                    string dir = Path.GetDirectoryName(exePath) ?? string.Empty;
                    string swiftIco = Path.Combine(dir, "SwiftFlyouts.ico");
                    string legacyIco = Path.Combine(dir, "ModernFlyouts.ico");
                    iconPath = File.Exists(swiftIco) ? swiftIco : (File.Exists(legacyIco) ? legacyIco : (exePath + ",0"));
                }

                string openCommand = "\"" + exePath + "\" \"%1\"";

                // Fast-path: if already registered to the exact same executable & icon, skip redundant
                // registry writes and SHChangeNotify (which stalls Explorer icon cache at logon).
                try
                {
                    using (var existingCmd = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\shell\open\command", false))
                    using (var existingCap = Registry.CurrentUser.OpenSubKey(@"Software\ModernFlyouts\Capabilities", false))
                    {
                        string curCmd = existingCmd != null ? existingCmd.GetValue("") as string : null;
                        string curIcon = existingCap != null ? existingCap.GetValue("ApplicationIcon") as string : null;
                        if (string.Equals(curCmd, openCommand, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(curIcon, iconPath, StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }
                    }
                }
                catch { }

                // 1. Capabilities key for Windows Settings -> Apps -> Default apps
                using (var capKey = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities"))
                {
                    if (capKey != null)
                    {
                        capKey.SetValue("ApplicationName", "SwiftFlyouts");
                        capKey.SetValue("ApplicationDescription", "Modern Fluent Design System Flyouts (OSD) for Windows");
                        capKey.SetValue("ApplicationIcon", iconPath);
                    }
                }

                using (var fileAssoc = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\FileAssociations"))
                {
                    if (fileAssoc != null)
                    {
                        fileAssoc.SetValue(".mflyout", "ModernFlyouts.Preset");
                    }
                }

                using (var urlAssoc = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\URLAssociations"))
                {
                    if (urlAssoc != null)
                    {
                        urlAssoc.SetValue("modernflyouts", "ModernFlyouts.Protocol");
                    }
                }

                // 2. Register under HKCU\Software\RegisteredApplications
                using (var regApps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                {
                    if (regApps != null)
                    {
                        regApps.SetValue("ModernFlyouts", @"Software\ModernFlyouts\Capabilities");
                    }
                }

                // 3. ProgID for .mflyout preset files
                using (var extKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout"))
                {
                    if (extKey != null)
                    {
                        extKey.SetValue("", "ModernFlyouts.Preset");
                    }
                }
                using (var owp = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout\OpenWithProgids"))
                {
                    if (owp != null)
                    {
                        owp.SetValue("ModernFlyouts.Preset", "");
                    }
                }

                RegisterProgId(@"Software\Classes\ModernFlyouts.Preset", "SwiftFlyouts Theme & Layout Preset", iconPath, openCommand, isProtocol: false);

                // 4. ProgID & direct handler for modernflyouts:// URL protocol
                RegisterProgId(@"Software\Classes\ModernFlyouts.Protocol", "URL:SwiftFlyouts Protocol", iconPath, openCommand, isProtocol: true);
                RegisterProgId(@"Software\Classes\modernflyouts", "URL:SwiftFlyouts Protocol", iconPath, openCommand, isProtocol: true);

                // 5. Applications\SwiftFlyouts.exe entry
                using (var appKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe"))
                {
                    if (appKey != null)
                    {
                        appKey.SetValue("FriendlyAppName", "SwiftFlyouts");
                    }
                }
                using (var appIcon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\DefaultIcon"))
                {
                    if (appIcon != null) appIcon.SetValue("", iconPath);
                }
                using (var sup = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\SupportedTypes"))
                {
                    if (sup != null) sup.SetValue(".mflyout", "");
                }
                using (var appCmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\SwiftFlyouts.exe\shell\open\command"))
                {
                    if (appCmd != null) appCmd.SetValue("", openCommand);
                }

                SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
            }
        }

        private static void RegisterProgId(string subKeyPath, string description, string iconPath, string openCommand, bool isProtocol)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(subKeyPath))
            {
                if (key == null) return;
                key.SetValue("", description);
                if (isProtocol)
                {
                    key.SetValue("URL Protocol", "");
                }
            }
            using (var iconKey = Registry.CurrentUser.CreateSubKey(subKeyPath + @"\DefaultIcon"))
            {
                if (iconKey != null) iconKey.SetValue("", iconPath);
            }
            using (var cmdKey = Registry.CurrentUser.CreateSubKey(subKeyPath + @"\shell\open\command"))
            {
                if (cmdKey != null) cmdKey.SetValue("", openCommand);
            }
        }
    }
}
