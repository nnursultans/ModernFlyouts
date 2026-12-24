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
        public const int DWMWA_CLOAK = 13;                                // Windows 8/10/11
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19; // Windows 10 1903/1909
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;             // Windows 10 20H1+ & Windows 11
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;            // Windows 11+
        public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;                 // Windows 11 22H2+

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

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, [MarshalAs(UnmanagedType.Bool)] bool bRedraw);

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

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

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder packageFullName);

        private static bool? _isPackagedMsix;

        public static bool IsPackagedMsix
        {
            get
            {
                if (!_isPackagedMsix.HasValue)
                {
                    try
                    {
                        int length = 0;
                        int res = GetCurrentPackageFullName(ref length, null);
                        // ERROR_INSUFFICIENT_BUFFER (122) or ERROR_SUCCESS (0) means running inside an MSIX package
                        _isPackagedMsix = (res == 0 || res == 122);
                    }
                    catch
                    {
                        _isPackagedMsix = false;
                    }
                }
                return _isPackagedMsix.Value;
            }
        }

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

        public static int OsBuildNumber
        {
            get { return Environment.OSVersion.Version.Build; }
        }

        public static bool IsWindows11OrNewer
        {
            get { return OsBuildNumber >= 22000; }
        }

        public static bool SupportsSystemBackdrop
        {
            get { return OsBuildNumber >= 22523; }
        }

        public static bool SupportsWin10Acrylic
        {
            get { return OsBuildNumber >= 17134; } // Windows 10 1803+
        }

        public static bool SupportsSmtcMediaControls
        {
            get { return OsBuildNumber >= 17763; } // Windows 10 1809+
        }

        public static string GetOsDisplayLabel()
        {
            int build = OsBuildNumber;
            string os = build >= 22000 ? "Windows 11" : "Windows 10";
            string backdrop;
            if (SupportsSystemBackdrop) backdrop = "DWM Acrylic";
            else if (SupportsWin10Acrylic) backdrop = "Win10 Acrylic";
            else backdrop = "Win10 BlurBehind";
            return string.Format("{0} (Build {1}) · {2}", os, build, backdrop);
        }

        public static void SetWindowCloaked(IntPtr hwnd, bool cloaked)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int val = cloaked ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref val, sizeof(int));
            }
            catch { }
        }

        /// <summary>
        /// Applies dark/light title bar attribute across both Windows 11 and all Windows 10 builds (1903+).
        /// </summary>
        public static void ApplyDarkTitleBar(IntPtr hwnd, bool isDark)
        {
            if (hwnd == IntPtr.Zero) return;
            int darkVal = isDark ? 1 : 0;
            int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));
            if (hr != 0)
            {
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref darkVal, sizeof(int));
            }
        }

        /// <summary>
        /// Applies rounded or sharp window corners cleanly on both Windows 11 (DWM) and Windows 10 (SetWindowRgn).
        /// </summary>
        public static void ApplyWindowCorners(IntPtr hwnd, bool rounded, int pixelWidth, int pixelHeight, int radiusPx)
        {
            if (hwnd == IntPtr.Zero) return;

            if (IsWindows11OrNewer)
            {
                int pref = rounded ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                return;
            }

            // Windows 10: clip HWND + Acrylic backdrop cleanly using CreateRoundRectRgn
            if (!rounded || pixelWidth <= 0 || pixelHeight <= 0 || radiusPx <= 0)
            {
                SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }

            int ellipse = radiusPx * 2;
            IntPtr rgn = CreateRoundRectRgn(0, 0, pixelWidth + 1, pixelHeight + 1, ellipse, ellipse);
            if (rgn != IntPtr.Zero)
            {
                // System owns the region once SetWindowRgn succeeds; delete only on failure
                if (SetWindowRgn(hwnd, rgn, true) == 0)
                {
                    DeleteObject(rgn);
                }
            }
        }

        public static void ApplyWindowBackdrop(IntPtr hwnd, bool isDark, bool useAcrylic, byte tintAlpha, bool roundedCorners = true, bool isDragging = false)
        {
            if (hwnd == IntPtr.Zero) return;

            ApplyDarkTitleBar(hwnd, isDark);

            if (IsWindows11OrNewer)
            {
                int cornerPref = roundedCorners ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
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
                // Windows 10 (all builds) and Windows 11 21H2
                ApplyWin10CompositionBlur(hwnd, isDark, useAcrylic, isDragging);
            }
        }

        private static void ApplyWin10CompositionBlur(IntPtr hwnd, bool isDark, bool enable, bool isDragging)
        {
            try
            {
                // Use minimal alpha (0x01) in AccentPolicy so WPF FlyoutSurfaceBrush controls the exact user opacity
                // without double-tinting, and switch to BlurBehind while dragging to eliminate the Win10 Acrylic drag-lag bug.
                uint rgb = isDark ? 0x00202020u : 0x00F3F3F3u;
                uint gradientColor = 0x01000000u | rgb;

                AccentState state;
                if (!enable)
                {
                    state = AccentState.ACCENT_DISABLED;
                }
                else if (!SupportsWin10Acrylic || isDragging)
                {
                    state = AccentState.ACCENT_ENABLE_BLURBEHIND;
                }
                else
                {
                    state = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND;
                }

                var accent = new AccentPolicy
                {
                    AccentState = state,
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
        private static readonly object OemClipGate = new object();
        private static readonly object PidCacheGate = new object();
        private static readonly HashSet<IntPtr> _clippedOemHwnds = new HashSet<IntPtr>();
        private static IntPtr _winEventHookShow = IntPtr.Zero;
        private static IntPtr _winEventHookLoc = IntPtr.Zero;
        private static readonly WinEventDelegate WinEventCallback = OnWinEventNotification;
        private static readonly Dictionary<uint, string> PidNameCache = new Dictionary<uint, string>();
        private static DateTime _pidCacheResetUtc = DateTime.UtcNow;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        public static bool TrackClippedOemHwnd(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            lock (OemClipGate)
            {
                return _clippedOemHwnds.Add(hwnd);
            }
        }

        public static IntPtr[] DrainClippedOemHwnds()
        {
            lock (OemClipGate)
            {
                IntPtr[] snapshot = new IntPtr[_clippedOemHwnds.Count];
                _clippedOemHwnds.CopyTo(snapshot);
                _clippedOemHwnds.Clear();
                return snapshot;
            }
        }

        public static int GetClippedOemHwndCount()
        {
            lock (OemClipGate)
            {
                return _clippedOemHwnds.Count;
            }
        }

        public static void ClearPidNameCache()
        {
            lock (PidCacheGate)
            {
                PidNameCache.Clear();
                _pidCacheResetUtc = DateTime.UtcNow;
            }
        }

        public static event EventHandler OemHotkeyOsdDetected;

        private const uint EVENT_OBJECT_SHOW = 0x8002;
        private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_HIDEWINDOW = 0x0080;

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
                SuppressOemOsdWindows(true);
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
            SuppressOemOsdWindows(false);
            ClearPidNameCache();
        }

        private static void ClipAndHideOemWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            try
            {
                bool alreadyTracked;
                lock (OemClipGate)
                {
                    alreadyTracked = _clippedOemHwnds.Contains(hwnd);
                }

                if (!alreadyTracked)
                {
                    IntPtr emptyRgn = CreateRectRgn(0, 0, 0, 0);
                    if (emptyRgn != IntPtr.Zero)
                    {
                        if (SetWindowRgn(hwnd, emptyRgn, true) == 0)
                        {
                            DeleteObject(emptyRgn);
                        }
                        else
                        {
                            TrackClippedOemHwnd(hwnd);
                        }
                    }
                }
                SetWindowPos(hwnd, IntPtr.Zero, -32000, -32000, 0, 0, SWP_NOZORDER | SWP_NOACTIVATE | SWP_HIDEWINDOW);
                ShowWindow(hwnd, SW_HIDE);
            }
            catch { }
        }

        public static void SuppressOemOsdWindows(bool hide)
        {
            try
            {
                if (!hide)
                {
                    IntPtr[] toRestore = DrainClippedOemHwnds();
                    foreach (IntPtr h in toRestore)
                    {
                        if (h != IntPtr.Zero && IsWindow(h))
                        {
                            try { SetWindowRgn(h, IntPtr.Zero, true); } catch { }
                        }
                    }
                    return;
                }

                if (!AppSettings.Current.HideDefaultWindowsOSD || AppSettings.Current.FlyoutsPaused) return;

                EnumWindows((hwnd, lParam) =>
                {
                    var clsSb = new StringBuilder(64);
                    if (GetClassName(hwnd, clsSb, clsSb.Capacity) <= 0) return true;
                    string cls = clsSb.ToString();

                    if (string.Equals(cls, "FNHOTKEYCAPSLKNUMLK", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(cls, "FNForMonitorMic", StringComparison.OrdinalIgnoreCase))
                    {
                        ClipAndHideOemWindow(hwnd);
                        return true;
                    }

                    if (string.Equals(cls, "#32770", StringComparison.Ordinal))
                    {
                        uint pid;
                        GetWindowThreadProcessId(hwnd, out pid);
                        string procName = ResolveProcessNameCached(pid);
                        if (procName.StartsWith("FnHotkey", StringComparison.OrdinalIgnoreCase))
                        {
                            ClipAndHideOemWindow(hwnd);
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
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

            var clsSb = new StringBuilder(128);
            if (GetClassName(hwnd, clsSb, clsSb.Capacity) <= 0) return;
            string cls = clsSb.ToString();

            // 1. Windows 10 (and Windows 8/11 21H2) NativeHWNDHost OSD — checked BEFORE size limit so 150%/200% HiDPI works too
            if (string.Equals(cls, "NativeHWNDHost", StringComparison.Ordinal))
            {
                if (FindWindowEx(hwnd, IntPtr.Zero, "DirectUIHWND", "") != IntPtr.Zero)
                {
                    _cachedNativeOsdHwnd = hwnd;
                    ShowWindow(hwnd, SW_HIDE);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_HIDEWINDOW);
                }
                return;
            }

            // 2. Lenovo FnHotkeyUtility / FnHotkeyCapsLKNumLK OSD (checked BEFORE size limit because FNHOTKEYCAPSLKNUMLK uses 1440x789 canvas)
            if (string.Equals(cls, "FNHOTKEYCAPSLKNUMLK", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cls, "FNForMonitorMic", StringComparison.OrdinalIgnoreCase))
            {
                ClipAndHideOemWindow(hwnd);
                return;
            }

            RECT rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 10 || h <= 10 || w > 640 || h > 420) return;

            // 3. Windows 11 22H2+/24H2+ bottom hardware indicator pill (Explorer WASDK island)
            if (string.Equals(cls, "XamlExplorerHostIslandWindow_WASDK", StringComparison.Ordinal) ||
                string.Equals(cls, "XamlExplorerHostIslandWindow", StringComparison.Ordinal))
            {
                var titleSb = new StringBuilder(64);
                GetWindowText(hwnd, titleSb, titleSb.Capacity);
                if (titleSb.Length == 0 && w >= 80 && w <= 560 && h >= 24 && h <= 200)
                {
                    var screen = System.Windows.Forms.Screen.PrimaryScreen;
                    if (screen != null && rect.Top > (int)(screen.Bounds.Height * 0.60))
                    {
                        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                }
                return;
            }

            // 4. Logitech Options+ bottom click-through OSD overlay (Caps Lock / Volume / Hotkeys)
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

            // 5. Lenovo FnHotkeyUtility bottom square OSD (160x160 #32770)
            if (string.Equals(cls, "#32770", StringComparison.Ordinal))
            {
                if (w <= 360 && h <= 360)
                {
                    uint pid;
                    GetWindowThreadProcessId(hwnd, out pid);
                    string procName = ResolveProcessNameCached(pid);
                    if (procName.StartsWith("FnHotkey", StringComparison.OrdinalIgnoreCase))
                    {
                        ClipAndHideOemWindow(hwnd);
                        var oemEvt = OemHotkeyOsdDetected;
                        if (oemEvt != null)
                        {
                            try { oemEvt(null, EventArgs.Empty); } catch { }
                        }
                    }
                }
            }
        }

        private static string ResolveProcessNameCached(uint pid)
        {
            if (pid == 0) return string.Empty;
            lock (PidCacheGate)
            {
                if ((DateTime.UtcNow - _pidCacheResetUtc).TotalSeconds > 45)
                {
                    PidNameCache.Clear();
                    _pidCacheResetUtc = DateTime.UtcNow;
                }

                string cached;
                if (PidNameCache.TryGetValue(pid, out cached)) return cached;
            }

            string resolved = string.Empty;
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    resolved = p.ProcessName ?? string.Empty;
                }
            }
            catch { }

            lock (PidCacheGate)
            {
                PidNameCache[pid] = resolved;
            }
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
                        if (hide)
                        {
                            ShowWindow(hwndParent, SW_HIDE);
                            SetWindowPos(hwndParent, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_HIDEWINDOW);
                        }
                        else
                        {
                            ShowWindow(hwndParent, SW_RESTORE);
                        }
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
