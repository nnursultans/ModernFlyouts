using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ModernFlyouts.Core
{
    public static class ThemeManager
    {
        public static bool IsDarkEffective { get; private set; }
        public static event EventHandler ThemeUpdated;

        static ThemeManager()
        {
            IsDarkEffective = true;
        }

        public static void Initialize()
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            ApplyCurrentTheme();
        }

        public static void Shutdown()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                if (Application.Current != null)
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(ApplyCurrentTheme));
                }
            }
        }

        public static bool DetectSystemDarkTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                        {
                            return ((int)val) == 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        public static void ApplyCurrentTheme()
        {
            if (Application.Current == null) return;

            var settings = AppSettings.Current;
            bool isDark;
            if (string.Equals(settings.Theme, "Light", StringComparison.OrdinalIgnoreCase))
                isDark = false;
            else if (string.Equals(settings.Theme, "Dark", StringComparison.OrdinalIgnoreCase))
                isDark = true;
            else
                isDark = DetectSystemDarkTheme();

            IsDarkEffective = isDark;

            double opacity = settings.UseAcrylicBlur ? settings.FlyoutOpacity : 1.0;
            byte alpha = (byte)Math.Max(60, Math.Min(255, (int)Math.Round(opacity * 255.0)));

            var res = Application.Current.Resources;

            if (isDark)
            {
                res["FlyoutSurfaceBrush"] = CreateBrush(Color.FromArgb(alpha, 30, 32, 36));
                res["FlyoutBorderBrush"] = CreateBrush(Color.FromArgb(75, 255, 255, 255));
                res["CardSurfaceBrush"] = CreateBrush(Color.FromArgb(115, 45, 48, 55));
                res["CardBorderBrush"] = CreateBrush(Color.FromArgb(35, 255, 255, 255));
                res["PrimaryTextBrush"] = CreateBrush(Color.FromRgb(248, 250, 252));
                res["SecondaryTextBrush"] = CreateBrush(Color.FromRgb(176, 184, 196));
                res["MutedTextBrush"] = CreateBrush(Color.FromRgb(130, 138, 150));
                res["SubtleHoverBrush"] = CreateBrush(Color.FromArgb(32, 255, 255, 255));
                res["SubtlePressedBrush"] = CreateBrush(Color.FromArgb(18, 255, 255, 255));
                res["AccentBrush"] = CreateBrush(Color.FromRgb(96, 205, 255));
                res["AccentHoverBrush"] = CreateBrush(Color.FromRgb(124, 215, 255));
                res["OnAccentBrush"] = CreateBrush(Color.FromRgb(12, 20, 28));
                res["SliderTrackBrush"] = CreateBrush(Color.FromArgb(75, 255, 255, 255));
                res["SettingsBgBrush"] = CreateBrush(Color.FromRgb(24, 25, 28));
                res["SettingsSidebarBrush"] = CreateBrush(Color.FromRgb(31, 33, 38));
                res["SettingsCardBrush"] = CreateBrush(Color.FromRgb(39, 42, 48));
                res["SettingsCardBorderBrush"] = CreateBrush(Color.FromArgb(30, 255, 255, 255));
            }
            else
            {
                res["FlyoutSurfaceBrush"] = CreateBrush(Color.FromArgb(alpha, 245, 247, 250));
                res["FlyoutBorderBrush"] = CreateBrush(Color.FromArgb(45, 0, 0, 0));
                res["CardSurfaceBrush"] = CreateBrush(Color.FromArgb(170, 255, 255, 255));
                res["CardBorderBrush"] = CreateBrush(Color.FromArgb(22, 0, 0, 0));
                res["PrimaryTextBrush"] = CreateBrush(Color.FromRgb(24, 26, 31));
                res["SecondaryTextBrush"] = CreateBrush(Color.FromRgb(92, 99, 112));
                res["MutedTextBrush"] = CreateBrush(Color.FromRgb(132, 140, 152));
                res["SubtleHoverBrush"] = CreateBrush(Color.FromArgb(18, 0, 0, 0));
                res["SubtlePressedBrush"] = CreateBrush(Color.FromArgb(30, 0, 0, 0));
                res["AccentBrush"] = CreateBrush(Color.FromRgb(0, 103, 192));
                res["AccentHoverBrush"] = CreateBrush(Color.FromRgb(20, 118, 208));
                res["OnAccentBrush"] = CreateBrush(Color.FromRgb(255, 255, 255));
                res["SliderTrackBrush"] = CreateBrush(Color.FromArgb(55, 0, 0, 0));
                res["SettingsBgBrush"] = CreateBrush(Color.FromRgb(243, 244, 246));
                res["SettingsSidebarBrush"] = CreateBrush(Color.FromRgb(234, 237, 241));
                res["SettingsCardBrush"] = CreateBrush(Color.FromRgb(255, 255, 255));
                res["SettingsCardBorderBrush"] = CreateBrush(Color.FromArgb(22, 0, 0, 0));
            }

            var handler = ThemeUpdated;
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }

        private static SolidColorBrush CreateBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
