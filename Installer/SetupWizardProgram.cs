using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("ModernFlyouts Setup")]
[assembly: AssemblyDescription("Установщик программы ModernFlyouts (Fluent Design OSD)")]
[assembly: AssemblyProduct("ModernFlyouts Installer")]
[assembly: AssemblyCompany("ModernFlyouts Custom")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ModernFlyouts.Setup
{
    internal static class SetupNative
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }

    internal sealed class InstallOptions
    {
        public string InstallDir;
        public bool CreateDesktopShortcut;
        public bool CreateStartMenuShortcut;
        public bool RunAtWindowsStartup;
    }

    internal static class InstallerEngine
    {
        public const string AppVersion = "1.0.0";
        public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts";
        public const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string GetDefaultInstallDir(out bool existingDetected)
        {
            existingDetected = false;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(UninstallRegPath, false))
                {
                    if (key != null)
                    {
                        string prev = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(prev))
                        {
                            existingDetected = true;
                            return prev;
                        }
                    }
                }
            }
            catch { }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "Programs", "ModernFlyouts");
        }

        public static void ExecuteInstall(InstallOptions opts, Action<int, string> progressCallback)
        {
            Report(progressCallback, 8, "Проверка и остановка запущенной копии ModernFlyouts...");
            StopRunningProcesses();

            Report(progressCallback, 22, "Создание папки установки: " + opts.InstallDir);
            if (!Directory.Exists(opts.InstallDir))
            {
                Directory.CreateDirectory(opts.InstallDir);
            }

            string appExePath = Path.Combine(opts.InstallDir, "ModernFlyouts.exe");
            string uninstallExePath = Path.Combine(opts.InstallDir, "Uninstall.exe");
            string iconPath = Path.Combine(opts.InstallDir, "ModernFlyouts.ico");

            Report(progressCallback, 45, "Распаковка основного приложения ModernFlyouts.exe...");
            ExtractCompressedResource("Payload.ModernFlyouts.exe.gz", appExePath);

            Report(progressCallback, 65, "Распаковка ресурсов и программы удаления Uninstall.exe...");
            ExtractCompressedResource("Payload.Uninstall.exe.gz", uninstallExePath);
            ExtractCompressedResource("Payload.ModernFlyouts.ico.gz", iconPath);

            if (opts.CreateStartMenuShortcut)
            {
                Report(progressCallback, 78, "Создание ярлыков в меню «Пуск»...");
                string startMenuFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts");
                if (!Directory.Exists(startMenuFolder))
                {
                    Directory.CreateDirectory(startMenuFolder);
                }

                CreateWindowsShortcut(
                    Path.Combine(startMenuFolder, "ModernFlyouts.lnk"),
                    appExePath,
                    opts.InstallDir,
                    "ModernFlyouts — Всплывающие индикаторы Fluent Design",
                    iconPath);

                CreateWindowsShortcut(
                    Path.Combine(startMenuFolder, "Удалить ModernFlyouts.lnk"),
                    uninstallExePath,
                    opts.InstallDir,
                    "Удалить ModernFlyouts с компьютера",
                    uninstallExePath + ",0");
            }

            if (opts.CreateDesktopShortcut)
            {
                Report(progressCallback, 86, "Создание ярлыка на Рабочем столе...");
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "ModernFlyouts.lnk");
                CreateWindowsShortcut(
                    desktopLnk,
                    appExePath,
                    opts.InstallDir,
                    "ModernFlyouts — Всплывающие индикаторы Fluent Design",
                    iconPath);
            }

            Report(progressCallback, 93, "Регистрация в разделе «Установленные приложения» Windows...");
            RegisterUninstallerInWindows(opts.InstallDir, appExePath, uninstallExePath);

            Report(progressCallback, 97, "Применение настроек автозапуска Windows...");
            ConfigureAutostart(opts.RunAtWindowsStartup, appExePath);

            Report(progressCallback, 100, "Установка успешно завершена!");
        }

        private static void Report(Action<int, string> cb, int pct, string message)
        {
            if (cb != null) cb(pct, message);
        }

        private static void StopRunningProcesses()
        {
            try
            {
                foreach (var p in Process.GetProcessesByName("ModernFlyouts"))
                {
                    try
                    {
                        p.Kill();
                        p.WaitForExit(2500);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static void ExtractCompressedResource(string resourceName, string targetFile)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream(resourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Не найден встроенный пакет установки: " + resourceName);
                }

                using (var gz = new GZipStream(resStream, CompressionMode.Decompress))
                using (var outFs = new FileStream(targetFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    gz.CopyTo(outFs);
                }
            }
        }

        private static void CreateWindowsShortcut(
            string shortcutPath,
            string targetExe,
            string workingDir,
            string description,
            string iconLocation)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;

                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                if (shortcut == null) return;
                Type scType = shortcut.GetType();

                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch
            {
            }
        }

        private static void RegisterUninstallerInWindows(string installDir, string appExePath, string uninstallExePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
                {
                    if (key == null) return;

                    long totalBytes = 0;
                    if (File.Exists(appExePath)) totalBytes += new FileInfo(appExePath).Length;
                    if (File.Exists(uninstallExePath)) totalBytes += new FileInfo(uninstallExePath).Length;
                    int sizeKb = Math.Max(120, (int)(totalBytes / 1024));

                    key.SetValue("DisplayName", "ModernFlyouts");
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", "ModernFlyouts Custom");
                    key.SetValue("DisplayIcon", "\"" + appExePath + "\",0");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    key.SetValue("UninstallString", "\"" + uninstallExePath + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninstallExePath + "\" /S");
                    key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static void ConfigureAutostart(bool enable, string appExePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue("ModernFlyouts", "\"" + appExePath + "\" --minimized");
                    }
                    else if (key.GetValue("ModernFlyouts") != null)
                    {
                        key.DeleteValue("ModernFlyouts", false);
                    }
                }
            }
            catch { }
        }
    }

    internal sealed class SetupWizardWindow : Window
    {
        private readonly SolidColorBrush _bgBrush = new SolidColorBrush(Color.FromRgb(23, 25, 29));
        private readonly SolidColorBrush _headerBrush = new SolidColorBrush(Color.FromRgb(30, 33, 39));
        private readonly SolidColorBrush _cardBrush = new SolidColorBrush(Color.FromRgb(37, 40, 48));
        private readonly SolidColorBrush _borderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255));
        private readonly SolidColorBrush _textPrimary = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private readonly SolidColorBrush _textSecondary = new SolidColorBrush(Color.FromRgb(172, 180, 194));
        private readonly SolidColorBrush _accentBrush = new SolidColorBrush(Color.FromRgb(96, 205, 255));
        private readonly SolidColorBrush _onAccentBrush = new SolidColorBrush(Color.FromRgb(12, 20, 28));
        private readonly SolidColorBrush _successBrush = new SolidColorBrush(Color.FromRgb(74, 222, 128));

        private int _currentStep = 0; // 0: Welcome, 1: Options, 2: Progress, 3: Finish
        private bool _isInstalling;

        private TextBlock _stepSubtitleText;
        private Grid _pagesHost;
        private FrameworkElement _pageWelcome;
        private FrameworkElement _pageOptions;
        private FrameworkElement _pageProgress;
        private FrameworkElement _pageFinish;

        private TextBox _pathTextBox;
        private TextBlock _diskSpaceText;
        private CheckBox _desktopShortcutCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _autostartCheck;

        private ProgressBar _installProgressBar;
        private TextBlock _progressPercentText;
        private ListBox _installLogList;

        private TextBlock _finishPathLabel;
        private CheckBox _launchNowCheck;

        private Button _backBtn;
        private Button _nextBtn;
        private Button _cancelBtn;

        public SetupWizardWindow()
        {
            Title = "Установка ModernFlyouts " + InstallerEngine.AppVersion;
            Width = 630;
            Height = 475;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = _bgBrush;
            Foreground = _textPrimary;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                SetupNative.DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            };

            Closing += (s, e) =>
            {
                if (_isInstalling) e.Cancel = true;
            };

            BuildLayout();
            ShowStep(0);
        }

        private void BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top Banner
            var banner = new Border
            {
                Background = _headerBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(26, 18, 26, 18)
            };

            var bannerRow = new StackPanel { Orientation = Orientation.Horizontal };
            var logoBorder = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(11),
                Background = _accentBrush,
                Child = LoadEmbeddedLogoOrGlyph()
            };

            var bannerTitles = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            bannerTitles.Children.Add(new TextBlock
            {
                Text = "Мастер установки ModernFlyouts",
                FontSize = 17.5,
                FontWeight = FontWeights.Bold,
                Foreground = _textPrimary
            });
            _stepSubtitleText = new TextBlock
            {
                Text = "Шаг 1 из 4 — Добро пожаловать",
                FontSize = 12.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            };
            bannerTitles.Children.Add(_stepSubtitleText);

            bannerRow.Children.Add(logoBorder);
            bannerRow.Children.Add(bannerTitles);
            banner.Child = bannerRow;
            Grid.SetRow(banner, 0);
            root.Children.Add(banner);

            // Pages Container
            _pagesHost = new Grid { Margin = new Thickness(26, 20, 26, 16) };
            _pageWelcome = CreateWelcomePage();
            _pageOptions = CreateOptionsPage();
            _pageProgress = CreateProgressPage();
            _pageFinish = CreateFinishPage();

            _pagesHost.Children.Add(_pageWelcome);
            _pagesHost.Children.Add(_pageOptions);
            _pagesHost.Children.Add(_pageProgress);
            _pagesHost.Children.Add(_pageFinish);
            Grid.SetRow(_pagesHost, 1);
            root.Children.Add(_pagesHost);

            // Bottom Action Bar
            var footer = new Border
            {
                Background = _headerBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(26, 14, 26, 14)
            };

            var footerGrid = new Grid();
            _cancelBtn = CreateSecondaryButton("Отмена", 100);
            _cancelBtn.HorizontalAlignment = HorizontalAlignment.Left;
            _cancelBtn.Click += (s, e) => Close();

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _backBtn = CreateSecondaryButton("← Назад", 105);
            _backBtn.Margin = new Thickness(0, 0, 10, 0);
            _backBtn.Click += OnBackClicked;

            _nextBtn = CreateAccentButton("Далее →", 135);
            _nextBtn.Click += OnNextClicked;

            rightBtns.Children.Add(_backBtn);
            rightBtns.Children.Add(_nextBtn);

            footerGrid.Children.Add(_cancelBtn);
            footerGrid.Children.Add(rightBtns);
            footer.Child = footerGrid;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private UIElement LoadEmbeddedLogoOrGlyph()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream res = asm.GetManifestResourceStream("Payload.ModernFlyouts.ico.gz"))
                {
                    if (res != null)
                    {
                        using (var gz = new GZipStream(res, CompressionMode.Decompress))
                        using (var ms = new MemoryStream())
                        {
                            gz.CopyTo(ms);
                            ms.Position = 0;
                            var decoder = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                            if (decoder.Frames.Count > 0)
                            {
                                return new Image
                                {
                                    Source = decoder.Frames[decoder.Frames.Count - 1],
                                    Width = 34,
                                    Height = 34,
                                    Stretch = Stretch.Uniform
                                };
                            }
                        }
                    }
                }
            }
            catch { }

            return new TextBlock
            {
                Text = "\uE995",
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 20,
                Foreground = _onAccentBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private FrameworkElement CreateWelcomePage()
        {
            bool existing;
            string defaultDir = InstallerEngine.GetDefaultInstallDir(out existing);

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "Добро пожаловать в установщик ModernFlyouts " + InstallerEngine.AppVersion,
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            stack.Children.Add(new TextBlock
            {
                Text = "Программа заменяет стандартные системные индикаторы Windows на современные панели Fluent Design с размытием Acrylic и управлением мультимедиа.",
                FontSize = 13,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var featuresCard = CreateCard();
            var featStack = new StackPanel();
            featStack.Children.Add(CreateBulletRow("\uE995", "Звук и медиа (SMTC): громкость, обложка трека и кнопки управления плеером"));
            featStack.Children.Add(CreateBulletRow("\uE706", "Индикаторы яркости экрана и беспроводного режима «В самолёте»"));
            featStack.Children.Add(CreateBulletRow("\uE765", "Статусы клавиш Caps Lock, Num Lock, Scroll Lock и Insert"));
            featStack.Children.Add(CreateBulletRow("\uE790", "Свободное перетаскивание, Acrylic, темы оформления и работа в трее"));
            featuresCard.Child = featStack;
            stack.Children.Add(featuresCard);

            if (existing)
            {
                var updateNote = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(30, 96, 205, 255)),
                    BorderBrush = _accentBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 8, 0, 0),
                    Child = new TextBlock
                    {
                        Text = "Обнаружена установленная версия (" + defaultDir + "). Файлы программы будут обновлены.",
                        FontSize = 12,
                        Foreground = _accentBrush,
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                stack.Children.Add(updateNote);
            }

            return stack;
        }

        private UIElement CreateBulletRow(string glyph, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 14,
                Foreground = _accentBrush,
                Width = 24,
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 12.8,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            return row;
        }

        private FrameworkElement CreateOptionsPage()
        {
            bool existing;
            string defaultDir = InstallerEngine.GetDefaultInstallDir(out existing);

            var stack = new StackPanel();

            // Destination Card
            var dirCard = CreateCard();
            var dirStack = new StackPanel();
            dirStack.Children.Add(new TextBlock
            {
                Text = "Папка установки",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var pathGrid = new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _pathTextBox = new TextBox
            {
                Text = defaultDir,
                Height = 32,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 0, 8, 0),
                Background = _bgBrush,
                Foreground = _textPrimary,
                CaretBrush = _textPrimary,
                BorderBrush = _borderBrush,
                FontSize = 12.5
            };
            _pathTextBox.TextChanged += (s, e) => RefreshDiskSpaceInfo();
            Grid.SetColumn(_pathTextBox, 0);

            var browseBtn = CreateSecondaryButton("Обзор...", 95);
            browseBtn.Height = 32;
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            browseBtn.Click += OnBrowseFolderClicked;
            Grid.SetColumn(browseBtn, 1);

            pathGrid.Children.Add(_pathTextBox);
            pathGrid.Children.Add(browseBtn);
            dirStack.Children.Add(pathGrid);

            _diskSpaceText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 8, 0, 0)
            };
            dirStack.Children.Add(_diskSpaceText);
            dirCard.Child = dirStack;
            stack.Children.Add(dirCard);

            // Shortcuts & Startup Options Card
            var optsCard = CreateCard();
            optsCard.Margin = new Thickness(0, 12, 0, 0);
            var optsStack = new StackPanel();
            optsStack.Children.Add(new TextBlock
            {
                Text = "Дополнительные параметры",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            _desktopShortcutCheck = CreateCheckBox("Создать ярлык на Рабочем столе", true);
            _startMenuCheck = CreateCheckBox("Добавить ярлыки в меню «Пуск»", true);
            _autostartCheck = CreateCheckBox("Запускать ModernFlyouts автоматически при входе в Windows", true);

            optsStack.Children.Add(_desktopShortcutCheck);
            optsStack.Children.Add(_startMenuCheck);
            optsStack.Children.Add(_autostartCheck);
            optsCard.Child = optsStack;
            stack.Children.Add(optsCard);

            RefreshDiskSpaceInfo();
            return stack;
        }

        private CheckBox CreateCheckBox(string label, bool isChecked)
        {
            return new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Foreground = _textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 5, 0, 5)
            };
        }

        private void RefreshDiskSpaceInfo()
        {
            if (_diskSpaceText == null || _pathTextBox == null) return;
            string freeStr = "неизвестно";
            try
            {
                string root = Path.GetPathRoot(_pathTextBox.Text.Trim());
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady)
                    {
                        double gb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                        freeStr = gb.ToString("0.0") + " ГБ";
                    }
                }
            }
            catch { }

            _diskSpaceText.Text = "Требуется места на диске: ~0.4 МБ   |   Доступно: " + freeStr;
        }

        private void OnBrowseFolderClicked(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку для установки ModernFlyouts";
                dlg.ShowNewFolderButton = true;
                if (Directory.Exists(_pathTextBox.Text))
                {
                    dlg.SelectedPath = _pathTextBox.Text;
                }

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string selected = dlg.SelectedPath;
                    if (!selected.EndsWith("ModernFlyouts", StringComparison.OrdinalIgnoreCase))
                    {
                        selected = Path.Combine(selected, "ModernFlyouts");
                    }
                    _pathTextBox.Text = selected;
                }
            }
        }

        private FrameworkElement CreateProgressPage()
        {
            var stack = new StackPanel();
            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            topRow.Children.Add(new TextBlock
            {
                Text = "Выполняется установка файлов и настройка окружения...",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            });
            _progressPercentText = new TextBlock
            {
                Text = "0%",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = _accentBrush,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            topRow.Children.Add(_progressPercentText);
            stack.Children.Add(topRow);

            _installProgressBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Height = 8,
                Background = _cardBrush,
                Foreground = _accentBrush,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 14)
            };
            stack.Children.Add(_installProgressBar);

            _installLogList = new ListBox
            {
                Height = 195,
                Background = _cardBrush,
                Foreground = _textSecondary,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 12,
                Padding = new Thickness(6)
            };
            stack.Children.Add(_installLogList);

            return stack;
        }

        private FrameworkElement CreateFinishPage()
        {
            var stack = new StackPanel();

            var heroCard = CreateCard();
            var heroRow = new StackPanel { Orientation = Orientation.Horizontal };
            heroRow.Children.Add(new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(21),
                Background = new SolidColorBrush(Color.FromArgb(35, 74, 222, 128)),
                Child = new TextBlock
                {
                    Text = "\uE73E",
                    FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                    FontSize = 20,
                    Foreground = _successBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });

            var heroTexts = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            heroTexts.Children.Add(new TextBlock
            {
                Text = "ModernFlyouts успешно установлен!",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textPrimary
            });
            heroTexts.Children.Add(new TextBlock
            {
                Text = "Программа зарегистрирована в системе и готова к работе.",
                FontSize = 12.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            });
            heroRow.Children.Add(heroTexts);
            heroCard.Child = heroRow;
            stack.Children.Add(heroCard);

            var detailsCard = CreateCard();
            detailsCard.Margin = new Thickness(0, 12, 0, 14);
            var detailsStack = new StackPanel();
            detailsStack.Children.Add(new TextBlock
            {
                Text = "Установлено в каталог:",
                FontSize = 11.5,
                Foreground = _textSecondary
            });
            _finishPathLabel = new TextBlock
            {
                Text = "",
                FontSize = 12.5,
                Foreground = _textPrimary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 8)
            };
            detailsStack.Children.Add(_finishPathLabel);
            detailsStack.Children.Add(new TextBlock
            {
                Text = "Удалить программу в любой момент можно через «Параметры Windows → Приложения → Установленные приложения» или из меню «Пуск».",
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap
            });
            detailsCard.Child = detailsStack;
            stack.Children.Add(detailsCard);

            _launchNowCheck = CreateCheckBox("Запустить ModernFlyouts сейчас", true);
            _launchNowCheck.FontWeight = FontWeights.SemiBold;
            stack.Children.Add(_launchNowCheck);

            return stack;
        }

        private Border CreateCard()
        {
            return new Border
            {
                Background = _cardBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(16, 13, 16, 13)
            };
        }

        private Button CreateAccentButton(string text, double width)
        {
            return new Button
            {
                Content = text,
                Width = width,
                Height = 35,
                FontWeight = FontWeights.SemiBold,
                Background = _accentBrush,
                Foreground = _onAccentBrush,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private Button CreateSecondaryButton(string text, double width)
        {
            return new Button
            {
                Content = text,
                Width = width,
                Height = 35,
                Background = _cardBrush,
                Foreground = _textPrimary,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private void ShowStep(int step)
        {
            _currentStep = step;
            _pageWelcome.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
            _pageOptions.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            _pageProgress.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
            _pageFinish.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;

            if (step == 0)
            {
                _stepSubtitleText.Text = "Шаг 1 из 4 — Добро пожаловать";
                _backBtn.Visibility = Visibility.Collapsed;
                _nextBtn.Content = "Далее →";
                _cancelBtn.Visibility = Visibility.Visible;
            }
            else if (step == 1)
            {
                _stepSubtitleText.Text = "Шаг 2 из 4 — Папка установки и ярлыки";
                _backBtn.Visibility = Visibility.Visible;
                _nextBtn.Content = "Установить";
                _cancelBtn.Visibility = Visibility.Visible;
            }
            else if (step == 2)
            {
                _stepSubtitleText.Text = "Шаг 3 из 4 — Установка программы";
                _backBtn.Visibility = Visibility.Collapsed;
                _nextBtn.IsEnabled = false;
                _cancelBtn.IsEnabled = false;
            }
            else if (step == 3)
            {
                _stepSubtitleText.Text = "Шаг 4 из 4 — Установка завершена";
                _backBtn.Visibility = Visibility.Collapsed;
                _cancelBtn.Visibility = Visibility.Collapsed;
                _nextBtn.IsEnabled = true;
                _nextBtn.Content = "Готово";
            }
        }

        private void OnBackClicked(object sender, RoutedEventArgs e)
        {
            if (_currentStep == 1) ShowStep(0);
        }

        private async void OnNextClicked(object sender, RoutedEventArgs e)
        {
            if (_currentStep == 0)
            {
                ShowStep(1);
            }
            else if (_currentStep == 1)
            {
                string targetDir = _pathTextBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(targetDir))
                {
                    MessageBox.Show(this, "Укажите корректную папку установки.", "Установка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                await RunInstallationAsync(new InstallOptions
                {
                    InstallDir = targetDir,
                    CreateDesktopShortcut = _desktopShortcutCheck.IsChecked == true,
                    CreateStartMenuShortcut = _startMenuCheck.IsChecked == true,
                    RunAtWindowsStartup = _autostartCheck.IsChecked == true
                });
            }
            else if (_currentStep == 3)
            {
                if (_launchNowCheck.IsChecked == true)
                {
                    try
                    {
                        string installedExe = Path.Combine(_pathTextBox.Text.Trim(), "ModernFlyouts.exe");
                        if (File.Exists(installedExe))
                        {
                            Process.Start(new ProcessStartInfo(installedExe)
                            {
                                WorkingDirectory = _pathTextBox.Text.Trim(),
                                UseShellExecute = true
                            });
                        }
                    }
                    catch { }
                }
                Close();
            }
        }

        private async Task RunInstallationAsync(InstallOptions opts)
        {
            ShowStep(2);
            _isInstalling = true;
            _installLogList.Items.Clear();

            try
            {
                await Task.Run(() =>
                {
                    InstallerEngine.ExecuteInstall(opts, (pct, msg) =>
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _installProgressBar.Value = pct;
                            _progressPercentText.Text = pct + "%";
                            _installLogList.Items.Add("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg);
                            _installLogList.ScrollIntoView(_installLogList.Items[_installLogList.Items.Count - 1]);
                        }));
                        System.Threading.Thread.Sleep(140);
                    });
                });

                _isInstalling = false;
                _finishPathLabel.Text = opts.InstallDir;
                ShowStep(3);
            }
            catch (UnauthorizedAccessException)
            {
                _isInstalling = false;
                _cancelBtn.IsEnabled = true;
                _nextBtn.IsEnabled = true;
                ShowStep(1);

                var res = MessageBox.Show(
                    this,
                    "Для записи в выбранную системную папку требуются права администратора.\n\nПерезапустить установщик от имени администратора?",
                    "Требуются права администратора",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (res == MessageBoxResult.Yes)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location)
                        {
                            Verb = "runas",
                            UseShellExecute = true
                        });
                        Close();
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                _isInstalling = false;
                _cancelBtn.IsEnabled = true;
                _nextBtn.IsEnabled = true;
                ShowStep(1);
                MessageBox.Show(this, "Ошибка при установке:\n" + ex.Message, "Ошибка установки", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                }
            }

            if (silent)
            {
                bool existing;
                var opts = new InstallOptions
                {
                    InstallDir = InstallerEngine.GetDefaultInstallDir(out existing),
                    CreateDesktopShortcut = true,
                    CreateStartMenuShortcut = true,
                    RunAtWindowsStartup = true
                };
                InstallerEngine.ExecuteInstall(opts, null);
                return 0;
            }

            var app = new Application();
            app.Run(new SetupWizardWindow());
            return 0;
        }
    }
}
