using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Windows.Devices.Radios;
using ModernFlyouts.Core;

namespace ModernFlyouts.Modules
{
    public sealed class AirplaneModeEventArgs : EventArgs
    {
        public bool IsEnabled { get; set; }
    }

    public sealed class AirplaneModeModule : IDisposable
    {
        // Native Windows Radio Management COM API (rmapi.dll / LocalServer32)
        private static readonly Guid ClsidRadioManagementApi = new Guid("581333F6-28DB-41BE-BC7A-FF201F12F3F6");
        private static readonly Guid IidRadioManager = new Guid("DB3AFBFB-08E6-46C6-AA70-BF9A34C30AB7");
        private const uint CLSCTX_LOCAL_SERVER = 0x4;
        private const uint CLSCTX_ALL = 0x17;

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid,
            IntPtr pUnkOuter,
            uint dwClsContext,
            ref Guid riid,
            out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetSystemRadioStateInvoker(IntPtr self, out int pbEnabled, out int param2, out int param3);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetSystemRadioStateInvoker(IntPtr self, int bEnabled);

        private readonly List<Radio> _trackedRadios = new List<Radio>();
        private readonly DispatcherTimer _pollTimer;
        private bool? _lastAirplaneState;
        private bool _toggling;
        private int _disposedInt;
        private volatile bool _disposed;
        private DateTime _suppressExternalUntil = DateTime.MinValue;

        public bool IsAirplaneModeOn
        {
            get { return _lastAirplaneState == true; }
        }

        public bool IsAvailable
        {
            get { return true; }
        }

        public event EventHandler<AirplaneModeEventArgs> StateChanged;

        public AirplaneModeModule()
        {
            bool initial;
            if (TryGetNativeAirplaneState(out initial))
            {
                _lastAirplaneState = initial;
            }

            var initTask = InitializeRadiosAsync();

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(550)
            };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();
        }

