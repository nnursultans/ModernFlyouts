using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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

[assembly: AssemblyTitle("SwiftFlyouts Setup")]
[assembly: AssemblyDescription("SwiftFlyouts Setup Wizard (Fluent Design OSD)")]
[assembly: AssemblyProduct("SwiftFlyouts Installer")]
[assembly: AssemblyCompany("Nurik228")]
[assembly: AssemblyVersion("1.5.1.0")]
[assembly: AssemblyFileVersion("1.5.1.0")]

namespace ModernFlyouts.Setup
{
    internal static class SetupNative
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static void ApplyDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int dark = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
        }
    }

    internal static class SetupLocale
    {
        public static string CurrentLang = DetectInitialLang();

        private static string DetectInitialLang()
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            if (iso == "ru" || iso == "zh" || iso == "fr") return iso;
            return "en";
        }

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // key -> [en, ru, zh, fr]
            { "WinTitle", new[] {
                "SwiftFlyouts 1.5.1 Setup",
                "Установка SwiftFlyouts 1.5.1",
                "SwiftFlyouts 1.5.1 安装程序",
                "Installation de SwiftFlyouts 1.5.1"
            } },
            { "BannerTitle", new[] {
                "SwiftFlyouts Setup Wizard",
                "Мастер установки SwiftFlyouts",
                "SwiftFlyouts 安装向导",
                "Assistant d'installation SwiftFlyouts"
            } },
            { "Step1", new[] {
                "Step 1 of 4 — Welcome",
                "Шаг 1 из 4 — Добро пожаловать",
                "第 1 步（共 4 步）— 欢迎",
                "Étape 1 sur 4 — Bienvenue"
            } },
            { "Step2", new[] {
                "Step 2 of 4 — Destination & Shortcuts",
                "Шаг 2 из 4 — Папка установки и ярлыки",
                "第 2 步（共 4 步）— 安装路径与快捷方式",
                "Étape 2 sur 4 — Dossier et raccourcis"
            } },
            { "Step3", new[] {
                "Step 3 of 4 — Installing",
                "Шаг 3 из 4 — Установка программы",
                "第 3 步（共 4 步）— 正在安装",
                "Étape 3 sur 4 — Installation en cours"
            } },
            { "Step4", new[] {
                "Step 4 of 4 — Completed",
                "Шаг 4 из 4 — Установка завершена",
                "第 4 步（共 4 步）— 安装完成",
                "Étape 4 sur 4 — Terminé"
            } },
            { "WelcomeTitle", new[] {
                "Welcome to SwiftFlyouts 1.5.1 Setup",
                "Добро пожаловать в установщик SwiftFlyouts 1.5.1",
                "欢迎使用 SwiftFlyouts 1.5.1 安装程序",
                "Bienvenue dans l'installation de SwiftFlyouts 1.5.1"
            } },
            { "WelcomeDesc", new[] {
                "Replaces legacy Windows hardware indicators with Fluent Design OSD flyouts featuring DWM Acrylic blur, 9 languages, multi-session SMTC media controls, and multi-monitor support.",
                "Заменяет стандартные системные индикаторы Windows на панели Fluent Design с размытием Acrylic, 9 языками, управлением несколькими плеерами SMTC и поддержкой нескольких мониторов.",
                "将传统 Windows 硬件提示替换为 Fluent Design 浮窗，支持 DWM 亚克力模糊、9 种界面语言、多播放器 SMTC 媒体控制与多显示器支持。",
                "Remplace les indicateurs système Windows classiques par des panneaux Fluent Design avec flou Acrylique DWM, 9 langues, contrôle média SMTC multi-sessions et support multi-écrans."
            } },
            { "Bullet1", new[] {
                "Audio & Media (SMTC): device name, artwork, interactive seekbar & session switcher",
                "Звук и медиа (SMTC): имя устройства, обложка, перемотка и выбор плеера",
                "音频与媒体 (SMTC)：输出设备名称、专辑封面、进度条拖动与播放器切换",
                "Audio et média (SMTC) : nom du périphérique, pochette, barre de progression et changement de lecteur"
            } },
            { "Bullet2", new[] {
                "Display Brightness, Airplane Mode, and Caps / Num / Scroll Lock / Insert indicators",
                "Яркость экрана, режим «В самолёте» и индикаторы Caps / Num / Scroll / Insert",
                "屏幕亮度、飞行模式以及 Caps / Num / Scroll Lock / Insert 锁定键提示",
                "Luminosité de l'écran, mode Avion et indicateurs Caps / Num / Scroll Lock / Inser"
            } },
            { "Bullet3", new[] {
                "9 built-in UI languages, Windows Accent sync, Flyout scale & multi-monitor placement",
                "9 языков интерфейса, синхронизация акцента Windows, масштаб и выбор монитора",
                "内置 9 种界面语言、Windows 主题色同步、浮窗缩放与多显示器定位",
                "9 langues intégrées, synchronisation de la couleur d'accent Windows, échelle et placement multi-écrans"
            } },
            { "Bullet4", new[] {
                "Non-activating overlay (never steals game focus) + Quick Summon (Ctrl + Alt + F)",
                "Работа без перехвата фокуса в играх + быстрый вызов по Ctrl + Alt + F",
                "无焦点浮窗（不抢占游戏焦点）+ 快捷呼出 (Ctrl + Alt + F)",
                "Affichage sans prise de focus (idéal en jeu) + appel rapide (Ctrl + Alt + F)"
            } },
            { "ExistingFmt", new[] {
                "Existing installation detected ({0}). Setup will upgrade the installed files.",
                "Обнаружена установленная версия ({0}). Мастер обновит файлы программы.",
                "检测到已安装的版本 ({0})，安装程序将自动升级现有文件。",
                "Installation existante détectée ({0}). L'assistant mettra à jour les fichiers."
            } },
            { "DestTitle", new[] {
                "Destination Folder",
                "Папка установки",
                "安装目录",
                "Dossier de destination"
            } },
            { "Browse", new[] {
                "Browse...",
                "Обзор...",
                "浏览...",
                "Parcourir..."
            } },
            { "SpaceFmt", new[] {
                "Space required: ~0.5 MB   |   Space available: {0}",
                "Требуется на диске: ~0.5 МБ   |   Доступно: {0}",
                "所需空间：约 0.5 MB   |   可用空间：{0}",
                "Espace requis : ~0,5 Mo   |   Espace disponible : {0}"
            } },
            { "OptsTitle", new[] {
                "Additional Options",
                "Дополнительные параметры",
                "附加选项",
                "Options supplémentaires"
            } },
            { "OptDesktop", new[] {
                "Create a Desktop shortcut",
                "Создать ярлык на Рабочем столе",
                "创建桌面快捷方式",
                "Créer un raccourci sur le Bureau"
            } },
            { "OptStart", new[] {
                "Create Start Menu shortcuts",
                "Добавить ярлыки в меню «Пуск»",
                "在「开始」菜单创建快捷方式",
                "Créer des raccourcis dans le menu Démarrer"
            } },
            { "OptStartup", new[] {
                "Launch SwiftFlyouts automatically at Windows startup",
                "Запускать SwiftFlyouts автоматически при входе в Windows",
                "随 Windows 开机自动启动 SwiftFlyouts",
                "Lancer SwiftFlyouts automatiquement au démarrage de Windows"
            } },
            { "InstallingHeader", new[] {
                "Installing application files and configuring shortcuts...",
                "Выполняется установка файлов и настройка ярлыков...",
                "正在安装程序文件并配置快捷方式...",
                "Installation des fichiers et configuration des raccourcis..."
            } },
            { "FinishTitle", new[] {
                "SwiftFlyouts 1.5.1 has been installed!",
                "SwiftFlyouts 1.5.1 успешно установлен!",
                "SwiftFlyouts 1.5.1 安装完成！",
                "SwiftFlyouts 1.5.1 a été installé !"
            } },
            { "FinishSub", new[] {
                "The application is registered in Windows and ready to use.",
                "Программа зарегистрирована в системе и готова к работе.",
                "程序已在 Windows 中注册，现在即可使用。",
                "L'application est enregistrée dans Windows et prête à être utilisée."
            } },
            { "FinishLoc", new[] {
                "Installed location:",
                "Установлено в каталог:",
                "安装位置：",
                "Emplacement d'installation :"
            } },
            { "FinishUninstHint", new[] {
                "You can uninstall SwiftFlyouts anytime from Windows Settings → Apps → Installed apps or via the Start Menu.",
                "Удалить программу можно в любой момент через «Параметры Windows → Приложения → Установленные приложения» или из меню «Пуск».",
                "您随时可以在「Windows 设置 → 应用 → 已安装的应用」或「开始」菜单中卸载 SwiftFlyouts。",
                "Vous pouvez désinstaller SwiftFlyouts à tout moment depuis Paramètres Windows → Applications → Applications installées ou via le menu Démarrer."
            } },
            { "LaunchNow", new[] {
                "Launch SwiftFlyouts now",
                "Запустить SwiftFlyouts сейчас",
                "立即启动 SwiftFlyouts",
                "Lancer SwiftFlyouts maintenant"
            } },
            { "Cancel", new[] {
                "Cancel",
                "Отмена",
                "取消",
                "Annuler"
            } },
            { "Back", new[] {
                "← Back",
                "← Назад",
                "← 上一步",
                "← Retour"
            } },
            { "Next", new[] {
                "Next →",
                "Далее →",
                "下一步 →",
                "Suivant →"
            } },
            { "Install", new[] {
                "Install",
                "Установить",
                "安装",
                "Installer"
            } },
            { "Finish", new[] {
                "Finish",
                "Готово",
                "完成",
                "Terminer"
            } }
        };

        public static string Get(string key)
        {
            string[] arr;
            if (!Table.TryGetValue(key, out arr)) return key;
            if (CurrentLang == "ru") return arr[1];
            if (CurrentLang == "zh") return arr[2];
            if (CurrentLang == "fr") return arr[3];
            return arr[0];
        }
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
        public const string AppVersion = "1.5.1";
        public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SwiftFlyouts";
        public const string LegacyUninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts";
        public const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string GetDefaultInstallDir(out bool existingDetected)
        {
            existingDetected = false;
            foreach (string regPath in new[] { UninstallRegPath, LegacyUninstallRegPath })
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(regPath, false))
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
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "Programs", "SwiftFlyouts");
        }

        public static void ExecuteInstall(InstallOptions opts, Action<int, string> progressCallback)
        {
            Report(progressCallback, 8, "Stopping any running instance of SwiftFlyouts...");
            StopRunningProcesses();

            Report(progressCallback, 22, "Preparing installation directory: " + opts.InstallDir);
            if (!Directory.Exists(opts.InstallDir))
            {
                Directory.CreateDirectory(opts.InstallDir);
            }

            string appExePath = Path.Combine(opts.InstallDir, "SwiftFlyouts.exe");
            string uninstallExePath = Path.Combine(opts.InstallDir, "Uninstall.exe");
            string iconPath = Path.Combine(opts.InstallDir, "SwiftFlyouts.ico");

            Report(progressCallback, 45, "Extracting SwiftFlyouts.exe (v" + AppVersion + ")...");
            ExtractCompressedResource("Payload.SwiftFlyouts.exe.gz", appExePath);

            // Clean up legacy ModernFlyouts files & shortcuts if upgrading in-place
            foreach (string oldFile in new[] { "ModernFlyouts.exe", "ModernFlyouts.ico" })
            {
                string legacyPath = Path.Combine(opts.InstallDir, oldFile);
                if (File.Exists(legacyPath)) { try { File.Delete(legacyPath); } catch { } }
            }
            try
            {
                string oldDesktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "ModernFlyouts.lnk");
                if (File.Exists(oldDesktopLnk)) File.Delete(oldDesktopLnk);

                string oldStartDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts");
                if (Directory.Exists(oldStartDir)) Directory.Delete(oldStartDir, true);

                string oldStartLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "ModernFlyouts.lnk");
                if (File.Exists(oldStartLnk)) File.Delete(oldStartLnk);
            }
            catch { }

            Report(progressCallback, 65, "Extracting icon resources and Uninstall.exe...");
            ExtractCompressedResource("Payload.Uninstall.exe.gz", uninstallExePath);
            ExtractCompressedResource("Payload.SwiftFlyouts.ico.gz", iconPath);

            if (opts.CreateStartMenuShortcut)
            {
                Report(progressCallback, 78, "Creating Start Menu shortcuts...");
                string startMenuFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "SwiftFlyouts");
                if (!Directory.Exists(startMenuFolder))
                {
                    Directory.CreateDirectory(startMenuFolder);
                }

                CreateWindowsShortcut(
                    Path.Combine(startMenuFolder, "SwiftFlyouts.lnk"),
                    appExePath,
                    opts.InstallDir,
                    "SwiftFlyouts — Fluent Design System Flyouts",
                    iconPath);

                CreateWindowsShortcut(
                    Path.Combine(startMenuFolder, "Uninstall SwiftFlyouts.lnk"),
                    uninstallExePath,
                    opts.InstallDir,
                    "Uninstall SwiftFlyouts from your computer",
                    uninstallExePath + ",0");
            }

            if (opts.CreateDesktopShortcut)
            {
                Report(progressCallback, 86, "Creating Desktop shortcut...");
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "SwiftFlyouts.lnk");
                CreateWindowsShortcut(
                    desktopLnk,
                    appExePath,
                    opts.InstallDir,
                    "SwiftFlyouts — Fluent Design System Flyouts",
                    iconPath);
            }

            Report(progressCallback, 92, "Registering application in Windows Installed Apps & Default Apps...");
            RegisterUninstallerInWindows(opts.InstallDir, appExePath, uninstallExePath, iconPath);
            RegisterDefaultAppsAndAssociations(appExePath, iconPath);

            Report(progressCallback, 97, "Configuring Windows startup preferences...");
            ConfigureAutostart(opts.RunAtWindowsStartup, appExePath);

            Report(progressCallback, 100, "Installation completed successfully!");
        }

        private static void Report(Action<int, string> cb, int pct, string message)
        {
            if (cb != null) cb(pct, message);
        }

        private static void StopRunningProcesses()
        {
            foreach (string procName in new[] { "SwiftFlyouts", "ModernFlyouts" })
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName(procName))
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
        }

        private static void ExtractCompressedResource(string resourceName, string targetFile)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream(resourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Missing embedded installer payload: " + resourceName);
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

        private static void RegisterUninstallerInWindows(string installDir, string appExePath, string uninstallExePath, string iconPath)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
                {
                    if (key == null) return;

                    long totalBytes = 0;
                    if (File.Exists(appExePath)) totalBytes += new FileInfo(appExePath).Length;
                    if (File.Exists(uninstallExePath)) totalBytes += new FileInfo(uninstallExePath).Length;
                    int sizeKb = Math.Max(150, (int)(totalBytes / 1024));

                    string displayIcon = File.Exists(iconPath) ? iconPath : (appExePath + ",0");

                    key.SetValue("DisplayName", "SwiftFlyouts");
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", "Nurik228");
                    key.SetValue("URLInfoAbout", "https://github.com/nnursultans/ModernFlyouts");
                    key.SetValue("DisplayIcon", displayIcon);
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    key.SetValue("UninstallString", "\"" + uninstallExePath + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninstallExePath + "\" /S");
                    key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
                try { Registry.CurrentUser.DeleteSubKeyTree(LegacyUninstallRegPath, false); } catch { }
            }
            catch { }
        }

        private static void RegisterDefaultAppsAndAssociations(string appExePath, string iconPath)
        {
            try
            {
                string effectiveIcon = File.Exists(iconPath) ? iconPath : (appExePath + ",0");
                string openCmd = "\"" + appExePath + "\" \"%1\"";

                using (var capKey = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities"))
                {
                    if (capKey != null)
                    {
                        capKey.SetValue("ApplicationName", "ModernFlyouts");
                        capKey.SetValue("ApplicationDescription", "Modern Fluent Design System Flyouts (OSD) for Windows");
                        capKey.SetValue("ApplicationIcon", effectiveIcon);
                    }
                }
                using (var fa = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\FileAssociations"))
                {
                    if (fa != null) fa.SetValue(".mflyout", "ModernFlyouts.Preset");
                }
                using (var ua = Registry.CurrentUser.CreateSubKey(@"Software\ModernFlyouts\Capabilities\URLAssociations"))
                {
                    if (ua != null) ua.SetValue("modernflyouts", "ModernFlyouts.Protocol");
                }
                using (var ra = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                {
                    if (ra != null) ra.SetValue("ModernFlyouts", @"Software\ModernFlyouts\Capabilities");
                }

                using (var ext = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout"))
                {
                    if (ext != null) ext.SetValue("", "ModernFlyouts.Preset");
                }
                using (var owp = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.mflyout\OpenWithProgids"))
                {
                    if (owp != null) owp.SetValue("ModernFlyouts.Preset", "");
                }

                CreateProgId(@"Software\Classes\ModernFlyouts.Preset", "ModernFlyouts Theme & Layout Preset", effectiveIcon, openCmd, false);
                CreateProgId(@"Software\Classes\ModernFlyouts.Protocol", "URL:ModernFlyouts Protocol", effectiveIcon, openCmd, true);
                CreateProgId(@"Software\Classes\modernflyouts", "URL:ModernFlyouts Protocol", effectiveIcon, openCmd, true);

                using (var appK = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\ModernFlyouts.exe"))
                {
                    if (appK != null) appK.SetValue("FriendlyAppName", "ModernFlyouts");
                }
                using (var appIco = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\ModernFlyouts.exe\DefaultIcon"))
                {
                    if (appIco != null) appIco.SetValue("", effectiveIcon);
                }
                using (var sup = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\ModernFlyouts.exe\SupportedTypes"))
                {
                    if (sup != null) sup.SetValue(".mflyout", "");
                }
                using (var appCmd = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\ModernFlyouts.exe\shell\open\command"))
                {
                    if (appCmd != null) appCmd.SetValue("", openCmd);
                }

                SetupNative.SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        private static void CreateProgId(string subKey, string desc, string icon, string cmd, bool isProto)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(subKey))
            {
                if (k == null) return;
                k.SetValue("", desc);
                if (isProto) k.SetValue("URL Protocol", "");
            }
            using (var ik = Registry.CurrentUser.CreateSubKey(subKey + @"\DefaultIcon"))
            {
                if (ik != null) ik.SetValue("", icon);
            }
            using (var ck = Registry.CurrentUser.CreateSubKey(subKey + @"\shell\open\command"))
            {
                if (ck != null) ck.SetValue("", cmd);
            }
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

        private int _currentStep = 0;
        private bool _isInstalling;
        private bool _existingDetected;
        private string _detectedDir = string.Empty;

        private TextBlock _bannerTitleText;
        private TextBlock _stepSubtitleText;
        private ComboBox _langPicker;
        private Grid _pagesHost;
        private FrameworkElement _pageWelcome;
        private FrameworkElement _pageOptions;
        private FrameworkElement _pageProgress;
        private FrameworkElement _pageFinish;

        private TextBlock _welcomeTitleText;
        private TextBlock _welcomeDescText;
        private TextBlock _bullet1Text;
        private TextBlock _bullet2Text;
        private TextBlock _bullet3Text;
        private TextBlock _bullet4Text;
        private TextBlock _existingNoteText;

        private TextBlock _destTitleText;
        private TextBox _pathTextBox;
        private Button _browseBtn;
        private TextBlock _diskSpaceText;
        private TextBlock _optsTitleText;
        private CheckBox _desktopShortcutCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _autostartCheck;

        private TextBlock _installingHeaderText;
        private ProgressBar _installProgressBar;
        private TextBlock _progressPercentText;
        private ListBox _installLogList;

        private TextBlock _finishTitleText;
        private TextBlock _finishSubText;
        private TextBlock _finishLocTitleText;
        private TextBlock _finishPathLabel;
        private TextBlock _finishUninstHintText;
        private CheckBox _launchNowCheck;

        private Button _backBtn;
        private Button _nextBtn;
        private Button _cancelBtn;

        public SetupWizardWindow()
        {
            _detectedDir = InstallerEngine.GetDefaultInstallDir(out _existingDetected);

            Width = 650;
            Height = 495;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = _bgBrush;
            Foreground = _textPrimary;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                SetupNative.ApplyDarkTitleBar(hwnd);
            };

            Closing += (s, e) =>
            {
                if (_isInstalling) e.Cancel = true;
            };

            BuildLayout();
            ApplyLocale();
            ShowStep(0);
        }

        private void BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top Banner with Language Switcher
            var banner = new Border
            {
                Background = _headerBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(26, 16, 26, 16)
            };

            var bannerGrid = new Grid();
            bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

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
            _bannerTitleText = new TextBlock
            {
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = _textPrimary
            };
            _stepSubtitleText = new TextBlock
            {
                FontSize = 12.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            };
            bannerTitles.Children.Add(_bannerTitleText);
            bannerTitles.Children.Add(_stepSubtitleText);

            bannerRow.Children.Add(logoBorder);
            bannerRow.Children.Add(bannerTitles);
            Grid.SetColumn(bannerRow, 0);

            _langPicker = new ComboBox
            {
                Width = 124,
                Height = 28,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _langPicker.Items.Add(new ComboBoxItem { Tag = "en", Content = "English" });
            _langPicker.Items.Add(new ComboBoxItem { Tag = "ru", Content = "Русский" });
            _langPicker.Items.Add(new ComboBoxItem { Tag = "zh", Content = "中文 (简体)" });
            _langPicker.Items.Add(new ComboBoxItem { Tag = "fr", Content = "Français" });
            foreach (ComboBoxItem ci in _langPicker.Items)
            {
                if (string.Equals(ci.Tag as string, SetupLocale.CurrentLang, StringComparison.OrdinalIgnoreCase))
                {
                    _langPicker.SelectedItem = ci;
                    break;
                }
            }
            _langPicker.SelectionChanged += (s, e) =>
            {
                var item = _langPicker.SelectedItem as ComboBoxItem;
                if (item != null && item.Tag is string)
                {
                    SetupLocale.CurrentLang = (string)item.Tag;
                    ApplyLocale();
                }
            };
            Grid.SetColumn(_langPicker, 1);

            bannerGrid.Children.Add(bannerRow);
            bannerGrid.Children.Add(_langPicker);
            banner.Child = bannerGrid;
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

            // Footer
            var footer = new Border
            {
                Background = _headerBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(26, 14, 26, 14)
            };

            var footerGrid = new Grid();
            _cancelBtn = CreateSecondaryButton("Cancel", 105);
            _cancelBtn.HorizontalAlignment = HorizontalAlignment.Left;
            _cancelBtn.Click += (s, e) => Close();

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _backBtn = CreateSecondaryButton("← Back", 105);
            _backBtn.Margin = new Thickness(0, 0, 10, 0);
            _backBtn.Click += OnBackClicked;

            _nextBtn = CreateAccentButton("Next →", 135);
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

        private void ApplyLocale()
        {
            Title = SetupLocale.Get("WinTitle");
            _bannerTitleText.Text = SetupLocale.Get("BannerTitle");
            _welcomeTitleText.Text = SetupLocale.Get("WelcomeTitle");
            _welcomeDescText.Text = SetupLocale.Get("WelcomeDesc");
            _bullet1Text.Text = SetupLocale.Get("Bullet1");
            _bullet2Text.Text = SetupLocale.Get("Bullet2");
            _bullet3Text.Text = SetupLocale.Get("Bullet3");
            _bullet4Text.Text = SetupLocale.Get("Bullet4");
            if (_existingNoteText != null)
            {
                _existingNoteText.Text = string.Format(SetupLocale.Get("ExistingFmt"), _detectedDir);
            }

            _destTitleText.Text = SetupLocale.Get("DestTitle");
            _browseBtn.Content = SetupLocale.Get("Browse");
            _optsTitleText.Text = SetupLocale.Get("OptsTitle");
            _desktopShortcutCheck.Content = SetupLocale.Get("OptDesktop");
            _startMenuCheck.Content = SetupLocale.Get("OptStart");
            _autostartCheck.Content = SetupLocale.Get("OptStartup");

            _installingHeaderText.Text = SetupLocale.Get("InstallingHeader");
            _finishTitleText.Text = SetupLocale.Get("FinishTitle");
            _finishSubText.Text = SetupLocale.Get("FinishSub");
            _finishLocTitleText.Text = SetupLocale.Get("FinishLoc");
            _finishUninstHintText.Text = SetupLocale.Get("FinishUninstHint");
            _launchNowCheck.Content = SetupLocale.Get("LaunchNow");

            _cancelBtn.Content = SetupLocale.Get("Cancel");
            _backBtn.Content = SetupLocale.Get("Back");
            RefreshDiskSpaceInfo();
            UpdateStepLabels();
        }

        private UIElement LoadEmbeddedLogoOrGlyph()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (Stream res = asm.GetManifestResourceStream("Payload.SwiftFlyouts.ico.gz"))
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
            var stack = new StackPanel();
            _welcomeTitleText = new TextBlock
            {
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            stack.Children.Add(_welcomeTitleText);

            _welcomeDescText = new TextBlock
            {
                FontSize = 12.8,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            };
            stack.Children.Add(_welcomeDescText);

            var featuresCard = CreateCard();
            var featStack = new StackPanel();
            featStack.Children.Add(CreateBulletRow("\uE995", out _bullet1Text));
            featStack.Children.Add(CreateBulletRow("\uE706", out _bullet2Text));
            featStack.Children.Add(CreateBulletRow("\uE774", out _bullet3Text));
            featStack.Children.Add(CreateBulletRow("\uE790", out _bullet4Text));
            featuresCard.Child = featStack;
            stack.Children.Add(featuresCard);

            if (_existingDetected)
            {
                _existingNoteText = new TextBlock
                {
                    FontSize = 12,
                    Foreground = _accentBrush,
                    TextWrapping = TextWrapping.Wrap
                };
                var updateNote = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(30, 96, 205, 255)),
                    BorderBrush = _accentBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 8, 0, 0),
                    Child = _existingNoteText
                };
                stack.Children.Add(updateNote);
            }

            return stack;
        }

        private UIElement CreateBulletRow(string glyph, out TextBlock textBlock)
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
            textBlock = new TextBlock
            {
                FontSize = 12.6,
                Foreground = _textPrimary,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 530,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(textBlock);
            return row;
        }

        private FrameworkElement CreateOptionsPage()
        {
            var stack = new StackPanel();

            var dirCard = CreateCard();
            var dirStack = new StackPanel();
            _destTitleText = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            dirStack.Children.Add(_destTitleText);

            var pathGrid = new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _pathTextBox = new TextBox
            {
                Text = _detectedDir,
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

            _browseBtn = CreateSecondaryButton("Browse...", 108);
            _browseBtn.Height = 32;
            _browseBtn.Margin = new Thickness(8, 0, 0, 0);
            _browseBtn.Click += OnBrowseFolderClicked;
            Grid.SetColumn(_browseBtn, 1);

            pathGrid.Children.Add(_pathTextBox);
            pathGrid.Children.Add(_browseBtn);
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

            var optsCard = CreateCard();
            optsCard.Margin = new Thickness(0, 12, 0, 0);
            var optsStack = new StackPanel();
            _optsTitleText = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            };
            optsStack.Children.Add(_optsTitleText);

            _desktopShortcutCheck = CreateCheckBox("", true);
            _startMenuCheck = CreateCheckBox("", true);
            _autostartCheck = CreateCheckBox("", true);

            optsStack.Children.Add(_desktopShortcutCheck);
            optsStack.Children.Add(_startMenuCheck);
            optsStack.Children.Add(_autostartCheck);
            optsCard.Child = optsStack;
            stack.Children.Add(optsCard);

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
            string freeStr = "N/A";
            try
            {
                string root = Path.GetPathRoot(_pathTextBox.Text.Trim());
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady)
                    {
                        double gb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                        freeStr = gb.ToString("0.0") + " GB";
                    }
                }
            }
            catch { }

            _diskSpaceText.Text = string.Format(SetupLocale.Get("SpaceFmt"), freeStr);
        }

        private void OnBrowseFolderClicked(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = SetupLocale.Get("DestTitle");
                dlg.ShowNewFolderButton = true;
                if (Directory.Exists(_pathTextBox.Text))
                {
                    dlg.SelectedPath = _pathTextBox.Text;
                }

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string selected = dlg.SelectedPath;
                    if (!selected.EndsWith("SwiftFlyouts", StringComparison.OrdinalIgnoreCase))
                    {
                        selected = Path.Combine(selected, "SwiftFlyouts");
                    }
                    _pathTextBox.Text = selected;
                }
            }
        }

        private FrameworkElement CreateProgressPage()
        {
            var stack = new StackPanel();
            var topRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            _installingHeaderText = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            };
            topRow.Children.Add(_installingHeaderText);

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
                Height = 205,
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
            _finishTitleText = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textPrimary
            };
            _finishSubText = new TextBlock
            {
                FontSize = 12.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 2, 0, 0)
            };
            heroTexts.Children.Add(_finishTitleText);
            heroTexts.Children.Add(_finishSubText);
            heroRow.Children.Add(heroTexts);
            heroCard.Child = heroRow;
            stack.Children.Add(heroCard);

            var detailsCard = CreateCard();
            detailsCard.Margin = new Thickness(0, 12, 0, 14);
            var detailsStack = new StackPanel();
            _finishLocTitleText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = _textSecondary
            };
            _finishPathLabel = new TextBlock
            {
                Text = "",
                FontSize = 12.5,
                Foreground = _textPrimary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 8)
            };
            _finishUninstHintText = new TextBlock
            {
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap
            };
            detailsStack.Children.Add(_finishLocTitleText);
            detailsStack.Children.Add(_finishPathLabel);
            detailsStack.Children.Add(_finishUninstHintText);
            detailsCard.Child = detailsStack;
            stack.Children.Add(detailsCard);

            _launchNowCheck = CreateCheckBox("", true);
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

        private void UpdateStepLabels()
        {
            if (_currentStep == 0)
            {
                _stepSubtitleText.Text = SetupLocale.Get("Step1");
                _nextBtn.Content = SetupLocale.Get("Next");
            }
            else if (_currentStep == 1)
            {
                _stepSubtitleText.Text = SetupLocale.Get("Step2");
                _nextBtn.Content = SetupLocale.Get("Install");
            }
            else if (_currentStep == 2)
            {
                _stepSubtitleText.Text = SetupLocale.Get("Step3");
            }
            else if (_currentStep == 3)
            {
                _stepSubtitleText.Text = SetupLocale.Get("Step4");
                _nextBtn.Content = SetupLocale.Get("Finish");
            }
        }

        private void ShowStep(int step)
        {
            _currentStep = step;
            _pageWelcome.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
            _pageOptions.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            _pageProgress.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
            _pageFinish.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;

            _backBtn.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            _cancelBtn.Visibility = step < 3 ? Visibility.Visible : Visibility.Collapsed;
            _langPicker.IsEnabled = step != 2;

            if (step == 2)
            {
                _nextBtn.IsEnabled = false;
                _cancelBtn.IsEnabled = false;
            }
            else
            {
                _nextBtn.IsEnabled = true;
                _cancelBtn.IsEnabled = true;
            }

            UpdateStepLabels();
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
                    MessageBox.Show(this, "Please specify a valid destination directory.", "Setup", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                        string installedExe = Path.Combine(_pathTextBox.Text.Trim(), "SwiftFlyouts.exe");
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
                        System.Threading.Thread.Sleep(130);
                    });
                });

                _isInstalling = false;
                _finishPathLabel.Text = opts.InstallDir;
                ShowStep(3);
            }
            catch (UnauthorizedAccessException)
            {
                _isInstalling = false;
                ShowStep(1);

                var res = MessageBox.Show(
                    this,
                    "Administrator privileges are required to install into the selected system folder.\n\nRestart Setup as Administrator?",
                    "Administrator Privileges Required",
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
                ShowStep(1);
                MessageBox.Show(this, "Installation failed:\n" + ex.Message, "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = false;
            bool createDesktop = false;
            bool runAtStartup = true;
            string customDir = null;

            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.IsNullOrWhiteSpace(a)) continue;
                    string trimmed = a.Trim();

                    if (string.Equals(trimmed, "/S", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/SILENT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/VERYSILENT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/Q", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "/QUIET", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "--silent", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "--quiet", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                    else if (string.Equals(trimmed, "/DESKTOP", StringComparison.OrdinalIgnoreCase))
                    {
                        createDesktop = true;
                    }
                    else if (string.Equals(trimmed, "/NOSTARTUP", StringComparison.OrdinalIgnoreCase))
                    {
                        runAtStartup = false;
                    }
                    else if (trimmed.StartsWith("/D=", StringComparison.OrdinalIgnoreCase))
                    {
                        customDir = trimmed.Substring(3).Trim('"');
                    }
                    else if (trimmed.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
                    {
                        customDir = trimmed.Substring(5).Trim('"');
                    }
                }
            }

            if (silent)
            {
                try
                {
                    bool existing;
                    string targetDir = !string.IsNullOrWhiteSpace(customDir)
                        ? customDir
                        : InstallerEngine.GetDefaultInstallDir(out existing);

                    var opts = new InstallOptions
                    {
                        InstallDir = targetDir,
                        CreateDesktopShortcut = createDesktop,
                        CreateStartMenuShortcut = true,
                        RunAtWindowsStartup = runAtStartup
                    };
                    InstallerEngine.ExecuteInstall(opts, null);
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            var app = new Application();
            app.Run(new SetupWizardWindow());
            return 0;
        }
    }
}
