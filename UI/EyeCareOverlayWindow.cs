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
        private bool _active;
        private bool _allowClose;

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

                HwndSource src = HwndSource.FromHwnd(hwnd);
                if (src != null)
                {
                    src.AddHook(WndProc);
                }
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(NativeMethods.MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        public void SyncVirtualScreenBounds()
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = Math.Max(100, SystemParameters.VirtualScreenWidth);
            Height = Math.Max(100, SystemParameters.VirtualScreenHeight);
        }

        public void UpdateTintBrush()
        {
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
                    if (!_active && IsVisible) Hide();
                };
                _tintSurface.BeginAnimation(OpacityProperty, fadeOut);
            }
        }

        public void AllowClose()
        {
            _allowClose = true;
            try { Close(); } catch { }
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
