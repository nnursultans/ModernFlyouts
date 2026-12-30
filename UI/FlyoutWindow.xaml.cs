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
        private readonly AirplaneModeModule _airplane;
        private readonly MicrophoneModule _microphone;
        private readonly TouchpadModule _touchpad;
        private readonly DisplayMonitorModule _display;

        private readonly DispatcherTimer _hideTimer;
        private readonly DispatcherTimer _timelineTickTimer;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _updatingAudioUi;
        private bool _updatingBrightnessUi;
        private bool _updatingMicUi;
        private bool _updatingSeekUi;
        private bool _isUserSeeking;
        private int _dismissGeneration;
        private Action _statusPillToggleAction;

        // Custom non-activating drag state
        private bool _isDragging;
        private NativeMethods.POINT _dragStartCursor;
        private double _dragStartLeft;
        private double _dragStartTop;

        public event EventHandler OpenSettingsRequested;

        public FlyoutWindow(
            AudioModule audio,
            MediaModule media,
            BrightnessModule brightness,
            AirplaneModeModule airplane,
            MicrophoneModule microphone,
            TouchpadModule touchpad,
            DisplayMonitorModule display)
        {
            _audio = audio;
            _media = media;
            _brightness = brightness;
            _airplane = airplane;
            _microphone = microphone;
            _touchpad = touchpad;
            _display = display;

            InitializeComponent();

            _hideTimer = new DispatcherTimer();
            _hideTimer.Tick += OnHideTimerTick;

            _timelineTickTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            _timelineTickTimer.Tick += OnTimelineTick;

            AppSettings.SettingsChanged += OnSettingsChanged;
            ThemeManager.ThemeUpdated += OnThemeUpdated;
            LocalizationManager.LanguageChanged += OnLanguageChanged;
            DragBarArea.LostMouseCapture += OnDragBarLostMouseCapture;
            MediaSeekSlider.LostMouseCapture += OnSeekSliderLostMouseCapture;

            ApplyLocalizedTooltips();
            ApplyScaleFromSettings();
            RefreshQuickControlsState();
        }

        protected override void OnClosed(EventArgs e)
        {
            _hideTimer.Stop();
            _timelineTickTimer.Stop();
            AppSettings.SettingsChanged -= OnSettingsChanged;
            ThemeManager.ThemeUpdated -= OnThemeUpdated;
            LocalizationManager.LanguageChanged -= OnLanguageChanged;
            DragBarArea.LostMouseCapture -= OnDragBarLostMouseCapture;
            MediaSeekSlider.LostMouseCapture -= OnSeekSliderLostMouseCapture;
            base.OnClosed(e);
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

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ApplyLocalizedTooltips();
                UpdateAudioControls(_audio.CurrentVolumePercent, _audio.IsMuted);
                UpdateMicControls(_microphone.CurrentVolumePercent, _microphone.IsMuted);
                ApplyMediaSnapshot(_media.LatestSnapshot);
                RefreshQuickControlsState();
            }));
        }

        private void ApplyLocalizedTooltips()
        {
            DragBarArea.ToolTip = LocalizationManager.Get("DragTooltip");
            PinTopBarBtn.ToolTip = LocalizationManager.Get("PinTooltip");
            ResetPosBtn.ToolTip = LocalizationManager.Get("ResetPosTooltip");
            SettingsShortcutBtn.ToolTip = LocalizationManager.Get("SettingsTooltip");
            DismissBtn.ToolTip = LocalizationManager.Get("HideTooltip");
            MuteBtn.ToolTip = LocalizationManager.Get("MuteTooltip");
            ShuffleBtn.ToolTip = LocalizationManager.Get("ShuffleTooltip");
            PrevTrackBtn.ToolTip = LocalizationManager.Get("PrevTooltip");
            PlayPauseBtn.ToolTip = LocalizationManager.Get("PlayPauseTooltip");
            NextTrackBtn.ToolTip = LocalizationManager.Get("NextTooltip");
            RepeatBtn.ToolTip = LocalizationManager.Get("RepeatTooltip");
            PrevSessionBtn.ToolTip = LocalizationManager.Get("PrevSessionTooltip");
            NextSessionBtn.ToolTip = LocalizationManager.Get("NextSessionTooltip");
            BrightnessLabelText.Text = LocalizationManager.Get("BrightnessLabel");

            MicMuteBtn.ToolTip = LocalizationManager.Get("MicMuteTooltip");
            QuickMicLabel.Text = LocalizationManager.Get("QuickMic");
            QuickTouchpadLabel.Text = LocalizationManager.Get("QuickTouchpad");
            QuickAirplaneLabel.Text = LocalizationManager.Get("QuickAirplane");
            QuickDisplayLabel.Text = LocalizationManager.Get("QuickMonitors");
            QuickMicBtn.ToolTip = LocalizationManager.Get("MicModTitle");
            QuickTouchpadBtn.ToolTip = LocalizationManager.Get("TouchpadModTitle");
            QuickAirplaneBtn.ToolTip = LocalizationManager.Get("AirModTitle");
            QuickDisplayBtn.ToolTip = LocalizationManager.Get("DisplayModTitle");

            ProjInternalText.Text = LocalizationManager.Get("ProjInternal");
            ProjCloneText.Text = LocalizationManager.Get("ProjClone");
            ProjExtendText.Text = LocalizationManager.Get("ProjExtend");
            ProjExternalText.Text = LocalizationManager.Get("ProjExternal");
        }

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ApplyScaleFromSettings();
                RefreshBackdropAndTopBar();
                ApplyPositionFromSettings();
                if (AudioSection.Visibility == Visibility.Visible || MediaSection.Visibility == Visibility.Visible)
                {
                    QuickControlsSection.Visibility = AppSettings.Current.ShowQuickControlsInFlyout ? Visibility.Visible : Visibility.Collapsed;
                }
                RefreshQuickControlsState();
                if (AppSettings.Current.FlyoutsPaused && _isFlyoutVisible)
                {
                    HideAndStopTimers();
                }
            }));
        }

        private void OnThemeUpdated(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RefreshBackdropAndTopBar();
                RefreshQuickControlsState();
                if (DisplaySection.Visibility == Visibility.Visible)
                {
                    HighlightActiveProjectionButton(_display.CurrentProjectionMode);
                }
            }));
        }

        private void ApplyScaleFromSettings()
        {
            double scale = AppSettings.Current.FlyoutScale;
            FlyoutScaleTransform.ScaleX = scale;
            FlyoutScaleTransform.ScaleY = scale;
        }

        private void RefreshBackdropAndTopBar()
        {
            var settings = AppSettings.Current;
            bool rounded = settings.UseRoundedCorners();
            OuterSurface.CornerRadius = rounded ? new CornerRadius(8) : new CornerRadius(0);

            byte alpha = (byte)Math.Max(60, Math.Min(255, (int)Math.Round(settings.FlyoutOpacity * 255)));
            NativeMethods.ApplyWindowBackdrop(_hwnd, ThemeManager.IsDarkEffective, settings.UseAcrylicBlur, alpha, rounded, _isDragging);
            UpdateWin10WindowRegion();

            UpdateTopBarVisibility(IsMouseOver);
        }

        private void UpdateWin10WindowRegion()
        {
            if (_hwnd == IntPtr.Zero || NativeMethods.IsWindows11OrNewer) return;

            bool rounded = AppSettings.Current.UseRoundedCorners();
            if (!rounded)
            {
                NativeMethods.ApplyWindowCorners(_hwnd, false, 0, 0, 0);
                return;
            }

            double scaleX = 1.0;
            double scaleY = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                scaleX = source.CompositionTarget.TransformToDevice.M11;
                scaleY = source.CompositionTarget.TransformToDevice.M22;
            }

            int pxW = (int)Math.Round(ActualWidth * scaleX);
            int pxH = (int)Math.Round(ActualHeight * scaleY);
            int radiusPx = (int)Math.Round(8.0 * scaleX);
            if (pxW > 0 && pxH > 0)
            {
                NativeMethods.ApplyWindowCorners(_hwnd, true, pxW, pxH, radiusPx);
            }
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

        private void CollapseAllSections()
        {
            AudioSection.Visibility = Visibility.Collapsed;
            AudioMediaDivider.Visibility = Visibility.Collapsed;
            MediaSection.Visibility = Visibility.Collapsed;
            BrightnessSection.Visibility = Visibility.Collapsed;
            MicrophoneSection.Visibility = Visibility.Collapsed;
            DisplaySection.Visibility = Visibility.Collapsed;
            StatusIndicatorSection.Visibility = Visibility.Collapsed;
            QuickControlsSection.Visibility = Visibility.Collapsed;
            _statusPillToggleAction = null;
        }

        public void ShowAudioAndMediaFlyout(int volumePercent, bool isMuted, bool includeVolume = true, bool showQuickControls = true)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.AudioModuleEnabled) return;

            // Fast-path: if Audio flyout is already visible on screen, update volume in-place
            // without collapsing/rebuilding sections or triggering layout flicker on rapid key presses.
            if (_isFlyoutVisible && includeVolume && AudioSection.Visibility == Visibility.Visible)
            {
                _dismissGeneration++;
                DateTime nowUtc = DateTime.UtcNow;
                double msSinceLast = (nowUtc - _lastPresentUtc).TotalMilliseconds;
                _isRapidAdjusting = (msSinceLast >= 0 && msSinceLast <= 650);
                _lastPresentUtc = nowUtc;

                if (NativeMethods.SupportsSystemBackdrop && _hwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowCloaked(_hwnd, false);
                }
                OuterSurface.BeginAnimation(OpacityProperty, null);
                SlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
                OuterSurface.Opacity = 1.0;
                SlideTransform.Y = 0.0;
                UpdateAudioControls(volumePercent, isMuted);
                RestartHideTimer();
                return;
            }

            CollapseAllSections();

            if (includeVolume)
            {
                AudioSection.Visibility = Visibility.Visible;
                UpdateAudioControls(volumePercent, isMuted);
            }

            bool showMedia = settings.ShowMediaInAudioFlyout && (_media.LatestSnapshot.HasActiveSession || !includeVolume);
            if (showMedia)
            {
                ApplyMediaSnapshot(_media.LatestSnapshot);
                MediaSection.Visibility = Visibility.Visible;
                AudioMediaDivider.Visibility = includeVolume ? Visibility.Visible : Visibility.Collapsed;
                _timelineTickTimer.Start();
            }
            else
            {
                _timelineTickTimer.Stop();
            }

            if (showQuickControls && settings.ShowQuickControlsInFlyout)
            {
                RefreshQuickControlsState();
                QuickControlsSection.Visibility = Visibility.Visible;
            }

            PresentFlyout();
        }

        public void UpdateLiveMediaIfVisible(MediaSessionSnapshot snap)
        {
            ApplyMediaSnapshot(snap);
            if (!_isFlyoutVisible || AudioSection.Visibility != Visibility.Visible) return;

            bool showMedia = AppSettings.Current.ShowMediaInAudioFlyout && snap.HasActiveSession;
            MediaSection.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
            AudioMediaDivider.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
            if (showMedia) _timelineTickTimer.Start();
            else _timelineTickTimer.Stop();
        }

        public void ShowBrightnessFlyout(int brightnessPercent)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.BrightnessModuleEnabled) return;

            if (settings.HideDefaultWindowsOSD)
            {
                NativeMethods.SuppressLegacyNativeOsd(true);
            }

            _timelineTickTimer.Stop();
            CollapseAllSections();

            BrightnessSection.Visibility = Visibility.Visible;
            UpdateBrightnessControls(brightnessPercent);

            PresentFlyout();
        }

        public void ShowMicrophoneFlyout(int volumePercent, bool isMuted)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.MicrophoneModuleEnabled) return;

            _timelineTickTimer.Stop();
            CollapseAllSections();

            MicrophoneSection.Visibility = Visibility.Visible;
            UpdateMicControls(volumePercent, isMuted);
            if (settings.ShowQuickControlsInFlyout)
            {
                RefreshQuickControlsState();
                QuickControlsSection.Visibility = Visibility.Visible;
            }

            PresentFlyout();
        }

        public void ShowTouchpadFlyout(bool isEnabled)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.TouchpadModuleEnabled) return;

            ShowStatusFlyout(
                glyph: "\uEFA5",
                title: LocalizationManager.Get("TouchpadTitle"),
                subtitle: isEnabled ? LocalizationManager.Get("TouchpadOnSub") : LocalizationManager.Get("TouchpadOffSub"),
                isActive: isEnabled,
                pillText: isEnabled ? LocalizationManager.Get("PillOn") : LocalizationManager.Get("PillOff"),
                pillClickAction: () => { var t = _touchpad.ToggleAndNotifyAsync(); },
                includeQuickControls: true);
        }

        public void ShowDisplayFlyout(DisplayMonitorEventArgs args)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.DisplayModuleEnabled) return;

            string title = LocalizationManager.Get("DisplayTitle");
            if (args != null)
            {
                if (args.ChangeKind == DisplayChangeKind.MonitorConnected)
                    title = LocalizationManager.Get("DisplayConnectedTitle");
                else if (args.ChangeKind == DisplayChangeKind.MonitorDisconnected)
                    title = LocalizationManager.Get("DisplayDisconnectedTitle");
            }

            int count = args != null ? args.MonitorCount : _display.MonitorCount;
            string resSummary = (args != null && !string.IsNullOrEmpty(args.Summary)) ? args.Summary : _display.GetMonitorsSummary();
            DisplayProjectionMode mode = args != null ? args.ProjectionMode : _display.CurrentProjectionMode;

            ShowDisplayProjectionCard(title, count, resSummary, mode);
        }

        public void ShowDisplayProjectionFlyout()
        {
            if (AppSettings.Current.FlyoutsPaused) return;
            _display.RefreshState();
            ShowDisplayProjectionCard(
                LocalizationManager.Get("DisplayTitle"),
                _display.MonitorCount,
                _display.GetMonitorsSummary(),
                _display.CurrentProjectionMode);
        }

        public void HandleProjectHotkeyPress()
        {
            if (AppSettings.Current.FlyoutsPaused || !AppSettings.Current.DisplayModuleEnabled) return;

            // If Display Projection card is already visible and 2+ monitors are connected, cycle modes like Win+P
            if (_isFlyoutVisible && DisplaySection.Visibility == Visibility.Visible && _display.MonitorCount >= 2)
            {
                DisplayProjectionMode cur = _display.CurrentProjectionMode;
                DisplayProjectionMode next = DisplayProjectionMode.Internal;
                if (cur == DisplayProjectionMode.Internal) next = DisplayProjectionMode.Clone;
                else if (cur == DisplayProjectionMode.Clone) next = DisplayProjectionMode.Extend;
                else if (cur == DisplayProjectionMode.Extend) next = DisplayProjectionMode.External;
                else next = DisplayProjectionMode.Internal;

                _display.SetProjectionMode(next, triggerFlyout: true);
                return;
            }

            ShowDisplayProjectionFlyout();
        }

        private void ShowDisplayProjectionCard(string title, int count, string resSummary, DisplayProjectionMode mode)
        {
            _timelineTickTimer.Stop();
            CollapseAllSections();

            DisplayTitleText.Text = title;
            string countText = string.Format(LocalizationManager.Get("DisplayCountFmt"), count);
            string secondHint = LocalizationManager.Get("DisplayConnectSecondHint");
            if (string.Equals(resSummary, secondHint, StringComparison.Ordinal))
            {
                DisplaySummaryText.Text = resSummary;
            }
            else
            {
                DisplaySummaryText.Text = string.IsNullOrEmpty(resSummary) ? countText : (countText + "  \u00B7  " + resSummary);
            }
            HighlightActiveProjectionButton(mode);

            DisplaySection.Visibility = Visibility.Visible;
            if (AppSettings.Current.ShowQuickControlsInFlyout)
            {
                RefreshQuickControlsState();
                QuickControlsSection.Visibility = Visibility.Visible;
            }
            PresentFlyout();
        }

        public void ShowAirplaneFlyout(bool isEnabled)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.AirplaneModeModuleEnabled) return;

            ShowStatusFlyout(
                glyph: "\uE709",
                title: LocalizationManager.Get("AirplaneTitle"),
                subtitle: isEnabled ? LocalizationManager.Get("AirplaneOnSub") : LocalizationManager.Get("AirplaneOffSub"),
                isActive: isEnabled,
                pillText: isEnabled ? LocalizationManager.Get("PillOn") : LocalizationManager.Get("PillOff"),
                pillClickAction: () => { var t = _airplane.ToggleAirplaneModeAsync(); },
                includeQuickControls: true);
        }

        public void ShowLockKeyFlyout(LockKeyEventArgs args)
        {
            var settings = AppSettings.Current;
            if (settings.FlyoutsPaused || !settings.LockKeysModuleEnabled) return;

            string glyph = args.KeyKind == LockKeyKind.Insert ? "\uE765" : "\uE72E";
            string pill = args.KeyKind == LockKeyKind.Insert
                ? (args.IsActive ? LocalizationManager.Get("PillOvr") : LocalizationManager.Get("PillIns"))
                : (args.IsActive ? LocalizationManager.Get("PillOn") : LocalizationManager.Get("PillOff"));

            ShowStatusFlyout(glyph, args.Title, args.StatusText, args.IsActive, pill, null);
        }

        private void ShowStatusFlyout(string glyph, string title, string subtitle, bool isActive, string pillText, Action pillClickAction, bool includeQuickControls = false)
        {
            _timelineTickTimer.Stop();
            CollapseAllSections();
            _statusPillToggleAction = pillClickAction;
            StatusPillBtn.Cursor = pillClickAction != null ? Cursors.Hand : Cursors.Arrow;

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
            if (includeQuickControls && AppSettings.Current.ShowQuickControlsInFlyout)
            {
                RefreshQuickControlsState();
                QuickControlsSection.Visibility = Visibility.Visible;
            }
            PresentFlyout();
        }

        private DateTime _lastPresentUtc = DateTime.MinValue;
        private bool _isRapidAdjusting;
        private bool _isFlyoutVisible;

        public bool IsFlyoutVisible
        {
            get { return _isFlyoutVisible; }
        }

        private void PresentFlyout()
        {
            int gen = ++_dismissGeneration;
            DateTime nowUtc = DateTime.UtcNow;
            double msSinceLast = (nowUtc - _lastPresentUtc).TotalMilliseconds;
            _isRapidAdjusting = (msSinceLast >= 0 && msSinceLast <= 650);
            _lastPresentUtc = nowUtc;

            UpdateLayout();
            ApplyPositionFromSettings();

            bool wasHidden = !_isFlyoutVisible;
            _isFlyoutVisible = true;
            int configuredTimeout = Math.Max(100, Math.Min(10000, AppSettings.Current.HideTimeoutMs));
            bool animate = AppSettings.Current.EnableAnimations && configuredTimeout >= 200;
            bool win11Backdrop = NativeMethods.SupportsSystemBackdrop;

            OuterSurface.BeginAnimation(OpacityProperty, null);
            SlideTransform.BeginAnimation(TranslateTransform.YProperty, null);

            if (wasHidden)
            {
                bool fromBottom = AppSettings.Current.AlignmentPreset.StartsWith("Bottom", StringComparison.OrdinalIgnoreCase);
                OuterSurface.Opacity = win11Backdrop ? 1.0 : (animate ? 0.0 : 1.0);
                SlideTransform.Y = animate ? (fromBottom ? 8.0 : -8.0) : 0.0;

                if (win11Backdrop && _hwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowCloaked(_hwnd, true);
                    if (!base.IsVisible)
                    {
                        Show();
                    }
                    ApplyPositionFromSettings();
                    UpdateLayout();

                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                    {
                        if (gen != _dismissGeneration || !_isFlyoutVisible) return;
                        NativeMethods.SetWindowCloaked(_hwnd, false);
                        if (animate)
                        {
                            var slideIn = new DoubleAnimation(fromBottom ? 8.0 : -8.0, 0.0, TimeSpan.FromMilliseconds(130))
                            {
                                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                            };
                            SlideTransform.BeginAnimation(TranslateTransform.YProperty, slideIn);
                        }
                        else
                        {
                            SlideTransform.Y = 0.0;
                        }
                    }));
                }
                else
                {
                    Show();
                    ApplyPositionFromSettings();
                    if (animate)
                    {
                        var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140))
                        {
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                        };
                        var slideIn = new DoubleAnimation(fromBottom ? 8.0 : -8.0, 0.0, TimeSpan.FromMilliseconds(140))
                        {
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                        };
                        OuterSurface.BeginAnimation(OpacityProperty, fadeIn);
                        SlideTransform.BeginAnimation(TranslateTransform.YProperty, slideIn);
                    }
                }
            }
            else
            {
                if (win11Backdrop && _hwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowCloaked(_hwnd, false);
                }
                OuterSurface.Opacity = 1.0;
                SlideTransform.Y = 0.0;
            }

            RestartHideTimer();
        }

        private void RestartHideTimer()
        {
            _hideTimer.Stop();
            if (IsMouseOver || _isDragging || _isUserSeeking) return;

            int timeoutMs = Math.Max(100, Math.Min(10000, AppSettings.Current.HideTimeoutMs));
            // During rapid consecutive key presses (e.g. holding or tapping Volume Up/Down),
            // keep the flyout open across key-repeat gaps so it does not close and reopen repeatedly.
            if (_isRapidAdjusting && timeoutMs < 600)
            {
                timeoutMs = 600;
            }
            _hideTimer.Interval = TimeSpan.FromMilliseconds(timeoutMs);
            _hideTimer.Start();
        }

        private void OnHideTimerTick(object sender, EventArgs e)
        {
            _hideTimer.Stop();
            if (IsMouseOver || _isDragging || _isUserSeeking) return;

            if (LockKeysModule.IsVolumeKeyHeld)
            {
                RestartHideTimer();
                return;
            }

            _isRapidAdjusting = false;
            DismissWithAnimation();
        }

        private void HideAndStopTimers()
        {
            _isFlyoutVisible = false;
            _hideTimer.Stop();
            _timelineTickTimer.Stop();
            if (NativeMethods.SupportsSystemBackdrop && _hwnd != IntPtr.Zero)
            {
                // Keep the WPF D3D surface alive (cloaked & parked off-screen) instead of calling Hide(),
                // so Windows 11 DWM Acrylic NEVER flashes an empty gray box on rapid reopen!
                NativeMethods.SetWindowCloaked(_hwnd, true);
                Left = -32000;
                Top = -32000;
                return;
            }
            Hide();
        }

        public void DismissWithAnimation()
        {
            _hideTimer.Stop();
            if (!_isFlyoutVisible) return;

            int gen = ++_dismissGeneration;
            int configuredTimeout = Math.Max(100, Math.Min(10000, AppSettings.Current.HideTimeoutMs));
            if (!AppSettings.Current.EnableAnimations || configuredTimeout < 200)
            {
                HideAndStopTimers();
                return;
            }

            // On Windows 11 DWM Acrylic, fading OuterSurface.Opacity to 0 leaves a blank gray Acrylic box.
            // Use a quick slide-out and hide cleanly so no empty gray box ever appears.
            if (NativeMethods.SupportsSystemBackdrop)
            {
                bool fromBottom = AppSettings.Current.AlignmentPreset.StartsWith("Bottom", StringComparison.OrdinalIgnoreCase);
                var slideOut = new DoubleAnimation(SlideTransform.Y, fromBottom ? 6.0 : -6.0, TimeSpan.FromMilliseconds(85))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                slideOut.Completed += (s, args) =>
                {
                    if (gen == _dismissGeneration)
                    {
                        SlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
                        SlideTransform.Y = 0.0;
                        HideAndStopTimers();
                    }
                };
                SlideTransform.BeginAnimation(TranslateTransform.YProperty, slideOut);
                return;
            }

            var fadeOut = new DoubleAnimation(OuterSurface.Opacity, 0.0, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, args) =>
            {
                if (gen == _dismissGeneration && OuterSurface.Opacity <= 0.05)
                {
                    HideAndStopTimers();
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
                bool avail = _audio != null && _audio.IsAvailable;
                string devName = avail ? _audio.CurrentDeviceName : "No audio device";
                AudioDeviceNameText.Text = devName;
                AudioDeviceGlyphText.Text = avail ? ResolveDeviceGlyph(devName) : "\uE74F";
                VolumeSlider.IsEnabled = avail;
                MuteBtn.IsEnabled = avail;
                VolumeSlider.Value = avail ? percent : 0;
                VolumeSlider.Opacity = (!avail || isMuted) ? 0.45 : 1.0;
                VolumeValueText.Text = !avail ? "--" : (isMuted ? LocalizationManager.Get("MutedLabel") : percent.ToString());
                VolumeValueText.FontSize = (avail && isMuted) ? 11.5 : 14;
                VolumeGlyphText.Text = ResolveVolumeGlyph(avail ? percent : 0, !avail || isMuted);
                VolumeGlyphText.Foreground = (!avail || isMuted)
                    ? (Brush)Application.Current.Resources["MutedTextBrush"]
                    : (Brush)Application.Current.Resources["PrimaryTextBrush"];
            }
            finally
            {
                _updatingAudioUi = false;
            }
        }

        private static string ResolveDeviceGlyph(string deviceName)
        {
            if (!string.IsNullOrEmpty(deviceName))
            {
                string low = deviceName.ToLowerInvariant();
                if (low.Contains("headphone") || low.Contains("headset") || low.Contains("airpods") ||
                    low.Contains("buds") || low.Contains("ear") || low.Contains("наушник") || low.Contains("гарнитур"))
                {
                    return "\uE7F6"; // Headphones
                }
                if (low.Contains("hdmi") || low.Contains("monitor") || low.Contains("display") || low.Contains("tv"))
                {
                    return "\uE7F4"; // Display
                }
            }
            return "\uE767"; // Speakers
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
                MediaSourceBadge.Text = LocalizationManager.Get("MediaPlayer");
                SessionSwitcherPanel.Visibility = Visibility.Collapsed;
                if (SessionPillsPanel != null)
                {
                    SessionPillsPanel.Children.Clear();
                    SessionPillsPanel.Visibility = Visibility.Collapsed;
                }
                if (StopTrackBtn != null) StopTrackBtn.Visibility = Visibility.Collapsed;
                MediaTitleText.Text = LocalizationManager.Get("NoActiveMedia");
                MediaArtistText.Text = LocalizationManager.Get("NoActiveMediaSub");
                AlbumArtBorder.Visibility = Visibility.Collapsed;
                MediaFallbackIcon.Visibility = Visibility.Visible;
                MediaTimelineContainer.Visibility = Visibility.Collapsed;
                PlayPauseGlyph.Text = "\uE768";
                return;
            }

            MediaSourceBadge.Text = snap.SourceApp;
            if (snap.SessionCount > 1)
            {
                SessionIndexText.Text = (snap.ActiveSessionIndex + 1) + "/" + snap.SessionCount;
                SessionSwitcherPanel.Visibility = Visibility.Visible;
                RebuildSessionPills(snap);
            }
            else
            {
                SessionSwitcherPanel.Visibility = Visibility.Collapsed;
                if (SessionPillsPanel != null)
                {
                    SessionPillsPanel.Children.Clear();
                    SessionPillsPanel.Visibility = Visibility.Collapsed;
                }
            }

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
            AlbumArtBorder.Opacity = snap.IsPlaying ? 1.0 : 0.55;
            PlayPauseBtn.IsEnabled = snap.CanPlayPause;
            if (StopTrackBtn != null)
            {
                StopTrackBtn.Visibility = snap.CanStop ? Visibility.Visible : Visibility.Collapsed;
                StopTrackBtn.IsEnabled = snap.CanStop;
            }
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
                UpdateTimelineDisplay(snap);
                MediaSeekSlider.IsEnabled = snap.CanSeek;
                MediaTimelineContainer.Visibility = Visibility.Visible;
            }
            else
            {
                MediaTimelineContainer.Visibility = Visibility.Collapsed;
            }
        }

        private void OnTimelineTick(object sender, EventArgs e)
        {
            if (!_isFlyoutVisible || MediaSection.Visibility != Visibility.Visible || _isUserSeeking) return;
            var snap = _media.LatestSnapshot;
            if (snap != null && snap.HasActiveSession && snap.DurationSeconds > 1.0)
            {
                UpdateTimelineDisplay(snap);
            }
        }

        private void UpdateTimelineDisplay(MediaSessionSnapshot snap)
        {
            if (_isUserSeeking) return;
            _updatingSeekUi = true;
            try
            {
                double est = snap.GetEstimatedPositionSeconds();
                MediaSeekSlider.Maximum = snap.DurationSeconds;
                MediaSeekSlider.Value = est;
                MediaElapsedText.Text = FormatTime(est);
                MediaDurationText.Text = FormatTime(snap.DurationSeconds);
            }
            finally
            {
                _updatingSeekUi = false;
            }
        }

        private static string FormatTime(double totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            var ts = TimeSpan.FromSeconds(totalSeconds);
            if (ts.TotalHours >= 1.0)
            {
                return string.Format("{0}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            }
            return string.Format("{0}:{1:D2}", ts.Minutes, ts.Seconds);
        }

        public void UpdateMicControls(int percent, bool isMuted)
        {
            _updatingMicUi = true;
            try
            {
                bool avail = _microphone.IsAvailable;
                MicDeviceNameText.Text = avail ? _microphone.CurrentDeviceName : LocalizationManager.Get("MicUnavailable");
                string glyph = (!avail || isMuted || percent == 0) ? "\uEC54" : "\uE720";
                MicHeaderGlyphText.Text = glyph;
                MicGlyphText.Text = glyph;
                MicVolumeSlider.IsEnabled = avail;
                MicVolumeSlider.Value = percent;
                MicVolumeSlider.Opacity = (!avail || isMuted) ? 0.45 : 1.0;

                bool active = avail && !isMuted;
                MicVolumeValueText.Text = (!avail || isMuted) ? LocalizationManager.Get("MutedLabel") : percent.ToString();
                MicVolumeValueText.FontSize = (!avail || isMuted) ? 11.5 : 13.5;

                MicStatePillText.Text = active ? LocalizationManager.Get("PillOn") : LocalizationManager.Get("PillOff");
                MicStatePill.Background = active
                    ? (Brush)Application.Current.Resources["AccentBrush"]
                    : (Brush)Application.Current.Resources["SubtleHoverBrush"];
                MicStatePillText.Foreground = active
                    ? (Brush)Application.Current.Resources["OnAccentBrush"]
                    : (Brush)Application.Current.Resources["SecondaryTextBrush"];
                MicHeaderGlyphText.Foreground = active
                    ? (Brush)Application.Current.Resources["AccentBrush"]
                    : (Brush)Application.Current.Resources["MutedTextBrush"];
                MicGlyphText.Foreground = active
                    ? (Brush)Application.Current.Resources["PrimaryTextBrush"]
                    : (Brush)Application.Current.Resources["MutedTextBrush"];
            }
            finally
            {
                _updatingMicUi = false;
            }
        }

        public void RefreshQuickControlsState()
        {
            if (QuickMicBtn == null) return;

            bool micActive = _microphone != null && _microphone.IsMicrophoneActive;
            QuickMicGlyph.Text = micActive ? "\uE720" : "\uEC54";
            ApplyQuickTileVisual(QuickMicBtn, QuickMicGlyph, QuickMicLabel, micActive);

            bool showTpTile = DeviceDetector.ShouldShowTouchpadControls;
            QuickTouchpadBtn.Visibility = showTpTile ? Visibility.Visible : Visibility.Collapsed;
            if (QuickControlsGrid != null)
            {
                QuickControlsGrid.Columns = showTpTile ? 4 : 3;
            }

            bool tpActive = _touchpad != null && _touchpad.IsEnabled;
            ApplyQuickTileVisual(QuickTouchpadBtn, QuickTouchpadGlyph, QuickTouchpadLabel, tpActive);

            bool airActive = _airplane != null && _airplane.IsAirplaneModeOn;
            ApplyQuickTileVisual(QuickAirplaneBtn, QuickAirplaneGlyph, QuickAirplaneLabel, airActive);

            bool dispActive = (DisplaySection != null && DisplaySection.Visibility == Visibility.Visible)
                              || (_display != null && _display.MonitorCount > 1);
            ApplyQuickTileVisual(QuickDisplayBtn, QuickDisplayGlyph, QuickDisplayLabel, dispActive);
        }

        private static void ApplyQuickTileVisual(System.Windows.Controls.Button btn, System.Windows.Controls.TextBlock glyph, System.Windows.Controls.TextBlock label, bool active)
        {
            if (btn == null) return;
            Brush accent = (Brush)Application.Current.Resources["AccentBrush"];
            Brush accentSubtle = (Brush)Application.Current.Resources["AccentSubtleBrush"];
            Brush cardBg = (Brush)Application.Current.Resources["CardSurfaceBrush"];
            Brush cardBorder = (Brush)Application.Current.Resources["CardBorderBrush"];
            Brush primaryFg = (Brush)Application.Current.Resources["PrimaryTextBrush"];
            Brush secondaryFg = (Brush)Application.Current.Resources["SecondaryTextBrush"];

            btn.Background = active ? accentSubtle : cardBg;
            btn.BorderBrush = active ? accent : cardBorder;
            if (glyph != null) glyph.Foreground = active ? accent : secondaryFg;
            if (label != null) label.Foreground = active ? primaryFg : secondaryFg;
        }

        private void HighlightActiveProjectionButton(DisplayProjectionMode activeMode)
        {
            ApplyQuickTileVisual(ProjInternalBtn, ProjInternalGlyph, ProjInternalText, activeMode == DisplayProjectionMode.Internal);
            ApplyQuickTileVisual(ProjCloneBtn, ProjCloneGlyph, ProjCloneText, activeMode == DisplayProjectionMode.Clone);
            ApplyQuickTileVisual(ProjExtendBtn, ProjExtendGlyph, ProjExtendText, activeMode == DisplayProjectionMode.Extend);
            ApplyQuickTileVisual(ProjExternalBtn, ProjExternalGlyph, ProjExternalText, activeMode == DisplayProjectionMode.External);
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

        // --- Multi-Monitor Aware Positioning & Dragging ---

        private Rect ResolveTargetWorkAreaDips()
        {
            var screen = ResolveTargetScreen();
            if (screen == null) return SystemParameters.WorkArea;

            double scaleX = 1.0;
            double scaleY = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                scaleX = source.CompositionTarget.TransformToDevice.M11;
                scaleY = source.CompositionTarget.TransformToDevice.M22;
            }

            var wa = screen.WorkingArea;
            return new Rect(
                wa.Left / scaleX,
                wa.Top / scaleY,
                wa.Width / scaleX,
                wa.Height / scaleY);
        }

        private static System.Windows.Forms.Screen ResolveTargetScreen()
        {
            string target = AppSettings.Current.TargetMonitor;
            var all = System.Windows.Forms.Screen.AllScreens;
            if (all == null || all.Length == 0) return System.Windows.Forms.Screen.PrimaryScreen;

            if (string.Equals(target, "Cursor", StringComparison.OrdinalIgnoreCase))
            {
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    return System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
                }
            }
            else if (target != null && target.StartsWith("Screen:", StringComparison.OrdinalIgnoreCase))
            {
                int idx;
                if (int.TryParse(target.Substring(7), out idx) && idx >= 0 && idx < all.Length)
                {
                    return all[idx];
                }
            }

            return System.Windows.Forms.Screen.PrimaryScreen;
        }

        public void ApplyPositionFromSettings()
        {
            if (_isDragging) return;

            var settings = AppSettings.Current;
            Rect workArea = ResolveTargetWorkAreaDips();
            double w = ActualWidth > 10 ? ActualWidth : (360 * settings.FlyoutScale);
            double h = ActualHeight > 10 ? ActualHeight : (115 * settings.FlyoutScale);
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
                    {
                        double minLeft = SystemParameters.VirtualScreenLeft;
                        double minTop = SystemParameters.VirtualScreenTop;
                        double maxLeft = Math.Max(minLeft, minLeft + SystemParameters.VirtualScreenWidth - w);
                        double maxTop = Math.Max(minTop, minTop + SystemParameters.VirtualScreenHeight - h);
                        targetLeft = Math.Max(minLeft, Math.Min(maxLeft, settings.CustomLeft));
                        targetTop = Math.Max(minTop, Math.Min(maxTop, settings.CustomTop));
                        break;
                    }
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
            UpdateWin10WindowRegion();
            if (!_isDragging && (e.HeightChanged || e.WidthChanged))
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
            if (!NativeMethods.SupportsSystemBackdrop)
            {
                RefreshBackdropAndTopBar(); // Switch Win10 Acrylic to zero-lag BlurBehind while dragging
            }
            element.CaptureMouse();
            e.Handled = true;
        }

        private void OnDragBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                FinishDrag(sender as UIElement);
                return;
            }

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

            Left = Math.Round(_dragStartLeft + dx);
            Top = Math.Round(_dragStartTop + dy);
        }

        private void OnDragBarMouseUp(object sender, MouseButtonEventArgs e)
        {
            FinishDrag(sender as UIElement);
        }

        private void OnDragBarLostMouseCapture(object sender, MouseEventArgs e)
        {
            FinishDrag(sender as UIElement);
        }

        private void FinishDrag(UIElement el)
        {
            if (!_isDragging) return;
            _isDragging = false;
            if (el != null && el.IsMouseCaptured) el.ReleaseMouseCapture();

            AppSettings.Current.AlignmentPreset = "Custom";
            AppSettings.Current.CustomLeft = Left;
            AppSettings.Current.CustomTop = Top;
            AppSettings.Current.Save(notify: true);

            if (!NativeMethods.SupportsSystemBackdrop)
            {
                RefreshBackdropAndTopBar(); // Restore Win10 Acrylic after dragging finishes
            }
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
            int step = Math.Max(1, AppSettings.Current.VolumeWheelStep);
            int delta = e.Delta > 0 ? step : -step;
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

        private void OnSeekSliderMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isUserSeeking = true;
            _hideTimer.Stop();
        }

        private void OnSeekSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingSeekUi) return;
            MediaElapsedText.Text = FormatTime(e.NewValue);
        }

        private async void OnSeekSliderMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isUserSeeking) return;
            _isUserSeeking = false;
            double target = MediaSeekSlider.Value;
            await _media.SeekToSecondsAsync(target);
            RestartHideTimer();
        }

        private void OnSeekSliderLostMouseCapture(object sender, MouseEventArgs e)
        {
            if (!_isUserSeeking) return;
            _isUserSeeking = false;
            RestartHideTimer();
        }

        private async void OnPrevSessionClick(object sender, RoutedEventArgs e)
        {
            await _media.SwitchSessionAsync(-1);
        }

        private async void OnNextSessionClick(object sender, RoutedEventArgs e)
        {
            await _media.SwitchSessionAsync(1);
        }

        private async void OnPlayPauseClick(object sender, RoutedEventArgs e)
        {
            await _media.TogglePlayPauseAsync();
        }

        private async void OnStopTrackClick(object sender, RoutedEventArgs e)
        {
            await _media.StopAsync();
        }

        private void RebuildSessionPills(MediaSessionSnapshot snap)
        {
            if (SessionPillsPanel == null) return;
            SessionPillsPanel.Children.Clear();
            if (snap == null || snap.SessionNames == null || snap.SessionNames.Length <= 1)
            {
                SessionPillsPanel.Visibility = Visibility.Collapsed;
                return;
            }

            Brush accent = (Brush)Application.Current.Resources["AccentBrush"];
            Brush accentSubtle = (Brush)Application.Current.Resources["AccentSubtleBrush"];
            Brush cardBg = (Brush)Application.Current.Resources["CardSurfaceBrush"];
            Brush cardBorder = (Brush)Application.Current.Resources["CardBorderBrush"];
            Brush primaryFg = (Brush)Application.Current.Resources["PrimaryTextBrush"];
            Brush secondaryFg = (Brush)Application.Current.Resources["SecondaryTextBrush"];

            int maxPills = Math.Min(snap.SessionNames.Length, 5);
            for (int i = 0; i < maxPills; i++)
            {
                bool active = i == snap.ActiveSessionIndex;
                int capturedIdx = i;
                string label = string.IsNullOrWhiteSpace(snap.SessionNames[i]) ? ("#" + (i + 1)) : snap.SessionNames[i];
                if (label.Length > 14) label = label.Substring(0, 13) + "\u2026";

                var pillBtn = new System.Windows.Controls.Button
                {
                    Content = label,
                    FontSize = 10,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, 0, 4, 3),
                    Background = active ? accentSubtle : cardBg,
                    BorderBrush = active ? accent : cardBorder,
                    BorderThickness = new Thickness(1),
                    Foreground = active ? primaryFg : secondaryFg,
                    Cursor = Cursors.Hand,
                    Focusable = false
                };
                pillBtn.Click += async (s, args) =>
                {
                    try { await _media.SelectSessionAsync(capturedIdx); }
                    catch { }
                };
                SessionPillsPanel.Children.Add(pillBtn);
            }

            SessionPillsPanel.Visibility = Visibility.Visible;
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

        private void OnMicMuteButtonClick(object sender, RoutedEventArgs e)
        {
            if (!_microphone.IsAvailable) return;
            _microphone.SetMuted(!_microphone.IsMuted, suppressFlyoutTrigger: true);
            UpdateMicControls(_microphone.CurrentVolumePercent, _microphone.IsMuted);
            RefreshQuickControlsState();
        }

        private void OnMicSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingMicUi) return;
            int pct = (int)Math.Round(e.NewValue);
            _microphone.SetVolumePercent(pct, suppressFlyoutTrigger: true);
            UpdateMicControls(pct, _microphone.IsMuted);
            RefreshQuickControlsState();
        }

        private void OnMicSectionMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_microphone.IsAvailable) return;
            int step = Math.Max(1, AppSettings.Current.VolumeWheelStep);
            int delta = e.Delta > 0 ? step : -step;
            int next = Math.Max(0, Math.Min(100, _microphone.CurrentVolumePercent + delta));
            _microphone.SetVolumePercent(next, suppressFlyoutTrigger: true);
            UpdateMicControls(next, _microphone.IsMuted);
            RefreshQuickControlsState();
            e.Handled = true;
        }

        private void OnProjectionModeBtnClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as System.Windows.Controls.Button;
            if (btn == null || !(btn.Tag is string)) return;

            string tag = (string)btn.Tag;
            DisplayProjectionMode mode = DisplayProjectionMode.Extend;
            if (tag == "Internal") mode = DisplayProjectionMode.Internal;
            else if (tag == "Clone") mode = DisplayProjectionMode.Clone;
            else if (tag == "Extend") mode = DisplayProjectionMode.Extend;
            else if (tag == "External") mode = DisplayProjectionMode.External;

            bool applied = _display.SetProjectionMode(mode, triggerFlyout: false);
            if (applied)
            {
                string countText = string.Format(LocalizationManager.Get("DisplayCountFmt"), _display.MonitorCount);
                string resSummary = _display.GetMonitorsSummary();
                DisplaySummaryText.Text = string.IsNullOrEmpty(resSummary) ? countText : (countText + "  \u00B7  " + resSummary);
                HighlightActiveProjectionButton(mode);
            }
            else
            {
                DisplaySummaryText.Text = LocalizationManager.Get("DisplayConnectSecondHint");
                HighlightActiveProjectionButton(_display.CurrentProjectionMode);
            }
            RefreshQuickControlsState();
            RestartHideTimer();
        }

        private void OnStatusPillClick(object sender, RoutedEventArgs e)
        {
            var act = _statusPillToggleAction;
            if (act != null) act();
        }

        private void OnQuickMicClick(object sender, RoutedEventArgs e)
        {
            _microphone.ToggleMuteAndNotifyFlyout();
            RefreshQuickControlsState();
        }

        private void OnQuickMicRightClick(object sender, MouseButtonEventArgs e)
        {
            ShowMicrophoneFlyout(_microphone.CurrentVolumePercent, _microphone.IsMuted);
            e.Handled = true;
        }

        private async void OnQuickTouchpadClick(object sender, RoutedEventArgs e)
        {
            await _touchpad.ToggleAndNotifyAsync();
            RefreshQuickControlsState();
        }

        private async void OnQuickAirplaneClick(object sender, RoutedEventArgs e)
        {
            await _airplane.ToggleAirplaneModeAsync();
            RefreshQuickControlsState();
        }

        private void OnQuickDisplayClick(object sender, RoutedEventArgs e)
        {
            if (DisplaySection.Visibility == Visibility.Visible)
            {
                ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
            }
            else
            {
                ShowDisplayProjectionFlyout();
            }
        }
    }
}
