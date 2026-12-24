using System;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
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
        private const ushort VK_F21 = 0x84;
        private const ushort VK_F22 = 0x85;
        private const ushort VK_F23 = 0x86;
        private const ushort VK_F24 = 0x87;

        internal static readonly IntPtr SelfInjectedExtraInfo = new IntPtr(0x53465450); // "SFTP"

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
        private readonly object _watcherGate = new object();
        private ManagementEventWatcher _lenovoKeyLockWatcher;
        private ManagementEventWatcher _lenovoUtilityWatcher;
        private bool _lastEnabled = true;
        private bool _lastSpiEnabled = true;
        private int _lastStateMask = -1;
        private bool? _lastGameZoneTpLocked;
        private bool _hasInitial;
        private bool _toggling;
        private int _disposedInt;
        private volatile bool _disposed;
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
                int mask;
                if (TryGetSpiTouchpadState(out present, out enabled, out mask))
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
            int mask;
            if (TryReadCurrentState(out initial, out mask))
            {
                _lastSpiEnabled = initial;
                _lastEnabled = initial;
                _lastStateMask = mask;
                _hasInitial = true;
            }

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();

            // Subscribe Lenovo WMI event watchers asynchronously so startup is instant
            Task.Run(() =>
            {
                if (_disposed) return;
                StartLenovoWmiWatchers();
            });
        }

        private void StartLenovoWmiWatchers()
        {
            // Lenovo LOQ / Legion laptops (e.g. LOQ 15IAX9 Fn+F8) toggle Touchpad Lock in the EC
            // and emit root\WMI LENOVO_GAMEZONE_KEYLOCK_STATUS_EVENT (bit 1 = Touchpad locked)
            // without changing Windows SPI_GETTOUCHPADPARAMETERS.
            if (_disposed) return;
            ManagementEventWatcher keyWatcher = null;
            try
            {
                var scope = new ManagementScope(@"\\.\root\WMI");
                var keyLockQuery = new WqlEventQuery("SELECT * FROM LENOVO_GAMEZONE_KEYLOCK_STATUS_EVENT");
                keyWatcher = new ManagementEventWatcher(scope, keyLockQuery);
                keyWatcher.EventArrived += OnLenovoKeyLockEventArrived;
                keyWatcher.Start();

                lock (_watcherGate)
                {
                    if (_disposed)
                    {
                        keyWatcher.EventArrived -= OnLenovoKeyLockEventArrived;
                        DisposeWatcher(ref keyWatcher);
                        return;
                    }
                    _lenovoKeyLockWatcher = keyWatcher;
                    keyWatcher = null;
                }
            }
            catch
            {
                DisposeWatcher(ref keyWatcher);
            }

            if (_disposed) return;
            ManagementEventWatcher utilWatcher = null;
            try
            {
                var scope = new ManagementScope(@"\\.\root\WMI");
                var utilQuery = new WqlEventQuery("SELECT * FROM LENOVO_UTILITY_EVENT");
                utilWatcher = new ManagementEventWatcher(scope, utilQuery);
                utilWatcher.EventArrived += OnLenovoUtilityEventArrived;
                utilWatcher.Start();

                lock (_watcherGate)
                {
                    if (_disposed)
                    {
                        utilWatcher.EventArrived -= OnLenovoUtilityEventArrived;
                        DisposeWatcher(ref utilWatcher);
                        return;
                    }
                    _lenovoUtilityWatcher = utilWatcher;
                    utilWatcher = null;
                }
            }
            catch
            {
                DisposeWatcher(ref utilWatcher);
            }
        }

        private void OnLenovoKeyLockEventArrived(object sender, EventArrivedEventArgs e)
        {
            if (_disposed) return;
            try
            {
                if (e == null || e.NewEvent == null) return;
                object raw = e.NewEvent.Properties["KeyLockState"].Value;
                if (raw == null) return;

                uint state = Convert.ToUInt32(raw);
                bool tpLocked = (state & 0x02u) != 0;
                bool winLocked = (state & 0x01u) != 0;

                // Ignore events where only WinKey lock (bit 0) changed while Touchpad lock (bit 1) stayed unchanged
                if (_lastGameZoneTpLocked.HasValue && _lastGameZoneTpLocked.Value == tpLocked)
                {
                    return;
                }

                bool firstEvent = !_lastGameZoneTpLocked.HasValue;
                _lastGameZoneTpLocked = tpLocked;
                if (firstEvent && !tpLocked && winLocked)
                {
                    return;
                }

                bool nowEnabled = _lastSpiEnabled && !tpLocked;
                var app = Application.Current;
                if (app != null)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ModernFlyouts.Core.NativeMethods.SuppressOemOsdWindows(true);
                        _lastEnabled = nowEnabled;
                        _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(600);
                        RaiseStateChanged(true);
                    }));
                }
            }
            catch { }
        }

        private void OnLenovoUtilityEventArrived(object sender, EventArrivedEventArgs e)
        {
            if (_disposed) return;
            try
            {
                var app = Application.Current;
                if (app != null)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_disposed) NotifyOemOsdDetected();
                    }));
                }
            }
            catch { }
        }

        private static void DisposeWatcher(ref ManagementEventWatcher watcher)
        {
            if (watcher == null) return;
            try { watcher.Stop(); } catch { }
            try { watcher.Dispose(); } catch { }
            watcher = null;
        }

        private static bool TryGetSpiTouchpadState(out bool present, out bool enabled, out int stateMask)
        {
            present = false;
            enabled = true;
            stateMask = 0;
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
                    // BitTouchpadEnabled (0x08) is Windows's master Touchpad On/Off state (even when an external mouse
                    // is connected with LeaveOnWithMouse=0). Track both bits in stateMask so any change triggers OSD.
                    enabled = swEnabled;
                    stateMask = (swEnabled ? 1 : 0) | (active ? 2 : 0);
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
            inp.U.ki.dwExtraInfo = SelfInjectedExtraInfo;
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
            int mask;
            return TryReadCurrentState(out enabled, out mask);
        }

        private static bool TryReadCurrentState(out bool enabled, out int stateMask)
        {
            bool present;
            if (TryGetSpiTouchpadState(out present, out enabled, out stateMask) && present)
            {
                return true;
            }
            bool ok = TryReadFallbackRegistryState(out enabled);
            stateMask = enabled ? 1 : 0;
            return ok;
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            PollImmediate();
        }

        public void PollImmediate()
        {
            if (_toggling) return;

            bool currentSpi;
            int mask;
            if (!TryReadCurrentState(out currentSpi, out mask)) return;

            if (!_hasInitial)
            {
                _lastSpiEnabled = currentSpi;
                _lastEnabled = currentSpi && !(_lastGameZoneTpLocked.HasValue && _lastGameZoneTpLocked.Value);
                _lastStateMask = mask;
                _hasInitial = true;
                return;
            }

            if (currentSpi != _lastSpiEnabled || (_lastStateMask >= 0 && mask != _lastStateMask))
            {
                _lastSpiEnabled = currentSpi;
                _lastStateMask = mask;
                _lastEnabled = currentSpi && !(_lastGameZoneTpLocked.HasValue && _lastGameZoneTpLocked.Value);
                bool trigger = DateTime.UtcNow > _suppressExternalUntil;
                RaiseStateChanged(trigger);
            }
        }

        public async void NotifyOemOsdDetected()
        {
            if (_disposed) return;
            try
            {
                await Task.Delay(50);
                if (_disposed) return;
                PollImmediate();
                await Task.Delay(140);
                if (_disposed) return;
                PollImmediate();
            }
            catch (Exception ex)
            {
                ModernFlyouts.Core.Logger.Warning("TouchpadModule.NotifyOemOsdDetected", ex);
            }
        }

        /// <summary>
        /// Invoked when an external hardware/OEM Touchpad key (Ctrl+Win+F24, F21, F22, F23) is detected
        /// in WH_KEYBOARD_LL. If Windows or the OEM utility already toggled SPI state, displays the OSD
        /// immediately; if Windows ignored a non-extended OEM SendInput chord, completes the toggle natively.
        /// </summary>
        public async Task HandleHardwareTouchpadKeyAsync(int vk)
        {
            if (_disposed || _toggling) return;
            _toggling = true;
            try
            {
                bool before;
                int beforeMask;
                if (TryReadCurrentState(out before, out beforeMask))
                {
                    _lastEnabled = before;
                    _lastStateMask = beforeMask;
                }

                _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(700);
                await Task.Delay(85);

                bool after;
                int afterMask;
                if (TryReadCurrentState(out after, out afterMask) && after != _lastSpiEnabled)
                {
                    _lastSpiEnabled = after;
                    _lastEnabled = after && !(_lastGameZoneTpLocked.HasValue && _lastGameZoneTpLocked.Value);
                    _lastStateMask = afterMask;
                    RaiseStateChanged(true);
                    return;
                }

                // Determine desired state for F22 (Enable), F23 (Disable), or F21/F24 (Toggle)
                bool desired = !_lastEnabled;
                if (vk == VK_F22) desired = true;
                else if (vk == VK_F23) desired = false;

                if (desired == _lastEnabled)
                {
                    // Already in requested explicit state (e.g. F22 when already ON) — still show OSD confirmation!
                    RaiseStateChanged(true);
                    return;
                }

                SendPrecisionTouchpadToggleChord();
                await Task.Delay(120);

                if (TryReadCurrentState(out after, out afterMask))
                {
                    _lastEnabled = after;
                    _lastStateMask = afterMask;
                }
                RaiseStateChanged(true);
            }
            finally
            {
                _toggling = false;
            }
        }

        public async Task ToggleAndNotifyAsync()
        {
            if (_disposed || _toggling) return;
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
                int afterMask;
                if (TryReadCurrentState(out after, out afterMask) && after != _lastSpiEnabled)
                {
                    _lastSpiEnabled = after;
                    _lastEnabled = after && !(_lastGameZoneTpLocked.HasValue && _lastGameZoneTpLocked.Value);
                    _lastStateMask = afterMask;
                    RaiseStateChanged(true);
                    return;
                }

                // 2. Secondary native fallback when external mouse is attached: SPI_SETTOUCHPADPARAMETERS LeaveOnWithMouse
                if (TrySetLeaveOnWithMouseFallback(desired) && TryReadCurrentState(out after, out afterMask))
                {
                    _lastEnabled = desired;
                    _lastStateMask = afterMask;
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
            if (System.Threading.Interlocked.Exchange(ref _disposedInt, 1) != 0)
            {
                return;
            }
            ManagementEventWatcher keyW;
            ManagementEventWatcher utilW;
            lock (_watcherGate)
            {
                _disposed = true;
                keyW = _lenovoKeyLockWatcher;
                _lenovoKeyLockWatcher = null;
                utilW = _lenovoUtilityWatcher;
                _lenovoUtilityWatcher = null;
            }
            _pollTimer.Stop();
            _pollTimer.Tick -= OnPollTick;
            if (keyW != null)
            {
                keyW.EventArrived -= OnLenovoKeyLockEventArrived;
                DisposeWatcher(ref keyW);
            }
            if (utilW != null)
            {
                utilW.EventArrived -= OnLenovoUtilityEventArrived;
                DisposeWatcher(ref utilW);
            }
            StateChanged = null;
        }
    }
}
