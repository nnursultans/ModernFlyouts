using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;

namespace ModernFlyouts.UI
{
    public partial class SettingsWindow : Window
    {
        private readonly FlyoutWindow _flyout;
        private readonly AudioModule _audio;
        private readonly BrightnessModule _brightness;
        private readonly AirplaneModeModule _airplane;
        private readonly MicrophoneModule _microphone;
        private readonly TouchpadModule _touchpad;
        private readonly DisplayMonitorModule _display;
        private readonly LockKeysModule _lockKeys;
        private readonly EyeCareModule _eyeCare;
        private CancellationTokenSource _googleAuthCts;
        private CancellationTokenSource _updateDownloadCts;

        private bool _loadingUi;
        private bool _allowClose;
        private bool _checkingUpdates;
        private bool _downloadingUpdate;
        private ReleaseUpdateInfo _availableUpdate;

        public event EventHandler UpdateInstallerLaunched;

        public SettingsWindow(
            FlyoutWindow flyout,
            AudioModule audio,
            BrightnessModule brightness,
            AirplaneModeModule airplane,
            MicrophoneModule microphone,
            TouchpadModule touchpad,
            DisplayMonitorModule display,
            LockKeysModule lockKeys,
            EyeCareModule eyeCare)
        {
            _flyout = flyout;
            _audio = audio;
            _brightness = brightness;
            _airplane = airplane;
            _microphone = microphone;
            _touchpad = touchpad;
            _display = display;
            _lockKeys = lockKeys;
            _eyeCare = eyeCare;

            InitializeComponent();
            if (NativeMethods.IsPackagedMsix)
            {
                BtnCheckUpdates.Visibility = Visibility.Collapsed;
            }
            ApplyVersionLabels();
            PopulateLanguageDropdown();
            ApplyLocalization();
            LoadValuesFromSettings();

            AppSettings.SettingsChanged += OnExternalSettingsChanged;
            ThemeManager.ThemeUpdated += OnThemeUpdated;
            LocalizationManager.LanguageChanged += OnLanguageChanged;
            GoogleAccountSync.SyncStateChanged += OnGoogleSyncStateChanged;
            _display.DisplayChanged += OnHardwareDisplayChanged;
            Loaded += (s, e) => HighlightActiveAccentSwatch(AppSettings.Current.AccentColorMode);
        }

        private void ApplyVersionLabels()
        {
            try
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                string verStr = string.Format("{0}.{1}.{2}", v.Major, v.Minor, v.Build);
                SidebarVersionText.Text = "v" + verStr;
                AboutVersionValueText.Text = verStr;
                AboutOsEnvText.Text = NativeMethods.GetOsDisplayLabel();
            }
            catch
            {
            }
        }

        public void NavigateTo(string pageName)
        {
            if (string.IsNullOrWhiteSpace(pageName)) return;
            string p = pageName.Trim().ToLowerInvariant();
            if (p == "appearance") NavAppearance.IsChecked = true;
            else if (p == "layout" || p == "position") NavLayout.IsChecked = true;
            else if (p == "modules") NavModules.IsChecked = true;
            else if (p == "general" || p == "preview") NavGeneral.IsChecked = true;
            else if (p == "about") NavAbout.IsChecked = true;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ApplyWindowTitleBarTheme();
        }