        private static bool TryGetNativeAirplaneState(out bool airplaneOn)
        {
            airplaneOn = false;
            IntPtr rm = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidRadioManagementApi;
                Guid iid = IidRadioManager;
                int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_LOCAL_SERVER, ref iid, out rm);
                if (hr != 0 || rm == IntPtr.Zero)
                {
                    hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref iid, out rm);
                }
                if (hr != 0 || rm == IntPtr.Zero) return false;

                IntPtr vtable = Marshal.ReadIntPtr(rm);
                IntPtr fnPtr = Marshal.ReadIntPtr(vtable, 5 * IntPtr.Size); // slot 5: GetSystemRadioState
                var getState = (GetSystemRadioStateInvoker)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(GetSystemRadioStateInvoker));

                int radiosEnabled, p2, p3;
                if (getState(rm, out radiosEnabled, out p2, out p3) == 0)
                {
                    // radiosEnabled == 0 means system-wide Airplane Mode is ON
                    airplaneOn = (radiosEnabled == 0);
                    return true;
                }
            }
            catch { }
            finally
            {
                if (rm != IntPtr.Zero)
                {
                    try { Marshal.Release(rm); } catch { }
                }
            }
            return false;
        }

        private static bool TrySetNativeAirplaneState(bool turnOnAirplane)
        {
            IntPtr rm = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidRadioManagementApi;
                Guid iid = IidRadioManager;
                int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_LOCAL_SERVER, ref iid, out rm);
                if (hr != 0 || rm == IntPtr.Zero)
                {
                    hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref iid, out rm);
                }
                if (hr != 0 || rm == IntPtr.Zero) return false;

                IntPtr vtable = Marshal.ReadIntPtr(rm);
                IntPtr fnPtr = Marshal.ReadIntPtr(vtable, 6 * IntPtr.Size); // slot 6: SetSystemRadioState
                var setState = (SetSystemRadioStateInvoker)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SetSystemRadioStateInvoker));

                // bEnabled: 0 = Airplane Mode ON (disable radios), 1 = Airplane Mode OFF (enable radios)
                int bEnabled = turnOnAirplane ? 0 : 1;
                return setState(rm, bEnabled) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (rm != IntPtr.Zero)
                {
                    try { Marshal.Release(rm); } catch { }
                }
            }
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (_disposed || _toggling) return;

            bool current;
            if (!TryGetNativeAirplaneState(out current)) return;

            if (!_lastAirplaneState.HasValue)
            {
                _lastAirplaneState = current;
                return;
            }

            if (_lastAirplaneState.Value != current)
            {
                _lastAirplaneState = current;
                if (DateTime.UtcNow > _suppressExternalUntil)
                {
                    RaiseStateChanged(current);
                }
            }
        }

        private readonly object _radiosGate = new object();

        private async Task InitializeRadiosAsync()
        {
            try
            {
                var radios = await WinRtBridge.ToTask(Radio.GetRadiosAsync()).ConfigureAwait(false);
                if (radios == null || _disposed) return;

                lock (_radiosGate)
                {
                    if (_disposed) return;
                    foreach (var radio in radios)
                    {
                        if (radio.Kind == RadioKind.WiFi || radio.Kind == RadioKind.Bluetooth || radio.Kind == RadioKind.MobileBroadband)
                        {
                            if (!_trackedRadios.Contains(radio))
                            {
                                _trackedRadios.Add(radio);
                                radio.StateChanged += OnRadioStateChanged;
                            }
                        }
                    }
                }

                if (!_lastAirplaneState.HasValue)
                {
                    _lastAirplaneState = EvaluateWinRtAirplaneState();
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Initializing WinRT radios failed", ex);
            }
        }

        private void OnRadioStateChanged(Radio sender, object args)
        {
            if (_disposed || _toggling) return;

            bool current;
            if (!TryGetNativeAirplaneState(out current))
            {
                current = EvaluateWinRtAirplaneState();
            }

            if (_lastAirplaneState.HasValue && _lastAirplaneState.Value == current)
                return;

            bool shouldNotify = _lastAirplaneState.HasValue && DateTime.UtcNow > _suppressExternalUntil;
            _lastAirplaneState = current;

            if (shouldNotify && Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    RaiseStateChanged(current);
                }));
            }
        }

        public async Task ToggleAirplaneModeAsync()
        {
            if (_toggling || _disposed) return;
            _toggling = true;
            try
            {
                bool currentOn;
                if (!TryGetNativeAirplaneState(out currentOn))
                {
                    currentOn = _lastAirplaneState == true;
                }

                bool desiredOn = !currentOn;
                _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(1200);

                // 1. Primary path: Native Windows IRadioManager::SetSystemRadioState (toggles real Windows Airplane Mode)
                bool ok = await Task.Run(() => TrySetNativeAirplaneState(desiredOn));
                if (ok)
                {
                    await Task.Delay(120);
                    bool verified;
                    _lastAirplaneState = TryGetNativeAirplaneState(out verified) ? verified : desiredOn;
                    RaiseStateChanged(_lastAirplaneState.Value);
                    return;
                }

                // 2. Secondary path: WinRT Radio.SetStateAsync on tracked radios
                Radio[] radioSnapshot;
                lock (_radiosGate)
                {
                    radioSnapshot = _trackedRadios.ToArray();
                }
                if (radioSnapshot.Length > 0)
                {
                    var access = await WinRtBridge.ToTask(Radio.RequestAccessAsync());
                    if (access == RadioAccessStatus.Allowed)
                    {
                        RadioState targetState = desiredOn ? RadioState.Off : RadioState.On;
                        foreach (var r in radioSnapshot)
                        {
                            try { await WinRtBridge.ToTask(r.SetStateAsync(targetState)); } catch { }
                        }
                        _lastAirplaneState = desiredOn;
                        RaiseStateChanged(desiredOn);
                        return;
                    }
                }

                OpenAirplaneSettings();
            }
            catch (Exception ex)
            {
                Logger.Warning("AirplaneModeModule.ToggleAirplaneModeAsync", ex);
                OpenAirplaneSettings();
            }
            finally
            {
                _toggling = false;
            }
        }

        public static void OpenAirplaneSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:network-airplanemode")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void RaiseStateChanged(bool isEnabled)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new AirplaneModeEventArgs { IsEnabled = isEnabled });
            }
        }

        private bool EvaluateWinRtAirplaneState()
        {
            lock (_radiosGate)
            {
                if (_trackedRadios.Count == 0) return false;
                foreach (var r in _trackedRadios)
                {
                    if (r.State == RadioState.On)
                        return false;
                }
                return true;
            }
        }

        public void Dispose()
        {
            if (System.Threading.Interlocked.Exchange(ref _disposedInt, 1) != 0)
            {
                return;
            }
            _disposed = true;
            _pollTimer.Stop();
            _pollTimer.Tick -= OnPollTick;
            lock (_radiosGate)
            {
                foreach (var r in _trackedRadios)
                {
                    try { r.StateChanged -= OnRadioStateChanged; } catch { }
                }
                _trackedRadios.Clear();
            }
            StateChanged = null;
        }
    }
}
