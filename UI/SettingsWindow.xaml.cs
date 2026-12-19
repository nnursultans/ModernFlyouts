using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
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

        private bool _loadingUi;

        public SettingsWindow(
            FlyoutWindow flyout,
            AudioModule audio,
            BrightnessModule brightness,
            AirplaneModeModule airplane)
        {
            _flyout = flyout;
            _audio = audio;
            _brightness = brightness;
            _airplane = airplane;

            InitializeComponent();
            LoadValuesFromSettings();

            AppSettings.SettingsChanged += OnExternalSettingsChanged;
            ThemeManager.ThemeUpdated += OnThemeUpdated;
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
            int dark = ThemeManager.IsDarkEffective ? 1 : 0;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        }

        private void OnThemeUpdated(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(ApplyWindowTitleBarTheme));
        }

        private void OnExternalSettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(LoadValuesFromSettings));
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Keep running in system tray when user closes Settings window
            e.Cancel = true;
            Hide();
        }

        private void LoadValuesFromSettings()
        {
            _loadingUi = true;
            try
            {
                var s = AppSettings.Current;

                SelectComboByTag(ThemeCombo, s.Theme);
                AcrylicToggle.IsChecked = s.UseAcrylicBlur;
                int opacityPct = (int)Math.Round(s.FlyoutOpacity * 100.0);
                OpacitySlider.Value = opacityPct;
                OpacityPercentText.Text = opacityPct + "%";
                SelectComboByTag(TopBarCombo, s.TopBarMode);

                SelectComboByTag(AlignmentCombo, s.AlignmentPreset);
                TimeoutSlider.Value = s.HideTimeoutMs;
                TimeoutValueText.Text = (s.HideTimeoutMs / 1000.0).ToString("0.0") + " сек";

                AudioModuleToggle.IsChecked = s.AudioModuleEnabled;
                ShowMediaToggle.IsChecked = s.ShowMediaInAudioFlyout;
                ShowVolOnMediaKeysToggle.IsChecked = s.ShowVolumeOnMediaKeys;
                BrightnessModuleToggle.IsChecked = s.BrightnessModuleEnabled;
                AirplaneModuleToggle.IsChecked = s.AirplaneModeModuleEnabled;

                LockKeysModuleToggle.IsChecked = s.LockKeysModuleEnabled;
                CapsLockToggle.IsChecked = s.CapsLockEnabled;
                NumLockToggle.IsChecked = s.NumLockEnabled;
                ScrollLockToggle.IsChecked = s.ScrollLockEnabled;
                InsertKeyToggle.IsChecked = s.InsertKeyEnabled;

                CapsLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                NumLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                ScrollLockToggle.IsEnabled = s.LockKeysModuleEnabled;
                InsertKeyToggle.IsEnabled = s.LockKeysModuleEnabled;

                HideDefaultOsdToggle.IsChecked = s.HideDefaultWindowsOSD;
                StartupToggle.IsChecked = s.RunAtStartup;
                PauseFlyoutsToggle.IsChecked = s.FlyoutsPaused;

                BrightnessSupportLabel.Text = _brightness.IsHardwareSupported
                    ? "Аппаратное управление подсветкой WMI активно"
                    : "Внешний монитор без WMI-подсветки (доступен режим предпросмотра)";
            }
            finally
            {
                _loadingUi = false;
            }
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

        private void OnAlignmentComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingUi) return;
            var item = AlignmentCombo.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag is string)
            {
                AppSettings.Current.AlignmentPreset = (string)item.Tag;
                AppSettings.Current.Save(notify: true);
                _flyout.ShowAudioAndMediaFlyout(_audio.CurrentVolumePercent, _audio.IsMuted);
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

        private void OnTimeoutSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int ms = (int)Math.Round(e.NewValue);
            if (TimeoutValueText != null)
            {
                TimeoutValueText.Text = (ms / 1000.0).ToString("0.0") + " сек";
            }
            if (_loadingUi) return;

            AppSettings.Current.HideTimeoutMs = ms;
            AppSettings.Current.Save(notify: true);
        }

        private void OnControlToggled(object sender, RoutedEventArgs e)
        {
            if (_loadingUi) return;

            var s = AppSettings.Current;
            s.UseAcrylicBlur = AcrylicToggle.IsChecked == true;
            s.AudioModuleEnabled = AudioModuleToggle.IsChecked == true;
            s.ShowMediaInAudioFlyout = ShowMediaToggle.IsChecked == true;
            s.ShowVolumeOnMediaKeys = ShowVolOnMediaKeysToggle.IsChecked == true;
            s.BrightnessModuleEnabled = BrightnessModuleToggle.IsChecked == true;
            s.AirplaneModeModuleEnabled = AirplaneModuleToggle.IsChecked == true;

            s.LockKeysModuleEnabled = LockKeysModuleToggle.IsChecked == true;
            s.CapsLockEnabled = CapsLockToggle.IsChecked == true;
            s.NumLockEnabled = NumLockToggle.IsChecked == true;
            s.ScrollLockEnabled = ScrollLockToggle.IsChecked == true;
            s.InsertKeyEnabled = InsertKeyToggle.IsChecked == true;

            s.HideDefaultWindowsOSD = HideDefaultOsdToggle.IsChecked == true;
            s.RunAtStartup = StartupToggle.IsChecked == true;
            s.FlyoutsPaused = PauseFlyoutsToggle.IsChecked == true;

            NativeMethods.SuppressLegacyNativeOsd(s.HideDefaultWindowsOSD);
            ThemeManager.ApplyCurrentTheme();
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
                StatusText = capsActive ? "Включён" : "Выключен"
            });
        }

        private void OnTestInsertClick(object sender, RoutedEventArgs e)
        {
            EnsureUnpausedAndModule(() =>
            {
                AppSettings.Current.LockKeysModuleEnabled = true;
                AppSettings.Current.InsertKeyEnabled = true;
            });
            bool insActive = NativeMethods.IsKeyToggled(NativeMethods.VK_INSERT);
            _flyout.ShowLockKeyFlyout(new LockKeyEventArgs
            {
                KeyKind = LockKeyKind.Insert,
                IsActive = insActive,
                Title = "Режим ввода (Insert)",
                StatusText = insActive ? "Замена текста (Overtype)" : "Вставка текста (Insert)"
            });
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
