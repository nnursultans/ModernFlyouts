using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ModernFlyouts.Core;

namespace ModernFlyouts.UI
{
    /// <summary>
    /// Ultra-lightweight, 100% click-through (WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE)
    /// warm eye-comfort reading overlay that softens harsh white browser/document glare.
    /// </summary>
    public sealed class EyeCareOverlayWindow : Window
    {
        private const int WS_EX_LAYERED = 0x00080000;
        private readonly Border _tintSurface;
        private HwndSource _hwndSource;
        private bool _active;
        private bool _allowClose;
        private int _closedFlag;

        public bool IsHookInstalled
        {
            get { return _hwndSource != null && System.Threading.Interlocked.CompareExchange(ref _closedFlag, 0, 0) == 0; }
        }

        public bool IsWindowClosed
        {
            get { return System.Threading.Interlocked.CompareExchange(ref _closedFlag, 0, 0) != 0; }
        }

        public EyeCareOverlayWindow()
        {
            Title = "SwiftFlyouts EyeCare";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            IsHitTestVisible = false;

            _tintSurface = new Border
            {
                IsHitTestVisible = false,
                Opacity = 0.0
            };
            Content = _tintSurface;

            SyncVirtualScreenBounds();
            UpdateTintBrush();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
                exStyle |= WS_EX_LAYERED
                         | NativeMethods.WS_EX_TRANSPARENT
                         | NativeMethods.WS_EX_TOOLWINDOW
                         | NativeMethods.WS_EX_NOACTIVATE;
                NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

                _hwndSource = HwndSource.FromHwnd(hwnd);
                if (_hwndSource != null)
                {
                    _hwndSource.AddHook(WndProc);
                }
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (IsWindowClosed) return IntPtr.Zero;
            if (msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(NativeMethods.MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        public void SyncVirtualScreenBounds()
        {
            if (IsWindowClosed) return;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = Math.Max(100, SystemParameters.VirtualScreenWidth);
            Height = Math.Max(100, SystemParameters.VirtualScreenHeight);
        }

        public void UpdateTintBrush()
        {
            if (IsWindowClosed) return;
            var s = AppSettings.Current;
            int pct = Math.Max(5, Math.Min(55, s.EyeCareIntensityPercent));
            // Map 5..55% comfort intensity to gentle translucent alpha 7..68 so text stays razor-sharp
            byte alpha = (byte)Math.Max(7, Math.Min(68, (int)Math.Round(pct * 1.24)));

            Color baseTone;
            string tone = s.EyeCareTone ?? "Amber";
            if (string.Equals(tone, "Sage", StringComparison.OrdinalIgnoreCase))
            {
                baseTone = Color.FromRgb(164, 218, 178); // Soft soothing sage green
            }
            else if (string.Equals(tone, "Peach", StringComparison.OrdinalIgnoreCase))
            {
                baseTone = Color.FromRgb(255, 184, 150); // Warm evening peach
            }
            else
            {
                baseTone = Color.FromRgb(255, 182, 92); // Classic warm amber paper (anti-blue-light)
            }

            var brush = new SolidColorBrush(Color.FromArgb(alpha, baseTone.R, baseTone.G, baseTone.B));
            brush.Freeze();
            _tintSurface.Background = brush;
        }

        public void SetFilterActive(bool shouldShow)
        {
            if (IsWindowClosed) return;
            SyncVirtualScreenBounds();
            UpdateTintBrush();

            if (shouldShow)
            {
                if (!IsVisible) Show();
                if (!_active)
                {
                    _active = true;
                    _tintSurface.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(260)));
                }
            }
            else
            {
                if (!_active && !IsVisible) return;
                _active = false;
                var fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220));
                fadeOut.Completed += (s, e) =>
                {
                    if (!IsWindowClosed && !_active && IsVisible) Hide();
                };
                _tintSurface.BeginAnimation(OpacityProperty, fadeOut);
            }
        }

        public void AllowClose()
        {
            _allowClose = true;
            if (IsWindowClosed) return;
            try
            {
                Close();
            }
            catch { }
            finally
            {
                CleanupWindowHooks();
            }
        }

        private void CleanupWindowHooks()
        {
            if (System.Threading.Interlocked.Exchange(ref _closedFlag, 1) != 0)
            {
                return;
            }

            _active = false;
            try { _tintSurface.BeginAnimation(OpacityProperty, null); } catch { }

            HwndSource src = _hwndSource;
            _hwndSource = null;
            if (src != null)
            {
                try { src.RemoveHook(WndProc); } catch { }
                try { if (!src.IsDisposed) src.Dispose(); } catch { }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            CleanupWindowHooks();
            base.OnClosed(e);
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }
    }
}
