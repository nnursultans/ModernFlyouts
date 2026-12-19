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
            // Language ("Auto", "en", "ru", "kk", "es", "de", "fr", "tr", "zh", "ja")
            Language = "Auto";

            // Modules
            AudioModuleEnabled = true;
            ShowMediaInAudioFlyout = true;
            ShowVolumeOnMediaKeys = true;
            VolumeWheelStep = 2;
            BrightnessModuleEnabled = true;
            AirplaneModeModuleEnabled = true;
            LockKeysModuleEnabled = true;
            CapsLockEnabled = true;
            NumLockEnabled = true;
            ScrollLockEnabled = true;
            InsertKeyEnabled = true;

            // Appearance
            Theme = "System";
            AccentColorMode = "Windows";
            UseAcrylicBlur = true;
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
        public bool BrightnessModuleEnabled { get; set; }
        public bool AirplaneModeModuleEnabled { get; set; }
        public bool LockKeysModuleEnabled { get; set; }
        public bool CapsLockEnabled { get; set; }
        public bool NumLockEnabled { get; set; }
        public bool ScrollLockEnabled { get; set; }
        public bool InsertKeyEnabled { get; set; }

        // Appearance
        public string Theme { get; set; }
        public string AccentColorMode { get; set; }
        public bool UseAcrylicBlur { get; set; }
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
            try
            {
                if (File.Exists(SettingsPath))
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
            }

            Current.ClampValues();
        }

        public void Save(bool notify = true)
        {
            ClampValues();
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                var serializer = new XmlSerializer(typeof(AppSettings));
                using (var stream = new FileStream(SettingsPath, FileMode.Create, FileAccess.Write))
                {
                    serializer.Serialize(stream, this);
                }

                ApplyStartupRegistry();
            }
            catch
            {
            }

            if (notify)
            {
                NotifyChanged();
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

        private void ClampValues()
        {
            if (string.IsNullOrWhiteSpace(Language)) Language = "Auto";
            if (FlyoutOpacity < 0.25) FlyoutOpacity = 0.25;
            if (FlyoutOpacity > 1.0) FlyoutOpacity = 1.0;
            if (FlyoutScale < 0.85) FlyoutScale = 0.85;
            if (FlyoutScale > 1.25) FlyoutScale = 1.25;
            if (HideTimeoutMs < 800) HideTimeoutMs = 800;
            if (HideTimeoutMs > 15000) HideTimeoutMs = 15000;
            if (VolumeWheelStep < 1) VolumeWheelStep = 1;
            if (VolumeWheelStep > 10) VolumeWheelStep = 10;
            if (string.IsNullOrWhiteSpace(Theme)) Theme = "System";
            if (string.IsNullOrWhiteSpace(AccentColorMode)) AccentColorMode = "Windows";
            if (string.IsNullOrWhiteSpace(TopBarMode)) TopBarMode = "Hover";
            if (string.IsNullOrWhiteSpace(AlignmentPreset)) AlignmentPreset = "TopLeft";
            if (string.IsNullOrWhiteSpace(TargetMonitor)) TargetMonitor = "Primary";
        }

        public void ApplyStartupRegistry()
        {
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
