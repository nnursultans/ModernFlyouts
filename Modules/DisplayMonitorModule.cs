using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ModernFlyouts.Modules
{
    public enum DisplayProjectionMode
    {
        Internal = 1, // PC screen only
        Clone = 2,    // Duplicate
        Extend = 4,   // Extend
        External = 8  // Second screen only
    }

    public enum DisplayChangeKind
    {
        TopologyOrResolutionChanged,
        MonitorConnected,
        MonitorDisconnected
    }

    public sealed class DisplayMonitorEventArgs : EventArgs
    {
        public int MonitorCount { get; set; }
        public int PreviousCount { get; set; }
        public DisplayProjectionMode ProjectionMode { get; set; }
        public DisplayChangeKind ChangeKind { get; set; }
        public string Summary { get; set; }
        public bool TriggerFlyout { get; set; }
    }

    public sealed class DisplayMonitorModule : IDisposable
    {
        private const uint QDC_DATABASE_CURRENT = 0x00000004;
        private const uint SDC_APPLY = 0x00000080;
        private const int PathInfoStrideBytes = 72;
        private const int ModeInfoStrideBytes = 64;

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(
            uint flags,
            out uint numPathArrayElements,
            out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            IntPtr pathArray,
            ref uint numModeInfoArrayElements,
            IntPtr modeInfoArray,
            out uint currentTopologyId);

        [DllImport("user32.dll")]
        private static extern int SetDisplayConfig(
            uint numPathArrayElements,
            IntPtr pathArray,
            uint numModeInfoArrayElements,
            IntPtr modeInfoArray,
            uint flags);

        private readonly DispatcherTimer _debounceTimer;
        private int _lastMonitorCount;
        private DisplayProjectionMode _lastProjection;
        private string _lastSignature;
        private DateTime _suppressExternalUntil = DateTime.MinValue;
        private bool _disposed;

        public int MonitorCount
        {
            get
            {
                Screen[] all = Screen.AllScreens;
                return (all != null && all.Length > 0) ? all.Length : 1;
            }
        }

        public DisplayProjectionMode CurrentProjectionMode
        {
            get { return _lastProjection; }
        }

        public event EventHandler<DisplayMonitorEventArgs> DisplayChanged;

        public DisplayMonitorModule()
        {
            _lastMonitorCount = MonitorCount;
            _lastProjection = QueryCurrentTopology(_lastMonitorCount);
            _lastSignature = BuildDisplaySignature();

            _debounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(450)
            };
            _debounceTimer.Tick += OnDebounceTick;

            SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
        }

        private void OnSystemDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_disposed) return;
            var app = System.Windows.Application.Current;
            if (app != null)
            {
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed) return;
                    _debounceTimer.Stop();
                    _debounceTimer.Start();
                }));
            }
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            _debounceTimer.Stop();
            if (_disposed) return;

            int prevCount = _lastMonitorCount;
            int nowCount = MonitorCount;
            DisplayProjectionMode nowProj = QueryCurrentTopology(nowCount);
            string nowSig = BuildDisplaySignature();

            if (nowCount == prevCount && nowProj == _lastProjection && string.Equals(nowSig, _lastSignature, StringComparison.Ordinal))
                return;

            _lastMonitorCount = nowCount;
            _lastProjection = nowProj;
            _lastSignature = nowSig;

            DisplayChangeKind kind = DisplayChangeKind.TopologyOrResolutionChanged;
            if (nowCount > prevCount) kind = DisplayChangeKind.MonitorConnected;
            else if (nowCount < prevCount) kind = DisplayChangeKind.MonitorDisconnected;

            bool trigger = DateTime.UtcNow > _suppressExternalUntil;
            RaiseDisplayChanged(nowCount, prevCount, nowProj, kind, trigger);
        }

        public string GetMonitorsSummary()
        {
            try
            {
                Screen[] screens = Screen.AllScreens;
                if (screens == null || screens.Length == 0) return "1 Display";

                List<string> parts = new List<string>();
                for (int i = 0; i < screens.Length && i < 3; i++)
                {
                    var b = screens[i].Bounds;
                    parts.Add(b.Width + "\u00D7" + b.Height);
                }
                return string.Join("  +  ", parts.ToArray());
            }
            catch
            {
                return string.Empty;
            }
        }

        private string BuildDisplaySignature()
        {
            try
            {
                Screen[] screens = Screen.AllScreens;
                if (screens == null) return string.Empty;
                List<string> items = new List<string>();
                foreach (Screen s in screens)
                {
                    items.Add(s.DeviceName + ":" + s.Bounds.Width + "x" + s.Bounds.Height + "@" + s.Bounds.X + "," + s.Bounds.Y);
                }
                return string.Join("|", items.ToArray());
            }
            catch
            {
                return string.Empty;
            }
        }

        private static DisplayProjectionMode QueryCurrentTopology(int screenCount)
        {
            IntPtr pathPtr = IntPtr.Zero;
            IntPtr modePtr = IntPtr.Zero;
            try
            {
                uint numPaths;
                uint numModes;
                if (GetDisplayConfigBufferSizes(QDC_DATABASE_CURRENT, out numPaths, out numModes) == 0 && numPaths > 0)
                {
                    pathPtr = Marshal.AllocHGlobal((int)numPaths * PathInfoStrideBytes);
                    modePtr = Marshal.AllocHGlobal(Math.Max(1, (int)numModes) * ModeInfoStrideBytes);
                    uint topologyId;
                    if (QueryDisplayConfig(QDC_DATABASE_CURRENT, ref numPaths, pathPtr, ref numModes, modePtr, out topologyId) == 0)
                    {
                        if (topologyId == 1) return DisplayProjectionMode.Internal;
                        if (topologyId == 2) return DisplayProjectionMode.Clone;
                        if (topologyId == 4) return DisplayProjectionMode.Extend;
                        if (topologyId == 8) return DisplayProjectionMode.External;
                    }
                }
            }
            catch { }
            finally
            {
                if (pathPtr != IntPtr.Zero) Marshal.FreeHGlobal(pathPtr);
                if (modePtr != IntPtr.Zero) Marshal.FreeHGlobal(modePtr);
            }

            return screenCount > 1 ? DisplayProjectionMode.Extend : DisplayProjectionMode.Internal;
        }

        /// <summary>
        /// Applies the requested multi-monitor topology directly via Win32 SetDisplayConfig without
        /// ever spawning DisplaySwitch.exe (which pops open Windows 11's native Project Win+P flyout).
        /// Returns false when no external monitor is connected for multi-display modes.
        /// </summary>
        public bool SetProjectionMode(DisplayProjectionMode mode, bool triggerFlyout = true)
        {
            _suppressExternalUntil = DateTime.UtcNow.AddMilliseconds(900);
            uint topologyFlag = (uint)mode;
            int hr = -1;
            try
            {
                hr = SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_APPLY | topologyFlag);
            }
            catch { }

            int count = MonitorCount;
            if (hr != 0)
            {
                // No external monitor attached for Clone/Extend/External — keep actual kernel state
                // and report inside SwiftFlyouts without opening Windows's Project popup.
                DisplayProjectionMode actual = QueryCurrentTopology(count);
                _lastProjection = actual;
                _lastMonitorCount = count;
                _lastSignature = BuildDisplaySignature();
                if (triggerFlyout)
                {
                    string hint = (count < 2 && mode != DisplayProjectionMode.Internal)
                        ? ModernFlyouts.Core.LocalizationManager.Get("DisplayConnectSecondHint")
                        : GetMonitorsSummary();
                    var handler = DisplayChanged;
                    if (handler != null)
                    {
                        handler(this, new DisplayMonitorEventArgs
                        {
                            MonitorCount = count,
                            PreviousCount = count,
                            ProjectionMode = actual,
                            ChangeKind = DisplayChangeKind.TopologyOrResolutionChanged,
                            Summary = hint,
                            TriggerFlyout = true
                        });
                    }
                }
                return false;
            }

            _lastProjection = mode;
            RaiseDisplayChanged(count, _lastMonitorCount, mode, DisplayChangeKind.TopologyOrResolutionChanged, triggerFlyout);
            _lastMonitorCount = count;
            _lastSignature = BuildDisplaySignature();
            return true;
        }

        public static void OpenDisplaySettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:display")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        public void RefreshState()
        {
            int count = MonitorCount;
            _lastMonitorCount = count;
            _lastProjection = QueryCurrentTopology(count);
            _lastSignature = BuildDisplaySignature();
        }

        private void RaiseDisplayChanged(int count, int prevCount, DisplayProjectionMode mode, DisplayChangeKind kind, bool triggerFlyout)
        {
            var handler = DisplayChanged;
            if (handler != null)
            {
                handler(this, new DisplayMonitorEventArgs
                {
                    MonitorCount = count,
                    PreviousCount = prevCount,
                    ProjectionMode = mode,
                    ChangeKind = kind,
                    Summary = GetMonitorsSummary(),
                    TriggerFlyout = triggerFlyout
                });
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _debounceTimer.Stop();
            _debounceTimer.Tick -= OnDebounceTick;
            SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
        }
    }
}
