using System;
using System.Management;
using System.Threading.Tasks;
using System.Windows;

namespace ModernFlyouts.Modules
{
    public sealed class BrightnessEventArgs : EventArgs
    {
        public int BrightnessPercent { get; set; }
        public bool IsHardwareSupported { get; set; }
        public bool TriggerFlyout { get; set; }
    }

    public sealed class BrightnessModule : IDisposable
    {
        private ManagementEventWatcher _watcher;
        private int _currentPercent = 75;
        private bool _hardwareSupported;
        private volatile bool _disposed;
        private DateTime _suppressWatcherUntil = DateTime.MinValue;

        public int CurrentBrightness
        {
            get { return _currentPercent; }
        }

        public bool IsHardwareSupported
        {
            get { return _hardwareSupported; }
        }

        public event EventHandler<BrightnessEventArgs> BrightnessChanged;

        public BrightnessModule()
        {
            // Run WMI brightness probe & watcher off the UI thread so Windows autostart never blocks on WMI
            Task.Run(() =>
            {
                if (_disposed) return;
                ProbeInitialBrightness();
                if (_disposed) return;
                StartHardwareWatcher();
            });
        }

        private void ProbeInitialBrightness()
        {
            try
            {
                var scope = new ManagementScope(@"root\WMI");
                var query = new SelectQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness");
                using (var searcher = new ManagementObjectSearcher(scope, query))
                using (var collection = searcher.Get())
                {
                    foreach (ManagementObject obj in collection)
                    {
                        using (obj)
                        {
                            object val = obj["CurrentBrightness"];
                            if (val != null)
                            {
                                _currentPercent = Math.Max(0, Math.Min(100, Convert.ToInt32(val)));
                                _hardwareSupported = true;
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                _hardwareSupported = false;
            }
        }

        private void StartHardwareWatcher()
        {
            if (!_hardwareSupported) return;
            try
            {
                var scope = new ManagementScope(@"root\WMI");
                var eventQuery = new WqlEventQuery("SELECT * FROM WmiMonitorBrightnessEvent");
                _watcher = new ManagementEventWatcher(scope, eventQuery);
                _watcher.EventArrived += OnWmiBrightnessEvent;
                _watcher.Start();
            }
            catch
            {
                _watcher = null;
            }
        }

        private void OnWmiBrightnessEvent(object sender, EventArrivedEventArgs e)
        {
            try
            {
                if (e.NewEvent == null || e.NewEvent.Properties["Brightness"] == null) return;
                object raw = e.NewEvent.Properties["Brightness"].Value;
                if (raw == null) return;

                int pct = Math.Max(0, Math.Min(100, Convert.ToInt32(raw)));
                _currentPercent = pct;

                bool trigger = DateTime.UtcNow > _suppressWatcherUntil;
                NotifyOnUi(pct, trigger);
            }
            catch
            {
            }
        }

        public void SetBrightness(int percent, bool triggerFlyout = false)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            _currentPercent = clamped;

            if (_hardwareSupported)
            {
                try
                {
                    _suppressWatcherUntil = DateTime.UtcNow.AddMilliseconds(400);
                    var scope = new ManagementScope(@"root\WMI");
                    var query = new SelectQuery("SELECT * FROM WmiMonitorBrightnessMethods");
                    using (var searcher = new ManagementObjectSearcher(scope, query))
                    using (var results = searcher.Get())
                    {
                        foreach (ManagementObject obj in results)
                        {
                            using (obj)
                            {
                                obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)clamped });
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore WMI write failure
                }
            }

            if (triggerFlyout)
            {
                NotifyOnUi(clamped, true);
            }
        }

        private void NotifyOnUi(int percent, bool trigger)
        {
            if (Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var handler = BrightnessChanged;
                    if (handler != null)
                    {
                        handler(this, new BrightnessEventArgs
                        {
                            BrightnessPercent = percent,
                            IsHardwareSupported = _hardwareSupported,
                            TriggerFlyout = trigger
                        });
                    }
                }));
            }
        }

        public void Dispose()
        {
            _disposed = true;
            if (_watcher != null)
            {
                try
                {
                    _watcher.Stop();
                    _watcher.EventArrived -= OnWmiBrightnessEvent;
                    _watcher.Dispose();
                }
                catch { }
                _watcher = null;
            }
        }
    }
}
