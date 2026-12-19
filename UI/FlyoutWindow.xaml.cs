using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;

namespace ModernFlyouts.UI
{
    public partial class FlyoutWindow : Window
    {
        private readonly AudioModule _audio;
        private readonly MediaModule _media;
        private readonly BrightnessModule _brightness;

        private readonly DispatcherTimer _hideTimer;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _updatingAudioUi;
        private bool _updatingBrightnessUi;

        // Custom non-activating drag state
        private bool _isDragging;
        private NativeMethods.POINT _dragStartCursor;
        private double _dragStartLeft;
        private double _dragStartTop;

        public event EventHandler OpenSettingsRequested;

        public FlyoutWindow(AudioModule audio, MediaModule media, BrightnessModule brightness)
        {
            _audio = audio;
            _media = media;
            _brightness = brightness;

            InitializeComponent();

            _hideTimer = new DispatcherTimer();
            _hideTimer.Tick += OnHideTimerTick;

            AppSettings.SettingsChanged += OnSettingsChanged;
            ThemeManager.ThemeUpdated += OnThemeUpdated;
        }

        public void EnsureHandleReady()
        {
            var helper = new WindowInteropHelper(this);
            _hwnd = helper.EnsureHandle();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;

            // Prevent Alt+Tab entry and prevent stealing focus from active apps/games
            long exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

            var source = HwndSource.FromHwnd(_hwnd);
            if (source != null)
            {
                if (source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                }
                source.AddHook(WndProc);
            }

            RefreshBackdropAndTopBar();
            ApplyPositionFromSettings();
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

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RefreshBackdropAndTopBar();
                ApplyPositionFromSettings();
                if (AppSettings.Current.FlyoutsPaused && IsVisible)
                {
                    Hide();
                }
            }));
        }

        private void OnThemeUpdated(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(RefreshBackdropAndTopBar));
        }

        private void RefreshBackdropAndTopBar()
        {
            var settings = AppSettings.Current;
            byte alpha = (byte)Math.Max(60, Math.Min(255, (int)Math.Round(settings.FlyoutOpacity * 255)));
            NativeMethods.ApplyWindowBackdrop(_hwnd, ThemeManager.IsDarkEffective, settings.UseAcrylicBlur, alpha);

            UpdateTopBarVisibility(IsMouseOver);
        }

        private void UpdateTopBarVisibility(bool hovering)
        {
            string mode = AppSettings.Current.TopBarMode;
            if (string.Equals(mode, "Always", StringComparison.OrdinalIgnoreCase))
            {
                TopBarGrid.Visibility = Visibility.Visible;
                PinTopBarGlyph.Foreground = (Brush)Application.Current.Resources["AccentBrush"];
            }
            else if (string.Equals(mode, "Hidden", StringComparison.OrdinalIgnoreCase))
            {
                TopBarGrid.Visibility = Visibility.Collapsed;
            }
            else
            {
                TopBarGrid.Visibility = hovering ? Visibility.Visible : Visibility.Collapsed;
                PinTopBarGlyph.Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"];
            }
        }

        // --- Display Triggers ---

        public void ShowAudioAndMediaFlyout(int volumePercent, bool isMuted, bool includeVolume = true)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.AudioModuleEnabled) return;

            if (settings.HideDefaultWindowsOSD)
            {
                NativeMethods.SuppressLegacyNativeOsd(true);
            }

            BrightnessSection.Visibility = Visibility.Collapsed;
            StatusIndicatorSection.Visibility = Visibility.Collapsed;

            if (includeVolume)
            {
                AudioSection.Visibility = Visibility.Visible;
                UpdateAudioControls(volumePercent, isMuted);
            }
            else
            {
                AudioSection.Visibility = Visibility.Collapsed;
            }

            bool showMedia = settings.ShowMediaInAudioFlyout && (_media.LatestSnapshot.HasActiveSession || !includeVolume);
            if (showMedia)
            {
                ApplyMediaSnapshot(_media.LatestSnapshot);
                MediaSection.Visibility = Visibility.Visible;
                AudioMediaDivider.Visibility = includeVolume ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                MediaSection.Visibility = Visibility.Collapsed;
                AudioMediaDivider.Visibility = Visibility.Collapsed;
            }

            PresentFlyout();
        }

        public void UpdateLiveMediaIfVisible(MediaSessionSnapshot snap)
        {
            ApplyMediaSnapshot(snap);
            if (!IsVisible || AudioSection.Visibility != Visibility.Visible) return;

            bool showMedia = AppSettings.Current.ShowMediaInAudioFlyout && snap.HasActiveSession;
            MediaSection.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
            AudioMediaDivider.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
        }

        public void ShowBrightnessFlyout(int brightnessPercent)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.BrightnessModuleEnabled) return;

            if (settings.HideDefaultWindowsOSD)
            {
                NativeMethods.SuppressLegacyNativeOsd(true);
            }

            AudioSection.Visibility = Visibility.Collapsed;
            AudioMediaDivider.Visibility = Visibility.Collapsed;
            MediaSection.Visibility = Visibility.Collapsed;
            StatusIndicatorSection.Visibility = Visibility.Collapsed;

            BrightnessSection.Visibility = Visibility.Visible;
            UpdateBrightnessControls(brightnessPercent);

            PresentFlyout();
        }

        public void ShowAirplaneFlyout(bool isEnabled)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.AirplaneModeModuleEnabled) return;

            ShowStatusFlyout(
                glyph: "\uE709",
                title: "Airplane Mode",
                subtitle: isEnabled ? "All wireless networks are turned off" : "Wireless networks are active",
                isActive: isEnabled,
                pillText: isEnabled ? "ON" : "OFF");
        }

        public void ShowLockKeyFlyout(LockKeyEventArgs args)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.LockKeysModuleEnabled) return;

            string glyph = args.KeyKind == LockKeyKind.Insert ? "\uE765" : "\uE72E";
            string pill = args.KeyKind == LockKeyKind.Insert
                ? (args.IsActive ? "OVR" : "INS")
                : (args.IsActive ? "ON" : "OFF");

            ShowStatusFlyout(glyph, args.Title, args.StatusText, args.IsActive, pill);
        }

        private void ShowStatusFlyout(string glyph, string title, string subtitle, bool isActive, string pillText)
        {
            AudioSection.Visibility = Visibility.Collapsed;
            AudioMediaDivider.Visibility = Visibility.Collapsed;
            MediaSection.Visibility = Visibility.Collapsed;
            BrightnessSection.Visibility = Visibility.Collapsed;

            StatusGlyphText.Text = glyph;
            StatusTitleText.Text = title;
            StatusSubtitleText.Text = subtitle;
            StatusPillLabel.Text = pillText;

            if (isActive)
            {
                StatusGlyphText.Foreground = (Brush)Application.Current.Resources["AccentBrush"];
                StatusStatePill.Background = (Brush)Application.Current.Resources["AccentBrush"];
                StatusPillLabel.Foreground = (Brush)Application.Current.Resources["OnAccentBrush"];
            }
            else
            {
                StatusGlyphText.Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"];
                StatusStatePill.Background = (Brush)Application.Current.Resources["SubtleHoverBrush"];
                StatusPillLabel.Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"];
            }

            StatusIndicatorSection.Visibility = Visibility.Visible;
            PresentFlyout();
        }

        private void PresentFlyout()
        {
            UpdateLayout();
            ApplyPositionFromSettings();

            bool wasHidden = !IsVisible;
            if (wasHidden)
            {
                OuterSurface.BeginAnimation(OpacityProperty, null);
                OuterSurface.Opacity = 0.0;
                Show();
                ApplyPositionFromSettings();

                var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                bool fromBottom = AppSettings.Current.AlignmentPreset.StartsWith("Bottom", StringComparison.OrdinalIgnoreCase);
                var slideIn = new DoubleAnimation(fromBottom ? 10.0 : -10.0, 0.0, TimeSpan.FromMilliseconds(170))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };

                OuterSurface.BeginAnimation(OpacityProperty, fadeIn);
                SlideTransform.BeginAnimation(TranslateTransform.YProperty, slideIn);
            }
            else
            {
                OuterSurface.BeginAnimation(OpacityProperty, null);
                OuterSurface.Opacity = 1.0;
            }

            RestartHideTimer();
        }

        private void RestartHideTimer()
        {
            _hideTimer.Stop();
            if (IsMouseOver || _isDragging) return;

            _hideTimer.Interval = TimeSpan.FromMilliseconds(AppSettings.Current.HideTimeoutMs);
            _hideTimer.Start();
        }

        private void OnHideTimerTick(object sender, EventArgs e)
        {
            _hideTimer.Stop();
            if (IsMouseOver || _isDragging) return;

            DismissWithAnimation();
        }

        public void DismissWithAnimation()
        {
            _hideTimer.Stop();
            if (!IsVisible) return;

            var fadeOut = new DoubleAnimation(OuterSurface.Opacity, 0.0, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, args) =>
            {
                if (OuterSurface.Opacity <= 0.05)
                {
                    Hide();
                }
            };
            OuterSurface.BeginAnimation(OpacityProperty, fadeOut);
        }

        // --- UI Updates ---

        public void UpdateAudioControls(int percent, bool isMuted)
        {
            _updatingAudioUi = true;
            try
            {
                VolumeSlider.Value = percent;
                VolumeValueText.Text = isMuted ? "Mute" : percent.ToString();
                VolumeValueText.FontSize = isMuted ? 12 : 14;
                VolumeGlyphText.Text = ResolveVolumeGlyph(percent, isMuted);
                VolumeGlyphText.Foreground = isMuted
                    ? (Brush)Application.Current.Resources["MutedTextBrush"]
                    : (Brush)Application.Current.Resources["PrimaryTextBrush"];
            }
            finally
            {
                _updatingAudioUi = false;
            }
        }

        private static string ResolveVolumeGlyph(int percent, bool isMuted)
        {
            if (isMuted || percent == 0) return "\uE74F";
            if (percent < 33) return "\uE993";
            if (percent < 66) return "\uE994";
            return "\uE995";
        }

        private void ApplyMediaSnapshot(MediaSessionSnapshot snap)
        {
            if (snap == null || !snap.HasActiveSession)
            {
                MediaSourceBadge.Text = "Media Player";
                MediaTitleText.Text = "No active media session";
                MediaArtistText.Text = "Play music or video to control it here";
                AlbumArtBorder.Visibility = Visibility.Collapsed;
                MediaFallbackIcon.Visibility = Visibility.Visible;
                MediaTimelineBar.Visibility = Visibility.Collapsed;
                PlayPauseGlyph.Text = "\uE768";
                return;
            }

            MediaSourceBadge.Text = snap.SourceApp;
            MediaTitleText.Text = snap.Title;
            MediaArtistText.Text = snap.Artist;

            if (snap.AlbumArt != null)
            {
                AlbumArtBrush.ImageSource = snap.AlbumArt;
                AlbumArtBorder.Visibility = Visibility.Visible;
                MediaFallbackIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                AlbumArtBorder.Visibility = Visibility.Collapsed;
                MediaFallbackIcon.Visibility = Visibility.Visible;
            }

            PlayPauseGlyph.Text = snap.IsPlaying ? "\uE769" : "\uE768";
            PlayPauseBtn.IsEnabled = snap.CanPlayPause;
            PrevTrackBtn.IsEnabled = snap.CanSkipPrevious;
            NextTrackBtn.IsEnabled = snap.CanSkipNext;

            ShuffleGlyph.Foreground = snap.IsShuffleActive
                ? (Brush)Application.Current.Resources["AccentBrush"]
                : (Brush)Application.Current.Resources["SecondaryTextBrush"];

            if (snap.RepeatMode == "Track")
            {
                RepeatGlyph.Text = "\uE8ED";
                RepeatGlyph.Foreground = (Brush)Application.Current.Resources["AccentBrush"];
            }
            else if (snap.RepeatMode == "List")
            {
                RepeatGlyph.Text = "\uE8EE";
                RepeatGlyph.Foreground = (Brush)Application.Current.Resources["AccentBrush"];
            }
            else
            {
                RepeatGlyph.Text = "\uE8EE";
                RepeatGlyph.Foreground = (Brush)Application.Current.Resources["SecondaryTextBrush"];
            }

            if (snap.DurationSeconds > 1.0)
            {
                MediaTimelineBar.Maximum = snap.DurationSeconds;
                MediaTimelineBar.Value = Math.Min(snap.DurationSeconds, snap.PositionSeconds);
                MediaTimelineBar.Visibility = Visibility.Visible;
            }
            else
            {
                MediaTimelineBar.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateBrightnessControls(int percent)
        {
            _updatingBrightnessUi = true;
            try
            {
                BrightnessSlider.Value = percent;
                BrightnessValueText.Text = percent.ToString();
            }
            finally
            {
                _updatingBrightnessUi = false;
            }
        }

        // --- Positioning & Dragging ---

        public void ApplyPositionFromSettings()
        {
            if (_isDragging) return;

            var settings = AppSettings.Current;
            Rect workArea = SystemParameters.WorkArea;
            double w = ActualWidth > 10 ? ActualWidth : Width;
            double h = ActualHeight > 10 ? ActualHeight : 110;
            const double margin = 24.0;

            double targetLeft;
            double targetTop;

            switch (settings.AlignmentPreset)
            {
                case "TopCenter":
                    targetLeft = workArea.Left + (workArea.Width - w) / 2.0;
                    targetTop = workArea.Top + margin;
                    break;
                case "TopRight":
                    targetLeft = workArea.Right - w - margin;
                    targetTop = workArea.Top + margin;
                    break;
                case "BottomLeft":
                    targetLeft = workArea.Left + margin;
                    targetTop = workArea.Bottom - h - margin;
                    break;
                case "BottomCenter":
                    targetLeft = workArea.Left + (workArea.Width - w) / 2.0;
                    targetTop = workArea.Bottom - h - margin;
                    break;
                case "BottomRight":
                    targetLeft = workArea.Right - w - margin;
                    targetTop = workArea.Bottom - h - margin;
                    break;
                case "Custom":
                    targetLeft = Math.Max(workArea.Left + 4, Math.Min(workArea.Right - w - 4, settings.CustomLeft));
                    targetTop = Math.Max(workArea.Top + 4, Math.Min(workArea.Bottom - h - 4, settings.CustomTop));
                    break;
                case "TopLeft":
                default:
                    targetLeft = workArea.Left + margin;
                    targetTop = workArea.Top + margin;
                    break;
            }

            Left = Math.Round(targetLeft);
            Top = Math.Round(targetTop);
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!_isDragging && e.HeightChanged)
            {
                ApplyPositionFromSettings();
            }
        }

        private void OnDragBarMouseDown(object sender, MouseButtonEventArgs e)
        {
            var element = sender as UIElement;
            if (element == null) return;

            NativeMethods.GetCursorPos(out _dragStartCursor);
            _dragStartLeft = Left;
            _dragStartTop = Top;
            _isDragging = true;
            _hideTimer.Stop();
            element.CaptureMouse();
            e.Handled = true;
        }

        private void OnDragBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            NativeMethods.POINT now;
            if (!NativeMethods.GetCursorPos(out now)) return;

            var source = PresentationSource.FromVisual(this);
            double scaleX = 1.0;
            double scaleY = 1.0;
            if (source != null && source.CompositionTarget != null)
            {
                scaleX = source.CompositionTarget.TransformToDevice.M11;
                scaleY = source.CompositionTarget.TransformToDevice.M22;
            }

            double dx = (now.X - _dragStartCursor.X) / scaleX;
            double dy = (now.Y - _dragStartCursor.Y) / scaleY;

            Rect workArea = SystemParameters.WorkArea;
            double w = ActualWidth > 10 ? ActualWidth : Width;
            double h = ActualHeight > 10 ? ActualHeight : 90;

            Left = Math.Max(workArea.Left + 4, Math.Min(workArea.Right - w - 4, _dragStartLeft + dx));
            Top = Math.Max(workArea.Top + 4, Math.Min(workArea.Bottom - h - 4, _dragStartTop + dy));
        }

        private void OnDragBarMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            var el = sender as UIElement;
            if (el != null) el.ReleaseMouseCapture();

            AppSettings.Current.AlignmentPreset = "Custom";
            AppSettings.Current.CustomLeft = Left;
            AppSettings.Current.CustomTop = Top;
            AppSettings.Current.Save(notify: true);

            RestartHideTimer();
        }

        // --- Interactive Events ---

        private void OnWindowMouseEnter(object sender, MouseEventArgs e)
        {
            _hideTimer.Stop();
            OuterSurface.BeginAnimation(OpacityProperty, null);
            OuterSurface.Opacity = 1.0;
            UpdateTopBarVisibility(hovering: true);
        }

        private void OnWindowMouseLeave(object sender, MouseEventArgs e)
        {
            UpdateTopBarVisibility(hovering: false);
            RestartHideTimer();
        }

        private void OnPinTopBarClick(object sender, RoutedEventArgs e)
        {
            bool currentlyPinned = string.Equals(AppSettings.Current.TopBarMode, "Always", StringComparison.OrdinalIgnoreCase);
            AppSettings.Current.TopBarMode = currentlyPinned ? "Hover" : "Always";
            AppSettings.Current.Save(notify: true);
        }

        private void OnResetPositionClick(object sender, RoutedEventArgs e)
        {
            if (AppSettings.Current.AlignmentPreset == "Custom")
            {
                AppSettings.Current.AlignmentPreset = "TopLeft";
                AppSettings.Current.Save(notify: true);
            }
            ApplyPositionFromSettings();
        }

        private void OnOpenSettingsClick(object sender, RoutedEventArgs e)
        {
            var handler = OpenSettingsRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void OnDismissClick(object sender, RoutedEventArgs e)
        {
            DismissWithAnimation();
        }

        private void OnMuteButtonClick(object sender, RoutedEventArgs e)
        {
            _audio.ToggleMute();
            UpdateAudioControls(_audio.CurrentVolumePercent, _audio.IsMuted);
        }

        private void OnVolumeSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingAudioUi) return;
            int pct = (int)Math.Round(e.NewValue);
            _audio.SetVolumePercent(pct, suppressFlyoutTrigger: true);
            UpdateAudioControls(pct, _audio.IsMuted);
        }

        private void OnAudioSectionMouseWheel(object sender, MouseWheelEventArgs e)
        {
            int delta = e.Delta > 0 ? 2 : -2;
            int next = Math.Max(0, Math.Min(100, _audio.CurrentVolumePercent + delta));
            _audio.SetVolumePercent(next, suppressFlyoutTrigger: true);
            UpdateAudioControls(next, _audio.IsMuted);
            e.Handled = true;
        }

        private void OnBrightnessSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingBrightnessUi) return;
            int pct = (int)Math.Round(e.NewValue);
            _brightness.SetBrightness(pct, triggerFlyout: false);
            BrightnessValueText.Text = pct.ToString();
        }

        private void OnBrightnessSectionMouseWheel(object sender, MouseWheelEventArgs e)
        {
            int delta = e.Delta > 0 ? 5 : -5;
            int next = Math.Max(0, Math.Min(100, _brightness.CurrentBrightness + delta));
            _brightness.SetBrightness(next, triggerFlyout: false);
            UpdateBrightnessControls(next);
            e.Handled = true;
        }

        private async void OnPlayPauseClick(object sender, RoutedEventArgs e)
        {
            await _media.TogglePlayPauseAsync();
        }

        private async void OnPrevTrackClick(object sender, RoutedEventArgs e)
        {
            await _media.SkipPreviousAsync();
        }

        private async void OnNextTrackClick(object sender, RoutedEventArgs e)
        {
            await _media.SkipNextAsync();
        }

        private async void OnShuffleClick(object sender, RoutedEventArgs e)
        {
            await _media.ToggleShuffleAsync();
        }

        private async void OnRepeatClick(object sender, RoutedEventArgs e)
        {
            await _media.CycleRepeatAsync();
        }
    }
}
