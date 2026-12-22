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

        private static Color _adaptivePrimary = Color.FromRgb(226, 183, 126);
        private static Color _adaptiveSecondary = Color.FromRgb(140, 197, 163);

        public static void SetAdaptivePalette(Color primary, Color secondary)
        {
            _adaptivePrimary = primary;
            _adaptiveSecondary = secondary;
        }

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

        private static Color DetectWindowsAccentColor(bool isDark)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (key != null)
                    {
                        object raw = key.GetValue("AccentColor");
                        if (raw is int)
                        {
                            uint abgr = unchecked((uint)(int)raw);
                            byte r = (byte)(abgr & 0xFF);
                            byte g = (byte)((abgr >> 8) & 0xFF);
                            byte b = (byte)((abgr >> 16) & 0xFF);
                            return AdjustAccentForContrast(Color.FromRgb(r, g, b), isDark);
                        }
                    }
                }
            }
            catch
            {
            }
            return isDark ? Color.FromRgb(96, 205, 255) : Color.FromRgb(0, 103, 192);
        }

        private static Color AdjustAccentForContrast(Color c, bool isDark)
        {
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            if (isDark && lum < 0.45)
            {
                // Lighten dark accent so it pops cleanly on dark Fluent surfaces
                double boost = 0.42;
                return Color.FromRgb(
                    (byte)Math.Min(255, (int)(c.R + (255 - c.R) * boost)),
                    (byte)Math.Min(255, (int)(c.G + (255 - c.G) * boost)),
                    (byte)Math.Min(255, (int)(c.B + (255 - c.B) * boost)));
            }
            if (!isDark && lum > 0.68)
            {
                // Deepen bright accent so it remains readable on light Fluent surfaces
                double factor = 0.68;
                return Color.FromRgb(
                    (byte)(c.R * factor),
                    (byte)(c.G * factor),
                    (byte)(c.B * factor));
            }
            return c;
        }

        private static Color[] ResolveAccentGradient(string mode, bool isDark)
        {
            if (string.Equals(mode, "GradientSunset", StringComparison.OrdinalIgnoreCase))
            {
                return isDark
                    ? new[] { Color.FromRgb(255, 107, 107), Color.FromRgb(245, 158, 11) }
                    : new[] { Color.FromRgb(225, 29, 72), Color.FromRgb(217, 119, 6) };
            }
            if (string.Equals(mode, "GradientOcean", StringComparison.OrdinalIgnoreCase))
            {
                return isDark
                    ? new[] { Color.FromRgb(56, 189, 248), Color.FromRgb(99, 102, 241) }
                    : new[] { Color.FromRgb(2, 132, 199), Color.FromRgb(79, 70, 229) };
            }
            if (string.Equals(mode, "GradientAurora", StringComparison.OrdinalIgnoreCase))
            {
                return isDark
                    ? new[] { Color.FromRgb(52, 211, 153), Color.FromRgb(34, 211, 238), Color.FromRgb(129, 140, 248) }
                    : new[] { Color.FromRgb(5, 150, 105), Color.FromRgb(8, 145, 178), Color.FromRgb(79, 70, 229) };
            }
            if (string.Equals(mode, "GradientNeon", StringComparison.OrdinalIgnoreCase))
            {
                return isDark
                    ? new[] { Color.FromRgb(236, 72, 153), Color.FromRgb(139, 92, 246), Color.FromRgb(56, 189, 248) }
                    : new[] { Color.FromRgb(219, 39, 119), Color.FromRgb(124, 58, 237), Color.FromRgb(2, 132, 199) };
            }
            if (string.Equals(mode, "GradientGold", StringComparison.OrdinalIgnoreCase))
            {
                return isDark
                    ? new[] { Color.FromRgb(253, 224, 71), Color.FromRgb(245, 158, 11) }
                    : new[] { Color.FromRgb(202, 138, 4), Color.FromRgb(180, 83, 9) };
            }
            return null;
        }

        private static Color ResolveAccentColor(string mode, bool isDark)
        {
            if (string.Equals(mode, "Blue", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(96, 205, 255) : Color.FromRgb(0, 103, 192);
            if (string.Equals(mode, "Emerald", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(52, 211, 153) : Color.FromRgb(5, 150, 105);
            if (string.Equals(mode, "Violet", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(167, 139, 250) : Color.FromRgb(109, 40, 217);
            if (string.Equals(mode, "Rose", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(251, 113, 133) : Color.FromRgb(225, 29, 72);
            if (string.Equals(mode, "Amber", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(251, 191, 36) : Color.FromRgb(217, 119, 6);
            if (string.Equals(mode, "Teal", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(45, 212, 191) : Color.FromRgb(13, 148, 136);
            if (string.Equals(mode, "Indigo", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(129, 140, 248) : Color.FromRgb(79, 70, 229);
            if (string.Equals(mode, "Coral", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(251, 146, 60) : Color.FromRgb(234, 88, 12);
            if (string.Equals(mode, "Silver", StringComparison.OrdinalIgnoreCase))
                return isDark ? Color.FromRgb(203, 213, 225) : Color.FromRgb(71, 85, 105);

            return DetectWindowsAccentColor(isDark);
        }

        private static Color ComputeOnAccentColor(Color accent)
        {
            double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
            return lum > 0.58 ? Color.FromRgb(14, 20, 28) : Color.FromRgb(255, 255, 255);
        }

        private static Color Lighten(Color c, double amount)
        {
            return Color.FromRgb(
                (byte)Math.Min(255, (int)(c.R + (255 - c.R) * amount)),
                (byte)Math.Min(255, (int)(c.G + (255 - c.G) * amount)),
                (byte)Math.Min(255, (int)(c.B + (255 - c.B) * amount)));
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
            Color[] gradStops = settings.AdaptiveAppColorEnabled
                ? new[] { AdjustAccentForContrast(_adaptivePrimary, isDark), AdjustAccentForContrast(_adaptiveSecondary, isDark) }
                : ResolveAccentGradient(settings.AccentColorMode, isDark);

            if (gradStops != null && gradStops.Length >= 2)
            {
                Color[] hoverStops = new Color[gradStops.Length];
                Color[] subtleStops = new Color[gradStops.Length];
                int rSum = 0, gSum = 0, bSum = 0;
                for (int i = 0; i < gradStops.Length; i++)
                {
                    hoverStops[i] = Lighten(gradStops[i], 0.14);
                    subtleStops[i] = Color.FromArgb(44, gradStops[i].R, gradStops[i].G, gradStops[i].B);
                    rSum += gradStops[i].R;
                    gSum += gradStops[i].G;
                    bSum += gradStops[i].B;
                }
                Color avgColor = Color.FromRgb(
                    (byte)(rSum / gradStops.Length),
                    (byte)(gSum / gradStops.Length),
                    (byte)(bSum / gradStops.Length));

                res["AccentBrush"] = CreateGradientBrush(gradStops);
                res["AccentHoverBrush"] = CreateGradientBrush(hoverStops);
                res["OnAccentBrush"] = CreateBrush(ComputeOnAccentColor(avgColor));
                res["AccentSubtleBrush"] = CreateGradientBrush(subtleStops);
            }
            else
            {
                Color accent = ResolveAccentColor(settings.AccentColorMode, isDark);
                Color accentHover = Lighten(accent, 0.16);
                Color onAccent = ComputeOnAccentColor(accent);

                res["AccentBrush"] = CreateBrush(accent);
                res["AccentHoverBrush"] = CreateBrush(accentHover);
                res["OnAccentBrush"] = CreateBrush(onAccent);
                res["AccentSubtleBrush"] = CreateBrush(Color.FromArgb(40, accent.R, accent.G, accent.B));
            }

            bool warmEyeCare = settings.AdaptiveAppColorEnabled ||
                               !string.Equals(settings.EyeCareScreenFilterMode, "Off", StringComparison.OrdinalIgnoreCase);

            if (isDark)
            {
                // Slightly warmer charcoal surfaces when Eye-Care / Adaptive color is active to reduce harsh blue glare
                res["FlyoutSurfaceBrush"] = CreateBrush(warmEyeCare ? Color.FromArgb(alpha, 34, 32, 29) : Color.FromArgb(alpha, 30, 32, 36));
                res["FlyoutBorderBrush"] = CreateBrush(Color.FromArgb(75, 255, 250, 242));
                res["CardSurfaceBrush"] = CreateBrush(warmEyeCare ? Color.FromArgb(115, 50, 47, 43) : Color.FromArgb(115, 45, 48, 55));
                res["CardBorderBrush"] = CreateBrush(Color.FromArgb(35, 255, 255, 255));
                res["PrimaryTextBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(250, 247, 240) : Color.FromRgb(248, 250, 252));
                res["SecondaryTextBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(186, 182, 174) : Color.FromRgb(176, 184, 196));
                res["MutedTextBrush"] = CreateBrush(Color.FromRgb(130, 138, 150));
                res["SubtleHoverBrush"] = CreateBrush(Color.FromArgb(32, 255, 255, 255));
                res["SubtlePressedBrush"] = CreateBrush(Color.FromArgb(18, 255, 255, 255));
                res["SliderTrackBrush"] = CreateBrush(Color.FromArgb(75, 255, 255, 255));
                res["SliderThumbBgBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(48, 45, 41) : Color.FromRgb(43, 46, 54));
                res["SettingsBgBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(26, 25, 23) : Color.FromRgb(24, 25, 28));
                res["SettingsSidebarBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(33, 32, 29) : Color.FromRgb(31, 33, 38));
                res["SettingsCardBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(42, 40, 37) : Color.FromRgb(39, 42, 48));
                res["SettingsCardBorderBrush"] = CreateBrush(Color.FromArgb(30, 255, 250, 242));
                res["ComboBoxBgBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(52, 49, 45) : Color.FromRgb(48, 52, 60));
                res["ScrollThumbBrush"] = CreateBrush(Color.FromArgb(64, 255, 255, 255));
                res["ScrollThumbHoverBrush"] = CreateBrush(Color.FromArgb(120, 255, 255, 255));
                res["ComboBoxPopupBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(40, 38, 34) : Color.FromRgb(36, 39, 46));
            }
            else
            {
                res["FlyoutSurfaceBrush"] = CreateBrush(warmEyeCare ? Color.FromArgb(alpha, 250, 246, 238) : Color.FromArgb(alpha, 245, 247, 250));
                res["FlyoutBorderBrush"] = CreateBrush(Color.FromArgb(45, 0, 0, 0));
                res["CardSurfaceBrush"] = CreateBrush(warmEyeCare ? Color.FromArgb(185, 255, 252, 245) : Color.FromArgb(175, 255, 255, 255));
                res["CardBorderBrush"] = CreateBrush(Color.FromArgb(22, 0, 0, 0));
                res["PrimaryTextBrush"] = CreateBrush(Color.FromRgb(28, 26, 24));
                res["SecondaryTextBrush"] = CreateBrush(Color.FromRgb(96, 94, 88));
                res["MutedTextBrush"] = CreateBrush(Color.FromRgb(132, 136, 142));
                res["SubtleHoverBrush"] = CreateBrush(Color.FromArgb(18, 0, 0, 0));
                res["SubtlePressedBrush"] = CreateBrush(Color.FromArgb(30, 0, 0, 0));
                res["SliderTrackBrush"] = CreateBrush(Color.FromArgb(55, 0, 0, 0));
                res["SliderThumbBgBrush"] = CreateBrush(Color.FromRgb(255, 253, 248));
                res["SettingsBgBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(246, 242, 234) : Color.FromRgb(243, 244, 246));
                res["SettingsSidebarBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(239, 234, 224) : Color.FromRgb(234, 237, 241));
                res["SettingsCardBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(254, 251, 245) : Color.FromRgb(255, 255, 255));
                res["SettingsCardBorderBrush"] = CreateBrush(Color.FromArgb(22, 0, 0, 0));
                res["ComboBoxBgBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(252, 249, 242) : Color.FromRgb(250, 251, 253));
                res["ScrollThumbBrush"] = CreateBrush(Color.FromArgb(70, 0, 0, 0));
                res["ScrollThumbHoverBrush"] = CreateBrush(Color.FromArgb(130, 0, 0, 0));
                res["ComboBoxPopupBrush"] = CreateBrush(warmEyeCare ? Color.FromRgb(254, 251, 245) : Color.FromRgb(255, 255, 255));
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

        private static LinearGradientBrush CreateGradientBrush(Color[] stops)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0.4)
            };
            double denom = Math.Max(1, stops.Length - 1);
            for (int i = 0; i < stops.Length; i++)
            {
                brush.GradientStops.Add(new GradientStop(stops[i], i / denom));
            }
            brush.Freeze();
            return brush;
        }
    }
}