        private void ApplyWindowTitleBarTheme()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.ApplyDarkTitleBar(hwnd, ThemeManager.IsDarkEffective);
        }

        private void OnThemeUpdated(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(ApplyWindowTitleBarTheme));
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ApplyLocalization();
                LoadValuesFromSettings();
            }));
        }

        private void OnExternalSettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(LoadValuesFromSettings));
        }

        internal void AllowClose()
        {
            _allowClose = true;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            AppSettings.SettingsChanged -= OnExternalSettingsChanged;
            ThemeManager.ThemeUpdated -= OnThemeUpdated;
            LocalizationManager.LanguageChanged -= OnLanguageChanged;
            GoogleAccountSync.SyncStateChanged -= OnGoogleSyncStateChanged;
            _display.DisplayChanged -= OnHardwareDisplayChanged;
            if (_googleAuthCts != null) { try { _googleAuthCts.Cancel(); } catch { } }
            if (_updateDownloadCts != null) { try { _updateDownloadCts.Cancel(); } catch { } }
            base.OnClosed(e);
        }

        private void OnGoogleSyncStateChanged(object sender, EventArgs e)
        {
            RefreshGoogleSyncUi();
        }

        private void OnHardwareDisplayChanged(object sender, DisplayMonitorEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _loadingUi = true;
                try
                {
                    RebuildLocalizedDropdowns();
                    SelectComboByTag(MonitorCombo, AppSettings.Current.TargetMonitor);
                    RebuildVisualMonitorPicker();
                }
                finally
                {
                    _loadingUi = false;
                }
            }));
        }

        private void PopulateLanguageDropdown()
        {
            LanguageCombo.Items.Clear();
            foreach (var lang in LocalizationManager.SupportedLanguages)
            {
                LanguageCombo.Items.Add(new ComboBoxItem { Tag = lang.Code, Content = lang.NativeName });
            }
        }

        private void RebuildLocalizedDropdowns()
        {
            ThemeCombo.Items.Clear();
            ThemeCombo.Items.Add(new ComboBoxItem { Tag = "System", Content = LocalizationManager.Get("ThemeSystem") });
            ThemeCombo.Items.Add(new ComboBoxItem { Tag = "Dark", Content = LocalizationManager.Get("ThemeDark") });
            ThemeCombo.Items.Add(new ComboBoxItem { Tag = "Light", Content = LocalizationManager.Get("ThemeLight") });

            AccentCombo.Items.Clear();
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Windows", Content = LocalizationManager.Get("AccentWindows") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Blue", Content = LocalizationManager.Get("AccentBlue") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Emerald", Content = LocalizationManager.Get("AccentEmerald") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Violet", Content = LocalizationManager.Get("AccentViolet") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Rose", Content = LocalizationManager.Get("AccentRose") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Amber", Content = LocalizationManager.Get("AccentAmber") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Teal", Content = LocalizationManager.Get("AccentTeal") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Indigo", Content = LocalizationManager.Get("AccentIndigo") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Coral", Content = LocalizationManager.Get("AccentCoral") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "Silver", Content = LocalizationManager.Get("AccentSilver") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "GradientSunset", Content = LocalizationManager.Get("AccentGradSunset") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "GradientOcean", Content = LocalizationManager.Get("AccentGradOcean") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "GradientAurora", Content = LocalizationManager.Get("AccentGradAurora") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "GradientNeon", Content = LocalizationManager.Get("AccentGradNeon") });
            AccentCombo.Items.Add(new ComboBoxItem { Tag = "GradientGold", Content = LocalizationManager.Get("AccentGradGold") });

            TopBarCombo.Items.Clear();
            TopBarCombo.Items.Add(new ComboBoxItem { Tag = "Hover", Content = LocalizationManager.Get("TopBarHover") });
            TopBarCombo.Items.Add(new ComboBoxItem { Tag = "Always", Content = LocalizationManager.Get("TopBarAlways") });
            TopBarCombo.Items.Add(new ComboBoxItem { Tag = "Hidden", Content = LocalizationManager.Get("TopBarHidden") });

            CornerStyleCombo.Items.Clear();
            CornerStyleCombo.Items.Add(new ComboBoxItem { Tag = "Auto", Content = LocalizationManager.Get("CornerAuto") });
            CornerStyleCombo.Items.Add(new ComboBoxItem { Tag = "Rounded", Content = LocalizationManager.Get("CornerRounded") });
            CornerStyleCombo.Items.Add(new ComboBoxItem { Tag = "Sharp", Content = LocalizationManager.Get("CornerSharp") });

            EyeCareModeCombo.Items.Clear();
            EyeCareModeCombo.Items.Add(new ComboBoxItem { Tag = "Off", Content = LocalizationManager.Get("EyeModeOff") });
            EyeCareModeCombo.Items.Add(new ComboBoxItem { Tag = "Browser", Content = LocalizationManager.Get("EyeModeBrowser") });
            EyeCareModeCombo.Items.Add(new ComboBoxItem { Tag = "Always", Content = LocalizationManager.Get("EyeModeAlways") });

            EyeCareToneCombo.Items.Clear();
            EyeCareToneCombo.Items.Add(new ComboBoxItem { Tag = "Amber", Content = LocalizationManager.Get("EyeToneAmber") });
            EyeCareToneCombo.Items.Add(new ComboBoxItem { Tag = "Sage", Content = LocalizationManager.Get("EyeToneSage") });
            EyeCareToneCombo.Items.Add(new ComboBoxItem { Tag = "Peach", Content = LocalizationManager.Get("EyeTonePeach") });

            MonitorCombo.Items.Clear();
            MonitorCombo.Items.Add(new ComboBoxItem { Tag = "Primary", Content = LocalizationManager.Get("MonitorPrimary") });
            MonitorCombo.Items.Add(new ComboBoxItem { Tag = "Cursor", Content = LocalizationManager.Get("MonitorCursor") });
            var screens = System.Windows.Forms.Screen.AllScreens;
            if (screens != null && screens.Length > 1)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    string label = string.Format("Display {0} ({1}x{2})", i + 1, screens[i].Bounds.Width, screens[i].Bounds.Height);
                    MonitorCombo.Items.Add(new ComboBoxItem { Tag = "Screen:" + i, Content = label });
                }
            }

            AlignmentCombo.Items.Clear();
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "TopLeft", Content = LocalizationManager.Get("AlignTopLeft") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "TopCenter", Content = LocalizationManager.Get("AlignTopCenter") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "TopRight", Content = LocalizationManager.Get("AlignTopRight") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "BottomCenter", Content = LocalizationManager.Get("AlignBottomCenter") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "BottomLeft", Content = LocalizationManager.Get("AlignBottomLeft") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "BottomRight", Content = LocalizationManager.Get("AlignBottomRight") });
            AlignmentCombo.Items.Add(new ComboBoxItem { Tag = "Custom", Content = LocalizationManager.Get("AlignCustom") });
        }

        private void ApplyLocalization()
        {
            _loadingUi = true;
            try
            {
                Title = LocalizationManager.Get("AppTitle");
                SubtitleText.Text = LocalizationManager.Get("Subtitle");
                SidebarShowFlyoutBtn.Content = LocalizationManager.Get("ShowFlyoutBtn");
                TrayRunningHintText.Text = LocalizationManager.Get("TrayRunningHint");

                NavAppearanceText.Text = LocalizationManager.Get("NavAppearance");
                NavLayoutText.Text = LocalizationManager.Get("NavLayout");
                NavModulesText.Text = LocalizationManager.Get("NavModules");
                NavGeneralText.Text = LocalizationManager.Get("NavGeneral");
                NavAboutText.Text = LocalizationManager.Get("NavAbout");

                HeaderAppearanceText.Text = LocalizationManager.Get("HeaderAppearance");
                PreviewCardTitleText.Text = LocalizationManager.Get("PreviewCardTitle");
                SecGeneralText.Text = LocalizationManager.Get("SecGeneral");
                SecSurfaceText.Text = LocalizationManager.Get("SecSurface");
                SecBehaviorText.Text = LocalizationManager.Get("SecBehavior");

                LangTitleText.Text = LocalizationManager.Get("LangTitle");
                LangDescText.Text = LocalizationManager.Get("LangDesc");
                ThemeTitleText.Text = LocalizationManager.Get("ThemeTitle");
                ThemeDescText.Text = LocalizationManager.Get("ThemeDesc");
                AccentTitleText.Text = LocalizationManager.Get("AccentTitle");
                AccentDescText.Text = LocalizationManager.Get("AccentDesc");
                EyeCareCardTitleText.Text = LocalizationManager.Get("EyeCareCardTitle");
                EyeCareCardDescText.Text = LocalizationManager.Get("EyeCareCardDesc");
                EyeFilterLabelText.Text = LocalizationManager.Get("EyeFilterLabel");
                EyeToneLabelText.Text = LocalizationManager.Get("EyeToneLabel");
                EyeIntensityLabelText.Text = LocalizationManager.Get("EyeIntensityLabel");
                AcrylicTitleText.Text = LocalizationManager.Get("AcrylicTitle");
                AcrylicDescText.Text = LocalizationManager.Get("AcrylicDesc");
                CornerTitleText.Text = LocalizationManager.Get("CornerTitle");
                CornerDescText.Text = LocalizationManager.Get("CornerDesc");
                OpacityTitleText.Text = LocalizationManager.Get("OpacityTitle");
                OpacityDescText.Text = LocalizationManager.Get("OpacityDesc");
                ScaleTitleText.Text = LocalizationManager.Get("ScaleTitle");
                ScaleDescText.Text = LocalizationManager.Get("ScaleDesc");
                TopBarTitleText.Text = LocalizationManager.Get("TopBarTitle");
                TopBarDescText.Text = LocalizationManager.Get("TopBarDesc");
                AnimTitleText.Text = LocalizationManager.Get("AnimTitle");
                AnimDescText.Text = LocalizationManager.Get("AnimDesc");

                HeaderLayoutText.Text = LocalizationManager.Get("HeaderLayout");
                SecPlacementText.Text = LocalizationManager.Get("SecPlacement");
                SecTimingText.Text = LocalizationManager.Get("SecTiming");
                MonitorTitleText.Text = LocalizationManager.Get("MonitorTitle");
                MonitorDescText.Text = LocalizationManager.Get("MonitorDesc");
                AlignTitleText.Text = LocalizationManager.Get("AlignTitle");
                AlignDescText.Text = LocalizationManager.Get("AlignDesc");
                ResetCoordTitleText.Text = LocalizationManager.Get("ResetCoordTitle");
                ResetCoordDescText.Text = LocalizationManager.Get("ResetCoordDesc");
                ResetCoordBtn.Content = LocalizationManager.Get("ResetCoordBtn");
                TimeoutTitleText.Text = LocalizationManager.Get("TimeoutTitle");
                TimeoutDescText.Text = LocalizationManager.Get("TimeoutDesc");

                HeaderModulesText.Text = LocalizationManager.Get("HeaderModules");
                AudioModTitleText.Text = LocalizationManager.Get("AudioModTitle");
                AudioModDescText.Text = LocalizationManager.Get("AudioModDesc");
                ShowMediaToggle.Content = LocalizationManager.Get("ShowMediaOpt");
                ShowVolOnMediaKeysToggle.Content = LocalizationManager.Get("ShowVolOnMediaOpt");
                TrackChangeToggle.Content = LocalizationManager.Get("TrackChangeOpt");
                QuickControlsToggle.Content = LocalizationManager.Get("QuickControlsOpt");
                WheelStepLabelText.Text = LocalizationManager.Get("WheelStepLabel");
                KeyStepLabelText.Text = LocalizationManager.Get("KeyStepLabel");
                BrightModTitleText.Text = LocalizationManager.Get("BrightModTitle");
                MicModTitleText.Text = LocalizationManager.Get("MicModTitle");
                MicModDescText.Text = LocalizationManager.Get("MicModDesc");
                TouchpadModTitleText.Text = LocalizationManager.Get("TouchpadModTitle");
                TouchpadModDescText.Text = LocalizationManager.Get("TouchpadModDesc");
                AirModTitleText.Text = LocalizationManager.Get("AirModTitle");
                AirModDescText.Text = LocalizationManager.Get("AirModDesc");
                DisplayModTitleText.Text = LocalizationManager.Get("DisplayModTitle");
                DisplayModDescText.Text = LocalizationManager.Get("DisplayModDesc");

                string toggleLbl = LocalizationManager.Get("ToggleActionBtn");
                BtnToggleMicNow.Content = toggleLbl;
                BtnToggleTouchpadNow.Content = toggleLbl;
                BtnToggleAirplaneNow.Content = toggleLbl;

                BtnProjInternal.Content = LocalizationManager.Get("ProjInternal");
                BtnProjClone.Content = LocalizationManager.Get("ProjClone");
                BtnProjExtend.Content = LocalizationManager.Get("ProjExtend");
                BtnProjExternal.Content = LocalizationManager.Get("ProjExternal");

                LockModTitleText.Text = LocalizationManager.Get("LockModTitle");
                LockModDescText.Text = LocalizationManager.Get("LockModDesc");

                HeaderGeneralText.Text = LocalizationManager.Get("HeaderGeneral");
                SecSystemText.Text = LocalizationManager.Get("SecSystem");
                SecPresetsText.Text = LocalizationManager.Get("SecPresets");
                HotkeyTitleText.Text = LocalizationManager.Get("HotkeyTitle");
                HotkeyDescText.Text = LocalizationManager.Get("HotkeyDesc");
                HideOsdTitleText.Text = LocalizationManager.Get("HideOsdTitle");
                HideOsdDescText.Text = LocalizationManager.Get("HideOsdDesc");
                StartupTitleText.Text = LocalizationManager.Get("StartupTitle");
                StartupDescText.Text = LocalizationManager.Get("StartupDesc");
                PauseTitleText.Text = LocalizationManager.Get("PauseTitle");
                PauseDescText.Text = LocalizationManager.Get("PauseDesc");
                PresetTitleText.Text = LocalizationManager.Get("PresetTitle");
                PresetDescText.Text = LocalizationManager.Get("PresetDesc");
                BtnExportPreset.Content = LocalizationManager.Get("BtnExportPreset");
                BtnImportPreset.Content = LocalizationManager.Get("BtnImportPreset");
                GoogleSyncTitleText.Text = LocalizationManager.Get("GoogleSyncTitle");
                BtnGoogleSignIn.Content = LocalizationManager.Get("BtnGoogleSignIn");
                BtnGoogleSaveAndContinue.Content = LocalizationManager.Get("BtnGoogleSignIn");
                BtnGoogleSyncNow.Content = LocalizationManager.Get("BtnGoogleSyncNow");
                BtnGoogleRestore.Content = LocalizationManager.Get("BtnGoogleRestore");
                BtnGoogleSignOut.Content = LocalizationManager.Get("BtnGoogleSignOut");
                GoogleClientHintText.Text = LocalizationManager.Get("GoogleClientSetupHint");
                RefreshGoogleSyncUi();
                PreviewTitleText.Text = LocalizationManager.Get("PreviewTitle");
                PreviewDescText.Text = LocalizationManager.Get("PreviewDesc");
                BtnPreviewAudio.Content = LocalizationManager.Get("BtnPreviewAudio");
                BtnPreviewMic.Content = LocalizationManager.Get("BtnPreviewMic");
                BtnPreviewBright.Content = LocalizationManager.Get("BtnPreviewBright");
                BtnPreviewTouchpad.Content = LocalizationManager.Get("BtnPreviewTouchpad");
                BtnPreviewAir.Content = LocalizationManager.Get("BtnPreviewAir");
                BtnPreviewDisplay.Content = LocalizationManager.Get("BtnPreviewDisplay");
                BtnPreviewCaps.Content = LocalizationManager.Get("BtnPreviewCaps");
                BtnPreviewInsert.Content = LocalizationManager.Get("BtnPreviewInsert");

                HeaderAboutText.Text = LocalizationManager.Get("NavAbout");
                AboutVersionLabelText.Text = LocalizationManager.Get("AboutVersion");
                AboutOsEnvText.Text = NativeMethods.GetOsDisplayLabel() + "  \u00B7  " + DeviceDetector.GetLocalizedDeviceLabel();
                AboutDescText.Text = LocalizationManager.Get("AboutDesc");
                BtnCheckUpdates.Content = LocalizationManager.Get("BtnCheckUpdates");
                BtnDownloadInstallUpdate.Content = LocalizationManager.Get("UpdateDownloadInstall");
                BtnOpenGitHub.Content = LocalizationManager.Get("BtnOpenGitHub");
                if (_availableUpdate != null && !_downloadingUpdate)
                {
                    UpdateStatusTitleText.Text = LocalizationManager.Get("UpdateBalloonTitle");
                }
                BtnOpenLog.Content = LocalizationManager.Get("BtnOpenLog");
                BtnOpenFolder.Content = LocalizationManager.Get("BtnOpenFolder");
                ResetTitleText.Text = LocalizationManager.Get("ResetTitle");
                ResetDescText.Text = LocalizationManager.Get("ResetDesc");
                BtnReset.Content = LocalizationManager.Get("BtnReset");
                TipsCardTitleText.Text = LocalizationManager.Get("TipsCardTitle");
                TipHotkeyDescText.Text = LocalizationManager.Get("TipHotkeyDesc");
                TipWheelDescText.Text = LocalizationManager.Get("TipWheelDesc");
                TipProtoDescText.Text = LocalizationManager.Get("TipProtoDesc");

                RebuildLocalizedDropdowns();
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private void LoadValuesFromSettings()
        {
            _loadingUi = true;
            try
            {
                var s = AppSettings.Current;

                SelectComboByTag(LanguageCombo, s.Language);
                SelectComboByTag(ThemeCombo, s.Theme);
                SelectComboByTag(AccentCombo, s.AccentColorMode);
                HighlightActiveAccentSwatch(s.AccentColorMode);
                AdaptiveAppColorToggle.IsChecked = s.AdaptiveAppColorEnabled;
                SelectComboByTag(EyeCareModeCombo, s.EyeCareScreenFilterMode);
                SelectComboByTag(EyeCareToneCombo, s.EyeCareTone);
                EyeCareIntensitySlider.Value = s.EyeCareIntensityPercent;
                EyeIntensityValueText.Text = s.EyeCareIntensityPercent + "%";
                AcrylicToggle.IsChecked = s.UseAcrylicBlur;
                SelectComboByTag(CornerStyleCombo, s.CornerStyle);
                if (MockFlyoutBorder != null)
                {
                    MockFlyoutBorder.CornerRadius = s.UseRoundedCorners() ? new CornerRadius(8) : new CornerRadius(0);
                }

                int opacityPct = (int)Math.Round(s.FlyoutOpacity * 100.0);
                OpacitySlider.Value = opacityPct;
                OpacityPercentText.Text = opacityPct + "%";

                int scalePct = (int)Math.Round(s.FlyoutScale * 100.0);
                ScaleSlider.Value = scalePct;
                ScalePercentText.Text = scalePct + "%";
                UpdateLivePreviewScale(s.FlyoutScale);

                SelectComboByTag(TopBarCombo, s.TopBarMode);
                AnimationsToggle.IsChecked = s.EnableAnimations;

                SelectComboByTag(MonitorCombo, s.TargetMonitor);
                RebuildVisualMonitorPicker();
                SelectComboByTag(AlignmentCombo, s.AlignmentPreset);
                HighlightActiveAlignmentZone(s.AlignmentPreset);
                TimeoutSlider.Value = s.HideTimeoutMs;
                TimeoutMsBox.Text = s.HideTimeoutMs.ToString();
                TimeoutValueText.Text = LocalizationManager.Get("MsUnit");
                RefreshGoogleSyncUi();

                AudioModuleToggle.IsChecked = s.AudioModuleEnabled;
                ShowMediaToggle.IsChecked = s.ShowMediaInAudioFlyout;
                ShowVolOnMediaKeysToggle.IsChecked = s.ShowVolumeOnMediaKeys;
                TrackChangeToggle.IsChecked = s.ShowOnTrackChange;
                QuickControlsToggle.IsChecked = s.ShowQuickControlsInFlyout;
                SelectComboByTag(WheelStepCombo, s.VolumeWheelStep.ToString());
                SelectComboByTag(KeyStepCombo, s.VolumeKeyStep.ToString());

                BrightnessModuleToggle.IsChecked = s.BrightnessModuleEnabled;
                MicrophoneModuleToggle.IsChecked = s.MicrophoneModuleEnabled;
                TouchpadModuleToggle.IsChecked = s.TouchpadModuleEnabled;
                AirplaneModuleToggle.IsChecked = s.AirplaneModeModuleEnabled;
                DisplayModuleToggle.IsChecked = s.DisplayModuleEnabled;

                LockKeysModuleToggle.IsChecked = s.LockKeysModuleEnabled;
                CapsLockToggle.IsChecked = s.CapsLockEnabled;
                NumLockToggle.IsChecked = s.NumLockEnabled;
                ScrollLockToggle.IsChecked = s.ScrollLockEnabled;
                InsertKeyToggle.IsChecked = s.InsertKeyEnabled;

                CapsLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                NumLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                ScrollLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                InsertKeyToggle.IsEnabled = s.LockKeysModuleEnabled;

                HotkeyToggle.IsChecked = s.GlobalSummonHotkeyEnabled;
                HideDefaultOsdToggle.IsChecked = s.HideDefaultWindowsOSD;
                StartupToggle.IsChecked = s.RunAtStartup;
                PauseFlyoutsToggle.IsChecked = s.FlyoutsPaused;
                AutoUpdatesToggle.IsChecked = s.AutoCheckUpdatesEnabled;

                BrightnessSupportLabel.Text = _brightness.IsHardwareSupported
                    ? LocalizationManager.Get("BrightWmiActive")
                    : LocalizationManager.Get("BrightPreviewOnly");
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private void UpdateLivePreviewScale(double scale)
        {
            if (MockScale == null) return;
            double clamped = Math.Max(0.85, Math.Min(1.12, scale));
            MockScale.ScaleX = clamped;
            MockScale.ScaleY = clamped;
        }

        private static void SelectComboByTag(ComboBox combo, string tag)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private void OnNavTabChecked(object sender, RoutedEventArgs e)
        {
            if (PageAppearance == null) return;

            PageAppearance.Visibility = NavAppearance.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageLayout.Visibility = NavLayout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageModules.Visibility = NavModules.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageGeneral.Visibility = NavGeneral.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PageAbout.Visibility = NavAbout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnLanguageComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = LanguageCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                string code = (string)item.Tag;
                AppSettings.Current.Language = code;
                AppSettings.Current.Save(notify: false);
                LocalizationManager.ApplyLanguage(code);
            }
        }

        private void OnThemeComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = ThemeCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.Theme = (string)item.Tag;
                ThemeManager.ApplyCurrentTheme();
                AppSettings.Current.Save(notify: true);
            }
        }

        private void HighlightActiveAccentSwatch(string mode)
        {
            if (AccentSwatchPanel == null) return;
            var activeBrush = Application.Current.Resources["PrimaryTextBrush"] as System.Windows.Media.Brush;
            foreach (UIElement child in AccentSwatchPanel.Children)
            {
                var btn = child as Button;
                if (btn == null) continue;
                btn.ApplyTemplate();
                var ring = btn.Template.FindName("Ring", btn) as Border;
                if (ring != null)
                {
                    bool isMatch = string.Equals(btn.Tag as string, mode, StringComparison.OrdinalIgnoreCase);
                    ring.BorderBrush = isMatch ? activeBrush : System.Windows.Media.Brushes.Transparent;
                }
            }
        }

        private void HighlightActiveAlignmentZone(string preset)
        {
            Button[] zones = { ZoneTopLeft, ZoneTopCenter, ZoneTopRight, ZoneBottomLeft, ZoneBottomCenter, ZoneBottomRight };
            var accentStyle = Application.Current.Resources["FluentAccentButtonStyle"] as Style;
            var secondaryStyle = Application.Current.Resources["FluentSecondaryButtonStyle"] as Style;
            foreach (var btn in zones)
            {
                if (btn == null) continue;
                bool active = string.Equals(btn.Tag as string, preset, StringComparison.OrdinalIgnoreCase);
                btn.Style = active ? accentStyle : secondaryStyle;
            }
        }

        private void OnAccentSwatchClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || !(btn.Tag is string)) return;
            string mode = (string)btn.Tag;
            AppSettings.Current.AccentColorMode = mode;
            AppSettings.Current.AdaptiveAppColorEnabled = false;
            AdaptiveAppColorToggle.IsChecked = false;
            ThemeManager.ApplyCurrentTheme();
            AppSettings.Current.Save(notify: true);
            SelectComboByTag(AccentCombo, mode);
            HighlightActiveAccentSwatch(mode);
        }

        private void OnAlignmentZoneClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || !(btn.Tag is string)) return;
            string preset = (string)btn.Tag;
            AppSettings.Current.AlignmentPreset = preset;
            AppSettings.Current.Save(notify: true);
            SelectComboByTag(AlignmentCombo, preset);
            HighlightActiveAlignmentZone(preset);
            _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
        }

        private void OnAccentComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = AccentCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                string mode = (string)item.Tag;
                AppSettings.Current.AccentColorMode = mode;
                AppSettings.Current.AdaptiveAppColorEnabled = false;
                AdaptiveAppColorToggle.IsChecked = false;
                ThemeManager.ApplyCurrentTheme();
                AppSettings.Current.Save(notify: true);
                HighlightActiveAccentSwatch(mode);
            }
        }

        private void OnTopBarComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = TopBarCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.TopBarMode = (string)item.Tag;
                AppSettings.Current.Save(notify: true);
            }
        }

        private void OnCornerStyleComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = CornerStyleCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.CornerStyle = (string)item.Tag;
                if (MockFlyoutBorder != null)
                {
                    MockFlyoutBorder.CornerRadius = AppSettings.Current.UseRoundedCorners() ? new CornerRadius(8) : new CornerRadius(0);
                }
                AppSettings.Current.Save(notify: true);
                _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
            }
        }

        private void OnMonitorComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = MonitorCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.TargetMonitor = (string)item.Tag;
                if (AppSettings.Current.AlignmentPreset == "Custom")
                {
                    AppSettings.Current.AlignmentPreset = "TopLeft";
                }
                AppSettings.Current.Save(notify: true);
                RebuildVisualMonitorPicker();
                _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
            }
        }

        private void RebuildVisualMonitorPicker()
        {
            if (MonitorPickerCanvas == null) return;
            MonitorPickerCanvas.Children.Clear();

            var screens = System.Windows.Forms.Screen.AllScreens;
            if (screens == null || screens.Length == 0) return;

            var raw = new List<RawMonitorBounds>(screens.Length);
            int primaryIdx = 0;
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i].Primary) primaryIdx = i;
                raw.Add(new RawMonitorBounds
                {
                    Left = screens[i].Bounds.Left,
                    Top = screens[i].Bounds.Top,
                    Width = screens[i].Bounds.Width,
                    Height = screens[i].Bounds.Height,
                    IsPrimary = screens[i].Primary
                });
            }

            string target = AppSettings.Current.TargetMonitor ?? "Primary";
            int selectedIdx = -1;
            if (string.Equals(target, "Primary", StringComparison.OrdinalIgnoreCase))
            {
                selectedIdx = primaryIdx;
            }
            else if (target.StartsWith("Screen:", StringComparison.OrdinalIgnoreCase))
            {
                int parsed;
                if (int.TryParse(target.Substring(7), out parsed) && parsed >= 0 && parsed < screens.Length)
                {
                    selectedIdx = parsed;
                }
            }

            var tiles = DisplayMonitorLayoutCalculator.ComputeTiles(raw, MonitorPickerCanvas.Width, MonitorPickerCanvas.Height, 6.0);
            Brush accentBrush = (Brush)Application.Current.Resources["AccentBrush"];
            Brush accentSubtle = (Brush)Application.Current.Resources["AccentSubtleBrush"];
            Brush cardBg = (Brush)Application.Current.Resources["CardSurfaceBrush"];
            Brush cardBorder = (Brush)Application.Current.Resources["CardBorderBrush"];
            Brush primaryText = (Brush)Application.Current.Resources["PrimaryTextBrush"];
            Brush secondaryText = (Brush)Application.Current.Resources["SecondaryTextBrush"];

            foreach (var tile in tiles)
            {
                bool isSelected = tile.Index == selectedIdx;
                int capturedIndex = tile.Index;
                bool capturedIsPrimary = tile.IsPrimary;

                var stack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stack.Children.Add(new TextBlock
                {
                    Text = tile.DisplayNumber,
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isSelected ? accentBrush : primaryText,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                stack.Children.Add(new TextBlock
                {
                    Text = tile.ResolutionText,
                    FontSize = 10,
                    Foreground = secondaryText,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 1, 0, 0)
                });

                var btn = new Button
                {
                    Width = tile.Width,
                    Height = tile.Height,
                    Content = stack,
                    Background = isSelected ? accentSubtle : cardBg,
                    BorderBrush = isSelected ? accentBrush : cardBorder,
                    BorderThickness = new Thickness(isSelected ? 2 : 1),
                    Cursor = Cursors.Hand,
                    Focusable = false,
                    Padding = new Thickness(2),
                    ToolTip = string.Format("Display {0} ({1}){2}", tile.DisplayNumber, tile.ResolutionText, tile.IsPrimary ? " — Primary" : string.Empty)
                };
                btn.Click += (s, args) =>
                {
                    string newTarget = (screens.Length == 1 && capturedIsPrimary) ? "Primary" : ("Screen:" + capturedIndex);
                    AppSettings.Current.TargetMonitor = newTarget;
                    if (AppSettings.Current.AlignmentPreset == "Custom")
                    {
                        AppSettings.Current.AlignmentPreset = "TopLeft";
                    }
                    AppSettings.Current.Save(notify: true);
                    _loadingUi = true;
                    try
                    {
                        SelectComboByTag(MonitorCombo, newTarget);
                    }
                    finally
                    {
                        _loadingUi = false;
                    }
                    RebuildVisualMonitorPicker();
                    _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
                };

                Canvas.SetLeft(btn, tile.Left);
                Canvas.SetTop(btn, tile.Top);
                MonitorPickerCanvas.Children.Add(btn);
            }
        }

        private void OnAlignmentComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = AlignmentCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                string preset = (string)item.Tag;
                AppSettings.Current.AlignmentPreset = preset;
                AppSettings.Current.Save(notify: true);
                HighlightActiveAlignmentZone(preset);
                _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
            }
        }

        private void OnWheelStepComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = WheelStepCombo.SelectedItem as ComboBoxItem;
            int step;
            if (item != null && item.Tag is string && int.TryParse((string)item.Tag, out step))
            {
                AppSettings.Current.VolumeWheelStep = step;
                AppSettings.Current.Save(notify: true);
            }
        }

        private void OnKeyStepComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = KeyStepCombo.SelectedItem as ComboBoxItem;
            int step;
            if (item != null && item.Tag is string && int.TryParse((string)item.Tag, out step))
            {
                AppSettings.Current.VolumeKeyStep = step;
                AppSettings.Current.Save(notify: true);
            }
        }

        private void OnOpacitySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (OpacityPercentText != null)
            {
                OpacityPercentText.Text = ((int)Math.Round(e.NewValue)) + "%";
            }
            if (_loadingUi) return;

            AppSettings.Current.FlyoutOpacity = e.NewValue / 100.0;
            ThemeManager.ApplyCurrentTheme();
            AppSettings.Current.Save(notify: true);
        }

        private void OnScaleSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double scale = e.NewValue / 100.0;
            if (ScalePercentText != null)
            {
                ScalePercentText.Text = ((int)Math.Round(e.NewValue)) + "%";
            }
            UpdateLivePreviewScale(scale);
            if (_loadingUi) return;

            AppSettings.Current.FlyoutScale = scale;
            AppSettings.Current.Save(notify: true);
        }

        private void OnTimeoutSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int ms = (int)Math.Round(e.NewValue);
            if (TimeoutMsBox != null && !TimeoutMsBox.IsKeyboardFocused)
            {
                TimeoutMsBox.Text = ms.ToString();
            }
            if (TimeoutValueText != null)
            {
                TimeoutValueText.Text = LocalizationManager.Get("MsUnit");
            }
            if (_loadingUi) return;

            AppSettings.Current.HideTimeoutMs = ms;
            AppSettings.Current.Save(notify: true);
        }

        private void OnTimeoutMsBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitTimeoutMsFromTextBox();
                e.Handled = true;
            }
        }

        private void OnTimeoutMsBoxCommitted(object sender, RoutedEventArgs e)
        {
            CommitTimeoutMsFromTextBox();
        }

        private void CommitTimeoutMsFromTextBox()
        {
            if (_loadingUi || TimeoutMsBox == null) return;
            int parsed;
            if (int.TryParse((TimeoutMsBox.Text ?? string.Empty).Trim(), out parsed))
            {
                int clamped = Math.Max(100, Math.Min(10000, parsed));
                AppSettings.Current.HideTimeoutMs = clamped;
                _loadingUi = true;
                try
                {
                    TimeoutMsBox.Text = clamped.ToString();
                    TimeoutSlider.Value = Math.Min(TimeoutSlider.Maximum, Math.Max(TimeoutSlider.Minimum, clamped));
                }
                finally
                {
                    _loadingUi = false;
                }
                AppSettings.Current.Save(notify: true);
            }
            else
            {
                TimeoutMsBox.Text = AppSettings.Current.HideTimeoutMs.ToString();
            }
        }

        private void OnEyeCareModeComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = EyeCareModeCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.EyeCareScreenFilterMode = (string)item.Tag;
                ThemeManager.ApplyCurrentTheme();
                AppSettings.Current.Save(notify: true);
                if (_eyeCare != null) _eyeCare.RefreshNow();
            }
        }

        private void OnEyeCareToneComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = EyeCareToneCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.EyeCareTone = (string)item.Tag;
                AppSettings.Current.Save(notify: true);
                if (_eyeCare != null) _eyeCare.RefreshNow();
            }
        }

        private void OnEyeCareIntensityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int pct = (int)Math.Round(e.NewValue);
            if (EyeIntensityValueText != null)
            {
                EyeIntensityValueText.Text = pct + "%";
            }
            if (_loadingUi) return;
            AppSettings.Current.EyeCareIntensityPercent = pct;
            AppSettings.Current.Save(notify: true);
            if (_eyeCare != null) _eyeCare.RefreshNow();
        }

        private void OnControlToggled(object sender, RoutedEventArgs e)
        {
            if (_loadingUi) return;

            var s = AppSettings.Current;
            s.AdaptiveAppColorEnabled = AdaptiveAppColorToggle.IsChecked == true;
            s.UseAcrylicBlur = AcrylicToggle.IsChecked == true;
            s.EnableAnimations = AnimationsToggle.IsChecked == true;
            s.AudioModuleEnabled = AudioModuleToggle.IsChecked == true;
            s.ShowMediaInAudioFlyout = ShowMediaToggle.IsChecked == true;
            s.ShowVolumeOnMediaKeys = ShowVolOnMediaKeysToggle.IsChecked == true;
            s.ShowOnTrackChange = TrackChangeToggle.IsChecked == true;
            s.ShowQuickControlsInFlyout = QuickControlsToggle.IsChecked == true;
            s.BrightnessModuleEnabled = BrightnessModuleToggle.IsChecked == true;
            s.MicrophoneModuleEnabled = MicrophoneModuleToggle.IsChecked == true;
            s.TouchpadModuleEnabled = TouchpadModuleToggle.IsChecked == true;
            s.AirplaneModeModuleEnabled = AirplaneModuleToggle.IsChecked == true;
            s.DisplayModuleEnabled = DisplayModuleToggle.IsChecked == true;

            s.LockKeysModuleEnabled = LockKeysModuleToggle.IsChecked == true;
            s.CapsLockEnabled = CapsLockToggle.IsChecked == true;
            s.NumLockEnabled = NumLockToggle.IsChecked == true;
            s.ScrollLockEnabled = ScrollLockToggle.IsChecked == true;
            s.InsertKeyEnabled = InsertKeyToggle.IsChecked == true;

            s.GlobalSummonHotkeyEnabled = HotkeyToggle.IsChecked == true;
            s.HideDefaultWindowsOSD = HideDefaultOsdToggle.IsChecked == true;
            s.RunAtStartup = StartupToggle.IsChecked == true;
            s.FlyoutsPaused = PauseFlyoutsToggle.IsChecked == true;
            s.AutoCheckUpdatesEnabled = AutoUpdatesToggle.IsChecked == true;

            NativeMethods.SuppressLegacyNativeOsd(s.HideDefaultWindowsOSD);
            NativeMethods.SuppressOemOsdWindows(s.HideDefaultWindowsOSD && !s.FlyoutsPaused);
            ThemeManager.ApplyCurrentTheme();
            if (_eyeCare != null) _eyeCare.RefreshNow();
            s.Save(notify: true);
        }

        private void OnResetDefaultPosClick(object sender, RoutedEventArgs e)
        {
            AppSettings.Current.AlignmentPreset = "TopLeft";
            AppSettings.Current.CustomLeft = 24;
            AppSettings.Current.CustomTop = 24;
            AppSettings.Current.Save(notify: true);
            _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
        }

        private void OnExportPresetClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = LocalizationManager.Get("PresetTitle"),
                Filter = "ModernFlyouts Preset (*.mflyout)|*.mflyout",
                DefaultExt = ".mflyout",
                FileName = "MyModernFlyouts.mflyout"
            };
            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    AppSettings.Current.ExportPreset(dlg.FileName);
                }
                catch (Exception ex)
                {
                    Logger.Error("ExportPreset", ex);
                }
            }
        }

        private void OnImportPresetClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = LocalizationManager.Get("PresetTitle"),
                Filter = "ModernFlyouts Preset (*.mflyout)|*.mflyout",
                DefaultExt = ".mflyout"
            };
            if (dlg.ShowDialog(this) == true)
            {
                if (AppSettings.ImportPreset(dlg.FileName))
                {
                    LoadValuesFromSettings();
                    _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
                    MessageBox.Show(
                        this,
                        LocalizationManager.Get("PresetImportedOk"),
                        "ModernFlyouts",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
        }

        // --- About & Diagnostics Handlers ---

        internal void ShowAvailableUpdate(ReleaseUpdateInfo update, bool navigateToAbout)
        {
            if (update == null || NativeMethods.IsPackagedMsix) return;

            _availableUpdate = update;
            NavAboutUpdateDot.Visibility = Visibility.Visible;
            UpdateStatusPanel.Visibility = Visibility.Visible;
            UpdateStatusIcon.Text = "\uE896";
            UpdateStatusTitleText.Text = LocalizationManager.Get("UpdateBalloonTitle");

            Version current = UpdateChecker.GetCurrentVersion();
            UpdateStatusSubText.Text = string.Format("v{0}  \u2192  {1}", current, update.TagName);
            UpdateStatusSubText.Visibility = Visibility.Visible;

            if (!string.IsNullOrWhiteSpace(update.ReleaseNotes))
            {
                UpdateNotesText.Text = update.ReleaseNotes;
                UpdateNotesBox.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateNotesBox.Visibility = Visibility.Collapsed;
            }

            UpdateDownloadProgress.Visibility = Visibility.Collapsed;
            BtnDownloadInstallUpdate.Content = LocalizationManager.Get("UpdateDownloadInstall");
            BtnDownloadInstallUpdate.IsEnabled = true;
            BtnDownloadInstallUpdate.Visibility = Visibility.Visible;

            if (navigateToAbout)
            {
                NavigateTo("about");
            }
        }

        private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
        {
            if (_checkingUpdates || _downloadingUpdate || NativeMethods.IsPackagedMsix) return;
            _checkingUpdates = true;
            BtnCheckUpdates.IsEnabled = false;
            BtnCheckUpdates.Content = LocalizationManager.Get("UpdateChecking");

            try
            {
                var update = await UpdateChecker.CheckForUpdateAsync(isAutomatic: false);
                if (update == null)
                {
                    _availableUpdate = null;
                    NavAboutUpdateDot.Visibility = Visibility.Collapsed;
                    UpdateStatusPanel.Visibility = Visibility.Visible;
                    UpdateStatusIcon.Text = "\uE73E";
                    UpdateStatusTitleText.Text = LocalizationManager.Get("UpdateUpToDate");
                    UpdateStatusSubText.Text = "v" + UpdateChecker.GetCurrentVersion().ToString();
                    UpdateStatusSubText.Visibility = Visibility.Visible;
                    UpdateNotesBox.Visibility = Visibility.Collapsed;
                    UpdateDownloadProgress.Visibility = Visibility.Collapsed;
                    BtnDownloadInstallUpdate.Visibility = Visibility.Collapsed;
                    return;
                }

                ShowAvailableUpdate(update, navigateToAbout: false);
            }
            finally
            {
                _checkingUpdates = false;
                BtnCheckUpdates.IsEnabled = true;
                BtnCheckUpdates.Content = LocalizationManager.Get("BtnCheckUpdates");
            }
        }

        private async void OnDownloadInstallUpdateClick(object sender, RoutedEventArgs e)
        {
            if (_downloadingUpdate || _availableUpdate == null || NativeMethods.IsPackagedMsix) return;
            _downloadingUpdate = true;
            BtnCheckUpdates.IsEnabled = false;
            BtnDownloadInstallUpdate.IsEnabled = false;
            UpdateDownloadProgress.Value = 0;
            UpdateDownloadProgress.Visibility = Visibility.Visible;
            UpdateStatusSubText.Text = string.Format(LocalizationManager.Get("UpdateDownloadingPctFmt"), 0);
            UpdateStatusSubText.Visibility = Visibility.Visible;

            if (_updateDownloadCts != null) { try { _updateDownloadCts.Cancel(); } catch { } }
            _updateDownloadCts = new CancellationTokenSource();

            try
            {
                string setupPath = await UpdateChecker.DownloadFullInstallerAsync(_availableUpdate, pct =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        UpdateDownloadProgress.Value = pct;
                        UpdateStatusSubText.Text = string.Format(LocalizationManager.Get("UpdateDownloadingPctFmt"), pct);
                    }));
                }, _updateDownloadCts.Token);

                if (string.IsNullOrEmpty(setupPath))
                {
                    UpdateStatusIcon.Text = "\uE7BA";
                    UpdateStatusSubText.Text = string.IsNullOrWhiteSpace(UpdateChecker.LastVerificationError)
                        ? LocalizationManager.Get("UpdateFailed")
                        : LocalizationManager.Get("UpdateFailed") + " (" + UpdateChecker.LastVerificationError + ")";
                    UpdateDownloadProgress.Visibility = Visibility.Collapsed;
                    BtnCheckUpdates.IsEnabled = true;
                    BtnDownloadInstallUpdate.IsEnabled = true;
                    _downloadingUpdate = false;
                    return;
                }

                UpdateDownloadProgress.Value = 100;
                UpdateStatusSubText.Text = LocalizationManager.Get("UpdateInstalling");
                if (!UpdateChecker.LaunchFullInstaller(setupPath))
                {
                    UpdateStatusIcon.Text = "\uE7BA";
                    UpdateStatusSubText.Text = LocalizationManager.Get("UpdateFailed");
                    UpdateDownloadProgress.Visibility = Visibility.Collapsed;
                    BtnCheckUpdates.IsEnabled = true;
                    BtnDownloadInstallUpdate.IsEnabled = true;
                    _downloadingUpdate = false;
                    return;
                }

                var h = UpdateInstallerLaunched;
                if (h != null)
                {
                    h(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("SettingsWindow.DownloadInstallUpdate", ex);
                UpdateStatusIcon.Text = "\uE7BA";
                UpdateStatusSubText.Text = LocalizationManager.Get("UpdateFailed");
                UpdateDownloadProgress.Visibility = Visibility.Collapsed;
                BtnCheckUpdates.IsEnabled = true;
                BtnDownloadInstallUpdate.IsEnabled = true;
                _downloadingUpdate = false;
            }
        }

        private void OnOpenGitHubClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://github.com/nnursultans/ModernFlyouts")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void OnOpenLogClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string logPath = Logger.LogPath;
                string dir = Logger.LogDirectory;
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (!File.Exists(logPath))
                {
                    File.WriteAllText(logPath, "# SwiftFlyouts diagnostic log (no errors recorded yet)\r\n");
                }
                Process.Start(new ProcessStartInfo(logPath) { UseShellExecute = true });
            }
            catch { }
        }

        private void OnOpenFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = Path.GetDirectoryName(Logger.LogPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
                }
            }
            catch { }
        }

        private void OnResetAllClick(object sender, RoutedEventArgs e)
        {
            var res = MessageBox.Show(
                this,
                LocalizationManager.Get("ResetConfirm"),
                "ModernFlyouts",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
            {
                AppSettings.ResetToDefaults();
                LoadValuesFromSettings();
                _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
            }
        }

        // --- Interactive Demo / Preview Handlers ---

        private void OnTestAudioClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.AudioModuleEnabled = true);
            _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
        }

        private void OnTestBrightnessClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.BrightnessModuleEnabled = true);
            _flyout.ShowBrightnessFlyout(_brightness.CurrentBrightness);
        }

        private void OnTestAirplaneClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.AirplaneModeModuleEnabled = true);
            _flyout.ShowAirplaneFlyout(_airplane.IsAirplaneModeOn);
        }

        private void OnTestMicClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.MicrophoneModuleEnabled = true);
            _flyout.ShowMicrophoneFlyout(_microphone.CurrentVolumePercent, _microphone.IsMuted);
        }

        private void OnTestTouchpadClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.TouchpadModuleEnabled = true);
            _flyout.ShowTouchpadFlyout(_touchpad.IsEnabled);
        }

        private void OnTestDisplayClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.DisplayModuleEnabled = true);
            _flyout.ShowDisplayProjectionFlyout();
        }

        private void OnToggleMicNowClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.MicrophoneModuleEnabled = true);
            _microphone.ToggleMuteAndNotifyFlyout();
        }

        private async void OnToggleTouchpadNowClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.TouchpadModuleEnabled = true);
            await _touchpad.ToggleAndNotifyAsync();
        }

        private async void OnToggleAirplaneNowClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() => AppSettings.Current.AirplaneModeModuleEnabled = true);
            await _airplane.ToggleAirplaneModeAsync();
        }

        private void OnSettingsProjectionClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || !(btn.Tag is string)) return;
            EnsureUnpausedAndModule(() => AppSettings.Current.DisplayModuleEnabled = true);

            string tag = (string)btn.Tag;
            DisplayProjectionMode mode = DisplayProjectionMode.Extend;
            if (tag == "Internal") mode = DisplayProjectionMode.Internal;
            else if (tag == "Clone") mode = DisplayProjectionMode.Clone;
            else if (tag == "Extend") mode = DisplayProjectionMode.Extend;
            else if (tag == "External") mode = DisplayProjectionMode.External;

            _display.SetProjectionMode(mode, triggerFlyout: true);
        }

        private void OnTestCapsLockClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() =>
            {
                AppSettings.Current.LockKeysModuleEnabled = true;
                AppSettings.Current.CapsLockEnabled = true;
            });
            bool capsActive = NativeMethods.IsKeyToggled(NativeMethods.VK_CAPITAL);
            _flyout.ShowLockKeyFlyout(new LockKeyEventArgs
            {
                KeyKind = LockKeyKind.CapsLock,
                IsActive = capsActive,
                Title = "Caps Lock",
                StatusText = capsActive ? LocalizationManager.Get("CapsOn") : LocalizationManager.Get("CapsOff")
            });
        }

        private void OnTestInsertClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() =>
            {
                AppSettings.Current.LockKeysModuleEnabled = true;
                AppSettings.Current.InsertKeyEnabled = true;
            });
            bool insActive = _lockKeys != null ? _lockKeys.ToggleInsertForPreview() : NativeMethods.IsKeyToggled(NativeMethods.VK_INSERT);
            _flyout.ShowLockKeyFlyout(new LockKeyEventArgs
            {
                KeyKind = LockKeyKind.Insert,
                IsActive = insActive,
                Title = LocalizationManager.Get("InsertTitle"),
                StatusText = insActive ? LocalizationManager.Get("InsertOvertype") : LocalizationManager.Get("InsertNormal")
            });
        }

        // --- Google Account Settings Sync Handlers ---

        private void RefreshGoogleSyncUi()
        {
            if (GoogleSyncDescText == null) return;
            bool connected = GoogleAccountSync.IsConnected;
            if (connected)
            {
                GoogleSyncDescText.Text = string.Format(LocalizationManager.Get("GoogleSyncConnectedFmt"), GoogleAccountSync.ConnectedEmail);
                BtnGoogleSignIn.Visibility = Visibility.Collapsed;
                BtnGoogleSyncNow.Visibility = Visibility.Visible;
                BtnGoogleRestore.Visibility = Visibility.Visible;
                BtnGoogleSignOut.Visibility = Visibility.Visible;
                GoogleClientSetupPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                GoogleSyncDescText.Text = LocalizationManager.Get("GoogleSyncDescOff");
                BtnGoogleSignIn.Visibility = Visibility.Visible;
                BtnGoogleSyncNow.Visibility = Visibility.Collapsed;
                BtnGoogleRestore.Visibility = Visibility.Collapsed;
                BtnGoogleSignOut.Visibility = Visibility.Collapsed;
            }
        }

        private async void OnGoogleSignInClick(object sender, RoutedEventArgs e)
        {
            if (!GoogleAccountSync.HasOAuthClientConfigured())
            {
                string cid, sec;
                if (GoogleAccountSync.TryLoadOAuthClient(out cid, out sec))
                {
                    GoogleClientIdBox.Text = cid;
                    GoogleClientSecretBox.Text = sec;
                }
                GoogleClientSetupPanel.Visibility = GoogleClientSetupPanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                return;
            }

            await RunGoogleInteractiveSignInAsync();
        }

        private async void OnGoogleSaveClientAndSignInClick(object sender, RoutedEventArgs e)
        {
            string cid = (GoogleClientIdBox.Text ?? string.Empty).Trim();
            string sec = (GoogleClientSecretBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cid))
            {
                GoogleClientIdBox.Focus();
                return;
            }

            GoogleAccountSync.SaveOAuthClient(cid, sec);
            GoogleClientSetupPanel.Visibility = Visibility.Collapsed;
            await RunGoogleInteractiveSignInAsync();
        }

        private async System.Threading.Tasks.Task RunGoogleInteractiveSignInAsync()
        {
            if (_googleAuthCts != null) { try { _googleAuthCts.Cancel(); } catch { } }
            _googleAuthCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

            BtnGoogleSignIn.IsEnabled = false;
            GoogleSyncNoticeText.Visibility = Visibility.Collapsed;
            try
            {
                await GoogleAccountSync.SignInInteractiveAsync(_googleAuthCts.Token);
                RefreshGoogleSyncUi();
                ShowGoogleNotice(LocalizationManager.Get("GoogleSyncedOk"));
            }
            catch (OperationCanceledException)
            {
                RefreshGoogleSyncUi();
            }
            catch (Exception ex)
            {
                Logger.Warning("SettingsWindow.GoogleSignIn failed (" + ex.GetType().Name + ")");
                RefreshGoogleSyncUi();
                ShowGoogleNotice(ex.Message);
            }
            finally
            {
                BtnGoogleSignIn.IsEnabled = true;
            }
        }

        private async void OnGoogleSyncNowClick(object sender, RoutedEventArgs e)
        {
            BtnGoogleSyncNow.IsEnabled = false;
            try
            {
                bool ok = await GoogleAccountSync.UploadCurrentSettingsAsync();
                RefreshGoogleSyncUi();
                string err = string.IsNullOrEmpty(GoogleAccountSync.LastErrorDetail)
                    ? LocalizationManager.Get("GoogleSyncErrGeneric")
                    : GoogleAccountSync.LastErrorDetail;
                ShowGoogleNotice(ok ? LocalizationManager.Get("GoogleSyncedOk") : err);
            }
            finally
            {
                BtnGoogleSyncNow.IsEnabled = true;
            }
        }

        private async void OnGoogleRestoreClick(object sender, RoutedEventArgs e)
        {
            BtnGoogleRestore.IsEnabled = false;
            try
            {
                bool ok = await GoogleAccountSync.RestoreSettingsFromCloudAsync();
                LoadValuesFromSettings();
                RefreshGoogleSyncUi();
                string err = string.IsNullOrEmpty(GoogleAccountSync.LastErrorDetail)
                    ? LocalizationManager.Get("GoogleSyncErrGeneric")
                    : GoogleAccountSync.LastErrorDetail;
                ShowGoogleNotice(ok ? LocalizationManager.Get("GoogleRestoredOk") : err);
            }
            finally
            {
                BtnGoogleRestore.IsEnabled = true;
            }
        }

        private void OnGoogleSignOutClick(object sender, RoutedEventArgs e)
        {
            GoogleAccountSync.SignOut();
            GoogleSyncNoticeText.Visibility = Visibility.Collapsed;
            RefreshGoogleSyncUi();
        }

        private void OnOpenGoogleConsoleClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://console.cloud.google.com/apis/credentials")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void ShowGoogleNotice(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            GoogleSyncNoticeText.Text = text;
            GoogleSyncNoticeText.Visibility = Visibility.Visible;
        }

        private void EnsureUnpausedAndModule(Action enableAction)
        {
            if (AppSettings.Current.FlyoutsPaused)
            {
                AppSettings.Current.FlyoutsPaused = false;
            }
            if (enableAction != null) enableAction();
            LoadValuesFromSettings();
        }
    }
}
