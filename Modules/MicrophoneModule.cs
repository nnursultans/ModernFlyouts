using System;
using System.Collections.Generic;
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
        private const uint DEVICE_STATE_ACTIVE = 0x00000001;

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
        private delegate int EnumAudioEndpointsInvoker(IntPtr self, int dataFlow, uint stateMask, out IntPtr ppDevices);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDefaultEndpointInvoker(IntPtr self, int flow, int role, out IntPtr endpoint);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CollectionGetCountInvoker(IntPtr self, out uint pcDevices);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CollectionItemInvoker(IntPtr self, uint nDevice, out IntPtr ppDevice);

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

        private sealed class CaptureTarget
        {
            public string Id;
            public string Name;
            public IntPtr VolPtr;
            public GetScalarInvoker GetScalar;
            public SetScalarInvoker SetScalar;
            public GetMuteInvoker GetMute;
            public SetMuteInvoker SetMute;
            public bool LastMuted;
            public bool IsPrimary;
        }

        private readonly List<CaptureTarget> _targets = new List<CaptureTarget>();
        private readonly DispatcherTimer _syncTimer;
        private int _lastPercent = -1;
        private bool _lastMuted;
        private string _primaryDeviceId = string.Empty;
        private string _primaryDeviceName = string.Empty;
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
                return string.IsNullOrWhiteSpace(_primaryDeviceName)
                    ? LocalizationManager.Get("MicDefaultDevice")
                    : _primaryDeviceName;
            }
        }

        public bool IsAvailable
        {
            get { return _targets.Count > 0; }
        }

        public event EventHandler<MicrophoneStateEventArgs> StateChanged;

        public MicrophoneModule()
        {
            RebuildTargets();
            ReadHardwareState(out _lastPercent, out _lastMuted);

            _syncTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _syncTimer.Tick += OnSyncTick;
            _syncTimer.Start();
        }

        private static bool IsLoopbackStereoMix(string friendlyName)
        {
            if (string.IsNullOrEmpty(friendlyName)) return false;
            string low = friendlyName.ToLowerInvariant();
            return low.Contains("stereo mix") || low.Contains("стерео микшер") || low.Contains("what u hear");
        }

        private void ClearTargets()
        {
            foreach (var t in _targets)
            {
                t.GetScalar = null;
                t.SetScalar = null;
                t.GetMute = null;
                t.SetMute = null;
                ReleaseCom(ref t.VolPtr);
            }
            _targets.Clear();
        }

        private void RebuildTargets()
        {
            ClearTargets();
            _primaryDeviceId = string.Empty;
            _primaryDeviceName = string.Empty;

            IntPtr enumerator = IntPtr.Zero;
            IntPtr defaultDev = IntPtr.Zero;
            IntPtr collection = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidDeviceEnumerator;
                Guid iidEnum = IidDeviceEnumerator;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 23u, ref iidEnum, out enumerator) != 0 || enumerator == IntPtr.Zero)
                    return;

                var getDefault = GetSlot<GetDefaultEndpointInvoker>(enumerator, 4);
                if (getDefault(enumerator, FlowCapture, RoleCommunications, out defaultDev) != 0 || defaultDev == IntPtr.Zero)
                {
                    if (getDefault(enumerator, FlowCapture, RoleMultimedia, out defaultDev) != 0 || defaultDev == IntPtr.Zero)
                    {
                        getDefault(enumerator, FlowCapture, RoleConsole, out defaultDev);
                    }
                }

                if (defaultDev != IntPtr.Zero)
                {
                    _primaryDeviceId = ReadDeviceId(defaultDev);
                    _primaryDeviceName = ReadFriendlyDeviceName(defaultDev);
                }

                // Enumerate ALL active capture endpoints so laptop hardware Mic Mute keys (e.g. Lenovo Fn+F4 on Realtek array
                // while USB-C headset mic is also connected) are both monitored and muted together!
                var enumEndpoints = GetSlot<EnumAudioEndpointsInvoker>(enumerator, 3);
                if (enumEndpoints(enumerator, FlowCapture, DEVICE_STATE_ACTIVE, out collection) == 0 && collection != IntPtr.Zero)
                {
                    var getCount = GetSlot<CollectionGetCountInvoker>(collection, 3);
                    var getItem = GetSlot<CollectionItemInvoker>(collection, 4);
                    uint count;
                    if (getCount(collection, out count) == 0)
                    {
                        for (uint i = 0; i < count; i++)
                        {
                            IntPtr dev = IntPtr.Zero;
                            try
                            {
                                if (getItem(collection, i, out dev) != 0 || dev == IntPtr.Zero) continue;
                                string id = ReadDeviceId(dev);
                                string name = ReadFriendlyDeviceName(dev);
                                bool isDef = !string.IsNullOrEmpty(_primaryDeviceId) &&
                                             string.Equals(id, _primaryDeviceId, StringComparison.OrdinalIgnoreCase);

                                if (!isDef && IsLoopbackStereoMix(name)) continue;

                                AddDeviceTarget(dev, id, name, isDef);
                            }
                            finally
                            {
                                ReleaseCom(ref dev);
                            }
                        }
                    }
                }

                if (_targets.Count == 0 && defaultDev != IntPtr.Zero)
                {
                    AddDeviceTarget(defaultDev, _primaryDeviceId, _primaryDeviceName, true);
                }

                if (string.IsNullOrEmpty(_primaryDeviceName) && _targets.Count > 0)
                {
                    _primaryDeviceId = _targets[0].Id;
                    _primaryDeviceName = _targets[0].Name;
                    _targets[0].IsPrimary = true;
                }
            }
            catch
            {
                ClearTargets();
            }
            finally
            {
                ReleaseCom(ref collection);
                ReleaseCom(ref defaultDev);
                ReleaseCom(ref enumerator);
            }
        }

        private void AddDeviceTarget(IntPtr dev, string id, string name, bool isPrimary)
        {
            IntPtr volPtr = IntPtr.Zero;
            try
            {
                var activate = GetSlot<ActivateEndpointInvoker>(dev, 3);
                Guid iidVol = IidEndpointVolume;
                if (activate(dev, ref iidVol, 23u, IntPtr.Zero, out volPtr) == 0 && volPtr != IntPtr.Zero)
                {
                    var getMute = GetSlot<GetMuteInvoker>(volPtr, 15);
                    bool muted = false;
                    if (getMute != null) getMute(volPtr, out muted);

                    var target = new CaptureTarget
                    {
                        Id = id,
                        Name = name,
                        VolPtr = volPtr,
                        SetScalar = GetSlot<SetScalarInvoker>(volPtr, 7),
                        GetScalar = GetSlot<GetScalarInvoker>(volPtr, 9),
                        SetMute = GetSlot<SetMuteInvoker>(volPtr, 14),
                        GetMute = getMute,
                        LastMuted = muted,
                        IsPrimary = isPrimary
                    };
                    _targets.Add(target);
                    volPtr = IntPtr.Zero; // owned by target
                }
            }
            catch
            {
                ReleaseCom(ref volPtr);
            }
        }

        private CaptureTarget GetPrimaryTarget()
        {
            foreach (var t in _targets)
            {
                if (t.IsPrimary) return t;
            }
            return _targets.Count > 0 ? _targets[0] : null;
        }

        private void CheckDeviceListChanged()
        {
            IntPtr enumerator = IntPtr.Zero;
            IntPtr defaultDev = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidDeviceEnumerator;
                Guid iidEnum = IidDeviceEnumerator;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 23u, ref iidEnum, out enumerator) != 0 || enumerator == IntPtr.Zero)
                    return;

                var getDefault = GetSlot<GetDefaultEndpointInvoker>(enumerator, 4);
                if (getDefault(enumerator, FlowCapture, RoleCommunications, out defaultDev) != 0 || defaultDev == IntPtr.Zero)
                {
                    getDefault(enumerator, FlowCapture, RoleMultimedia, out defaultDev);
                }

                string newId = defaultDev != IntPtr.Zero ? ReadDeviceId(defaultDev) : string.Empty;
                if (!string.Equals(newId, _primaryDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    ReleaseCom(ref defaultDev);
                    ReleaseCom(ref enumerator);
                    RebuildTargets();
                }
            }
            catch { }
            finally
            {
                ReleaseCom(ref defaultDev);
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

            if (_targets.Count == 0)
            {
                RebuildTargets();
                if (_targets.Count == 0) return false;
            }

            try
            {
                CaptureTarget primary = GetPrimaryTarget();
                if (primary == null || primary.VolPtr == IntPtr.Zero) return false;

                float scalar;
                if (primary.GetScalar == null || primary.GetScalar(primary.VolPtr, out scalar) != 0)
                {
                    RebuildTargets();
                    return false;
                }
                percent = Math.Max(0, Math.Min(100, (int)Math.Round(scalar * 100.0f)));

                // Check mute across all tracked microphones; if an OEM key (e.g. Lenovo Fn+F4) changed ANY mic's mute state,
                // sync and reflect that transition immediately!
                bool anyChangedToMute = false;
                bool anyChangedToUnmute = false;
                bool primaryMute = false;

                foreach (var t in _targets)
                {
                    if (t.VolPtr == IntPtr.Zero || t.GetMute == null) continue;
                    bool m;
                    if (t.GetMute(t.VolPtr, out m) == 0)
                    {
                        if (m != t.LastMuted)
                        {
                            t.LastMuted = m;
                            if (m) anyChangedToMute = true;
                            else anyChangedToUnmute = true;
                        }
                        if (t.IsPrimary) primaryMute = m;
                    }
                }

                if (anyChangedToMute)
                {
                    muted = true;
                    // Keep secondary/primary mics in sync when hardware key toggles one of them
                    if (DateTime.UtcNow > _suppressExternalUntil) ApplyMuteToAllTargets(true);
                }
                else if (anyChangedToUnmute)
                {
                    muted = false;
                    if (DateTime.UtcNow > _suppressExternalUntil) ApplyMuteToAllTargets(false);
                }
                else
                {
                    muted = primaryMute;
                }

                return true;
            }
            catch
            {
                RebuildTargets();
                return false;
            }
        }

        private void ApplyMuteToAllTargets(bool muted)
        {
            Guid tag = SelfEventTag;
            foreach (var t in _targets)
            {
                if (t.VolPtr == IntPtr.Zero || t.SetMute == null) continue;
                try
                {
                    if (t.SetMute(t.VolPtr, muted, ref tag) == 0)
                    {
                        t.LastMuted = muted;
                    }
                }
                catch { }
            }
        }

        private void OnSyncTick(object sender, EventArgs e)
        {
            _deviceProbeCounter++;
            if (_deviceProbeCounter >= 16)
            {
                _deviceProbeCounter = 0;
                CheckDeviceListChanged();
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

                bool showFlyout = hadInitial && muteChanged && DateTime.UtcNow > _suppressExternalUntil;
                RaiseStateChanged(showFlyout);
            }
        }

        public void SetMuted(bool muted, bool suppressFlyoutTrigger = true)
        {
            if (_targets.Count == 0) RebuildTargets();
            if (_targets.Count == 0) return;

            try
            {
                if (suppressFlyoutTrigger)
                {
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(450);
                }

                ApplyMuteToAllTargets(muted);
                _lastMuted = muted;
            }
            catch
            {
                RebuildTargets();
            }
        }

        public void SetVolumePercent(int percent, bool suppressFlyoutTrigger = true)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            if (_targets.Count == 0) RebuildTargets();
            CaptureTarget primary = GetPrimaryTarget();
            if (primary == null || primary.VolPtr == IntPtr.Zero) return;

            try
            {
                if (suppressFlyoutTrigger)
                {
                    _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(450);
                }

                Guid tag = SelfEventTag;
                if (primary.SetScalar == null || primary.SetScalar(primary.VolPtr, clamped / 100.0f, ref tag) != 0)
                {
                    RebuildTargets();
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
                RebuildTargets();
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
            ClearTargets();
        }
    }
}
