using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ModernFlyouts.Modules
{
    public sealed class AudioStateEventArgs : EventArgs
    {
        public int VolumePercent { get; set; }
        public bool IsMuted { get; set; }
        public bool TriggerFlyout { get; set; }
    }

    public sealed class AudioModule : IDisposable
    {
        private static readonly Guid ClsidDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IidDeviceEnumerator = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
        private static readonly Guid IidEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid SelfEventTag = new Guid("71F4A8E1-52B9-4D1C-8A17-9E2F4C1B6D03");

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid,
            IntPtr pUnkOuter,
            uint dwClsContext,
            ref Guid riid,
            out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDefaultEndpointInvoker(IntPtr self, int flow, int role, out IntPtr endpoint);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ActivateEndpointInvoker(IntPtr self, ref Guid iid, uint clsCtx, IntPtr activationParams, out IntPtr iface);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetScalarInvoker(IntPtr self, float level, ref Guid ctx);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetScalarInvoker(IntPtr self, out float level);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetMuteInvoker(IntPtr self, [MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid ctx);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetMuteInvoker(IntPtr self, [MarshalAs(UnmanagedType.Bool)] out bool muted);

        private IntPtr _endpointVolPtr = IntPtr.Zero;
        private readonly DispatcherTimer _syncTimer;
        private int _lastPercent = -1;
        private bool _lastMuted;
        private DateTime _suppressExternalUntil = DateTime.MinValue;

        public int CurrentVolumePercent
        {
            get { return _lastPercent < 0 ? 50 : _lastPercent; }
        }

        public bool IsMuted
        {
            get { return _lastMuted; }
        }

        public bool IsAvailable
        {
            get { return _endpointVolPtr != IntPtr.Zero; }
        }

        public event EventHandler<AudioStateEventArgs> StateChanged;

        public AudioModule()
        {
            ReconnectEndpoint();
            ReadHardwareState(out _lastPercent, out _lastMuted);

            _syncTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(180)
            };
            _syncTimer.Tick += OnSyncTick;
            _syncTimer.Start();
        }

        private void ReconnectEndpoint()
        {
            ReleaseCom(ref _endpointVolPtr);

            IntPtr enumerator = IntPtr.Zero;
            IntPtr device = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidDeviceEnumerator;
                Guid iidEnum = IidDeviceEnumerator;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 23u, ref iidEnum, out enumerator) != 0 || enumerator == IntPtr.Zero)
                    return;

                var getDefault = GetSlot<GetDefaultEndpointInvoker>(enumerator, 4);
                if (getDefault(enumerator, 0, 1, out device) != 0 || device == IntPtr.Zero)
                    return;

                var activate = GetSlot<ActivateEndpointInvoker>(device, 3);
                Guid iidVol = IidEndpointVolume;
                if (activate(device, ref iidVol, 23u, IntPtr.Zero, out _endpointVolPtr) != 0)
                {
                    _endpointVolPtr = IntPtr.Zero;
                }
            }
            catch
            {
                _endpointVolPtr = IntPtr.Zero;
            }
            finally
            {
                ReleaseCom(ref device);
                ReleaseCom(ref enumerator);
            }
        }

        private static T GetSlot<T>(IntPtr comObj, int slotIndex) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(comObj);
            IntPtr fnPtr = Marshal.ReadIntPtr(vtable, slotIndex * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(T)) as T;
        }

        private static void ReleaseCom(ref IntPtr ptr)
        {
            if (ptr != IntPtr.Zero)
            {
                try { Marshal.Release(ptr); } catch { }
                ptr = IntPtr.Zero;
            }
        }

        private bool ReadHardwareState(out int percent, out bool muted)
        {
            percent = 50;
            muted = false;

            if (_endpointVolPtr == IntPtr.Zero)
            {
                ReconnectEndpoint();
                if (_endpointVolPtr == IntPtr.Zero) return false;
            }

            try
            {
                var getScalar = GetSlot<GetScalarInvoker>(_endpointVolPtr, 9);
                var getMute = GetSlot<GetMuteInvoker>(_endpointVolPtr, 15);

                float scalar;
                if (getScalar(_endpointVolPtr, out scalar) != 0)
                {
                    ReconnectEndpoint();
                    return false;
                }

                bool isMuted;
                getMute(_endpointVolPtr, out isMuted);

                percent = Math.Max(0, Math.Min(100, (int)Math.Round(scalar * 100.0f)));
                muted = isMuted;
                return true;
            }
            catch
            {
                ReconnectEndpoint();
                return false;
            }
        }

        private void OnSyncTick(object sender, EventArgs e)
        {
            int pct;
            bool muted;
            if (!ReadHardwareState(out pct, out muted)) return;

            if (pct != _lastPercent || muted != _lastMuted)
            {
                bool hadInitial = _lastPercent >= 0;
                _lastPercent = pct;
                _lastMuted = muted;

                bool showFlyout = hadInitial && DateTime.UtcNow > _suppressExternalUntil;
                var handler = StateChanged;
                if (handler != null)
                {
                    handler(this, new AudioStateEventArgs
                    {
                        VolumePercent = pct,
                        IsMuted = muted,
                        TriggerFlyout = showFlyout
                    });
                }
            }
        }

        public void RefreshAndNotify(bool triggerFlyout)
        {
            int pct;
            bool muted;
            if (ReadHardwareState(out pct, out muted))
            {
                _lastPercent = pct;
                _lastMuted = muted;
            }

            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new AudioStateEventArgs
                {
                    VolumePercent = CurrentVolumePercent,
                    IsMuted = _lastMuted,
                    TriggerFlyout = triggerFlyout
                });
            }
        }

        public void SetVolumePercent(int percent, bool suppressFlyoutTrigger = true)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            if (_endpointVolPtr == IntPtr.Zero) ReconnectEndpoint();
            if (_endpointVolPtr == IntPtr.Zero) return;

            try
            {
                if (suppressFlyoutTrigger)
                {
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(350);
                }

                var setScalar = GetSlot<SetScalarInvoker>(_endpointVolPtr, 7);
                Guid tag = SelfEventTag;
                setScalar(_endpointVolPtr, clamped / 100.0f, ref tag);
                _lastPercent = clamped;

                if (clamped > 0 && _lastMuted)
                {
                    SetMuted(false, suppressFlyoutTrigger);
                }
            }
            catch
            {
                ReconnectEndpoint();
            }
        }

        public void SetMuted(bool muted, bool suppressFlyoutTrigger = true)
        {
            if (_endpointVolPtr == IntPtr.Zero) ReconnectEndpoint();
            if (_endpointVolPtr == IntPtr.Zero) return;

            try
            {
                if (suppressFlyoutTrigger)
                {
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(350);
                }

                var setMute = GetSlot<SetMuteInvoker>(_endpointVolPtr, 14);
                Guid tag = SelfEventTag;
                setMute(_endpointVolPtr, muted, ref tag);
                _lastMuted = muted;
            }
            catch
            {
                ReconnectEndpoint();
            }
        }

        public void ToggleMute()
        {
            SetMuted(!_lastMuted, suppressFlyoutTrigger: true);
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new AudioStateEventArgs
                {
                    VolumePercent = CurrentVolumePercent,
                    IsMuted = _lastMuted,
                    TriggerFlyout = false
                });
            }
        }

        public void Dispose()
        {
            _syncTimer.Stop();
            ReleaseCom(ref _endpointVolPtr);
        }
    }
}
