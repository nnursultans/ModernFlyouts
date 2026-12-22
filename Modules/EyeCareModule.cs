using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Threading;
using ModernFlyouts.Core;

namespace ModernFlyouts.Modules
{
    public enum ForegroundContextKind
    {
        DesktopOrSystem,
        BrowserReading,
        BrowserMedia,
        CodeOrDocs,
        ChatOrSocial,
        MediaOrGame
    }

    public sealed class EyeCareContextEventArgs : EventArgs
    {
        public ForegroundContextKind Kind { get; set; }
        public string ProcessName { get; set; }
        public Color PrimaryColor { get; set; }
        public Color SecondaryColor { get; set; }
        public bool ShouldActivateBrowserEyeFilter { get; set; }
    }

    public sealed class EyeCareModule : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private readonly DispatcherTimer _timer;
        private readonly Dictionary<uint, string> _pidCache = new Dictionary<uint, string>();
        private DateTime _cacheResetUtc = DateTime.UtcNow;

        private string _lastContextKey = string.Empty;
        private ForegroundContextKind _currentKind = ForegroundContextKind.DesktopOrSystem;
        private Color _currentPrimary = Color.FromRgb(142, 202, 230);
        private Color _currentSecondary = Color.FromRgb(149, 213, 178);
        private bool _shouldFilterScreen;

        public ForegroundContextKind CurrentKind
        {
            get { return _currentKind; }
        }

        public Color CurrentPrimaryColor
        {
            get { return _currentPrimary; }
        }

        public Color CurrentSecondaryColor
        {
            get { return _currentSecondary; }
        }

        public bool ShouldFilterScreen
        {
            get { return _shouldFilterScreen; }
        }

        public event EventHandler<EyeCareContextEventArgs> ContextChanged;

