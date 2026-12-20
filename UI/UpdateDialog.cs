using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using ModernFlyouts.Core;

namespace ModernFlyouts.UI
{
    public sealed class UpdateDialog : Window
    {
        private readonly ReleaseUpdateInfo _info;
        private readonly Action _onInstallerLaunched;
        private readonly Button _installBtn;
        private readonly Button _laterBtn;
        private readonly ProgressBar _progressBar;
        private readonly TextBlock _statusText;
        private bool _isDownloading;

        public UpdateDialog(ReleaseUpdateInfo info, Action onInstallerLaunched)
        {
            _info = info;
            _onInstallerLaunched = onInstallerLaunched;

            Title = LocalizationManager.Get("UpdateBalloonTitle");
            Width = 460;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            SetResourceReference(BackgroundProperty, "SettingsBgBrush");
            SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.ApplyDarkTitleBar(hwnd, ThemeManager.IsDarkEffective);
            };

            Closing += (s, e) =>
            {
                if (_isDownloading) e.Cancel = true;
            };

            var root = new StackPanel { Margin = new Thickness(22, 20, 22, 20) };

            // Header
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            var badge = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(11),
                Child = new TextBlock
                {
                    Text = "\uE896",
                    FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                    FontSize = 19,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            badge.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            ((TextBlock)badge.Child).SetResourceReference(TextBlock.ForegroundProperty, "OnAccentBrush");

            var titleStack = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var titleText = new TextBlock
            {
                Text = LocalizationManager.Get("UpdateBalloonTitle"),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold
            };
            titleText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

            Version current = UpdateChecker.GetCurrentVersion();
            var versionText = new TextBlock
            {
                Text = string.Format("v{0}  \u2192  {1}", current, info.TagName),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            };
            versionText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

            titleStack.Children.Add(titleText);
            titleStack.Children.Add(versionText);
            header.Children.Add(badge);
            header.Children.Add(titleStack);
            root.Children.Add(header);

            // Release notes card (if notes exist)
            if (!string.IsNullOrWhiteSpace(info.ReleaseNotes))
            {
                var notesCard = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 14),
                    MaxHeight = 160
                };
                notesCard.SetResourceReference(Border.BackgroundProperty, "SettingsCardBrush");
                notesCard.SetResourceReference(Border.BorderBrushProperty, "SettingsCardBorderBrush");

                var notesText = new TextBlock
                {
                    Text = info.ReleaseNotes,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12,
                    LineHeight = 18
                };
                notesText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

                notesCard.Child = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = notesText
                };
                root.Children.Add(notesCard);
            }

            // Progress area (hidden until download starts)
            _statusText = new TextBlock
            {
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 6),
                Visibility = Visibility.Collapsed
            };
            _statusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            root.Children.Add(_statusText);

            _progressBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Height = 6,
                Margin = new Thickness(0, 0, 0, 14),
                Visibility = Visibility.Collapsed
            };
            _progressBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
            root.Children.Add(_progressBar);

            // Action buttons
            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            _laterBtn = new Button
            {
                Content = LocalizationManager.Get("UpdateLater"),
                Margin = new Thickness(0, 0, 10, 0)
            };
            _laterBtn.SetResourceReference(StyleProperty, "FluentSecondaryButtonStyle");
            _laterBtn.Click += (s, e) => Close();

            _installBtn = new Button
            {
                Content = LocalizationManager.Get("UpdateDownloadInstall")
            };
            _installBtn.SetResourceReference(StyleProperty, "FluentAccentButtonStyle");
            _installBtn.Click += OnDownloadAndInstallClick;

            btnRow.Children.Add(_laterBtn);
            btnRow.Children.Add(_installBtn);
            root.Children.Add(btnRow);

            Content = root;
        }

        private async void OnDownloadAndInstallClick(object sender, RoutedEventArgs e)
        {
            if (_isDownloading) return;
            _isDownloading = true;
            _installBtn.IsEnabled = false;
            _laterBtn.IsEnabled = false;
            _statusText.Text = string.Format(LocalizationManager.Get("UpdateDownloadingPctFmt"), 0);
            _statusText.Visibility = Visibility.Visible;
            _progressBar.Value = 0;
            _progressBar.Visibility = Visibility.Visible;

            try
            {
                string setupPath = await UpdateChecker.DownloadFullInstallerAsync(_info, pct =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _progressBar.Value = pct;
                        _statusText.Text = string.Format(LocalizationManager.Get("UpdateDownloadingPctFmt"), pct);
                    }));
                });

                if (string.IsNullOrEmpty(setupPath) || !UpdateChecker.LaunchFullInstaller(setupPath))
                {
                    _isDownloading = false;
                    _installBtn.IsEnabled = true;
                    _laterBtn.IsEnabled = true;
                    _statusText.Visibility = Visibility.Collapsed;
                    _progressBar.Visibility = Visibility.Collapsed;

                    MessageBox.Show(
                        this,
                        LocalizationManager.Get("UpdateFailed"),
                        "ModernFlyouts",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                _isDownloading = false;
                Close();
                if (_onInstallerLaunched != null)
                {
                    _onInstallerLaunched();
                }
            }
            catch
            {
                _isDownloading = false;
                _installBtn.IsEnabled = true;
                _laterBtn.IsEnabled = true;
                MessageBox.Show(
                    this,
                    LocalizationManager.Get("UpdateFailed"),
                    "ModernFlyouts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
