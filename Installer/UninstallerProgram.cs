// SwiftFlyouts Uninstaller - modern Windows 11 Fluent Design dialog (EN / RU / ZH / FR). Strict C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

[assembly: AssemblyTitle("SwiftFlyouts Uninstaller")]
[assembly: AssemblyDescription("SwiftFlyouts Uninstaller")]
[assembly: AssemblyProduct("SwiftFlyouts")]
[assembly: AssemblyCompany("Nurik228")]
[assembly: AssemblyVersion("1.8.1.0")]
[assembly: AssemblyFileVersion("1.8.1.0")]

namespace ModernFlyouts.Uninstaller
{
    internal static class UninstallerNative
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static void ApplyFluentWindowAttributes(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int dark = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
            int roundPref = 2;
            DwmSetWindowAttribute(hwnd, 33, ref roundPref, sizeof(int));
        }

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
                "Removes the application, shortcuts, and Windows integration.",
                "Удаляет программу, ярлыки и системные ассоциации с компьютера.",
                "将从您的电脑中移除程序文件、快捷方式与系统关联。",
                "Supprime l'application, ses raccourcis et l'intégration Windows."
            } },
            { "LocLabel", new[] {
                "INSTALLATION FOLDER",
                "ПАПКА УСТАНОВКИ",
                "安装位置",
                "DOSSIER D'INSTALLATION"
            } },
            { "RemoveData", new[] {
                "Delete saved settings & preferences",
                "Удалить сохранённые настройки пользователя",
                "同时删除已保存的用户配置与设置",
                "Supprimer également les paramètres enregistrés"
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
                "立即卸载",
                "Désinstaller"
            } },
            { "DoneTitle", new[] {
                "SwiftFlyouts Uninstalled",
                "SwiftFlyouts удалён",
                "SwiftFlyouts 已卸载",
                "SwiftFlyouts désinstallé"
            } },
            { "DoneMsg", new[] {
                "SwiftFlyouts has been cleanly removed from your computer.",
                "Программа SwiftFlyouts успешно и полностью удалена с компьютера.",
                "SwiftFlyouts 已从您的电脑中彻底移除。",
                "SwiftFlyouts a été complètement supprimé de votre ordinateur."
            } },
            { "Close", new[] {
                "Close",
                "Закрыть",
                "关闭",
                "Fermer"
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

    internal static class UninstXaml
    {
        public const string Text = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Width='510' Height='330' ResizeMode='NoResize'
        WindowStartupLocation='CenterScreen' Background='#15171E' Foreground='#F6F8FC'
        FontFamily='Segoe UI Variable Text, Segoe UI' UseLayoutRounding='True' SnapsToDevicePixels='True'>
  <Window.Resources>
    <SolidColorBrush x:Key='Card' Color='#1F222C'/>
    <SolidColorBrush x:Key='Stroke' Color='#24FFFFFF'/>
    <SolidColorBrush x:Key='Fg' Color='#F6F8FC'/>
    <SolidColorBrush x:Key='Fg2' Color='#A3ADC2'/>

    <Style x:Key='DangerBtn' TargetType='Button'>
      <Setter Property='Foreground' Value='White'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='MinWidth' Value='126'/>
      <Setter Property='Height' Value='36'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' CornerRadius='8' Background='#E54854' Padding='18,0'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#F25C68'/></Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.85'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Bd' Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='SecondaryBtn' TargetType='Button'>
      <Setter Property='Foreground' Value='{StaticResource Fg}'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='MinWidth' Value='102'/>
      <Setter Property='Height' Value='36'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' CornerRadius='8' Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' Padding='16,0'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#2A2F3D'/></Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.85'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='Switch' TargetType='CheckBox'>
      <Setter Property='Foreground' Value='{StaticResource Fg}'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='CheckBox'>
            <Grid Background='Transparent'>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width='*'/>
                <ColumnDefinition Width='Auto'/>
              </Grid.ColumnDefinitions>
              <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='False'/>
              <Border x:Name='Track' Grid.Column='1' Width='42' Height='22' CornerRadius='11' Background='#343946' BorderBrush='#30FFFFFF' BorderThickness='1' Margin='12,0,0,0'>
                <Ellipse x:Name='Thumb' Width='14' Height='14' Fill='#D0D7E6' HorizontalAlignment='Left' Margin='3,0,0,0'/>
              </Border>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='Track' Property='Background' Value='#E54854'/>
                <Setter TargetName='Track' Property='BorderBrush' Value='#E54854'/>
                <Setter TargetName='Thumb' Property='Fill' Value='White'/>
                <Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>
                <Setter TargetName='Thumb' Property='Margin' Value='0,0,3,0'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>

  <Border BorderBrush='#28FFFFFF' BorderThickness='1'>
    <Grid>
      <Grid.RowDefinitions>
        <RowDefinition Height='36'/>
        <RowDefinition Height='*'/>
        <RowDefinition Height='Auto'/>
      </Grid.RowDefinitions>

      <Grid x:Name='DragBar' Grid.Row='0' Background='Transparent' Margin='18,4,6,0'>
        <TextBlock x:Name='TopCaption' FontSize='11.5' Foreground='#778199' VerticalAlignment='Center'/>
        <Button x:Name='CloseXBtn' Width='38' Height='28' HorizontalAlignment='Right' Cursor='Hand' Background='Transparent' BorderThickness='0' Foreground='#9BA5BA'>
          <TextBlock Text='&#xE8BB;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10'/>
        </Button>
      </Grid>

      <!-- Confirm View -->
      <StackPanel x:Name='ConfirmPane' Grid.Row='1' Margin='24,6,24,10'>
        <StackPanel Orientation='Horizontal' Margin='0,0,0,16'>
          <Border Width='46' Height='46' CornerRadius='13' Background='#24E54854' BorderBrush='#48E54854' BorderThickness='1'>
            <TextBlock Text='&#xE74D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='20' Foreground='#F87171' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <StackPanel VerticalAlignment='Center' Margin='14,0,0,0' MaxWidth='395'>
            <TextBlock x:Name='HdrText' FontSize='19' FontWeight='Bold' TextWrapping='Wrap'/>
            <TextBlock x:Name='SubText' FontSize='12.5' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,2,0,0'/>
          </StackPanel>
        </StackPanel>

        <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='14,12'>
          <StackPanel>
            <TextBlock x:Name='LocLabel' FontSize='10.5' FontWeight='SemiBold' Foreground='#7A849B'/>
            <TextBlock x:Name='PathLabel' FontFamily='Consolas' FontSize='12' Foreground='{StaticResource Fg}' TextTrimming='CharacterEllipsis' Margin='0,3,0,12'/>
            <Border Height='1' Background='#16FFFFFF' Margin='0,0,0,10'/>
            <CheckBox x:Name='PurgeSw' Style='{StaticResource Switch}'/>
          </StackPanel>
        </Border>
      </StackPanel>

      <!-- Done View -->
      <StackPanel x:Name='DonePane' Grid.Row='1' Visibility='Collapsed' Margin='24,24,24,10' VerticalAlignment='Center'>
        <StackPanel Orientation='Horizontal'>
          <Border Width='50' Height='50' CornerRadius='25' Background='#2210B981'>
            <Border Width='38' Height='38' CornerRadius='19' Background='#10B981' HorizontalAlignment='Center' VerticalAlignment='Center'>
              <TextBlock Text='&#xE73E;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='18' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
          </Border>
          <StackPanel VerticalAlignment='Center' Margin='15,0,0,0' MaxWidth='385'>
            <TextBlock x:Name='DoneTitle' FontSize='19' FontWeight='Bold'/>
            <TextBlock x:Name='DoneMsg' FontSize='13' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,4,0,0'/>
          </StackPanel>
        </StackPanel>
      </StackPanel>

      <!-- Footer -->
      <Border Grid.Row='2' Background='#12141B' BorderBrush='#1AFFFFFF' BorderThickness='0,1,0,0' Padding='24,12,24,14'>
        <StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
          <Button x:Name='CancelBtn' Style='{StaticResource SecondaryBtn}' Margin='0,0,10,0' IsCancel='True'/>
          <Button x:Name='ActionBtn' Style='{StaticResource DangerBtn}'/>
        </StackPanel>
      </Border>
    </Grid>
  </Border>
</Window>";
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

            Application app = new Application();
            Window win = BuildUninstallWindow();
            app.Run(win);
            return 0;
        }

        private static string ResolveInstallDirectory()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegPath, false))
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
            Window win = (Window)XamlReader.Parse(UninstXaml.Text);
            win.Title = UninstText.Get("WinTitle");

            try
            {
                WindowChrome chrome = new WindowChrome();
                chrome.CaptionHeight = 0;
                chrome.CornerRadius = new CornerRadius(12);
                chrome.GlassFrameThickness = new Thickness(1);
                chrome.ResizeBorderThickness = new Thickness(0);
                chrome.UseAeroCaptionButtons = false;
                WindowChrome.SetWindowChrome(win, chrome);
            }
            catch { }

            win.SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                UninstallerNative.ApplyFluentWindowAttributes(hwnd);
            };

            Grid dragBar = (Grid)win.FindName("DragBar");
            dragBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { win.DragMove(); } catch { }
                }
            };

            ((TextBlock)win.FindName("TopCaption")).Text = UninstText.Get("WinTitle");
            ((TextBlock)win.FindName("HdrText")).Text = UninstText.Get("Header");
            ((TextBlock)win.FindName("SubText")).Text = UninstText.Get("SubHeader");
            ((TextBlock)win.FindName("LocLabel")).Text = UninstText.Get("LocLabel");
            ((TextBlock)win.FindName("PathLabel")).Text = installDir;
            ((TextBlock)win.FindName("DoneTitle")).Text = UninstText.Get("DoneTitle");
            ((TextBlock)win.FindName("DoneMsg")).Text = UninstText.Get("DoneMsg");

            CheckBox purgeSw = (CheckBox)win.FindName("PurgeSw");
            purgeSw.Content = UninstText.Get("RemoveData");

            Button closeX = (Button)win.FindName("CloseXBtn");
            Button cancelBtn = (Button)win.FindName("CancelBtn");
            Button actionBtn = (Button)win.FindName("ActionBtn");
            FrameworkElement confirmPane = (FrameworkElement)win.FindName("ConfirmPane");
            FrameworkElement donePane = (FrameworkElement)win.FindName("DonePane");

            cancelBtn.Content = UninstText.Get("Cancel");
            actionBtn.Content = UninstText.Get("Uninstall");

            closeX.Click += delegate { win.Close(); };
            cancelBtn.Click += delegate { win.Close(); };

            bool finished = false;
            actionBtn.Click += delegate
            {
                if (finished)
                {
                    win.Close();
                    return;
                }
                actionBtn.IsEnabled = false;
                cancelBtn.Visibility = Visibility.Collapsed;
                PerformUninstall(purgeSw.IsChecked == true);
                finished = true;

                confirmPane.Visibility = Visibility.Collapsed;
                donePane.Visibility = Visibility.Visible;
                actionBtn.Style = (Style)win.FindResource("SecondaryBtn");
                actionBtn.Content = UninstText.Get("Close");
                actionBtn.IsEnabled = true;
            };

            return win;
        }

        public static void PerformUninstall(bool removeUserData)
        {
            string installDir = ResolveInstallDirectory();

            foreach (string procName in new string[] { "SwiftFlyouts", "ModernFlyouts" })
            {
                try
                {
                    foreach (Process proc in Process.GetProcessesByName(procName))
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
                foreach (string name in new string[] { "SwiftFlyouts", "ModernFlyouts" })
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
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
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

            try
            {
                using (RegistryKey ra = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true))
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
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\SwiftFlyouts.exe", false);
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

                // Google token, cloud settings mirror and staged updates live here
                try
                {
                    string syncDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "SwiftFlyoutsSync");
                    if (Directory.Exists(syncDir)) Directory.Delete(syncDir, true);
                }
                catch { }
            }

            try
            {
                string[] knownFiles = new string[]
                {
                    "SwiftFlyouts.exe", "SwiftFlyouts.pdb", "SwiftFlyouts.ico",
                    "ModernFlyouts.exe", "ModernFlyouts.pdb", "ModernFlyouts.ico"
                };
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

                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdArgs);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
        }
    }
}