        public EyeCareModule()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(420)
            };
            _timer.Tick += OnTick;
            _timer.Start();
            EvaluateForeground(forceNotify: false);
        }

        private void OnTick(object sender, EventArgs e)
        {
            var s = AppSettings.Current;
            bool needWatch = s.AdaptiveAppColorEnabled ||
                             !string.Equals(s.EyeCareScreenFilterMode, "Off", StringComparison.OrdinalIgnoreCase);
            if (!needWatch) return;

            EvaluateForeground(forceNotify: false);
        }

        public void RefreshNow()
        {
            EvaluateForeground(forceNotify: true);
        }

        private void EvaluateForeground(bool forceNotify)
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero && !forceNotify) return;

            uint pid = 0;
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            }

            string proc = ResolveProcessName(pid);
            // Ignore our own flyout/settings windows so clicking the flyout keeps the active app's pleasant palette
            if (!forceNotify &&
                (string.Equals(proc, "SwiftFlyouts", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(proc, "ModernFlyouts", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            string title = ReadWindowTitle(hwnd);
            ForegroundContextKind kind;
            Color c1, c2;
            int tabBucket;
            ClassifyWindow(proc, title, out kind, out c1, out c2, out tabBucket);

            string mode = AppSettings.Current.EyeCareScreenFilterMode ?? "Off";
            bool filterOn = false;
            if (string.Equals(mode, "Always", StringComparison.OrdinalIgnoreCase))
            {
                filterOn = true;
            }
            else if (string.Equals(mode, "Browser", StringComparison.OrdinalIgnoreCase))
            {
                filterOn = (kind == ForegroundContextKind.BrowserReading ||
                            kind == ForegroundContextKind.BrowserMedia ||
                            kind == ForegroundContextKind.CodeOrDocs ||
                            kind == ForegroundContextKind.ChatOrSocial);
            }

            string key = kind.ToString() + "|" + tabBucket + "|" + (filterOn ? "1" : "0");
            if (!forceNotify && string.Equals(key, _lastContextKey, StringComparison.Ordinal))
                return;

            _lastContextKey = key;
            _currentKind = kind;
            _currentPrimary = c1;
            _currentSecondary = c2;
            _shouldFilterScreen = filterOn;

            ThemeManager.SetAdaptivePalette(c1, c2);
            if (AppSettings.Current.AdaptiveAppColorEnabled)
            {
                ThemeManager.ApplyCurrentTheme();
            }

            var handler = ContextChanged;
            if (handler != null)
            {
                handler(this, new EyeCareContextEventArgs
                {
                    Kind = kind,
                    ProcessName = proc,
                    PrimaryColor = c1,
                    SecondaryColor = c2,
                    ShouldActivateBrowserEyeFilter = filterOn
                });
            }
        }

        private static void ClassifyWindow(
            string procName,
            string windowTitle,
            out ForegroundContextKind kind,
            out Color primary,
            out Color secondary,
            out int bucket)
        {
            string p = (procName ?? string.Empty).ToLowerInvariant();
            string t = (windowTitle ?? string.Empty).ToLowerInvariant();
            bucket = 0;

            bool isBrowser = p == "chrome" || p == "msedge" || p == "firefox" || p == "opera" ||
                             p == "brave" || p == "vivaldi" || p == "browser" || p == "yandex" ||
                             p == "arc" || p == "waterfox" || p == "thorium";

            if (isBrowser)
            {
                if (t.Contains("youtube") || t.Contains("twitch") || t.Contains("netflix") ||
                    t.Contains("video") || t.Contains("кино") || t.Contains("видео"))
                {
                    kind = ForegroundContextKind.BrowserMedia;
                    bucket = 1;
                    // Soft Peach & Warm Coral (gentle evening cinema palette)
                    primary = Color.FromRgb(238, 160, 122);
                    secondary = Color.FromRgb(229, 152, 155);
                    return;
                }
                if (t.Contains("github") || t.Contains("stack overflow") || t.Contains("docs") ||
                    t.Contains("wikipedia") || t.Contains("notion") || t.Contains("chatgpt"))
                {
                    kind = ForegroundContextKind.BrowserReading;
                    bucket = 2;
                    // Calm Matcha & Soft Mint (classic anti-eye-strain reading palette)
                    primary = Color.FromRgb(129, 199, 151);
                    secondary = Color.FromRgb(104, 182, 171);
                    return;
                }
                if (t.Contains("telegram") || t.Contains("whatsapp") || t.Contains("discord") ||
                    t.Contains("mail") || t.Contains("почта") || t.Contains("vk"))
                {
                    kind = ForegroundContextKind.BrowserReading;
                    bucket = 3;
                    // Soft Warm Lavender & Mauve
                    primary = Color.FromRgb(181, 166, 232);
                    secondary = Color.FromRgb(212, 165, 201);
                    return;
                }

                // General browser tabs: subtly vary between 2 soothing warm sand/sage reading palettes per tab title
                kind = ForegroundContextKind.BrowserReading;
                int hash = StableTitleBucket(t);
                bucket = 10 + (hash % 2);
                if (bucket == 10)
                {
                    // Warm Sand & Sage
                    primary = Color.FromRgb(226, 183, 126);
                    secondary = Color.FromRgb(140, 197, 163);
                }
                else
                {
                    // Honey Amber & Soft Olive
                    primary = Color.FromRgb(233, 196, 106);
                    secondary = Color.FromRgb(163, 196, 147);
                }
                return;
            }

            if (p == "code" || p == "devenv" || p == "rider64" || p == "idea64" ||
                p == "notepad" || p == "notepad++" || p == "winword" || p == "excel" ||
                p == "powerpnt" || p == "acrobat" || p == "obsidian" || p == "notion")
            {
                kind = ForegroundContextKind.CodeOrDocs;
                bucket = 20;
                // Soothing Matcha-Emerald
                primary = Color.FromRgb(116, 198, 157);
                secondary = Color.FromRgb(82, 183, 136);
                return;
            }

            if (p == "telegram" || p == "discord" || p == "whatsapp" || p == "teams" ||
                p == "ms-teams" || p == "slack" || p == "viber")
            {
                kind = ForegroundContextKind.ChatOrSocial;
                bucket = 30;
                // Soft Periwinkle-Lavender
                primary = Color.FromRgb(159, 168, 218);
                secondary = Color.FromRgb(179, 157, 219);
                return;
            }

            if (p == "spotify" || p == "vlc" || p == "music" || p == "aimp" || p == "steam")
            {
                kind = ForegroundContextKind.MediaOrGame;
                bucket = 40;
                // Warm Terracotta-Gold
                primary = Color.FromRgb(242, 166, 121);
                secondary = Color.FromRgb(233, 196, 106);
                return;
            }

            kind = ForegroundContextKind.DesktopOrSystem;
            bucket = 50;
            // Calm Eucalyptus & Soft Sky
            primary = Color.FromRgb(142, 202, 230);
            secondary = Color.FromRgb(149, 213, 178);
        }

        private static int StableTitleBucket(string title)
        {
            if (string.IsNullOrEmpty(title)) return 0;
            int h = 17;
            int max = Math.Min(title.Length, 32);
            for (int i = 0; i < max; i++)
            {
                h = unchecked(h * 31 + title[i]);
            }
            return h & 0x7FFFFFFF;
        }

        private static string ReadWindowTitle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;
            try
            {
                StringBuilder sb = new StringBuilder(160);
                if (NativeMethods.GetWindowText(hwnd, sb, sb.Capacity) > 0)
                {
                    return sb.ToString();
                }
            }
            catch { }
            return string.Empty;
        }

        private string ResolveProcessName(uint pid)
        {
            if (pid == 0) return string.Empty;
            if ((DateTime.UtcNow - _cacheResetUtc).TotalSeconds > 45)
            {
                _pidCache.Clear();
                _cacheResetUtc = DateTime.UtcNow;
            }

            string cached;
            if (_pidCache.TryGetValue(pid, out cached)) return cached;

            string name = string.Empty;
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    name = p.ProcessName ?? string.Empty;
                }
            }
            catch { }

            _pidCache[pid] = name;
            return name;
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            _pidCache.Clear();
        }
    }
}
