using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("SwiftFlyouts Uninstaller")]
[assembly: AssemblyDescription("SwiftFlyouts Uninstaller")]
[assembly: AssemblyProduct("SwiftFlyouts")]
[assembly: AssemblyVersion("1.5.1.0")]
[assembly: AssemblyFileVersion("1.5.1.0")]

namespace ModernFlyouts.Uninstaller
{
    internal static class UninstallerNative
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static void ApplyDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int dark = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static void RestoreLegacyOsd()
        {
            try
            {
                IntPtr hwndParent = IntPtr.Zero;
                while ((hwndParent = FindWindowEx(IntPtr.Zero, hwndParent, "NativeHWNDHost", "")) != IntPtr.Zero)
                {
                    IntPtr directUi = FindWindowEx(hwndParent, IntPtr.Zero, "DirectUIHWND", "");
                    if (directUi != IntPtr.Zero)
                    {
                        ShowWindow(hwndParent, 9);
                        break;
                    }
                }
            }
            catch { }
        }
    }

    internal static class UninstText
    {
        private static readonly string Lang = ResolveLang();

        private static string ResolveLang()
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            if (iso == "ru" || iso == "zh" || iso == "fr") return iso;
            return "en";
        }

        private static readonly Dictionary<string, string[]> Strings = new Dictionary<string, string[]>
        {
            // key -> [en, ru, zh, fr]
            { "WinTitle", new[] {
                "Uninstall SwiftFlyouts",
                "Удаление SwiftFlyouts",
                "卸载 SwiftFlyouts",
                "Désinstaller SwiftFlyouts"
            } },
            { "Header", new[] {
                "Uninstall SwiftFlyouts?",
                "Удалить SwiftFlyouts?",
                "确定要卸载 SwiftFlyouts 吗？",
                "Désinstaller SwiftFlyouts ?"
            } },
            { "SubHeader", new[] {
                "The application and its shortcuts will be removed from your PC",
                "Программа и ярлыки будут полностью удалены с компьютера",
                "程序及其快捷方式将从您的电脑中移除",
                "L'application et ses raccourcis seront supprimés de votre PC"
            } },
            { "LocLabel", new[] {
                "Installation Location:",
                "Папка установки:",
                "安装位置：",
                "Emplacement d'installation :"
            } },
            { "RemoveData", new[] {
                "Also delete saved user configuration & settings",
                "Удалить также сохранённые настройки пользователя",
                "同时删除已保存的用户配置和设置",
                "Supprimer également les paramètres utilisateur enregistrés"
            } },
            { "Cancel", new[] {
                "Cancel",
                "Отмена",
                "取消",
                "Annuler"
            } },
            { "Uninstall", new[] {
                "Uninstall",
                "Удалить",
                "卸载",
                "Désinstaller"
            } },
            { "DoneTitle", new[] {
                "Uninstall Complete",
                "Удаление завершено",
                "卸载完成",
                "Désinstallation terminée"
            } },
            { "DoneMsg", new[] {
                "SwiftFlyouts has been successfully uninstalled from your computer.",
                "SwiftFlyouts успешно удалён с вашего компьютера.",
                "SwiftFlyouts 已成功从您的电脑中卸载。",
                "SwiftFlyouts a été désinstallé de votre ordinateur avec succès."
            } }
        };

        public static string Get(string key)
        {
            string[] arr;
            if (!Strings.TryGetValue(key, out arr)) return key;
            if (Lang == "ru") return arr[1];
            if (Lang == "zh") return arr[2];
            if (Lang == "fr") return arr[3];
            return arr[0];
        }
    }

    internal static class Program
    {
        public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SwiftFlyouts";
        public const string LegacyUninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts";
        public const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = false;
            bool removeData = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.IsNullOrWhiteSpace(a)) continue;
                    string trimmed = a.Trim();

                    if (string.Equals(trimmed, "/S", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/SILENT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/VERYSILENT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/Q", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/QUIET", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "--silent", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "--quiet", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                    else if (string.Equals(trimmed, "/PURGE", StringComparison.OrdinalIgnoreCase))
                    {
                        removeData = true;
                    }
                }
            }

            if (silent)
            {
                try
                {
                    PerformUninstall(removeUserData: removeData);
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            var app = new Application();
            var win = BuildUninstallWindow();
            app.Run(win);
            return 0;
        }

        private static string ResolveInstallDirectory()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(UninstallRegPath, false))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                        {
                            return loc;
                        }
                    }
                }
            }
            catch { }

            return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        }

        private static Window BuildUninstallWindow()
        {
            string installDir = ResolveInstallDirectory();

            var bgBrush = new SolidColorBrush(Color.FromRgb(24, 25, 29));
            var cardBrush = new SolidColorBrush(Color.FromRgb(36, 39, 46));
            var borderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
            var textPrimary = new SolidColorBrush(Color.FromRgb(246, 248, 252));
            var textSecondary = new SolidColorBrush(Color.FromRgb(172, 180, 194));
            var dangerBrush = new SolidColorBrush(Color.FromRgb(228, 76, 85));

            var win = new Window
            {
                Title = UninstText.Get("WinTitle"),
                Width = 480,
                Height = 295,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = bgBrush,
                Foreground = textPrimary,
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI")
            };

            win.SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                UninstallerNative.ApplyDarkTitleBar(hwnd);
            };

            var root = new Grid { Margin = new Thickness(24, 20, 24, 20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            var iconBadge = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(10),
                Background = dangerBrush,
                Child = new TextBlock
                {
                    Text = "\uE74D",
                    FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                    FontSize = 19,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            var titleStack = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = UninstText.Get("Header"),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = UninstText.Get("SubHeader"),
                FontSize = 12.5,
                Foreground = textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            });
            headerPanel.Children.Add(iconBadge);
            headerPanel.Children.Add(titleStack);
            Grid.SetRow(headerPanel, 0);
            root.Children.Add(headerPanel);

            var removeSettingsCheck = new CheckBox
            {
                Content = UninstText.Get("RemoveData"),
                Foreground = textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 10, 0, 0),
                IsChecked = false
            };

            var bodyStack = new StackPanel();
            bodyStack.Children.Add(new TextBlock
            {
                Text = UninstText.Get("LocLabel"),
                FontSize = 11.5,
                Foreground = textSecondary
            });
            bodyStack.Children.Add(new TextBlock
            {
                Text = installDir,
                FontSize = 12.5,
                Foreground = textPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 6)
            });
            bodyStack.Children.Add(removeSettingsCheck);

            var card = new Border
            {
                Background = cardBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12),
                VerticalAlignment = VerticalAlignment.Top,
                Child = bodyStack
            };
            Grid.SetRow(card, 1);
            root.Children.Add(card);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var cancelBtn = new Button
            {
                Content = UninstText.Get("Cancel"),
                Width = 105,
                Height = 34,
                Margin = new Thickness(0, 0, 10, 0),
                Background = cardBrush,
                Foreground = textPrimary,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1)
            };
            cancelBtn.Click += (s, e) => win.Close();

            var uninstallBtn = new Button
            {
                Content = UninstText.Get("Uninstall"),
                Width = 125,
                Height = 34,
                FontWeight = FontWeights.SemiBold,
                Background = dangerBrush,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            uninstallBtn.Click += (s, e) =>
            {
                uninstallBtn.IsEnabled = false;
                cancelBtn.IsEnabled = false;
                PerformUninstall(removeSettingsCheck.IsChecked == true);
                MessageBox.Show(
                    win,
                    UninstText.Get("DoneMsg"),
                    UninstText.Get("DoneTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                win.Close();
            };

            btnPanel.Children.Add(cancelBtn);
            btnPanel.Children.Add(uninstallBtn);
            Grid.SetRow(btnPanel, 2);
            root.Children.Add(btnPanel);

            win.Content = root;
            return win;
        }

        public static void PerformUninstall(bool removeUserData)
        {
            string installDir = ResolveInstallDirectory();

            foreach (string procName in new[] { "SwiftFlyouts", "ModernFlyouts" })
            {
                try
                {
                    foreach (var proc in Process.GetProcessesByName(procName))
                    {
                        try
                        {
                            proc.Kill();
                            proc.WaitForExit(2000);
                        }
                        catch { }
                    }
                }
                catch { }
            }

            UninstallerNative.RestoreLegacyOsd();

            try
            {
                foreach (string name in new[] { "SwiftFlyouts", "ModernFlyouts" })
                {
                    string desktopShortcut = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        name + ".lnk");
                    if (File.Exists(desktopShortcut)) File.Delete(desktopShortcut);

                    string startMenuDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                        name);
                    if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

                    string startMenuSingle = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                        name + ".lnk");
                    if (File.Exists(startMenuSingle)) File.Delete(startMenuSingle);
                }
            }
            catch { }

            try
            {
                using (var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (runKey != null && runKey.GetValue("ModernFlyouts") != null)
                    {
                        runKey.DeleteValue("ModernFlyouts", false);
                    }
                }
            }
            catch { }

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);
                Registry.CurrentUser.DeleteSubKeyTree(LegacyUninstallRegPath, false);
            }
            catch { }

            // Remove Default Apps & .mflyout / modernflyouts:// registrations
            try
            {
                using (var ra = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true))
                {
                    if (ra != null && ra.GetValue("ModernFlyouts") != null)
                    {
                        ra.DeleteValue("ModernFlyouts", false);
                    }
                }
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\ModernFlyouts", false);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\.mflyout", false);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\ModernFlyouts.Preset", false);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\ModernFlyouts.Protocol", false);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\modernflyouts", false);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\ModernFlyouts.exe", false);
                UninstallerNative.SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }

            if (removeUserData)
            {
                try
                {
                    string settingsDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "ModernFlyoutsClone");
                    if (Directory.Exists(settingsDir)) Directory.Delete(settingsDir, true);
                }
                catch { }
            }

            try
            {
                string[] knownFiles = { "SwiftFlyouts.exe", "SwiftFlyouts.pdb", "SwiftFlyouts.ico", "ModernFlyouts.exe", "ModernFlyouts.pdb", "ModernFlyouts.ico" };
                foreach (string f in knownFiles)
                {
                    string full = Path.Combine(installDir, f);
                    if (File.Exists(full))
                    {
                        try { File.Delete(full); } catch { }
                    }
                }

                string selfExe = Assembly.GetExecutingAssembly().Location;
                string cmdArgs = string.Format(
                    "/C ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\" >nul 2>&1 & rmdir \"{1}\" >nul 2>&1",
                    selfExe,
                    installDir);

                var psi = new ProcessStartInfo("cmd.exe", cmdArgs)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch { }
        }
    }
}
