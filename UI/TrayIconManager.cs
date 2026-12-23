using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;

namespace ModernFlyouts.UI
{
    public sealed class TrayIconManager : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly NotifyIcon _notifyIcon;
        private readonly ToolStripMenuItem _showMenuItem;
        private readonly ToolStripMenuItem _settingsMenuItem;
        private readonly ToolStripMenuItem _micMenuItem;
        private readonly ToolStripMenuItem _touchpadMenuItem;
        private readonly ToolStripMenuItem _airplaneMenuItem;
        private readonly ToolStripMenuItem _displayMenuItem;
        private readonly ToolStripMenuItem _projInternalItem;
        private readonly ToolStripMenuItem _projCloneItem;
        private readonly ToolStripMenuItem _projExtendItem;
        private readonly ToolStripMenuItem _projExternalItem;
        private readonly ToolStripMenuItem _resetPosMenuItem;
        private readonly ToolStripMenuItem _pauseMenuItem;
        private readonly ToolStripMenuItem _exitMenuItem;
        private IntPtr _nativeIconHandle = IntPtr.Zero;

        public event EventHandler ShowFlyoutRequested;
        public event EventHandler OpenSettingsRequested;
        public event EventHandler ToggleMicRequested;
        public event EventHandler ToggleTouchpadRequested;
        public event EventHandler ToggleAirplaneRequested;
        public event EventHandler<DisplayProjectionMode> ProjectionModeRequested;
        public event EventHandler ExitRequested;
        public event EventHandler<ReleaseUpdateInfo> UpdateBalloonClicked;

        private ReleaseUpdateInfo _pendingUpdateInfo;

        public TrayIconManager()
        {
            var menu = new ContextMenuStrip();

            _showMenuItem = new ToolStripMenuItem();
            _showMenuItem.Click += (s, e) => { var h = ShowFlyoutRequested; if (h != null) h(this, EventArgs.Empty); };

            _settingsMenuItem = new ToolStripMenuItem();
            _settingsMenuItem.Font = new Font(_settingsMenuItem.Font, FontStyle.Bold);
            _settingsMenuItem.Click += (s, e) => { var h = OpenSettingsRequested; if (h != null) h(this, EventArgs.Empty); };

            _micMenuItem = new ToolStripMenuItem();
            _micMenuItem.Click += (s, e) => { var h = ToggleMicRequested; if (h != null) h(this, EventArgs.Empty); };

            _touchpadMenuItem = new ToolStripMenuItem();
            _touchpadMenuItem.Click += (s, e) => { var h = ToggleTouchpadRequested; if (h != null) h(this, EventArgs.Empty); };

            _airplaneMenuItem = new ToolStripMenuItem();
            _airplaneMenuItem.Click += (s, e) => { var h = ToggleAirplaneRequested; if (h != null) h(this, EventArgs.Empty); };

            _displayMenuItem = new ToolStripMenuItem();
            _projInternalItem = new ToolStripMenuItem();
            _projInternalItem.Click += (s, e) => { var h = ProjectionModeRequested; if (h != null) h(this, DisplayProjectionMode.Internal); };
            _projCloneItem = new ToolStripMenuItem();
            _projCloneItem.Click += (s, e) => { var h = ProjectionModeRequested; if (h != null) h(this, DisplayProjectionMode.Clone); };
            _projExtendItem = new ToolStripMenuItem();
            _projExtendItem.Click += (s, e) => { var h = ProjectionModeRequested; if (h != null) h(this, DisplayProjectionMode.Extend); };
            _projExternalItem = new ToolStripMenuItem();
            _projExternalItem.Click += (s, e) => { var h = ProjectionModeRequested; if (h != null) h(this, DisplayProjectionMode.External); };
            _displayMenuItem.DropDownItems.AddRange(new ToolStripItem[]
            {
                _projInternalItem,
                _projCloneItem,
                _projExtendItem,
                _projExternalItem
            });

            _resetPosMenuItem = new ToolStripMenuItem();
            _resetPosMenuItem.Click += (s, e) =>
            {
                AppSettings.Current.AlignmentPreset = "TopLeft";
                AppSettings.Current.Save(notify: true);
                var h = ShowFlyoutRequested;
                if (h != null) h(this, EventArgs.Empty);
            };

            _pauseMenuItem = new ToolStripMenuItem
            {
                Checked = AppSettings.Current.FlyoutsPaused
            };
            _pauseMenuItem.Click += (s, e) =>
            {
                AppSettings.Current.FlyoutsPaused = !AppSettings.Current.FlyoutsPaused;
                AppSettings.Current.Save(notify: true);
            };

            _exitMenuItem = new ToolStripMenuItem();
            _exitMenuItem.Click += (s, e) => { var h = ExitRequested; if (h != null) h(this, EventArgs.Empty); };

            menu.Items.Add(_showMenuItem);
            menu.Items.Add(_settingsMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_micMenuItem);
            menu.Items.Add(_touchpadMenuItem);
            menu.Items.Add(_airplaneMenuItem);
            menu.Items.Add(_displayMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_resetPosMenuItem);
            menu.Items.Add(_pauseMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_exitMenuItem);

            _notifyIcon = new NotifyIcon
            {
                Icon = BuildFluentTrayIcon(),
                Text = "SwiftFlyouts — Fluent OSD",
                ContextMenuStrip = menu,
                Visible = true
            };

            _notifyIcon.DoubleClick += (s, e) => { var h = OpenSettingsRequested; if (h != null) h(this, EventArgs.Empty); };
            _notifyIcon.BalloonTipClicked += (s, e) =>
            {
                var info = _pendingUpdateInfo;
                if (info != null)
                {
                    var h = UpdateBalloonClicked;
                    if (h != null) h(this, info);
                }
            };

            ApplyLocalization();
            AppSettings.SettingsChanged += OnSettingsChanged;
            LocalizationManager.LanguageChanged += OnLanguageChanged;
        }

