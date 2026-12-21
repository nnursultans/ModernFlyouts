using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using ModernFlyouts.Core;

namespace ModernFlyouts.Modules
{
    public sealed class MicrophoneStateEventArgs : EventArgs
    {
        public int VolumePercent { get; set; }
        public bool IsMuted { get; set; }
        public string DeviceName { get; set; }
        public bool TriggerFlyout { get; set; }
    }

    public sealed class MicrophoneModule : IDisposable
    {
        private const int FlowCapture = 1; // eCapture
        private const int RoleConsole = 0;
        private const int RoleMultimedia = 1;
        private const int RoleCommunications = 2;

        private static readonly Guid ClsidDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IidDeviceEnumerator = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
        private static readonly Guid IidEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid SelfEventTag = new Guid("94A7C2D1-61E8-4B3A-9C45-2E8D1B5F7A90");
        private static readonly Guid FriendlyNameFmtId = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0");

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid FmtId;
            public uint Pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropVariantRaw
        {
            public ushort Vt;
            public ushort Reserved1;
            public ushort Reserved2;
            public ushort Reserved3;
            public IntPtr Data1;
            public IntPtr Data2;
        }

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid,
            IntPtr pUnkOuter,
            uint dwClsContext,
            ref Guid riid,
            out IntPtr ppv);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariantRaw pvar);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDefaultEndpointInvoker(IntPtr self, int flow, int role, out IntPtr endpoint);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ActivateEndpointInvoker(IntPtr self, ref Guid iid, uint clsCtx, IntPtr activationParams, out IntPtr iface);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int OpenPropertyStoreInvoker(IntPtr self, uint stgmAccess, out IntPtr propStore);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDeviceIdInvoker(IntPtr self, out IntPtr ppstrId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int PropStoreGetValueInvoker(IntPtr self, ref PropertyKey key, out PropVariantRaw pv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetScalarInvoker(IntPtr self, float level, ref Guid ctx);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetScalarInvoker(IntPtr self, out float level);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetMuteInvoker(IntPtr self, [MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid ctx);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetMuteInvoker(IntPtr self, [MarshalAs(UnmanagedType.Bool)] out bool muted);

        private IntPtr _endpointVolPtr = IntPtr.Zero;
        private GetScalarInvoker _getScalar;
        private GetMuteInvoker _getMute;
        private SetScalarInvoker _setScalar;
        private SetMuteInvoker _setMute;

        private readonly DispatcherTimer _syncTimer;
        private int _lastPercent = -1;
        private bool _lastMuted;
        private string _currentDeviceId = string.Empty;
        private string _currentDeviceName = string.Empty;
        private int _deviceProbeCounter;
        private DateTime _suppressExternalUntil = DateTime.MinValue;

        public int CurrentVolumePercent
        {
            get { return _lastPercent < 0 ? 100 : _lastPercent; }
        }

        public bool IsMuted
        {
            get { return _lastMuted; }
        }

        public bool IsMicrophoneActive
        {
            get { return IsAvailable && !_lastMuted; }
        }

        public string CurrentDeviceName
        {
            get
            {
                return string.IsNullOrWhiteSpace(_currentDeviceName)
                    ? LocalizationManager.Get("MicDefaultDevice")
                    : _currentDeviceName;
            }
        }

        public bool IsAvailable
        {
            get { return _endpointVolPtr != IntPtr.Zero; }
        }

        public event EventHandler<MicrophoneStateEventArgs> StateChanged;

        public MicrophoneModule()
        {
            ReconnectEndpoint();
            ReadHardwareState(out _lastPercent, out _lastMuted);

            _syncTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(220)
            };
            _syncTimer.Tick += OnSyncTick;
            _syncTimer.Start();
        }

        private void ReconnectEndpoint()
        {
            ClearEndpointDelegates();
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
                if (getDefault(enumerator, FlowCapture, RoleMultimedia, out device) != 0 || device == IntPtr.Zero)
                {
                    if (getDefault(enumerator, FlowCapture, RoleConsole, out device) != 0 || device == IntPtr.Zero)
                        return;
                }

                _currentDeviceId = ReadDeviceId(device);
                _currentDeviceName = ReadFriendlyDeviceName(device);

                var activate = GetSlot<ActivateEndpointInvoker>(device, 3);
                Guid iidVol = IidEndpointVolume;
                if (activate(device, ref iidVol, 23u, IntPtr.Zero, out _endpointVolPtr) != 0)
                {
                    _endpointVolPtr = IntPtr.Zero;
                }
                else if (_endpointVolPtr != IntPtr.Zero)
                {
                    _setScalar = GetSlot<SetScalarInvoker>(_endpointVolPtr, 7);
                    _getScalar = GetSlot<GetScalarInvoker>(_endpointVolPtr, 9);
                    _setMute = GetSlot<SetMuteInvoker>(_endpointVolPtr, 14);
                    _getMute = GetSlot<GetMuteInvoker>(_endpointVolPtr, 15);
                }
            }
            catch
            {
                ClearEndpointDelegates();
                ReleaseCom(ref _endpointVolPtr);
            }
            finally
            {
                ReleaseCom(ref device);
                ReleaseCom(ref enumerator);
            }
        }

        private void ClearEndpointDelegates()
        {
            _getScalar = null;
            _getMute = null;
            _setScalar = null;
            _setMute = null;
        }

        private void CheckDefaultDeviceChanged()
        {
            IntPtr enumerator = IntPtr.Zero;
            IntPtr device = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidDeviceEnumerator;
                Guid iidEnum = IidDeviceEnumerator;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 23u, ref iidEnum, out enumerator) != 0 || enumerator == IntPtr.Zero)
                    return;

                var getDefault = GetSlot<GetDefaultEndpointInvoker>(enumerator, 4);
                if (getDefault(enumerator, FlowCapture, RoleMultimedia, out device) != 0 || device == IntPtr.Zero)
                {
                    if (_endpointVolPtr != IntPtr.Zero)
                    {
                        ClearEndpointDelegates();
                        ReleaseCom(ref _endpointVolPtr);
                        _currentDeviceId = string.Empty;
                        _currentDeviceName = string.Empty;
                    }
                    return;
                }

                string devId = ReadDeviceId(device);
                if (!string.Equals(devId, _currentDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    ReleaseCom(ref device);
                    ReleaseCom(ref enumerator);
                    ReconnectEndpoint();
                }
            }
            catch { }
            finally
            {
                ReleaseCom(ref device);
                ReleaseCom(ref enumerator);
            }
        }

        private static string ReadDeviceId(IntPtr devicePtr)
        {
            try
            {
                var getId = GetSlot<GetDeviceIdInvoker>(devicePtr, 5);
                IntPtr strPtr;
                if (getId(devicePtr, out strPtr) == 0 && strPtr != IntPtr.Zero)
                {
                    try
                    {
                        return Marshal.PtrToStringUni(strPtr) ?? string.Empty;
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(strPtr);
                    }
                }
            }
            catch { }
            return string.Empty;
        }

        private static string ReadFriendlyDeviceName(IntPtr devicePtr)
        {
            IntPtr propStore = IntPtr.Zero;
            try
            {
                var openStore = GetSlot<OpenPropertyStoreInvoker>(devicePtr, 4);
                if (openStore(devicePtr, 0u, out propStore) != 0 || propStore == IntPtr.Zero)
                    return string.Empty;

                var getValue = GetSlot<PropStoreGetValueInvoker>(propStore, 5);
                var key = new PropertyKey { FmtId = FriendlyNameFmtId, Pid = 14 };
                PropVariantRaw pv;
                if (getValue(propStore, ref key, out pv) == 0)
                {
                    try
                    {
                        if (pv.Vt == 31 && pv.Data1 != IntPtr.Zero)
                        {
                            return Marshal.PtrToStringUni(pv.Data1) ?? string.Empty;
                        }
                    }
                    finally
                    {
                        PropVariantClear(ref pv);
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(ref propStore);
            }
            return string.Empty;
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
            percent = 100;
            muted = false;

            if (_endpointVolPtr == IntPtr.Zero)
            {
                ReconnectEndpoint();
                if (_endpointVolPtr == IntPtr.Zero) return false;
            }

            try
            {
                var getScalar = _getScalar ?? (_getScalar = GetSlot<GetScalarInvoker>(_endpointVolPtr, 9));
                var getMute = _getMute ?? (_getMute = GetSlot<GetMuteInvoker>(_endpointVolPtr, 15));

                float scalar;
                if (getScalar == null || getMute == null || getScalar(_endpointVolPtr, out scalar) != 0)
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
            _deviceProbeCounter++;
            if (_deviceProbeCounter >= 16)
            {
                _deviceProbeCounter = 0;
                CheckDefaultDeviceChanged();
            }

            int pct;
            bool muted;
            if (!ReadHardwareState(out pct, out muted)) return;

            if (pct != _lastPercent || muted != _lastMuted)
            {
                bool hadInitial = _lastPercent >= 0;
                bool muteChanged = muted != _lastMuted;
                _lastPercent = pct;
                _lastMuted = muted;

                // Trigger flyout automatically when hardware/Windows mic mute changes externally
                bool showFlyout = hadInitial && muteChanged && DateTime.UtcNow > _suppressExternalUntil;
                RaiseStateChanged(showFlyout);
            }
        }

        private void SyncCommunicationsEndpointMute(bool muted)
        {
            IntPtr enumerator = IntPtr.Zero;
            IntPtr commDev = IntPtr.Zero;
            IntPtr commVol = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidDeviceEnumerator;
                Guid iidEnum = IidDeviceEnumerator;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 23u, ref iidEnum, out enumerator) != 0 || enumerator == IntPtr.Zero)
                    return;

                var getDefault = GetSlot<GetDefaultEndpointInvoker>(enumerator, 4);
                if (getDefault(enumerator, FlowCapture, RoleCommunications, out commDev) != 0 || commDev == IntPtr.Zero)
                    return;

                string commId = ReadDeviceId(commDev);
                if (string.Equals(commId, _currentDeviceId, StringComparison.OrdinalIgnoreCase))
                    return;

                var activate = GetSlot<ActivateEndpointInvoker>(commDev, 3);
                Guid iidVol = IidEndpointVolume;
                if (activate(commDev, ref iidVol, 23u, IntPtr.Zero, out commVol) == 0 && commVol != IntPtr.Zero)
                {
                    var setMute = GetSlot<SetMuteInvoker>(commVol, 14);
                    Guid tag = SelfEventTag;
                    if (setMute != null) setMute(commVol, muted, ref tag);
                }
            }
            catch { }
            finally
            {
                ReleaseCom(ref commVol);
                ReleaseCom(ref commDev);
                ReleaseCom(ref enumerator);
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
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(400);
                }

                var setMute = _setMute ?? (_setMute = GetSlot<SetMuteInvoker>(_endpointVolPtr, 14));
                Guid tag = SelfEventTag;
                if (setMute == null || setMute(_endpointVolPtr, muted, ref tag) != 0)
                {
                    ReconnectEndpoint();
                    return;
                }
                _lastMuted = muted;
                SyncCommunicationsEndpointMute(muted);
            }
            catch
            {
                ReconnectEndpoint();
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
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(400);
                }

                var setScalar = _setScalar ?? (_setScalar = GetSlot<SetScalarInvoker>(_endpointVolPtr, 7));
                Guid tag = SelfEventTag;
                if (setScalar == null || setScalar(_endpointVolPtr, clamped / 100.0f, ref tag) != 0)
                {
                    ReconnectEndpoint();
                    return;
                }
                _lastPercent = clamped;

                if (clamped > 0 && _lastMuted)
                {
                    SetMuted(false, suppressFlyoutTrigger);
                }
                RaiseStateChanged(false);
            }
            catch
            {
                ReconnectEndpoint();
            }
        }

        public void StepVolume(int deltaPercent)
        {
            int pct;
            bool muted;
            if (ReadHardwareState(out pct, out muted))
            {
                _lastPercent = pct;
                _lastMuted = muted;
            }
            int next = Math.Max(0, Math.Min(100, CurrentVolumePercent + deltaPercent));
            SetVolumePercent(next, suppressFlyoutTrigger: true);
            RaiseStateChanged(true);
        }

        public void ToggleMuteAndNotifyFlyout()
        {
            int pct;
            bool muted;
            if (ReadHardwareState(out pct, out muted))
            {
                _lastPercent = pct;
                _lastMuted = muted;
            }
            if (!IsAvailable)
            {
                RaiseStateChanged(true);
                return;
            }

            SetMuted(!_lastMuted, suppressFlyoutTrigger: true);
            RaiseStateChanged(true);
        }

        private void RaiseStateChanged(bool triggerFlyout)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new MicrophoneStateEventArgs
                {
                    VolumePercent = CurrentVolumePercent,
                    IsMuted = _lastMuted,
                    DeviceName = CurrentDeviceName,
                    TriggerFlyout = triggerFlyout
                });
            }
        }

        public void Dispose()
        {
            _syncTimer.Stop();
            _syncTimer.Tick -= OnSyncTick;
            ClearEndpointDelegates();
            ReleaseCom(ref _endpointVolPtr);
        }
    }
}
