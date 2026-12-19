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

    public sealed class LockKeysModule : IDisposable
    {
        private const int VK_F = 0x46;

        private IntPtr _hookHandle = IntPtr.Zero;
        // Keep delegate alive on instance to prevent GC collection
        private readonly NativeMethods.LowLevelKeyboardProc _hookCallback;
        private bool _insertOvertypeActive;

        public event EventHandler<LockKeyEventArgs> LockKeyTriggered;
        public event EventHandler VolumeOrMediaKeyTriggered;
        public event EventHandler MediaOnlyKeyTriggered;
        public event EventHandler QuickSummonTriggered;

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
            catch
            {
                _hookHandle = IntPtr.Zero;
            }
        }

        private static bool IsCtrlAltOnlyPressed()
        {
            bool ctrl = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
            bool alt = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
            bool shift = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
            return ctrl && alt && !shift;
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                var info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                int vk = (int)info.vkCode;

                if (isKeyDown)
                {
                    if (vk == NativeMethods.VK_VOLUME_UP || vk == NativeMethods.VK_VOLUME_DOWN || vk == NativeMethods.VK_VOLUME_MUTE)
                    {
                        DispatchAction(() =>
                        {
                            var h = VolumeOrMediaKeyTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                    else if (vk == NativeMethods.VK_MEDIA_PLAY_PAUSE || vk == NativeMethods.VK_MEDIA_NEXT_TRACK ||
                             vk == NativeMethods.VK_MEDIA_PREV_TRACK || vk == NativeMethods.VK_MEDIA_STOP)
                    {
                        DispatchAction(() =>
                        {
                            var h = MediaOnlyKeyTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                    else if (vk == VK_F && AppSettings.Current.GlobalSummonHotkeyEnabled && IsCtrlAltOnlyPressed())
                    {
                        DispatchAction(() =>
                        {
                            var h = QuickSummonTriggered;
                            if (h != null) h(this, EventArgs.Empty);
                        });
                    }
                }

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
                    else if (vk == NativeMethods.VK_INSERT && !NativeMethods.IsModifierPressed())
                    {
                        _insertOvertypeActive = !_insertOvertypeActive;
                        bool overtype = _insertOvertypeActive;
                        DispatchAction(() => RaiseLockEvent(LockKeyKind.Insert, overtype));
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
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
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
            }
        }

        public void Dispose()
        {
            if (_hookHandle != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_hookHandle); } catch { }
                _hookHandle = IntPtr.Zero;
            }
        }
    }
}
