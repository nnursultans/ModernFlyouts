using System;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace ModernFlyouts.Core
{
    public class AppSettings
    {
        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ModernFlyoutsClone");

        private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.xml");
        private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "ModernFlyouts";

        public static AppSettings Current { get; private set; }
        public static event EventHandler SettingsChanged;

        static AppSettings()
        {
            Current = new AppSettings();
        }

        public AppSettings()
        {
            // Language ("Auto", "en", "ru", "es", "de", "fr", "tr", "zh", "ja")
            Language = "Auto";

            // Modules
            AudioModuleEnabled = true;
            ShowMediaInAudioFlyout = true;
            ShowVolumeOnMediaKeys = true;
            VolumeWheelStep = 2;
            VolumeKeyStep = 2;
            ShowOnTrackChange = false;
            BrightnessModuleEnabled = true;
            AirplaneModeModuleEnabled = true;
            MicrophoneModuleEnabled = true;
            TouchpadModuleEnabled = true;
            DisplayModuleEnabled = true;
            ShowQuickControlsInFlyout = true;
            LockKeysModuleEnabled = true;
            CapsLockEnabled = true;
            NumLockEnabled = true;
            ScrollLockEnabled = true;
            InsertKeyEnabled = true;

            // Appearance & Eye-Care
            Theme = "System";
            AccentColorMode = "Windows";
            AdaptiveAppColorEnabled = true;
            EyeCareScreenFilterMode = "Browser"; // "Off", "Browser", "Always"
            EyeCareIntensityPercent = 18;
            EyeCareTone = "Amber"; // "Amber", "Sage", "Peach"
            UseAcrylicBlur = true;
            CornerStyle = "Auto"; // "Auto", "Rounded", "Sharp"
            FlyoutOpacity = 0.86;
            FlyoutScale = 1.0;
            TopBarMode = "Hover";
            EnableAnimations = true;

            // Position & Display
            TargetMonitor = "Primary"; // "Primary", "Cursor"
            AlignmentPreset = "TopLeft";
            CustomLeft = 48.0;
            CustomTop = 48.0;
            HideTimeoutMs = 3000;

            // System behavior
            GlobalSummonHotkeyEnabled = true;
            HideDefaultWindowsOSD = true;
            RunAtStartup = false;
            FlyoutsPaused = false;
        }

        // Language
        public string Language { get; set; }

        // Modules
        public bool AudioModuleEnabled { get; set; }
        public bool ShowMediaInAudioFlyout { get; set; }
        public bool ShowVolumeOnMediaKeys { get; set; }
        public int VolumeWheelStep { get; set; }
        public int VolumeKeyStep { get; set; }
        public bool ShowOnTrackChange { get; set; }
        public bool BrightnessModuleEnabled { get; set; }
        public bool AirplaneModeModuleEnabled { get; set; }
        public bool MicrophoneModuleEnabled { get; set; }
        public bool TouchpadModuleEnabled { get; set; }
        public bool DisplayModuleEnabled { get; set; }
        public bool ShowQuickControlsInFlyout { get; set; }
        public bool LockKeysModuleEnabled { get; set; }
        public bool CapsLockEnabled { get; set; }
        public bool NumLockEnabled { get; set; }
        public bool ScrollLockEnabled { get; set; }
        public bool InsertKeyEnabled { get; set; }

        // Appearance & Eye-Care
        public string Theme { get; set; }
        public string AccentColorMode { get; set; }
        public bool AdaptiveAppColorEnabled { get; set; }
        public string EyeCareScreenFilterMode { get; set; }
        public int EyeCareIntensityPercent { get; set; }
        public string EyeCareTone { get; set; }
        public bool UseAcrylicBlur { get; set; }
        public string CornerStyle { get; set; }
        public double FlyoutOpacity { get; set; }
        public double FlyoutScale { get; set; }
        public string TopBarMode { get; set; }
        public bool EnableAnimations { get; set; }

        // Position & Display
        public string TargetMonitor { get; set; }
        public string AlignmentPreset { get; set; }
        public double CustomLeft { get; set; }
        public double CustomTop { get; set; }
        public int HideTimeoutMs { get; set; }

        // System behavior
        public bool GlobalSummonHotkeyEnabled { get; set; }
        public bool HideDefaultWindowsOSD { get; set; }
        public bool RunAtStartup { get; set; }
        public bool FlyoutsPaused { get; set; }

        public static void Load()
        {
            bool hasSettingsFile = File.Exists(SettingsPath);
            try
            {
                if (hasSettingsFile)
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using (var stream = File.OpenRead(SettingsPath))
                    {
                        var loaded = serializer.Deserialize(stream) as AppSettings;
                        if (loaded != null)
                        {
                            Current = loaded;
                        }
                    }
                }
            }
            catch
            {
                Current = new AppSettings();
                hasSettingsFile = false;
            }

            if (!hasSettingsFile)
            {
                // Fresh install or accidental deletion: restore from Google Account sync / persistent mirror if available
                AppSettings restored = GoogleAccountSync.TryRestoreLocalMirror();
                if (restored != null)
                {
                    Current = restored;
                    hasSettingsFile = true;
                }
                else if (IsStartupRegistryEnabled())
                {
                    Current.RunAtStartup = true;
                }

                // On fresh Desktop PC installs without a touchpad, disable laptop-only modules by default
                if (!hasSettingsFile && DeviceDetector.IsDesktop && !DeviceDetector.HasTouchpad)
                {
                    Current.TouchpadModuleEnabled = false;
                    Current.BrightnessModuleEnabled = false;
                }

                // Also kick off async cloud check from Google Drive appDataFolder if account is linked
                GoogleAccountSync.TryRestoreFromCloudOnFreshInstallAsync();
            }

            Current.ClampValues();
        }

        private static bool IsStartupRegistryEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, false))
                {
                    if (key == null) return false;
                    string val = key.GetValue(StartupValueName) as string;
                    return !string.IsNullOrWhiteSpace(val);
                }
            }
            catch
            {
                return false;
            }
        }

        private static System.Windows.Threading.DispatcherTimer _saveTimer;
        private static bool _savePending;

        // UI updates immediately; the disk write is debounced so dragging a slider
        // does not rewrite settings.xml and the registry on every tick.
        public void Save(bool notify = true)
        {
            ClampValues();
            _savePending = true;

            var app = System.Windows.Application.Current;
            if (app != null)
            {
                if (_saveTimer == null)
                {
                    _saveTimer = new System.Windows.Threading.DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(400)
                    };
                    _saveTimer.Tick += (s, e) =>
                    {
                        _saveTimer.Stop();
                        FlushPendingSave();
                    };
                }
                _saveTimer.Stop();
                _saveTimer.Start();
            }
            else
            {
                FlushPendingSave();
            }

            if (notify)
            {
                NotifyChanged();
            }
        }

        public static void FlushPendingSave()
        {
            if (!_savePending) return;
            _savePending = false;
            if (_saveTimer != null) _saveTimer.Stop();

            var settings = Current;
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                // Write to a temp file first so a crash mid-write cannot corrupt settings.xml
                string tmp = SettingsPath + ".tmp";
                try
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    {
                        serializer.Serialize(stream, settings);
                    }

                    if (File.Exists(SettingsPath))
                    {
                        File.Replace(tmp, SettingsPath, null);
                    }
                    else
                    {
                        File.Move(tmp, SettingsPath);
                    }
                }
                finally
                {
                    if (File.Exists(tmp))
                    {
                        try { File.Delete(tmp); } catch { }
                    }
                }

                settings.ApplyStartupRegistry();
                GoogleAccountSync.NotifySettingsSaved(SettingsPath);
            }
            catch (Exception ex)
            {
                Logger.Error("Saving settings", ex);
            }
        }

        public static void NotifyChanged()
        {
            var handler = SettingsChanged;
            if (handler != null)
            {
                handler(Current, EventArgs.Empty);
            }
        }

        public static void ResetToDefaults()
        {
            var fresh = new AppSettings();
            fresh.ClampValues();
            Current = fresh;
            LocalizationManager.ApplyLanguage(fresh.Language);
            ThemeManager.ApplyCurrentTheme();
            fresh.Save(notify: true);
        }

        public void ExportPreset(string filePath)
        {
            ClampValues();
            var serializer = new XmlSerializer(typeof(AppSettings));
            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                serializer.Serialize(stream, this);
            }
        }

        public static bool ImportPreset(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return false;
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (var stream = File.OpenRead(filePath))
                {
                    var imported = serializer.Deserialize(stream) as AppSettings;
                    if (imported == null) return false;

                    // Preserve system startup choice while applying theme/layout/module preset
                    bool prevStartup = Current.RunAtStartup;
                    imported.RunAtStartup = prevStartup;
                    imported.ClampValues();
                    Current = imported;
                    LocalizationManager.ApplyLanguage(Current.Language);
                    ThemeManager.ApplyCurrentTheme();
                    Current.Save(notify: true);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool ApplyXmlStream(Stream xmlStream, bool preserveStartup, bool saveToDisk)
        {
            try
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                var imported = serializer.Deserialize(xmlStream) as AppSettings;
                if (imported == null) return false;

                if (preserveStartup)
                {
                    imported.RunAtStartup = Current.RunAtStartup;
                }
                imported.ClampValues();
                Current = imported;
                LocalizationManager.ApplyLanguage(Current.Language);
                ThemeManager.ApplyCurrentTheme();
                if (saveToDisk)
                {
                    Current.Save(notify: true);
                }
                else
                {
                    NotifyChanged();
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool UseRoundedCorners()
        {
            if (string.Equals(CornerStyle, "Sharp", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        private void ClampValues()
        {
            if (string.IsNullOrWhiteSpace(Language)) Language = "Auto";
            if (string.IsNullOrWhiteSpace(CornerStyle)) CornerStyle = "Auto";
            if (FlyoutOpacity < 0.25) FlyoutOpacity = 0.25;
            if (FlyoutOpacity > 1.0) FlyoutOpacity = 1.0;
            if (FlyoutScale < 0.85) FlyoutScale = 0.85;
            if (FlyoutScale > 1.25) FlyoutScale = 1.25;
            if (HideTimeoutMs < 650) HideTimeoutMs = 650;
            if (HideTimeoutMs > 15000) HideTimeoutMs = 15000;
            if (EyeCareIntensityPercent < 5) EyeCareIntensityPercent = 5;
            if (EyeCareIntensityPercent > 55) EyeCareIntensityPercent = 55;
            if (string.IsNullOrWhiteSpace(EyeCareScreenFilterMode)) EyeCareScreenFilterMode = "Off";
            if (string.IsNullOrWhiteSpace(EyeCareTone)) EyeCareTone = "Amber";
            if (VolumeWheelStep < 1) VolumeWheelStep = 1;
            if (VolumeWheelStep > 10) VolumeWheelStep = 10;
            if (VolumeKeyStep < 1) VolumeKeyStep = 1;
            if (VolumeKeyStep > 10) VolumeKeyStep = 10;
            if (string.IsNullOrWhiteSpace(Theme)) Theme = "System";
            if (string.IsNullOrWhiteSpace(AccentColorMode)) AccentColorMode = "Windows";
            if (string.IsNullOrWhiteSpace(TopBarMode)) TopBarMode = "Hover";
            if (string.IsNullOrWhiteSpace(AlignmentPreset)) AlignmentPreset = "TopLeft";
            if (string.IsNullOrWhiteSpace(TargetMonitor)) TargetMonitor = "Primary";
        }

        public void ApplyStartupRegistry()
        {
            if (NativeMethods.IsPackagedMsix) return;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, true))
                {
                    if (key == null) return;
                    if (RunAtStartup)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(StartupValueName, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                }
            }
            catch
            {
            }
        }
    }
}
