using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using ModernFlyouts.Core;

namespace ModernFlyouts.Modules
{
    public enum LockKeyKind
    {
        CapsLock,
        NumLock,
        ScrollLock,
        Insert
    }

    public sealed class LockKeyEventArgs : EventArgs
    {
        public LockKeyKind KeyKind { get; set; }
        public bool IsActive { get; set; }
        public string Title { get; set; }
        public string StatusText { get; set; }
    }

    public sealed class VolumeKeyInterceptEventArgs : EventArgs
    {
        public int DeltaPercent { get; set; }
        public bool IsMuteToggle { get; set; }
    }

    public sealed class MediaKeyInterceptEventArgs : EventArgs
    {
        public int VirtualKey { get; set; }
    }

    public sealed class LockKeysModule : IDisposable
    {
        private const int VK_F = 0x46;
        private const int VK_M = 0x4D;
        private const int VK_P = 0x50;
        private const int VK_T = 0x54;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;
        private const int VK_F20 = 0x83; // Windows hardware Microphone Mute key
        private const int VK_F21 = 0x84; // OEM hardware Touchpad Toggle key
        private const int VK_F22 = 0x85; // Windows hardware Touchpad On key
        private const int VK_F23 = 0x86; // Windows hardware Touchpad Off key
        private const int VK_F24 = 0x87; // Windows Precision Touchpad Toggle key (with Ctrl+Win)
        private const byte VK_DUMMY_SUPPRESS_START = 0xFF;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const int LLKHF_EXTENDED = 0x01;
        private static readonly IntPtr DummyExtraInfo = new IntPtr(0x53464F53);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, IntPtr dwExtraInfo);

        private IntPtr _hookHandle = IntPtr.Zero;
        private readonly NativeMethods.LowLevelKeyboardProc _hookCallback;
        private bool _insertOvertypeActive;
        private bool _insertKeyHeld;
        private bool _muteKeyHeld;
        private int _pendingVolumeDelta;
        private int _volumeDispatchQueued;
        private static volatile bool _volumeKeyHeld;
        private static long _lastVolumeKeyDownUtcTicks;

        // Minimum time the flyout stays up after any volume press, so quick taps reuse the open window
        private const double VolumeTapGraceMs = 600.0;
        // Windows "repeat delay" goes up to 1 s; a held key stays silent that long before auto-repeat starts
        private const double VolumeHoldTimeoutMs = 1100.0;

        public static bool IsVolumeInputActive(bool keyHeld, long lastKeyDownUtcTicks, long nowUtcTicks)
        {
            double elapsedMs = (nowUtcTicks - lastKeyDownUtcTicks) / (double)TimeSpan.TicksPerMillisecond;
            if (elapsedMs < 0) return false;
            return elapsedMs <= (keyHeld ? VolumeHoldTimeoutMs : VolumeTapGraceMs);
        }

        public static bool IsVolumeKeyHeld
        {
            get
            {
                long ticks = System.Threading.Interlocked.Read(ref _lastVolumeKeyDownUtcTicks);
                return IsVolumeInputActive(_volumeKeyHeld, ticks, DateTime.UtcNow.Ticks);
            }
        }
        private bool _micKeyHeld;
        private bool _mediaKeyHeld;
        private bool _lwinHeld;
        private bool _rwinHeld;
        private bool _projectKeyHeld;
        private bool _projectKeySwallowed;
        private bool _touchpadKeyHeld;

        public bool IsInsertOvertypeActive
        {
            get { return _insertOvertypeActive; }
        }

        public Func<bool> CanInterceptAudioKeys { get; set; }
        public Func<bool> CanInterceptMediaKeys { get; set; }

