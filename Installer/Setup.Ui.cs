// SwiftFlyouts Setup - Windows 11 Fluent wizard controller & 4-language localization (EN / RU / ZH / FR). Strict C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace SwiftFlyoutsSetup
{
    // ---------------------------------------------------------------- localization (en / ru / zh / fr)
    internal static class Loc
    {
        private static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>();
        private static int idx;

        public static string Code
        {
            get
            {
                if (idx == 1) return "ru";
                if (idx == 2) return "zh";
                if (idx == 3) return "fr";
                return "en";
            }
            set
            {
                if (value == "ru") idx = 1;
                else if (value == "zh") idx = 2;
                else if (value == "fr") idx = 3;
                else idx = 0;
            }
        }

        public static void DetectFromSystem()
        {
            string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            if (c == "ru" || c == "zh" || c == "fr") Code = c;
            else Code = "en";
        }

        public static string T(string key)
        {
            string[] v;
            return D.TryGetValue(key, out v) ? v[idx] : key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        private static void A(string key, string en, string ru, string zh, string fr)
        {
            D[key] = new string[] { en, ru, zh, fr };
        }

        static Loc()
        {
            A("title",
                "SwiftFlyouts Setup",
                "Установка SwiftFlyouts",
                "SwiftFlyouts 安装向导",
                "Installation de SwiftFlyouts");

            A("crumb",
                "STEP {0} OF 4",
                "ШАГ {0} ИЗ 4",
                "第 {0} / 4 步",
                "ÉTAPE {0} SUR 4");

            A("step1", "Welcome", "Приветствие", "欢迎", "Bienvenue");
            A("step2", "Options", "Параметры", "安装选项", "Options");
            A("step3", "Installing", "Установка", "正在安装", "Installation");
            A("step4", "Finish", "Готово", "完成", "Terminé");

            A("sidebar.tag",
                "Modern Fluent Design system flyouts for Windows 10 & 11",
                "Современные системные панели Fluent Design для Windows 10 и 11",
                "适用于 Windows 10 与 11 的现代 Fluent Design 系统浮窗",
                "Panneaux système Fluent Design modernes pour Windows 10 et 11");

            A("sidebar.noadmin",
                "Per-user install · No admin required",
                "Установка в профиль · Без прав админа",
                "当前用户安装 · 无需管理员权限",
                "Installation utilisateur · Sans droits admin");

            A("w.title",
                "Welcome to SwiftFlyouts",
                "Добро пожаловать в SwiftFlyouts",
                "欢迎安装 SwiftFlyouts",
                "Bienvenue dans SwiftFlyouts");

            A("w.title.upd",
                "Update SwiftFlyouts",
                "Обновление SwiftFlyouts",
                "更新 SwiftFlyouts",
                "Mettre à jour SwiftFlyouts");

            A("w.sub",
                "Replaces legacy Windows volume, media, brightness, and lock-key indicators with hardware-accelerated Fluent Design flyouts.",
                "Заменяет стандартные индикаторы громкости, медиа, яркости и клавиш Windows на быстрые панели в стиле Fluent Design.",
                "将传统 Windows 音量、媒体、亮度和按键指示器替换为硬件加速的 Fluent Design 浮窗。",
                "Remplace les indicateurs Windows de volume, média, luminosité et touches par des panneaux Fluent Design fluides.");

            A("w.ver", "v{0} · x64", "v{0} · x64", "v{0} · x64", "v{0} · x64");
            A("w.ver.upd", "{0} → {1}", "{0} → {1}", "{0} → {1}", "{0} → {1}");

            A("w.updbanner",
                "Existing installation detected ({0}). Setup will upgrade files while keeping all your settings and presets.",
                "Обнаружена установленная версия ({0}). Файлы будут обновлены с сохранением всех ваших настроек и пресетов.",
                "检测到已安装版本 ({0})。安装程序将在保留所有设置与预设的前提下升级文件。",
                "Installation existante détectée ({0}). Les fichiers seront mis à jour en conservant vos paramètres et préréglages.");

            A("f1.t",
                "Fluent Acrylic & Gradient Themes",
                "Акриловое размытие и градиенты",
                "亚克力模糊与渐变主题",
                "Flou Acrylique et dégradés Fluent");
            A("f1.d",
                "Hardware DWM Acrylic blur, Light/Dark modes, Windows accent sync, and vibrant gradient presets.",
                "Аппаратный DWM Acrylic, светлая и тёмная темы, синхронизация с Windows и градиентные акценты.",
                "硬件级 DWM 亚克力模糊、深浅色主题、Windows 主题色同步与精美渐变配色。",
                "Flou DWM Acrylique matériel, thèmes clair/sombre, couleur d'accent Windows et dégradés.");

            A("f2.t",
                "Audio, SMTC Media & Hardware OSD",
                "Звук, плеер SMTC и системные индикаторы",
                "音频、SMTC 媒体与硬件提示",
                "Audio, lecteur SMTC et indicateurs");
            A("f2.d",
                "Output device detection, album artwork, interactive seekbar, multi-player switcher, brightness & lock keys.",
                "Имя аудиоустройства, обложка трека, перемотка, переключение плееров, яркость экрана и клавиши Lock.",
                "输出设备识别、专辑封面、进度拖动、多播放器切换、屏幕亮度与锁定键提示。",
                "Périphérique audio, pochette, barre de progression, multi-lecteurs, luminosité et touches Lock.");

            A("f3.t",
                "Game-Safe Overlay & 8 Languages",
                "Без перехвата фокуса в играх · 8 языков",
                "游戏无焦点干扰 · 内置 8 种语言",
                "Sans perte de focus en jeu · 8 langues");
            A("f3.d",
                "Never steals focus from full-screen apps, supports multi-monitor placement, Ctrl+Alt+F & .mflyout presets.",
                "Не сворачивает полноэкранные игры, выбор монитора, быстрый вызов Ctrl+Alt+F и пресеты .mflyout.",
                "绝不抢占全屏游戏焦点，支持多显示器定位、Ctrl+Alt+F 快捷呼出与 .mflyout 预设。",
                "Ne vole jamais le focus en plein écran, placement multi-écrans, Ctrl+Alt+F et préréglages .mflyout.");

            A("o.title",
                "Installation options",
                "Параметры установки",
                "安装选项",
                "Options d'installation");
            A("o.title.upd",
                "Update options",
                "Параметры обновления",
                "更新选项",
                "Options de mise à jour");
            A("o.dir",
                "Destination folder",
                "Папка установки",
                "安装文件夹",
                "Dossier d'installation");
            A("o.resetdir",
                "Reset default",
                "По умолчанию",
                "恢复默认",
                "Par défaut");
            A("o.browse",
                "Browse…",
                "Обзор…",
                "浏览…",
                "Parcourir…");
            A("o.space.full",
                "Required: ~{0} MB   ·   Available on {1}: {2}",
                "Требуется: ~{0} МБ   ·   Доступно на {1}: {2}",
                "所需空间：约 {0} MB   ·   {1} 可用空间：{2}",
                "Espace requis : ~{0} Mo   ·   Disponible sur {1} : {2}");
            A("o.space.short",
                "Required space: ~{0} MB",
                "Требуется на диске: ~{0} МБ",
                "所需磁盘空间：约 {0} MB",
                "Espace requis : ~{0} Mo");

            A("o.desktop",
                "Create Desktop shortcut",
                "Ярлык на Рабочем столе",
                "创建桌面快捷方式",
                "Raccourci sur le Bureau");
            A("o.desktop.d",
                "Place a quick-launch SwiftFlyouts icon on your Desktop",
                "Добавить иконку быстрого запуска SwiftFlyouts на Рабочий стол",
                "在桌面上放置 SwiftFlyouts 快速启动图标",
                "Ajouter une icône SwiftFlyouts sur votre Bureau");

            A("o.menu",
                "Add to Start Menu",
                "Добавить в меню «Пуск»",
                "添加到「开始」菜单",
                "Ajouter au menu Démarrer");
            A("o.menu.d",
                "Register shortcuts in Windows Start Menu and search",
                "Создать папку программы в меню «Пуск» и поиске Windows",
                "在 Windows「开始」菜单与搜索中创建快捷方式",
                "Créer les raccourcis dans le menu Démarrer et la recherche");

            A("o.auto",
                "Start automatically with Windows",
                "Запускать вместе с Windows",
                "开机自动启动",
                "Démarrer avec Windows");
            A("o.auto.d",
                "Launch silently in the system tray when you sign in",
                "Тихий автозапуск в системном трее при входе в систему",
                "登录 Windows 时在系统托盘中静默启动",
                "Lancer automatiquement dans la barre d'état à la connexion");

            A("o.launch",
                "Launch SwiftFlyouts now",
                "Запустить SwiftFlyouts сейчас",
                "立即启动 SwiftFlyouts",
                "Lancer SwiftFlyouts maintenant");
            A("o.launch.d",
                "Start in the system tray and activate Fluent OSD indicators immediately",
                "Открыть в системном трее и сразу включить индикаторы Fluent Design",
                "立即在系统托盘中运行并启用 Fluent OSD 浮窗",
                "Démarrer dans la barre d'état et activer immédiatement les panneaux");

            A("o.baddir",
                "Please choose a valid folder path on a local drive.",
                "Укажите корректный путь к папке на локальном диске.",
                "请选择本地磁盘上的有效文件夹路径。",
                "Veuillez choisir un dossier valide sur un disque local.");

            A("i.title",
                "Installing SwiftFlyouts…",
                "Установка SwiftFlyouts…",
                "正在安装 SwiftFlyouts…",
                "Installation de SwiftFlyouts…");
            A("i.title.upd",
                "Updating SwiftFlyouts…",
                "Обновление SwiftFlyouts…",
                "正在更新 SwiftFlyouts…",
                "Mise à jour de SwiftFlyouts…");
            A("i.sub",
                "Extracting application files and configuring Windows integration. This takes just a moment.",
                "Распаковка файлов программы и настройка интеграции с Windows. Это займёт пару секунд.",
                "正在解压程序文件并配置 Windows 集成，只需片刻。",
                "Extraction des fichiers et configuration de l'intégration Windows en cours.");
            A("i.loghdr",
                "ACTIVITY LOG",
                "ЖУРНАЛ УСТАНОВКИ",
                "安装日志",
                "JOURNAL D'ACTIVITÉ");

            A("s.0", "Preparing destination", "Подготовка папки", "正在准备安装目录", "Préparation du dossier");
            A("s.1", "Closing running instances", "Закрытие запущенных копий", "正在关闭运行中的进程", "Fermeture des instances actives");
            A("s.2", "Extracting application files", "Распаковка файлов программы", "正在解压程序文件", "Extraction des fichiers");
            A("s.3", "Creating shortcuts", "Создание ярлыков", "正在创建快捷方式", "Création des raccourcis");
            A("s.4", "Registering in Windows", "Регистрация в Windows", "正在注册 Windows 组件", "Enregistrement dans Windows");
            A("s.5", "Completed", "Завершено", "已完成", "Terminé");

            A("d.ok",
                "SwiftFlyouts is ready!",
                "SwiftFlyouts успешно установлен!",
                "SwiftFlyouts 安装完成！",
                "SwiftFlyouts est prêt !");
            A("d.ok.upd",
                "Updated to v{0}!",
                "Обновлено до версии {0}!",
                "已成功更新至 v{0}！",
                "Mis à jour vers v{0} !");
            A("d.oksub",
                "SwiftFlyouts {0} has been configured and registered on your PC.",
                "Программа SwiftFlyouts {0} зарегистрирована в системе и готова к работе.",
                "SwiftFlyouts {0} 已在您的电脑上配置并注册完成。",
                "SwiftFlyouts {0} est configuré et enregistré sur votre PC.");
            A("d.loc",
                "INSTALLED FOLDER",
                "ПАПКА УСТАНОВКИ",
                "安装位置",
                "DOSSIER D'INSTALLATION");
            A("d.open",
                "Open folder",
                "Открыть папку",
                "打开文件夹",
                "Ouvrir le dossier");
            A("d.hint",
                "You can uninstall SwiftFlyouts anytime from Windows Settings → Apps → Installed apps or via the Start Menu.",
                "Удалить программу можно в любой момент через «Параметры Windows → Приложения → Установленные приложения» или меню «Пуск».",
                "您随时可以在「Windows 设置 → 应用 → 已安装的应用」或「开始」菜单中卸载 SwiftFlyouts。",
                "Vous pouvez désinstaller SwiftFlyouts à tout moment depuis Paramètres Windows → Applications → Applications installées.");

            A("d.fail",
                "Installation did not complete",
                "Не удалось завершить установку",
                "安装未能完成",
                "L'installation a échoué");
            A("d.failsub",
                "An error occurred and any partial changes were automatically rolled back.",
                "Произошла ошибка, все частичные изменения были автоматически отменены.",
                "发生错误，所有未完成的更改已自动回滚。",
                "Une erreur s'est produite et les modifications ont été annulées.");
            A("d.log",
                "Open setup log",
                "Открыть журнал",
                "打开安装日志",
                "Ouvrir le journal");

            A("b.back", "← Back", "← Назад", "← 上一步", "← Retour");
            A("b.next", "Next →", "Далее →", "下一步 →", "Suivant →");
            A("b.install", "Install", "Установить", "立即安装", "Installer");
            A("b.update", "Update", "Обновить", "立即更新", "Mettre à jour");
            A("b.finish", "Finish", "Готово", "完成", "Terminer");
            A("b.close", "Close", "Закрыть", "关闭", "Fermer");
            A("b.cancel", "Cancel", "Отмена", "取消", "Annuler");

            A("q.cancel",
                "Exit SwiftFlyouts Setup?",
                "Прервать установку SwiftFlyouts?",
                "确定要退出 SwiftFlyouts 安装向导吗？",
                "Quitter l'installation de SwiftFlyouts ?");
            A("q.admin",
                "Administrator privileges are required to write to the selected folder.\n\nRestart Setup as Administrator?",
                "Для установки в выбранную системную папку требуются права администратора.\n\nПерезапустить установщик от имени администратора?",
                "写入所选文件夹需要管理员权限。\n\n是否以管理员身份重新启动安装程序？",
                "Des droits d'administrateur sont requis pour ce dossier.\n\nRelancer l'assistant en tant qu'administrateur ?");
            A("q.running",
                "Another SwiftFlyouts Setup window is already open.",
                "Мастер установки SwiftFlyouts уже запущен.",
                "另一个 SwiftFlyouts 安装程序已在运行中。",
                "Une autre fenêtre d'installation SwiftFlyouts est déjà ouverte.");
            A("q.payload",
                "This installer package is incomplete or corrupted. Please download SwiftFlyouts_Setup.exe again.",
                "Файл установщика повреждён. Пожалуйста, скачайте SwiftFlyouts_Setup.exe заново.",
                "安装包不完整或已损坏，请重新下载 SwiftFlyouts_Setup.exe。",
                "Ce fichier d'installation est endommagé. Veuillez retélécharger SwiftFlyouts_Setup.exe.");
        }
    }

    internal sealed class Args
    {
        public bool Silent;
        public string Dir;
        public bool ForceDesktop, NoDesktop, NoMenu;
        public bool ForceAutostart, NoAutostart;
        public bool Launch;

        public static Args Parse(string[] argv)
        {
            Args a = new Args();
            if (argv == null) return a;
            foreach (string raw in argv)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string s = raw.Trim();
                string u = s.ToUpperInvariant();
                if (u == "/S" || u == "/SILENT" || u == "/VERYSILENT" || u == "/Q" || u == "/QUIET" || u == "--SILENT" || u == "--QUIET")
                    a.Silent = true;
                else if (u == "/DESKTOP") a.ForceDesktop = true;
                else if (u == "/NODESKTOP") a.NoDesktop = true;
                else if (u == "/NOSTARTMENU") a.NoMenu = true;
                else if (u == "/AUTOSTART") a.ForceAutostart = true;
                else if (u == "/NOSTARTUP" || u == "/NOAUTOSTART") a.NoAutostart = true;
                else if (u == "/LAUNCH") a.Launch = true;
                else if (u.StartsWith("/D=")) a.Dir = s.Substring(3).Trim('"');
                else if (u.StartsWith("/DIR=")) a.Dir = s.Substring(5).Trim('"');
            }
            return a;
        }
    }

    // ---------------------------------------------------------------- entry point
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] argv)
        {
            Loc.DetectFromSystem();
            Args args = Args.Parse(argv);

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\SwiftFlyouts_Setup_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    if (!args.Silent)
                    {
                        MessageBox.Show(Loc.T("q.running"), Loc.T("title"), MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    return 2;
                }
                if (!Payload.IsComplete())
                {
                    if (!args.Silent)
                    {
                        MessageBox.Show(Loc.T("q.payload"), Loc.T("title"), MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    return 3;
                }
                if (args.Silent) return RunSilent(args);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                WizardController wiz = new WizardController(args);
                return app.Run(wiz.Window);
            }
        }

        private static int RunSilent(Args a)
        {
            ExistingInstall existing = ExistingInstall.Detect();
            InstallOptions o = new InstallOptions();
            o.Dir = !string.IsNullOrEmpty(a.Dir) ? a.Dir : (existing != null ? existing.RecommendedDir : AppInfo.DefaultDir);
            o.LegacyMigrateFromDir = existing != null ? existing.LegacyMigrateDir : null;
            o.Desktop = a.ForceDesktop ? true : (a.NoDesktop ? false : (existing == null));
            o.StartMenu = !a.NoMenu;
            o.Autostart = a.NoAutostart ? false : (a.ForceAutostart ? true : ExistingInstall.AutostartEnabled(true));
            o.Launch = a.Launch;

            SetupEngine eng = new SetupEngine(o);
            try
            {
                eng.Run();
                if (o.Launch) WizardController.Launch(eng.ExePath);
                return 0;
            }
            catch
            {
                return 1;
            }
        }
    }

    // ---------------------------------------------------------------- wizard controller
    internal sealed class WizardController
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private readonly Window win;
        private readonly InstallOptions opt = new InstallOptions();
        private readonly ExistingInstall existing;
        private readonly string payloadVersion;
        private readonly double requiredMb;
        private int page;
        private bool installing;
        private bool succeeded;
        private bool allowClose;
        private string exePath;
        private string errorText;

        public Window Window { get { return win; } }

        public WizardController(Args args)
        {
            existing = ExistingInstall.Detect();
            payloadVersion = Payload.Version();
            requiredMb = Payload.EstimatedMegabytes();

            opt.Dir = !string.IsNullOrEmpty(args.Dir) ? args.Dir : (existing != null ? existing.RecommendedDir : AppInfo.DefaultDir);
            opt.LegacyMigrateFromDir = existing != null ? existing.LegacyMigrateDir : null;
            opt.Desktop = !args.NoDesktop;
            opt.StartMenu = !args.NoMenu;
            opt.Autostart = args.NoAutostart ? false : (args.ForceAutostart ? true : ExistingInstall.AutostartEnabled(true));
            opt.Launch = true;

            win = (Window)XamlReader.Parse(WindowXaml.Text);
            ApplyCustomWindowChrome();
            LoadEmbeddedBrandIcon();
            Wire();
            ApplyLocalization();
            ShowPage(0, false);
        }

        private void ApplyCustomWindowChrome()
        {
            try
            {
                WindowChrome chrome = new WindowChrome();
                chrome.CaptionHeight = 0;
                chrome.CornerRadius = new CornerRadius(12);
                chrome.GlassFrameThickness = new Thickness(1);
                chrome.ResizeBorderThickness = new Thickness(0);
                chrome.UseAeroCaptionButtons = false;
                WindowChrome.SetWindowChrome(win, chrome);
            }
            catch { }
        }

        private void LoadEmbeddedBrandIcon()
        {
            try
            {
                using (Stream s = Payload.Open(AppInfo.IconName))
                {
                    if (s == null) return;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        IconBitmapDecoder dec = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        if (dec.Frames.Count > 0)
                        {
                            BitmapFrame best = dec.Frames[0];
                            foreach (BitmapFrame fr in dec.Frames)
                            {
                                if (fr.PixelWidth > best.PixelWidth) best = fr;
                            }
                            win.Icon = best;
                            Image img = F<Image>("BrandIcon");
                            if (img != null)
                            {
                                img.Source = best;
                                img.Visibility = Visibility.Visible;
                                El("BrandGlyph").Visibility = Visibility.Collapsed;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // -- helpers
        private T F<T>(string name) where T : class { return win.FindName(name) as T; }
        private TextBlock Tb(string n) { return F<TextBlock>(n); }
        private Button Bt(string n) { return F<Button>(n); }
        private CheckBox Cb(string n) { return F<CheckBox>(n); }
        private FrameworkElement El(string n) { return F<FrameworkElement>(n); }
        private static Brush BrushFrom(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        private bool IsUpdate { get { return existing != null; } }

        public static void Launch(string exe)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                Process.Start(psi);
            }
            catch { }
        }

        private void DragWindow(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                try { win.DragMove(); } catch { }
            }
        }

        // -- wiring
        private void Wire()
        {
            win.SourceInitialized += delegate
            {
                try
                {
                    IntPtr h = new WindowInteropHelper(win).Handle;
                    int dark = 1;
                    if (DwmSetWindowAttribute(h, 20, ref dark, 4) != 0)
                    {
                        DwmSetWindowAttribute(h, 19, ref dark, 4);
                    }
                    // Windows 11 native DWM rounded corners (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2)
                    int roundPref = 2;
                    DwmSetWindowAttribute(h, 33, ref roundPref, 4);
                }
                catch { }
            };
            win.Closing += OnClosing;

            El("TopDragBar").MouseLeftButtonDown += DragWindow;
            El("SidebarDrag").MouseLeftButtonDown += DragWindow;

            Bt("MinBtn").Click += delegate { win.WindowState = WindowState.Minimized; };
            Bt("CloseBtn").Click += delegate { win.Close(); };

            Bt("BackBtn").Click += delegate { if (page == 1 && !installing) ShowPage(0, true); };
            Bt("NextBtn").Click += OnNext;
            Bt("CancelBtn").Click += delegate { win.Close(); };
            Bt("BrowseBtn").Click += OnBrowse;
            Bt("ResetDirBtn").Click += delegate
            {
                F<TextBox>("DirBox").Text = AppInfo.DefaultDir;
            };
            Bt("FinOpenBtn").Click += delegate
            {
                try
                {
                    string folder = Path.GetDirectoryName(exePath ?? Path.Combine(opt.Dir, "x"));
                    if (Directory.Exists(folder)) Process.Start("explorer.exe", "\"" + folder + "\"");
                }
                catch { }
            };
            Bt("FinLogBtn").Click += delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo(SetupEngine.LogPath) { UseShellExecute = true });
                }
                catch { }
            };

            F<RadioButton>("LangEn").Checked += delegate { SetLang("en"); };
            F<RadioButton>("LangRu").Checked += delegate { SetLang("ru"); };
            F<RadioButton>("LangZh").Checked += delegate { SetLang("zh"); };
            F<RadioButton>("LangFr").Checked += delegate { SetLang("fr"); };

            string c = Loc.Code;
            string radioName = c == "ru" ? "LangRu" : (c == "zh" ? "LangZh" : (c == "fr" ? "LangFr" : "LangEn"));
            F<RadioButton>(radioName).IsChecked = true;

            Cb("DesktopSw").IsChecked = opt.Desktop;
            Cb("MenuSw").IsChecked = opt.StartMenu;
            Cb("AutoSw").IsChecked = opt.Autostart;

            TextBox dirBox = F<TextBox>("DirBox");
            dirBox.Text = opt.Dir;
            dirBox.TextChanged += delegate
            {
                El("P2Error").Visibility = Visibility.Collapsed;
                UpdateDiskSpaceAndResetLink();
            };
        }

        private void SetLang(string code)
        {
            if (Loc.Code == code) return;
            Loc.Code = code;
            ApplyLocalization();
        }

        private void ApplyLocalization()
        {
            win.Title = Loc.T("title");
            Tb("SideTag").Text = Loc.T("sidebar.tag");
            Tb("SideNoAdmin").Text = Loc.T("sidebar.noadmin");
            for (int i = 1; i <= 4; i++) Tb("Step" + i).Text = Loc.T("step" + i);

            Tb("SideVerText").Text = IsUpdate && !string.IsNullOrEmpty(existing.Version) && existing.Version != payloadVersion
                ? Loc.F("w.ver.upd", existing.Version, payloadVersion)
                : Loc.F("w.ver", payloadVersion);

            Tb("P1Title").Text = Loc.T(IsUpdate ? "w.title.upd" : "w.title");
            Tb("P1Sub").Text = Loc.T("w.sub");

            if (IsUpdate)
            {
                El("UpdBanner").Visibility = Visibility.Visible;
                string verLabel = !string.IsNullOrEmpty(existing.Version) ? ("v" + existing.Version) : existing.CurrentDir;
                Tb("UpdBannerText").Text = Loc.F("w.updbanner", verLabel);
            }
            else
            {
                El("UpdBanner").Visibility = Visibility.Collapsed;
            }

            Tb("F1T").Text = Loc.T("f1.t"); Tb("F1D").Text = Loc.T("f1.d");
            Tb("F2T").Text = Loc.T("f2.t"); Tb("F2D").Text = Loc.T("f2.d");
            Tb("F3T").Text = Loc.T("f3.t"); Tb("F3D").Text = Loc.T("f3.d");

            Tb("P2Title").Text = Loc.T(IsUpdate ? "o.title.upd" : "o.title");
            Tb("DirLabel").Text = Loc.T("o.dir");
            Bt("ResetDirBtn").Content = "↺ " + Loc.T("o.resetdir");
            Bt("BrowseBtn").Content = Loc.T("o.browse");

            Cb("DesktopSw").Content = Loc.T("o.desktop");
            Cb("DesktopSw").Tag = Loc.T("o.desktop.d");
            Cb("MenuSw").Content = Loc.T("o.menu");
            Cb("MenuSw").Tag = Loc.T("o.menu.d");
            Cb("AutoSw").Content = Loc.T("o.auto");
            Cb("AutoSw").Tag = Loc.T("o.auto.d");

            Tb("P2Error").Text = Loc.T("o.baddir");

            Tb("P3Title").Text = Loc.T(IsUpdate ? "i.title.upd" : "i.title");
            Tb("P3Sub").Text = Loc.T("i.sub");
            Tb("LogHeader").Text = Loc.T("i.loghdr");

            Tb("FinLocLabel").Text = Loc.T("d.loc");
            Bt("FinOpenBtn").Content = Loc.T("d.open");
            Bt("FinLogBtn").Content = Loc.T("d.log");
            Cb("FinLaunchSw").Content = Loc.T("o.launch");
            Cb("FinLaunchSw").Tag = Loc.T("o.launch.d");
            Tb("FinHint").Text = Loc.T("d.hint");

            UpdateDiskSpaceAndResetLink();
            if (page == 3) FillFinishPage();
            UpdateButtons();
            UpdateSteps();
        }

        private void UpdateDiskSpaceAndResetLink()
        {
            TextBox dirBox = F<TextBox>("DirBox");
            if (dirBox == null) return;

            string raw = (dirBox.Text ?? "").Trim().Trim('"');
            bool isDefault = string.Equals(raw.TrimEnd('\\', '/'), AppInfo.DefaultDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            El("ResetDirBtn").Visibility = isDefault ? Visibility.Collapsed : Visibility.Visible;

            string reqStr = requiredMb.ToString("0.0", CultureInfo.InvariantCulture);
            try
            {
                if (!string.IsNullOrEmpty(raw))
                {
                    string root = Path.GetPathRoot(raw);
                    if (!string.IsNullOrEmpty(root))
                    {
                        DriveInfo di = new DriveInfo(root);
                        if (di.IsReady)
                        {
                            double freeGb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                            string freeLabel = freeGb >= 1.0
                                ? (freeGb.ToString("0.0") + " GB")
                                : ((di.AvailableFreeSpace / (1024.0 * 1024.0)).ToString("0") + " MB");
                            Tb("SpaceText").Text = Loc.F("o.space.full", reqStr, root.TrimEnd('\\'), freeLabel);
                            return;
                        }
                    }
                }
            }
            catch { }

            Tb("SpaceText").Text = Loc.F("o.space.short", reqStr);
        }

        // -- navigation
        private void ShowPage(int p, bool animate)
        {
            page = p;
            for (int i = 0; i < 4; i++)
            {
                FrameworkElement pg = El("Page" + (i + 1));
                pg.Visibility = (i == p) ? Visibility.Visible : Visibility.Collapsed;
                if (i == p && animate)
                {
                    pg.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(200))));
                }
            }
            if (p == 1)
            {
                El("P2Error").Visibility = Visibility.Collapsed;
                UpdateDiskSpaceAndResetLink();
            }
            El("LangBar").IsEnabled = !installing;
            UpdateButtons();
            UpdateSteps();
        }

        private void UpdateButtons()
        {
            Button back = Bt("BackBtn"), next = Bt("NextBtn"), cancel = Bt("CancelBtn"), close = Bt("CloseBtn");
            back.Content = Loc.T("b.back");
            cancel.Content = Loc.T("b.cancel");
            back.Visibility = (page == 1) ? Visibility.Visible : Visibility.Collapsed;
            cancel.Visibility = (page == 3) ? Visibility.Collapsed : Visibility.Visible;

            back.IsEnabled = !installing;
            cancel.IsEnabled = !installing;
            next.IsEnabled = !installing;
            close.IsEnabled = !installing;

            if (page == 0) next.Content = Loc.T("b.next");
            else if (page == 1) next.Content = Loc.T(IsUpdate ? "b.update" : "b.install");
            else if (page == 2) next.Content = Loc.T(IsUpdate ? "b.update" : "b.install");
            else next.Content = Loc.T(succeeded ? "b.finish" : "b.close");
        }

        private void UpdateSteps()
        {
            Tb("StepCrumb").Text = Loc.F("crumb", page + 1);

            Brush accent = BrushFrom("#4F8CFF");
            Brush haloActive = BrushFrom("#2B4F8CFF");
            Brush done = BrushFrom("#10B981");
            Brush idle = BrushFrom("#262A36");
            Brush transparent = Brushes.Transparent;

            for (int i = 1; i <= 4; i++)
            {
                int pageOfStep = i - 1;
                Border halo = F<Border>("Halo" + i);
                Border dot = F<Border>("Dot" + i);
                TextBlock num = Tb("Num" + i);
                TextBlock txt = Tb("Step" + i);

                bool isDone = pageOfStep < page || (page == 3 && succeeded);
                bool isActive = pageOfStep == page && !(page == 3 && succeeded);
                if (page == 3 && !succeeded && i == 4)
                {
                    isDone = false;
                    isActive = true;
                }

                halo.Background = isActive ? haloActive : transparent;
                dot.Background = isActive ? accent : (isDone ? done : idle);
                num.Text = isDone ? "\u2713" : i.ToString();
                txt.Foreground = BrushFrom(isActive ? "#FFFFFF" : (isDone ? "#D1FAE5" : "#788299"));
                txt.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;

                if (i <= 3)
                {
                    Border line = F<Border>("Line" + i);
                    if (line != null)
                    {
                        line.Background = (pageOfStep < page) ? done : idle;
                    }
                }
            }
        }

        private void OnNext(object sender, RoutedEventArgs e)
        {
            if (page == 0)
            {
                ShowPage(1, true);
                return;
            }
            if (page == 1)
            {
                if (!CollectOptions()) return;
                ShowPage(2, true);
                StartInstall();
                return;
            }
            if (page == 3)
            {
                if (succeeded && Cb("FinLaunchSw").IsChecked == true && exePath != null)
                {
                    Launch(exePath);
                }
                allowClose = true;
                win.Close();
            }
        }

        private void OnBrowse(object sender, RoutedEventArgs e)
        {
            try
            {
                using (System.Windows.Forms.FolderBrowserDialog d = new System.Windows.Forms.FolderBrowserDialog())
                {
                    d.Description = Loc.T("o.dir");
                    d.ShowNewFolderButton = true;
                    string cur = F<TextBox>("DirBox").Text;
                    try
                    {
                        if (!string.IsNullOrEmpty(cur) && Directory.Exists(cur)) d.SelectedPath = cur;
                    }
                    catch { }
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string p = d.SelectedPath;
                        if (!p.TrimEnd('\\').EndsWith(AppInfo.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            p = Path.Combine(p, AppInfo.Name);
                        }
                        F<TextBox>("DirBox").Text = p;
                    }
                }
            }
            catch { }
        }

        private bool CollectOptions()
        {
            string dir = (F<TextBox>("DirBox").Text ?? "").Trim().Trim('"');
            string full = null;
            try
            {
                if (dir.Length > 0) full = Path.GetFullPath(dir);
            }
            catch { full = null; }

            bool ok = full != null && Path.IsPathRooted(full) && full.Length > 3 && !full.StartsWith(@"\\");
            if (!ok)
            {
                El("P2Error").Visibility = Visibility.Visible;
                return false;
            }

            opt.Dir = full;
            opt.Desktop = Cb("DesktopSw").IsChecked == true;
            opt.StartMenu = Cb("MenuSw").IsChecked == true;
            opt.Autostart = Cb("AutoSw").IsChecked == true;
            return true;
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (allowClose || page == 3) return;
            if (installing)
            {
                e.Cancel = true;
                return;
            }
            if (page < 2)
            {
                MessageBoxResult r = MessageBox.Show(win, Loc.T("q.cancel"), Loc.T("title"), MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) e.Cancel = true;
            }
        }

        // -- installation
        private void StartInstall()
        {
            installing = true;
            succeeded = false;
            errorText = null;
            El("LangBar").IsEnabled = false;
            UpdateButtons();
            F<TextBox>("LogBox").Clear();

            ProgressBar pb = F<ProgressBar>("ProgBar");
            pb.BeginAnimation(ProgressBar.ValueProperty, null);
            pb.Value = 0;
            Tb("PctText").Text = "0%";
            Tb("StepNow").Text = Loc.T("s.0");

            SetupEngine engine = new SetupEngine(opt);
            engine.PaceMs = 135;
            engine.Report = delegate(SetupStep step, int pct, string msg)
            {
                SetupStep st = step;
                int pc = pct;
                string mg = msg;
                win.Dispatcher.BeginInvoke(new Action(delegate { OnProgress(st, pc, mg); }));
            };

            Thread t = new Thread(delegate()
            {
                Exception err = null;
                try { engine.Run(); }
                catch (Exception ex) { err = ex; }
                win.Dispatcher.BeginInvoke(new Action(delegate { OnInstallDone(engine, err); }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void OnProgress(SetupStep step, int pct, string msg)
        {
            Tb("StepNow").Text = Loc.T("s." + (int)step);
            Tb("PctText").Text = pct + "%";
            ProgressBar pb = F<ProgressBar>("ProgBar");
            pb.BeginAnimation(ProgressBar.ValueProperty, new DoubleAnimation(pct, new Duration(TimeSpan.FromMilliseconds(180))));
            TextBox log = F<TextBox>("LogBox");
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
            log.ScrollToEnd();
        }

        private void OnInstallDone(SetupEngine engine, Exception err)
        {
            installing = false;
            El("LangBar").IsEnabled = true;

            if (err is UnauthorizedAccessException)
            {
                ShowPage(1, false);
                MessageBoxResult res = MessageBox.Show(
                    win,
                    Loc.T("q.admin"),
                    Loc.T("title"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (res == MessageBoxResult.Yes)
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location);
                        psi.Verb = "runas";
                        psi.UseShellExecute = true;
                        psi.Arguments = "/D=\"" + opt.Dir + "\""
                            + (opt.Desktop ? " /DESKTOP" : " /NODESKTOP")
                            + (opt.StartMenu ? "" : " /NOSTARTMENU")
                            + (opt.Autostart ? " /AUTOSTART" : " /NOSTARTUP");
                        Process.Start(psi);
                        allowClose = true;
                        win.Close();
                        return;
                    }
                    catch { }
                }
            }

            succeeded = (err == null);
            exePath = engine.ExePath;
            errorText = (err == null) ? null : err.Message;
            FillFinishPage();
            ShowPage(3, true);
        }

        private void FillFinishPage()
        {
            Border halo = F<Border>("FinHalo");
            Border circle = F<Border>("FinCircle");
            TextBlock glyph = Tb("FinGlyph");
            if (succeeded)
            {
                halo.Background = BrushFrom("#2210B981");
                circle.Background = BrushFrom("#10B981");
                glyph.Text = "\uE73E";
                Tb("FinTitle").Text = IsUpdate ? Loc.F("d.ok.upd", payloadVersion) : Loc.T("d.ok");
                Tb("FinSub").Text = Loc.F("d.oksub", payloadVersion);
                Tb("FinPath").Text = opt.Dir;
                El("FinPathCard").Visibility = Visibility.Visible;
                El("FinErrorCard").Visibility = Visibility.Collapsed;
                El("FinLaunchCard").Visibility = Visibility.Visible;
                El("FinHint").Visibility = Visibility.Visible;
                Cb("FinLaunchSw").IsChecked = opt.Launch;
            }
            else
            {
                halo.Background = BrushFrom("#24EF4444");
                circle.Background = BrushFrom("#EF4444");
                glyph.Text = "\uE711";
                Tb("FinTitle").Text = Loc.T("d.fail");
                Tb("FinSub").Text = Loc.T("d.failsub");
                El("FinPathCard").Visibility = Visibility.Collapsed;
                F<TextBox>("FinError").Text = errorText ?? "";
                El("FinErrorCard").Visibility = Visibility.Visible;
                El("FinLaunchCard").Visibility = Visibility.Collapsed;
                El("FinHint").Visibility = Visibility.Collapsed;
            }
            UpdateButtons();
            UpdateSteps();
        }
    }
}
