using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ModernFlyouts.Modules
{
    public sealed class TouchpadStateEventArgs : EventArgs
    {
        public bool IsEnabled { get; set; }
        public bool TriggerFlyout { get; set; }
    }

    public sealed class TouchpadModule : IDisposable
    {
        private const string PrecisionKeyPath = @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
        private const string PrecisionStatusPath = @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad\Status";
        private const string SynapticsPath = @"Software\Synaptics\SynTP\TouchPadPS2";
        private const string ElanPath = @"Software\Elantech\SmartPad";

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_LCONTROL = 0xA2;
        private const ushort VK_F24 = 0x87;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
            [FieldOffset(0)]
            public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            IntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        private readonly DispatcherTimer _pollTimer;
        private bool _lastEnabled = true;
        private bool _hasInitial;
        private bool _toggling;
        private DateTime _suppressExternalUntil = DateTime.MinValue;

        public bool IsEnabled
        {
            get { return _lastEnabled; }
        }

        public bool IsSupported
        {
            get
            {
                bool val;
                return TryReadTouchpadEnabled(out val);
            }
        }

        public event EventHandler<TouchpadStateEventArgs> StateChanged;

        public TouchpadModule()
        {
            bool initial;
            if (TryReadTouchpadEnabled(out initial))
            {
                _lastEnabled = initial;
                _hasInitial = true;
            }

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(320)
            };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();
        }

        private static bool TryReadTouchpadEnabled(out bool enabled)
        {
            enabled = true;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(PrecisionStatusPath, false))
                {
                    if (k != null)
                    {
                        object raw = k.GetValue("Enabled");
                        if (raw != null)
                        {
                            enabled = Convert.ToInt32(raw) != 0;
                            return true;
                        }
                    }
                }

                using (RegistryKey syn = Registry.CurrentUser.OpenSubKey(SynapticsPath, false))
                {
                    if (syn != null)
                    {
                        object dis = syn.GetValue("DisableDevice");
                        if (dis != null)
                        {
                            enabled = Convert.ToInt32(dis) == 0;
                            return true;
                        }
                    }
                }

                using (RegistryKey elan = Registry.CurrentUser.OpenSubKey(ElanPath, false))
                {
                    if (elan != null)
                    {
                        object tap = elan.GetValue("DisableWhenType_Enable");
                        if (tap != null)
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (_toggling) return;

            bool current;
            if (!TryReadTouchpadEnabled(out current)) return;

            if (!_hasInitial)
            {
                _lastEnabled = current;
                _hasInitial = true;
                return;
            }

            if (current != _lastEnabled)
            {
                _lastEnabled = current;
                bool trigger = DateTime.UtcNow > _suppressExternalUntil;
                RaiseStateChanged(trigger);
            }
        }

        public async Task ToggleAndNotifyAsync()
        {
            if (_toggling) return;
            _toggling = true;
            try
            {
                bool before;
                bool supported = TryReadTouchpadEnabled(out before);
                if (supported) _lastEnabled = before;

                _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(700);

                // Send Microsoft Precision Touchpad hardware toggle shortcut: Left Ctrl + Left Win + F24
                SendPrecisionTouchpadToggleChord();
                await Task.Delay(160);

                bool after;
                if (TryReadTouchpadEnabled(out after) && after != _lastEnabled)
                {
                    _lastEnabled = after;
                    RaiseStateChanged(true);
                    return;
                }

                // Fallback: update PrecisionTouchPad / OEM user registry state & broadcast WM_SETTINGCHANGE
                bool desired = !_lastEnabled;
                if (TryWriteTouchpadRegistryState(desired))
                {
                    _lastEnabled = desired;
                }
                RaiseStateChanged(true);
            }
            finally
            {
                _toggling = false;
            }
        }

        private static bool TryWriteTouchpadRegistryState(bool enable)
        {
            bool wrote = false;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(PrecisionStatusPath))
                {
                    if (k != null)
                    {
                        k.SetValue("Enabled", enable ? 1 : 0, RegistryValueKind.DWord);
                        wrote = true;
                    }
                }
                using (RegistryKey syn = Registry.CurrentUser.OpenSubKey(SynapticsPath, true))
                {
                    if (syn != null)
                    {
                        syn.SetValue("DisableDevice", enable ? 0 : 1, RegistryValueKind.DWord);
                        wrote = true;
                    }
                }
                if (wrote)
                {
                    IntPtr res;
                    SendMessageTimeout(new IntPtr(0xFFFF), 0x001A /* WM_SETTINGCHANGE */, IntPtr.Zero, "PrecisionTouchPad", 0x0002 /* SMTO_ABORTIFHUNG */, 100, out res);
                }
            }
            catch { }
            return wrote;
        }

        private static void SendPrecisionTouchpadToggleChord()
        {
            try
            {
                INPUT[] inputs = new INPUT[6];
                inputs[0] = MakeKey(VK_LCONTROL, false);
                inputs[1] = MakeKey(VK_LWIN, false);
                inputs[2] = MakeKey(VK_F24, false);
                inputs[3] = MakeKey(VK_F24, true);
                inputs[4] = MakeKey(VK_LWIN, true);
                inputs[5] = MakeKey(VK_LCONTROL, true);
                SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            }
            catch { }
        }

        private static INPUT MakeKey(ushort vk, bool keyUp)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.U.ki.wVk = vk;
            inp.U.ki.dwFlags = keyUp ? KEYEVENTF_KEYUP : 0u;
            return inp;
        }

        public static void OpenTouchpadSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:devices-touchpad")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void RaiseStateChanged(bool triggerFlyout)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new TouchpadStateEventArgs
                {
                    IsEnabled = _lastEnabled,
                    TriggerFlyout = triggerFlyout
                });
            }
        }

        public void Dispose()
        {
            _pollTimer.Stop();
            _pollTimer.Tick -= OnPollTick;
        }
    }
}