        public event EventHandler<LockKeyEventArgs> LockKeyTriggered;
        public event EventHandler VolumeOrMediaKeyTriggered;
        public event EventHandler MediaOnlyKeyTriggered;
        public event EventHandler QuickSummonTriggered;
        public event EventHandler MicMuteHotkeyTriggered;
        public event EventHandler TouchpadToggleHotkeyTriggered;
        public event EventHandler<int> TouchpadHardwareKeyTriggered;
        public event EventHandler ProjectHotkeyTriggered;
        public event EventHandler<VolumeKeyInterceptEventArgs> VolumeKeyIntercepted;
        public event EventHandler<MediaKeyInterceptEventArgs> MediaKeyIntercepted;

        public LockKeysModule()
        {
            _insertOvertypeActive = NativeMethods.IsKeyToggled(NativeMethods.VK_INSERT);
            _hookCallback = HookProc;
            InstallHook();
        }

        private void InstallHook()
        {
            try
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule)
                {
                    IntPtr hMod = NativeMethods.GetModuleHandle(curModule != null ? curModule.ModuleName : null);
                    _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookCallback, hMod, 0);
                }
            }
            catch (Exception ex)
            {
                _hookHandle = IntPtr.Zero;
                Logger.Error("LockKeysModule.InstallHook", ex);
            }
        }

        private static bool IsCtrlAltOnlyPressed()
        {
            bool ctrl = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
            bool alt = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
            bool shift = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
            return ctrl && alt && !shift;
        }

        private bool ShouldSwallowVolumeKeys()
        {
            var s = AppSettings.Current;
            if (!s.HideDefaultWindowsOSD || !s.AudioModuleEnabled || s.FlyoutsPaused) return false;
            return CanInterceptAudioKeys != null && CanInterceptAudioKeys();
        }

        private bool ShouldSwallowMediaKeys()
        {
            var s = AppSettings.Current;
            if (!s.HideDefaultWindowsOSD || !s.AudioModuleEnabled || !s.ShowMediaInAudioFlyout || s.FlyoutsPaused) return false;
            return CanInterceptMediaKeys != null && CanInterceptMediaKeys();
        }

        private static bool ShouldSwallowProjectHotkey()
        {
            var s = AppSettings.Current;
            return s.HideDefaultWindowsOSD && s.DisplayModuleEnabled && !s.FlyoutsPaused;
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = wParam.ToInt32();
                    bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                    bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                    NativeMethods.KBDLLHOOKSTRUCT kb = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                    if (kb.dwExtraInfo == DummyExtraInfo || kb.dwExtraInfo == TouchpadModule.SelfInjectedExtraInfo)
                    {
                        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    int vk = (int)kb.vkCode;
                    int flags = (int)kb.flags;

                    if (vk == VK_LWIN)
                    {
                        _lwinHeld = isKeyDown;
                    }
                    else if (vk == VK_RWIN)
                    {
                        _rwinHeld = isKeyDown;
                    }

                    if (isKeyUp)
                    {
                        if (vk == NativeMethods.VK_VOLUME_MUTE)
                        {
                            _muteKeyHeld = false;
                        }
                        else if (vk == NativeMethods.VK_VOLUME_UP || vk == NativeMethods.VK_VOLUME_DOWN)
                        {
                            _volumeKeyHeld = false;
                        }
                        else if (vk == VK_F20)
                        {
                            _micKeyHeld = false;
                            if (AppSettings.Current.HideDefaultWindowsOSD && AppSettings.Current.MicrophoneModuleEnabled && !AppSettings.Current.FlyoutsPaused)
                            {
                                return new IntPtr(1);
                            }
                        }
                        else if (vk == VK_P && _projectKeySwallowed)
                        {
                            _projectKeyHeld = false;
                            _projectKeySwallowed = false;
                            return new IntPtr(1);
                        }
                        else if (vk == VK_F21 || vk == VK_F22 || vk == VK_F23 || vk == VK_F24)
                        {
                            _touchpadKeyHeld = false;
                        }
                        else if (vk == NativeMethods.VK_INSERT)
                        {
                            _insertKeyHeld = false;
                        }
                        else if (vk == NativeMethods.VK_MEDIA_PLAY_PAUSE || vk == NativeMethods.VK_MEDIA_NEXT_TRACK ||
                                 vk == NativeMethods.VK_MEDIA_PREV_TRACK || vk == NativeMethods.VK_MEDIA_STOP)
                        {
                            _mediaKeyHeld = false;
                        }
                    }

                    // 1. Hardware Volume Keys: intercept directly so Windows 11 & OEM bottom volume bars never trigger
                    if (vk == NativeMethods.VK_VOLUME_UP || vk == NativeMethods.VK_VOLUME_DOWN || vk == NativeMethods.VK_VOLUME_MUTE)
                    {
                        // Tracked even when the key is passed through to Windows
                        if (isKeyDown && vk != NativeMethods.VK_VOLUME_MUTE)
                        {
                            _volumeKeyHeld = true;
                            System.Threading.Interlocked.Exchange(ref _lastVolumeKeyDownUtcTicks, DateTime.UtcNow.Ticks);
                        }

                        if (ShouldSwallowVolumeKeys())
                        {
                            if (isKeyDown)
                            {
                                if (vk == NativeMethods.VK_VOLUME_UP)
                                {
                                    QueueCoalescedVolumeDelta(AppSettings.Current.VolumeKeyStep);
                                }
                                else if (vk == NativeMethods.VK_VOLUME_DOWN)
                                {
                                    QueueCoalescedVolumeDelta(-AppSettings.Current.VolumeKeyStep);
                                }
                                else if (vk == NativeMethods.VK_VOLUME_MUTE && !_muteKeyHeld)
                                {
                                    _muteKeyHeld = true;
                                    DispatchAction(() => RaiseVolumeIntercept(0, true));
                                }
                            }
                            return new IntPtr(1);
                        }

                        if (isKeyDown)
                        {
                            DispatchAction(() =>
                            {
                                var h = VolumeOrMediaKeyTriggered;
                                if (h != null) h(this, EventArgs.Empty);
                            });
                        }
                    }
                    // 2. Hardware Media Transport Keys
                    else if (vk == NativeMethods.VK_MEDIA_PLAY_PAUSE || vk == NativeMethods.VK_MEDIA_NEXT_TRACK ||
                             vk == NativeMethods.VK_MEDIA_PREV_TRACK || vk == NativeMethods.VK_MEDIA_STOP)
                    {
                        if (ShouldSwallowMediaKeys())
                        {
                            if (isKeyDown && !_mediaKeyHeld)
                            {
                                _mediaKeyHeld = true;
                                int capturedVk = vk;
                                DispatchAction(() =>
                                {
                                    var h = MediaKeyIntercepted;
                                    if (h != null) h(this, new MediaKeyInterceptEventArgs { VirtualKey = capturedVk });
                                });
                            }
                            return new IntPtr(1);
                        }

                        if (isKeyDown)
                        {
                            DispatchAction(() =>
                            {
                                var h = MediaOnlyKeyTriggered;
                                if (h != null) h(this, EventArgs.Empty);
                            });
                        }
                    }
                    // 3. Global Summon Shortcut (Ctrl + Alt + F) & Quick Mic Mute Shortcut (Ctrl + Alt + M)
                    else if (isKeyDown && vk == VK_F && AppSettings.Current.GlobalSummonHotkeyEnabled && IsCtrlAltOnlyPressed())
                    {
                        DispatchAction(() =>
                        {
                            var h = QuickSummonTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                    else if (isKeyDown && vk == VK_M && AppSettings.Current.GlobalSummonHotkeyEnabled && AppSettings.Current.MicrophoneModuleEnabled && IsCtrlAltOnlyPressed())
                    {
                        DispatchAction(() =>
                        {
                            var h = MicMuteHotkeyTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                    else if (isKeyDown && vk == VK_T && AppSettings.Current.GlobalSummonHotkeyEnabled && AppSettings.Current.TouchpadModuleEnabled && IsCtrlAltOnlyPressed())
                    {
                        DispatchAction(() =>
                        {
                            var h = TouchpadToggleHotkeyTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                    else if (isKeyDown && (vk == VK_F21 || vk == VK_F22 || vk == VK_F23 || vk == VK_F24) &&
                             AppSettings.Current.TouchpadModuleEnabled && !AppSettings.Current.FlyoutsPaused)
                    {
                        bool winOrCtrl = _lwinHeld || _rwinHeld ||
                            (NativeMethods.GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 ||
                            (NativeMethods.GetAsyncKeyState(VK_RWIN) & 0x8000) != 0 ||
                            (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;

                        // VK_F21/F22/F23 are dedicated Touchpad keys; VK_F24 is Touchpad when paired with Win or Ctrl
                        if (vk != VK_F24 || winOrCtrl)
                        {
                            if (!_touchpadKeyHeld)
                            {
                                _touchpadKeyHeld = true;
                                int capturedTpVk = vk;
                                DispatchAction(() =>
                                {
                                    var h = TouchpadHardwareKeyTriggered;
                                    if (h != null) h(this, capturedTpVk);
                                });
                            }
                        }
                    }

                    else if (isKeyDown && vk == VK_P && ShouldSwallowProjectHotkey())
                    {
                        bool winHeld = _lwinHeld || _rwinHeld ||
                            (NativeMethods.GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 ||
                            (NativeMethods.GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;
                        bool otherMods = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0 ||
                            (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0 ||
                            (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;

                        if (winHeld && !otherMods)
                        {
                            _projectKeySwallowed = true;
                            if (!_projectKeyHeld)
                            {
                                _projectKeyHeld = true;
                                // Tap unassigned 0xFF key so releasing Win does not open the Windows Start Menu
                                keybd_event(VK_DUMMY_SUPPRESS_START, 0, 0, DummyExtraInfo);
                                keybd_event(VK_DUMMY_SUPPRESS_START, 0, KEYEVENTF_KEYUP, DummyExtraInfo);

                                DispatchAction(() =>
                                {
                                    var h = ProjectHotkeyTriggered;
                                    if (h != null) h(this, EventArgs.Empty);
                                });
                            }
                            return new IntPtr(1);
                        }
                    }
                    else if (isKeyDown && vk == VK_F20 && AppSettings.Current.MicrophoneModuleEnabled && !AppSettings.Current.FlyoutsPaused)
                    {
                        if (!_micKeyHeld)
                        {
                            _micKeyHeld = true;
                            DispatchAction(() =>
                            {
                                var h = MicMuteHotkeyTriggered;
                                if (h != null) h(this, EventArgs.Empty);
                            });
                        }
                        if (AppSettings.Current.HideDefaultWindowsOSD)
                        {
                            return new IntPtr(1);
                        }
                    }
                    else if (isKeyDown && vk == NativeMethods.VK_INSERT && !_insertKeyHeld)
                    {
                        bool ctrlDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
                        bool altDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
                        bool shiftDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
                        bool isExtendedInsert = (flags & LLKHF_EXTENDED) != 0;

                        // Ignore Ctrl+Insert (Copy), Alt+Insert, and Shift+DedicatedInsert (Paste),
                        // while allowing Numpad Shift+0 (non-extended VK_INSERT) and dedicated/Fn Insert!
                        bool isClipboardShortcut = ctrlDown || altDown || (shiftDown && isExtendedInsert);
                        if (!isClipboardShortcut)
                        {
                            _insertKeyHeld = true;
                            _insertOvertypeActive = !_insertOvertypeActive;
                            bool overtype = _insertOvertypeActive;
                            DispatchAction(() => RaiseLockEvent(LockKeyKind.Insert, overtype));
                        }
                    }

                    // 4. Lock Keys (Caps Lock, Num Lock, Scroll Lock)
                    if (isKeyUp)
                    {
                        if (vk == NativeMethods.VK_CAPITAL)
                        {
                            ScheduleLockCheck(LockKeyKind.CapsLock, NativeMethods.VK_CAPITAL);
                        }
                        else if (vk == NativeMethods.VK_NUMLOCK)
                        {
                            ScheduleLockCheck(LockKeyKind.NumLock, NativeMethods.VK_NUMLOCK);
                        }
                        else if (vk == NativeMethods.VK_SCROLL)
                        {
                            ScheduleLockCheck(LockKeyKind.ScrollLock, NativeMethods.VK_SCROLL);
                        }
                    }
                }
            }
            catch
            {
            }

            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        private void RaiseVolumeIntercept(int delta, bool muteToggle)
        {
            var h = VolumeKeyIntercepted;
            if (h != null)
            {
                h(this, new VolumeKeyInterceptEventArgs
                {
                    DeltaPercent = delta,
                    IsMuteToggle = muteToggle
                });
            }
        }

        private void ScheduleLockCheck(LockKeyKind kind, int vkCode)
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                bool active = NativeMethods.IsKeyToggled(vkCode);
                RaiseLockEvent(kind, active);
            }));
        }

        private void RaiseLockEvent(LockKeyKind kind, bool isActive)
        {
            var settings = AppSettings.Current;
            if (!settings.LockKeysModuleEnabled) return;

            string title;
            string status;

            switch (kind)
            {
                case LockKeyKind.CapsLock:
                    if (!settings.CapsLockEnabled) return;
                    title = "Caps Lock";
                    status = isActive ? LocalizationManager.Get("CapsOn") : LocalizationManager.Get("CapsOff");
                    break;
                case LockKeyKind.NumLock:
                    if (!settings.NumLockEnabled) return;
                    title = "Num Lock";
                    status = isActive ? LocalizationManager.Get("NumOn") : LocalizationManager.Get("NumOff");
                    break;
                case LockKeyKind.ScrollLock:
                    if (!settings.ScrollLockEnabled) return;
                    title = "Scroll Lock";
                    status = isActive ? LocalizationManager.Get("ScrollOn") : LocalizationManager.Get("ScrollOff");
                    break;
                case LockKeyKind.Insert:
                    if (!settings.InsertKeyEnabled) return;
                    title = LocalizationManager.Get("InsertTitle");
                    status = isActive ? LocalizationManager.Get("InsertOvertype") : LocalizationManager.Get("InsertNormal");
                    break;
                default:
                    return;
            }

            var handler = LockKeyTriggered;
            if (handler != null)
            {
                handler(this, new LockKeyEventArgs
                {
                    KeyKind = kind,
                    IsActive = isActive,
                    Title = title,
                    StatusText = status
                });
            }
        }

        private static void DispatchAction(Action action)
        {
            if (Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Send, action);
            }
        }

        public bool ToggleInsertForPreview()
        {
            _insertOvertypeActive = !_insertOvertypeActive;
            return _insertOvertypeActive;
        }

        private void QueueCoalescedVolumeDelta(int delta)
        {
            System.Threading.Interlocked.Add(ref _pendingVolumeDelta, delta);
            if (System.Threading.Interlocked.CompareExchange(ref _volumeDispatchQueued, 1, 0) != 0)
            {
                return;
            }

            DispatchAction(() =>
            {
                System.Threading.Interlocked.Exchange(ref _volumeDispatchQueued, 0);
                int totalDelta = System.Threading.Interlocked.Exchange(ref _pendingVolumeDelta, 0);
                if (totalDelta != 0)
                {
                    RaiseVolumeIntercept(totalDelta, false);
                }
            });
        }

        public void Dispose()
        {
            _volumeKeyHeld = false;
            System.Threading.Interlocked.Exchange(ref _lastVolumeKeyDownUtcTicks, 0);
            if (_hookHandle != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_hookHandle); } catch { }
                _hookHandle = IntPtr.Zero;
            }
        }
    }
}
