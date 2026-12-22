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
        private const uint SPI_GETTOUCHPADPARAMETERS = 0x00AE;
        private const uint SPI_SETTOUCHPADPARAMETERS = 0x00AF;
        private const uint SPIF_UPDATEINIFILE = 0x0001;
        private const uint SPIF_SENDCHANGE = 0x0002;
        private const int TouchpadParamsSizeV1 = 44;
        private const int BitTouchpadPresent = 0x01;
        private const int BitLegacyPresent = 0x02;
        private const int BitExternalMousePresent = 0x04;
        private const int BitTouchpadEnabled = 0x08;
        private const int BitTouchpadActive = 0x10;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_LCONTROL = 0xA2;
        private const ushort VK_F24 = 0x87;

        private const string PrecisionStatusPath = @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad\Status";
        private const string SynapticsPath = @"Software\Synaptics\SynTP\TouchPadPS2";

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
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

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
                bool present, enabled;
                if (TryGetSpiTouchpadState(out present, out enabled))
                {
                    return present;
                }
                return TryReadFallbackRegistryState(out enabled);
            }
        }

        public event EventHandler<TouchpadStateEventArgs> StateChanged;

        public TouchpadModule()
        {
            bool initial;
            if (TryReadCurrentEnabled(out initial))
            {
                _lastEnabled = initial;
                _hasInitial = true;
            }

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(260)
            };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();
        }

        private static bool TryGetSpiTouchpadState(out bool present, out bool enabled)
        {
            present = false;
            enabled = true;
            IntPtr ptr = IntPtr.Zero;
            try
            {
                ptr = Marshal.AllocHGlobal(TouchpadParamsSizeV1);
                for (int i = 0; i < TouchpadParamsSizeV1; i++) Marshal.WriteByte(ptr, i, 0);
                Marshal.WriteInt32(ptr, 0, 1);

                if (SystemParametersInfo(SPI_GETTOUCHPADPARAMETERS, (uint)TouchpadParamsSizeV1, ptr, 0))
                {
                    int flags1 = Marshal.ReadInt32(ptr, 12);
                    present = (flags1 & (BitTouchpadPresent | BitLegacyPresent)) != 0;
                    bool swEnabled = (flags1 & BitTouchpadEnabled) != 0;
                    bool active = (flags1 & BitTouchpadActive) != 0;
                    bool mouseConnected = (flags1 & BitExternalMousePresent) != 0;
                    enabled = swEnabled && (!mouseConnected || active);
                    return true;
                }
            }
            catch { }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
            return false;
        }

        private static bool TrySetLeaveOnWithMouseFallback(bool enable)
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                ptr = Marshal.AllocHGlobal(TouchpadParamsSizeV1);
                for (int i = 0; i < TouchpadParamsSizeV1; i++) Marshal.WriteByte(ptr, i, 0);
                Marshal.WriteInt32(ptr, 0, 1);

                if (!SystemParametersInfo(SPI_GETTOUCHPADPARAMETERS, (uint)TouchpadParamsSizeV1, ptr, 0))
                    return false;

                int flags1 = Marshal.ReadInt32(ptr, 12);
                if ((flags1 & BitExternalMousePresent) == 0) return false;

                int flags2 = Marshal.ReadInt32(ptr, 16);
                if (enable) flags2 |= 0x01;
                else flags2 &= ~0x01;
                Marshal.WriteInt32(ptr, 16, flags2);

                return SystemParametersInfo(
                    SPI_SETTOUCHPADPARAMETERS,
                    (uint)TouchpadParamsSizeV1,
                    ptr,
                    SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
            catch
            {
                return false;
            }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
        }

        private static void SendPrecisionTouchpadToggleChord()
        {
            try
            {
                // VK_LWIN MUST include KEYEVENTF_EXTENDEDKEY (0x0001) + hardware scan code for win32k to toggle Precision Touchpad!
                INPUT[] inputs = new INPUT[]
                {
                    MakeKey(VK_LCONTROL, false, false),
                    MakeKey(VK_LWIN, true, false),
                    MakeKey(VK_F24, false, false),
                    MakeKey(VK_F24, false, true),
                    MakeKey(VK_LWIN, true, true),
                    MakeKey(VK_LCONTROL, false, true)
                };
                SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            }
            catch { }
        }

        private static INPUT MakeKey(ushort vk, bool extended, bool keyUp)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.U.ki.wVk = vk;
            inp.U.ki.wScan = (ushort)MapVirtualKey(vk, 0);
            inp.U.ki.dwFlags = (extended ? KEYEVENTF_EXTENDEDKEY : 0u) | (keyUp ? KEYEVENTF_KEYUP : 0u);
            return inp;
        }

        private static bool TryReadFallbackRegistryState(out bool enabled)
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
            }
            catch { }
            return false;
        }

        private static bool TryReadCurrentEnabled(out bool enabled)
        {
            bool present;
            if (TryGetSpiTouchpadState(out present, out enabled) && present)
            {
                return true;
            }
            return TryReadFallbackRegistryState(out enabled);
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (_toggling) return;

            bool current;
            if (!TryReadCurrentEnabled(out current)) return;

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
                if (TryReadCurrentEnabled(out before))
                {
                    _lastEnabled = before;
                }

                bool desired = !_lastEnabled;
                _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(700);

                // 1. Primary native toggle: Extended Left-Win + Left-Ctrl + F24 toggles BitTouchpadEnabled (0x08) in win32k!
                SendPrecisionTouchpadToggleChord();
                await Task.Delay(130);

                bool after;
                if (TryReadCurrentEnabled(out after) && after != _lastEnabled)
                {
                    _lastEnabled = after;
                    RaiseStateChanged(true);
                    return;
                }

                // 2. Secondary native fallback when external mouse is attached: SPI_SETTOUCHPADPARAMETERS LeaveOnWithMouse
                if (TrySetLeaveOnWithMouseFallback(desired) && TryReadCurrentEnabled(out after) && after == desired)
                {
                    _lastEnabled = after;
                    RaiseStateChanged(true);
                    return;
                }

                // 3. Legacy Synaptics fallback
                try
                {
                    using (RegistryKey syn = Registry.CurrentUser.OpenSubKey(SynapticsPath, true))
                    {
                        if (syn != null)
                        {
                            syn.SetValue("DisableDevice", desired ? 0 : 1, RegistryValueKind.DWord);
                            _lastEnabled = desired;
                            RaiseStateChanged(true);
                            return;
                        }
                    }
                }
                catch { }

                OpenTouchpadSettings();
                RaiseStateChanged(true);
            }
            finally
            {
                _toggling = false;
            }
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
