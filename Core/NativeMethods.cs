using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ModernFlyouts.Core
{
    internal static class NativeMethods
    {
        // Window Styles & Activation
        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const long WS_CHILD = 0x40000000L;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;

        // Keyboard Hook
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;

        // Virtual Keys
        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_MENU = 0x12; // Alt
        public const int VK_CAPITAL = 0x14; // Caps Lock
        public const int VK_INSERT = 0x2D; // Insert
        public const int VK_NUMLOCK = 0x90; // Num Lock
        public const int VK_SCROLL = 0x91; // Scroll Lock

        public const int VK_VOLUME_MUTE = 0xAD;
        public const int VK_VOLUME_DOWN = 0xAE;
        public const int VK_VOLUME_UP = 0xAF;
        public const int VK_MEDIA_NEXT_TRACK = 0xB0;
        public const int VK_MEDIA_PREV_TRACK = 0xB1;
        public const int VK_MEDIA_STOP = 0xB2;
        public const int VK_MEDIA_PLAY_PAUSE = 0xB3;

        // ShowWindow
        public const int SW_HIDE = 0;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_MINIMIZE = 6;
        public const int SW_RESTORE = 9;

        // DWM Attributes
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        public const int DWMWCP_DEFAULT = 0;
        public const int DWMWCP_DONOTROUND = 1;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;

        public const int DWMSBT_AUTO = 0;
        public const int DWMSBT_NONE = 1;
        public const int DWMSBT_MAINWINDOW = 2;      // Mica
        public const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public delegate void WinEventDelegate(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        internal enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
            ACCENT_INVALID_STATE = 5
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct AccentPolicy
        {
            public AccentState AccentState;
            public uint AccentFlags;
            public uint GradientColor;
            public uint AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
        private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
        private static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        {
            return IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);
        }

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            return IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, dwNewLong);
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        public static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        internal static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(
            uint eventMin,
            uint eventMax,
            IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc,
            uint idProcess,
            uint idThread,
            uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        public static bool IsKeyToggled(int vkCode)
        {
            return (GetKeyState(vkCode) & 0x0001) != 0;
        }

        public static bool IsModifierPressed()
        {
            return (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0
                || (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0
                || (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
        }

        public static bool IsWindows11OrNewer
        {
            get { return Environment.OSVersion.Version.Build >= 22000; }
        }

        public static bool SupportsSystemBackdrop
        {
            get { return Environment.OSVersion.Version.Build >= 22523; }
        }

        public static void ApplyWindowBackdrop(IntPtr hwnd, bool isDark, bool useAcrylic, byte tintAlpha)
        {
            if (hwnd == IntPtr.Zero) return;

            int darkVal = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));

            if (IsWindows11OrNewer)
            {
                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }

            var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);

            if (SupportsSystemBackdrop)
            {
                int backdrop = useAcrylic ? DWMSBT_TRANSIENTWINDOW : DWMSBT_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
            else
            {
                // Windows 10 Acrylic fallback via SetWindowCompositionAttribute
                ApplyLegacyCompositionAcrylic(hwnd, isDark, useAcrylic, tintAlpha);
            }
        }

        private static void ApplyLegacyCompositionAcrylic(IntPtr hwnd, bool isDark, bool enable, byte alpha)
        {
            try
            {
                uint rgb = isDark ? 0x00202020u : 0x00F3F3F3u;
                uint gradientColor = ((uint)Math.Max((byte)1, alpha) << 24) | rgb;

                var accent = new AccentPolicy
                {
                    AccentState = enable ? AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND : AccentState.ACCENT_DISABLED,
                    AccentFlags = 2,
                    GradientColor = gradientColor,
                    AnimationId = 0
                };

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    var data = new WindowCompositionAttributeData
                    {
                        Attribute = 19, // WCA_ACCENT_POLICY
                        SizeOfData = size,
                        Data = ptr
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
                // Ignore if unsupported
            }
        }

        private static IntPtr _cachedNativeOsdHwnd = IntPtr.Zero;
        private static IntPtr _winEventHookShow = IntPtr.Zero;
        private static IntPtr _winEventHookLoc = IntPtr.Zero;
        private static readonly WinEventDelegate WinEventCallback = OnWinEventNotification;
        private static readonly Dictionary<uint, string> PidNameCache = new Dictionary<uint, string>();
        private static DateTime _pidCacheResetUtc = DateTime.UtcNow;

        private const uint EVENT_OBJECT_SHOW = 0x8002;
        private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        public static void StartOsdWatcher()
        {
            if (_winEventHookShow == IntPtr.Zero)
            {
                _winEventHookShow = SetWinEventHook(
                    EVENT_OBJECT_SHOW,
                    EVENT_OBJECT_SHOW,
                    IntPtr.Zero,
                    WinEventCallback,
                    0,
                    0,
                    WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            }

            if (_winEventHookLoc == IntPtr.Zero)
            {
                _winEventHookLoc = SetWinEventHook(
                    EVENT_OBJECT_LOCATIONCHANGE,
                    EVENT_OBJECT_LOCATIONCHANGE,
                    IntPtr.Zero,
                    WinEventCallback,
                    0,
                    0,
                    WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            }

            if (AppSettings.Current.HideDefaultWindowsOSD)
            {
                SuppressLegacyNativeOsd(true);
            }
        }

        public static void StopOsdWatcher()
        {
            if (_winEventHookShow != IntPtr.Zero)
            {
                try { UnhookWinEvent(_winEventHookShow); } catch { }
                _winEventHookShow = IntPtr.Zero;
            }
            if (_winEventHookLoc != IntPtr.Zero)
            {
                try { UnhookWinEvent(_winEventHookLoc); } catch { }
                _winEventHookLoc = IntPtr.Zero;
            }
            SuppressLegacyNativeOsd(false);
        }

        private static void OnWinEventNotification(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            // Only top-level OBJID_WINDOW (0) notifications when OSD suppression is active
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            var settings = AppSettings.Current;
            if (!settings.HideDefaultWindowsOSD || settings.FlyoutsPaused) return;
            if (!IsWindowVisible(hwnd)) return;

            long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            if ((style & WS_CHILD) != 0) return;

            RECT rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 10 || h <= 10 || w > 520 || h > 360) return;

            var clsSb = new StringBuilder(128);
            if (GetClassName(hwnd, clsSb, clsSb.Capacity) <= 0) return;
            string cls = clsSb.ToString();

            // 1. Legacy Windows 8/10 NativeHWNDHost OSD
            if (string.Equals(cls, "NativeHWNDHost", StringComparison.Ordinal))
            {
                if (FindWindowEx(hwnd, IntPtr.Zero, "DirectUIHWND", "") != IntPtr.Zero)
                {
                    _cachedNativeOsdHwnd = hwnd;
                    ShowWindow(hwnd, SW_HIDE);
                }
                return;
            }

            // 2. Windows 11 22H2+/24H2+ bottom hardware indicator pill (Explorer WASDK island)
            if (string.Equals(cls, "XamlExplorerHostIslandWindow_WASDK", StringComparison.Ordinal))
            {
                var titleSb = new StringBuilder(64);
                GetWindowText(hwnd, titleSb, titleSb.Capacity);
                if (titleSb.Length == 0 && w >= 120 && w <= 460 && h >= 32 && h <= 140)
                {
                    var screen = System.Windows.Forms.Screen.PrimaryScreen;
                    if (screen != null && rect.Top > (int)(screen.Bounds.Height * 0.68))
                    {
                        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                }
                return;
            }

            // 3. Logitech Options+ bottom click-through OSD overlay (Caps Lock / Volume / Hotkeys)
            if (cls.StartsWith("Qt", StringComparison.Ordinal))
            {
                long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                bool isClickThroughTool = (exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_TRANSPARENT) != 0;
                if (isClickThroughTool)
                {
                    var titleSb = new StringBuilder(64);
                    GetWindowText(hwnd, titleSb, titleSb.Capacity);
                    if (string.Equals(titleSb.ToString(), "logioptionsplus_agent", StringComparison.OrdinalIgnoreCase))
                    {
                        ShowWindow(hwnd, SW_HIDE);
                        return;
                    }
                }
            }

            // 4. Lenovo FnHotkeyUtility / FnHotkeyCapsLKNumLK bottom square OSD (160x160 #32770)
            if (string.Equals(cls, "#32770", StringComparison.Ordinal) ||
                string.Equals(cls, "FNHOTKEYCAPSLKNUMLK", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cls, "FNForMonitorMic", StringComparison.OrdinalIgnoreCase))
            {
                if (w <= 320 && h <= 320)
                {
                    uint pid;
                    GetWindowThreadProcessId(hwnd, out pid);
                    string procName = ResolveProcessNameCached(pid);
                    if (procName.StartsWith("FnHotkey", StringComparison.OrdinalIgnoreCase))
                    {
                        ShowWindow(hwnd, SW_HIDE);
                    }
                }
            }
        }

        private static string ResolveProcessNameCached(uint pid)
        {
            if (pid == 0) return string.Empty;
            if ((DateTime.UtcNow - _pidCacheResetUtc).TotalSeconds > 45)
            {
                PidNameCache.Clear();
                _pidCacheResetUtc = DateTime.UtcNow;
            }

            string cached;
            if (PidNameCache.TryGetValue(pid, out cached)) return cached;

            string resolved = string.Empty;
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    resolved = p.ProcessName ?? string.Empty;
                }
            }
            catch { }

            PidNameCache[pid] = resolved;
            return resolved;
        }

        public static void SuppressLegacyNativeOsd(bool hide)
        {
            try
            {
                IntPtr hwndParent = IntPtr.Zero;
                while ((hwndParent = FindWindowEx(IntPtr.Zero, hwndParent, "NativeHWNDHost", "")) != IntPtr.Zero)
                {
                    IntPtr directUi = FindWindowEx(hwndParent, IntPtr.Zero, "DirectUIHWND", "");
                    if (directUi != IntPtr.Zero)
                    {
                        _cachedNativeOsdHwnd = hwndParent;
                        ShowWindow(hwndParent, hide ? SW_HIDE : SW_RESTORE);
                        break;
                    }
                }

                if (!hide && _cachedNativeOsdHwnd != IntPtr.Zero)
                {
                    ShowWindow(_cachedNativeOsdHwnd, SW_RESTORE);
                }
            }
            catch
            {
                // Ignore native window search failures
            }
        }
    }
}