        public void ShowUpdateBalloon(ReleaseUpdateInfo info)
        {
            if (info == null) return;
            _pendingUpdateInfo = info;
            try
            {
                string title = LocalizationManager.Get("UpdateBalloonTitle");
                string body = string.Format(LocalizationManager.Get("UpdateBalloonBodyFmt"), info.TagName);
                _notifyIcon.ShowBalloonTip(7000, title, body, ToolTipIcon.Info);
            }
            catch { }
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            ApplyLocalization();
        }

        public void UpdateHardwareStates(bool micActive, bool touchpadEnabled, bool airplaneOn, DisplayProjectionMode projMode)
        {
            _micMenuItem.Checked = micActive;
            _touchpadMenuItem.Visible = DeviceDetector.ShouldShowTouchpadControls;
            _touchpadMenuItem.Checked = touchpadEnabled;
            _airplaneMenuItem.Checked = airplaneOn;
            _projInternalItem.Checked = projMode == DisplayProjectionMode.Internal;
            _projCloneItem.Checked = projMode == DisplayProjectionMode.Clone;
            _projExtendItem.Checked = projMode == DisplayProjectionMode.Extend;
            _projExternalItem.Checked = projMode == DisplayProjectionMode.External;
        }

        private void ApplyLocalization()
        {
            _showMenuItem.Text = LocalizationManager.Get("TrayShow");
            _settingsMenuItem.Text = LocalizationManager.Get("TraySettings");
            _micMenuItem.Text = LocalizationManager.Get("TrayMic");
            _touchpadMenuItem.Text = LocalizationManager.Get("TrayTouchpad");
            _airplaneMenuItem.Text = LocalizationManager.Get("TrayAirplane");
            _displayMenuItem.Text = LocalizationManager.Get("TrayDisplay");
            _projInternalItem.Text = LocalizationManager.Get("ProjInternal");
            _projCloneItem.Text = LocalizationManager.Get("ProjClone");
            _projExtendItem.Text = LocalizationManager.Get("ProjExtend");
            _projExternalItem.Text = LocalizationManager.Get("ProjExternal");
            _resetPosMenuItem.Text = LocalizationManager.Get("TrayResetPos");
            _pauseMenuItem.Text = LocalizationManager.Get("TrayPause");
            _exitMenuItem.Text = LocalizationManager.Get("TrayExit");
        }

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            _pauseMenuItem.Checked = AppSettings.Current.FlyoutsPaused;
        }

        private Icon BuildFluentTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var bgPath = CreateRoundRect(2, 4, 28, 24, 7))
                using (var bgBrush = new LinearGradientBrush(
                    new Rectangle(0, 0, 32, 32),
                    Color.FromArgb(255, 0, 134, 218),
                    Color.FromArgb(255, 56, 189, 248),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                using (var trackPen = new Pen(Color.FromArgb(140, 255, 255, 255), 3.0f))
                using (var activePen = new Pen(Color.White, 3.0f))
                using (var knobBrush = new SolidBrush(Color.White))
                {
                    trackPen.StartCap = LineCap.Round;
                    trackPen.EndCap = LineCap.Round;
                    activePen.StartCap = LineCap.Round;
                    activePen.EndCap = LineCap.Round;

                    g.DrawLine(trackPen, 8, 16, 24, 16);
                    g.DrawLine(activePen, 8, 16, 19, 16);
                    g.FillEllipse(knobBrush, 15.5f, 12.5f, 7f, 7f);
                }

                _nativeIconHandle = bmp.GetHicon();
                return Icon.FromHandle(_nativeIconHandle);
            }
        }

        private static GraphicsPath CreateRoundRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2f;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Dispose()
        {
            AppSettings.SettingsChanged -= OnSettingsChanged;
            LocalizationManager.LanguageChanged -= OnLanguageChanged;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            if (_nativeIconHandle != IntPtr.Zero)
            {
                try { DestroyIcon(_nativeIconHandle); } catch { }
                _nativeIconHandle = IntPtr.Zero;
            }
        }
    }
}
