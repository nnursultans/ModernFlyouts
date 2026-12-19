using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("ModernFlyouts Uninstaller")]
[assembly: AssemblyDescription("ModernFlyouts Uninstaller")]
[assembly: AssemblyProduct("ModernFlyouts")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ModernFlyouts.Uninstaller
{
    internal static class UninstallerNative
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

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
                        ShowWindow(hwndParent, 9); // SW_RESTORE
                        break;
                    }
                }
            }
            catch { }
        }
    }

    internal static class Program
    {
        public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts";
        public const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--quiet", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                }
            }

            if (silent)
            {
                PerformUninstall(removeUserData: false);
                return 0;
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
                Title = "Uninstall ModernFlyouts",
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
                int dark = 1;
                UninstallerNative.DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            };

            var root = new Grid { Margin = new Thickness(24, 20, 24, 20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header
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
                Text = "Uninstall ModernFlyouts?",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "The application and its shortcuts will be removed from your PC",
                FontSize = 12.5,
                Foreground = textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            });
            headerPanel.Children.Add(iconBadge);
            headerPanel.Children.Add(titleStack);
            Grid.SetRow(headerPanel, 0);
            root.Children.Add(headerPanel);

            // Body Card
            var removeSettingsCheck = new CheckBox
            {
                Content = "Also delete saved user configuration & settings",
                Foreground = textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 10, 0, 0),
                IsChecked = false
            };

            var bodyStack = new StackPanel();
            bodyStack.Children.Add(new TextBlock
            {
                Text = "Installation Location:",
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

            // Footer Buttons
            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var cancelBtn = new Button
            {
                Content = "Cancel",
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
                Content = "Uninstall",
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
                    "ModernFlyouts has been successfully uninstalled from your computer.",
                    "Uninstall Complete",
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

            // 1. Stop running ModernFlyouts process
            try
            {
                foreach (var proc in Process.GetProcessesByName("ModernFlyouts"))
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

            // 2. Restore Windows native OSD if hidden
            UninstallerNative.RestoreLegacyOsd();

            // 3. Remove Desktop & Start Menu shortcuts
            try
            {
                string desktopShortcut = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "ModernFlyouts.lnk");
                if (File.Exists(desktopShortcut)) File.Delete(desktopShortcut);

                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

                string startMenuSingle = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts.lnk");
                if (File.Exists(startMenuSingle)) File.Delete(startMenuSingle);
            }
            catch { }

            // 4. Remove Startup & Uninstall Registry entries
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
            }
            catch { }

            // 5. Optional: remove user settings in %AppData%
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

            // 6. Remove installed files and schedule self-cleanup of Uninstall.exe
            try
            {
                string[] knownFiles = { "ModernFlyouts.exe", "ModernFlyouts.pdb", "ModernFlyouts.ico" };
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
