using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ModernFlyouts.Core;

namespace ModernFlyouts.UI
{
    public sealed class TrayIconManager : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly NotifyIcon _notifyIcon;
        private readonly ToolStripMenuItem _pauseMenuItem;
        private IntPtr _nativeIconHandle = IntPtr.Zero;

        public event EventHandler ShowFlyoutRequested;
        public event EventHandler OpenSettingsRequested;
        public event EventHandler ExitRequested;

        public TrayIconManager()
        {
            var menu = new ContextMenuStrip();

            var showItem = new ToolStripMenuItem("Показать панель звука");
            showItem.Click += (s, e) => { var h = ShowFlyoutRequested; if (h != null) h(this, EventArgs.Empty); };

            var settingsItem = new ToolStripMenuItem("Настройки...");
            settingsItem.Font = new Font(settingsItem.Font, FontStyle.Bold);
            settingsItem.Click += (s, e) => { var h = OpenSettingsRequested; if (h != null) h(this, EventArgs.Empty); };

            var resetPosItem = new ToolStripMenuItem("Сбросить позицию на экране");
            resetPosItem.Click += (s, e) =>
            {
                AppSettings.Current.AlignmentPreset = "TopLeft";
                AppSettings.Current.Save(notify: true);
                var h = ShowFlyoutRequested;
                if (h != null) h(this, EventArgs.Empty);
            };

            _pauseMenuItem = new ToolStripMenuItem("Приостановить индикаторы")
            {
                Checked = AppSettings.Current.FlyoutsPaused
            };
            _pauseMenuItem.Click += (s, e) =>
            {
                AppSettings.Current.FlyoutsPaused = !AppSettings.Current.FlyoutsPaused;
                AppSettings.Current.Save(notify: true);
            };

            var exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += (s, e) => { var h = ExitRequested; if (h != null) h(this, EventArgs.Empty); };

            menu.Items.Add(showItem);
            menu.Items.Add(settingsItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(resetPosItem);
            menu.Items.Add(_pauseMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon
            {
                Icon = BuildFluentTrayIcon(),
                Text = "ModernFlyouts — Fluent OSD",
                ContextMenuStrip = menu,
                Visible = true
            };

            _notifyIcon.DoubleClick += (s, e) => { var h = OpenSettingsRequested; if (h != null) h(this, EventArgs.Empty); };
            AppSettings.SettingsChanged += OnSettingsChanged;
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

                // Draw crisp white volume track & knob inside rounded Fluent card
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
