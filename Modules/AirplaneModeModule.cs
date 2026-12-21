using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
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
        private readonly List<Radio> _trackedRadios = new List<Radio>();
        private readonly HashSet<Radio> _activeBeforeAirplane = new HashSet<Radio>();
        private bool? _lastAirplaneState;
        private bool _toggling;
        private bool _disposed;

        public bool IsAirplaneModeOn
        {
            get { return _lastAirplaneState == true; }
        }

        public bool IsAvailable
        {
            get { return _trackedRadios.Count > 0; }
        }

        public event EventHandler<AirplaneModeEventArgs> StateChanged;

        public AirplaneModeModule()
        {
            var initTask = InitializeRadiosAsync();
        }

        private async Task InitializeRadiosAsync()
        {
            try
            {
                var radios = await WinRtBridge.ToTask(Radio.GetRadiosAsync()).ConfigureAwait(false);
                if (radios == null || _disposed) return;

                foreach (var radio in radios)
                {
                    if (radio.Kind == RadioKind.WiFi || radio.Kind == RadioKind.Bluetooth || radio.Kind == RadioKind.MobileBroadband)
                    {
                        _trackedRadios.Add(radio);
                        if (radio.State == RadioState.On)
                        {
                            _activeBeforeAirplane.Add(radio);
                        }
                        radio.StateChanged += OnRadioStateChanged;
                    }
                }

                _lastAirplaneState = EvaluateAirplaneState();
            }
            catch
            {
            }
        }

        private void OnRadioStateChanged(Radio sender, object args)
        {
            if (_disposed || _toggling) return;

            bool current = EvaluateAirplaneState();
            if (!current)
            {
                foreach (var r in _trackedRadios)
                {
                    if (r.State == RadioState.On) _activeBeforeAirplane.Add(r);
                }
            }

            if (_lastAirplaneState.HasValue && _lastAirplaneState.Value == current)
                return;

            bool shouldNotify = _lastAirplaneState.HasValue;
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

            if (_trackedRadios.Count == 0)
            {
                OpenAirplaneSettings();
                return;
            }

            _toggling = true;
            try
            {
                var access = await WinRtBridge.ToTask(Radio.RequestAccessAsync());
                if (access != RadioAccessStatus.Allowed)
                {
                    OpenAirplaneSettings();
                    return;
                }

                bool turnOnAirplane = !EvaluateAirplaneState();
                int changedCount = 0;

                if (turnOnAirplane)
                {
                    _activeBeforeAirplane.Clear();
                    foreach (var r in _trackedRadios)
                    {
                        if (r.State == RadioState.On)
                        {
                            _activeBeforeAirplane.Add(r);
                            var res = await WinRtBridge.ToTask(r.SetStateAsync(RadioState.Off));
                            if (res == RadioAccessStatus.Allowed) changedCount++;
                        }
                    }
                }
                else
                {
                    IEnumerable<Radio> toRestore = _activeBeforeAirplane.Count > 0
                        ? (IEnumerable<Radio>)_activeBeforeAirplane
                        : _trackedRadios;

                    foreach (var r in toRestore)
                    {
                        if (r.State != RadioState.On)
                        {
                            var res = await WinRtBridge.ToTask(r.SetStateAsync(RadioState.On));
                            if (res == RadioAccessStatus.Allowed) changedCount++;
                        }
                    }
                }

                bool newState = EvaluateAirplaneState();
                _lastAirplaneState = newState;

                if (changedCount == 0 && newState != turnOnAirplane)
                {
                    OpenAirplaneSettings();
                }

                RaiseStateChanged(newState);
            }
            catch
            {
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

        private bool EvaluateAirplaneState()
        {
            if (_trackedRadios.Count == 0) return false;
            foreach (var r in _trackedRadios)
            {
                if (r.State == RadioState.On)
                    return false;
            }
            return true;
        }

        public void Dispose()
        {
            _disposed = true;
            foreach (var r in _trackedRadios)
            {
                try { r.StateChanged -= OnRadioStateChanged; } catch { }
            }
            _trackedRadios.Clear();
            _activeBeforeAirplane.Clear();
        }
    }
}
