using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace ModernFlyouts.Core
{
    public class AppSettings
    {
        public const int MaxSettingsFileBytes = 256 * 1024;

        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ModernFlyoutsClone");

        private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.xml");
        private static readonly string BackupPath = Path.Combine(SettingsDir, "settings.xml.bak");
        private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "ModernFlyouts";

        private static readonly HashSet<string> AllowedLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Auto", "en", "ru", "es", "de", "fr", "tr", "zh", "ja"
        };

        private static readonly HashSet<string> AllowedThemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Dark", "Light"
        };

        private static readonly HashSet<string> AllowedCornerStyles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Auto", "Rounded", "Sharp"
        };

        private static readonly HashSet<string> AllowedEyeCareModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Off", "Browser", "Always"
        };

        private static readonly HashSet<string> AllowedEyeCareTones = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Amber", "Sage", "Peach"
        };

        private static readonly HashSet<string> AllowedTopBarModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Hover", "Visible", "Collapsed", "Hidden"
        };

        private static readonly HashSet<string> AllowedAccentColorModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Windows", "Blue", "Emerald", "Violet", "Rose", "Amber", "Teal", "Indigo", "Coral", "Silver",
            "GradientSunset", "GradientOcean", "GradientAurora", "GradientNeon", "GradientGold"
        };

        private static readonly HashSet<string> AllowedTargetMonitors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Primary", "Cursor"
        };

        private static readonly HashSet<string> AllowedAlignments = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TopLeft", "TopCenter", "TopRight", "BottomLeft", "BottomCenter", "BottomRight", "Custom"
        };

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

            // System behavior & Privacy
            GlobalSummonHotkeyEnabled = true;
            HideDefaultWindowsOSD = true;
            RunAtStartup = false;
            FlyoutsPaused = false;
            AutoCheckUpdatesEnabled = true;
            GoogleAutoSyncEnabled = true;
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

        // System behavior & Privacy
        public bool GlobalSummonHotkeyEnabled { get; set; }
        public bool HideDefaultWindowsOSD { get; set; }
        public bool RunAtStartup { get; set; }
        public bool FlyoutsPaused { get; set; }
        public bool AutoCheckUpdatesEnabled { get; set; }
        public bool GoogleAutoSyncEnabled { get; set; }

        /// <summary>
        /// Safely deserializes AppSettings XML with DTD prohibited, external resolver disabled,
        /// and strict size limits to prevent XXE and billion-laughs / OOM attacks.
        /// </summary>
        public static AppSettings DeserializeSafe(Stream stream)
        {
            if (stream == null)
            {
                throw new ArgumentNullException("stream");
            }

            byte[] buffer = new byte[8192];
            using (var bounded = new MemoryStream())
            {
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (bounded.Length + read > MaxSettingsFileBytes)
                    {
                        throw new InvalidDataException("Configuration file exceeds maximum allowed size of " + MaxSettingsFileBytes + " bytes.");
                    }
                    bounded.Write(buffer, 0, read);
                }

                if (bounded.Length == 0)
                {
                    throw new InvalidDataException("Configuration stream is empty.");
                }

                bounded.Position = 0;

                var readerSettings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = MaxSettingsFileBytes,
                    MaxCharactersFromEntities = 0,
                    IgnoreComments = true,
                    IgnoreProcessingInstructions = true
                };

                using (XmlReader xmlReader = XmlReader.Create(bounded, readerSettings))
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    var loaded = serializer.Deserialize(xmlReader) as AppSettings;
                    if (loaded == null)
                    {
                        throw new InvalidDataException("Deserialized configuration was null.");
                    }
                    loaded.ClampValues();
                    return loaded;
                }
            }
        }

        public static AppSettings LoadFromFileSafe(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return null;
            }

            var fi = new FileInfo(filePath);
            if (fi.Length == 0 || fi.Length > MaxSettingsFileBytes)
            {
                throw new InvalidDataException("Configuration file size is invalid or exceeds limit: " + fi.Length + " bytes.");
            }

            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return DeserializeSafe(stream);
            }
        }

        public static AppSettings LoadWithBackupRecovery(string primaryPath, string backupPath, out bool recoveredFromBackup)
        {
            recoveredFromBackup = false;
            if (!string.IsNullOrWhiteSpace(primaryPath) && File.Exists(primaryPath))
            {
                try
                {
                    AppSettings loaded = LoadFromFileSafe(primaryPath);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning(FormatXmlErrorContext("AppSettings.Load (primary settings.xml)", ex));
                }
            }

            if (!string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath))
            {
                try
                {
                    AppSettings backup = LoadFromFileSafe(backupPath);
                    if (backup != null)
                    {
                        recoveredFromBackup = true;
                        Logger.Info("Recovered configuration from backup settings file.");
                        return backup;
                    }
                }
                catch (Exception bakEx)
                {
                    Logger.Warning(FormatXmlErrorContext("AppSettings.Load (backup settings.xml.bak)", bakEx));
                }
            }

            return null;
        }

        public static void Load()
        {
            bool recoveredFromBackup;
            AppSettings loaded = LoadWithBackupRecovery(SettingsPath, BackupPath, out recoveredFromBackup);
            bool hasSettingsFile = loaded != null;
            if (hasSettingsFile)
            {
                Current = loaded;
            }
            else
            {
                Current = new AppSettings();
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
            catch (Exception ex)
            {
                Logger.Warning("Reading startup registry entry", ex);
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

        public void SaveAtomicWithBackup(string primaryPath, string backupPath)
        {
            if (string.IsNullOrWhiteSpace(primaryPath))
            {
                throw new ArgumentException("Target settings path cannot be empty.", "primaryPath");
            }

            ClampValues();
            string dir = Path.GetDirectoryName(primaryPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmp = primaryPath + ".tmp";
            try
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    serializer.Serialize(stream, this);
                    stream.Flush(true);
                }

                if (File.Exists(primaryPath))
                {
                    File.Replace(tmp, primaryPath, string.IsNullOrWhiteSpace(backupPath) ? null : backupPath, true);
                }
                else
                {
                    File.Move(tmp, primaryPath);
                }
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                }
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
                settings.SaveAtomicWithBackup(SettingsPath, BackupPath);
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
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Export file path cannot be empty.", "filePath");
            }

            ClampValues();
            string tmp = filePath + ".tmp";
            try
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    serializer.Serialize(stream, this);
                    stream.Flush(true);
                }

                if (File.Exists(filePath))
                {
                    File.Replace(tmp, filePath, null, true);
                }
                else
                {
                    File.Move(tmp, filePath);
                }
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                }
            }
        }

        public static bool ImportPreset(string filePath)
        {
            try
            {
                AppSettings imported = LoadFromFileSafe(filePath);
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
            catch (Exception ex)
            {
                Logger.Warning(FormatXmlErrorContext("AppSettings.ImportPreset", ex));
                return false;
            }
        }

        public static bool ApplyXmlStream(Stream xmlStream, bool preserveStartup, bool saveToDisk)
        {
            try
            {
                AppSettings imported = DeserializeSafe(xmlStream);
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
            catch (Exception ex)
            {
                Logger.Warning(FormatXmlErrorContext("AppSettings.ApplyXmlStream", ex));
                return false;
            }
        }

        private static string FormatXmlErrorContext(string operation, Exception ex)
        {
            if (ex == null) return operation + " failed";
            string typeChain = ex.GetType().Name;
            if (ex.InnerException != null)
            {
                typeChain += " -> " + ex.InnerException.GetType().Name;
            }
            return operation + " failed (" + typeChain + ")";
        }

        public bool UseRoundedCorners()
        {
            if (string.Equals(CornerStyle, "Sharp", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        public void ClampValues()
        {
            if (string.IsNullOrWhiteSpace(Language) || !AllowedLanguages.Contains(Language)) Language = "Auto";
            if (string.IsNullOrWhiteSpace(CornerStyle) || !AllowedCornerStyles.Contains(CornerStyle)) CornerStyle = "Auto";
            if (double.IsNaN(FlyoutOpacity) || double.IsInfinity(FlyoutOpacity)) FlyoutOpacity = 0.86;
            if (FlyoutOpacity < 0.25) FlyoutOpacity = 0.25;
            if (FlyoutOpacity > 1.0) FlyoutOpacity = 1.0;
            if (double.IsNaN(FlyoutScale) || double.IsInfinity(FlyoutScale)) FlyoutScale = 1.0;
            if (FlyoutScale < 0.85) FlyoutScale = 0.85;
            if (FlyoutScale > 1.25) FlyoutScale = 1.25;
            if (double.IsNaN(CustomLeft) || double.IsInfinity(CustomLeft) || CustomLeft < -10000 || CustomLeft > 20000) CustomLeft = 48.0;
            if (double.IsNaN(CustomTop) || double.IsInfinity(CustomTop) || CustomTop < -10000 || CustomTop > 20000) CustomTop = 48.0;
            if (HideTimeoutMs < 650) HideTimeoutMs = 650;
            if (HideTimeoutMs > 15000) HideTimeoutMs = 15000;
            if (EyeCareIntensityPercent < 5) EyeCareIntensityPercent = 5;
            if (EyeCareIntensityPercent > 55) EyeCareIntensityPercent = 55;
            if (string.IsNullOrWhiteSpace(EyeCareScreenFilterMode) || !AllowedEyeCareModes.Contains(EyeCareScreenFilterMode)) EyeCareScreenFilterMode = "Off";
            if (string.IsNullOrWhiteSpace(EyeCareTone) || !AllowedEyeCareTones.Contains(EyeCareTone)) EyeCareTone = "Amber";
            if (VolumeWheelStep < 1) VolumeWheelStep = 1;
            if (VolumeWheelStep > 10) VolumeWheelStep = 10;
            if (VolumeKeyStep < 1) VolumeKeyStep = 1;
            if (VolumeKeyStep > 10) VolumeKeyStep = 10;
            if (string.IsNullOrWhiteSpace(Theme) || !AllowedThemes.Contains(Theme)) Theme = "System";
            if (string.IsNullOrWhiteSpace(AccentColorMode) || !AllowedAccentColorModes.Contains(AccentColorMode)) AccentColorMode = "Windows";
            if (string.IsNullOrWhiteSpace(TopBarMode) || !AllowedTopBarModes.Contains(TopBarMode)) TopBarMode = "Hover";
            if (string.IsNullOrWhiteSpace(AlignmentPreset) || !AllowedAlignments.Contains(AlignmentPreset)) AlignmentPreset = "TopLeft";
            if (!IsValidTargetMonitor(TargetMonitor)) TargetMonitor = "Primary";
        }

        private static bool IsValidTargetMonitor(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            if (AllowedTargetMonitors.Contains(target)) return true;
            if (target.StartsWith("Screen:", StringComparison.OrdinalIgnoreCase))
            {
                int idx;
                if (int.TryParse(target.Substring(7), out idx) && idx >= 0 && idx < 32)
                {
                    return true;
                }
            }
            return false;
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
            catch (Exception ex)
            {
                Logger.Warning("Updating startup registry entry", ex);
            }
        }
    }
}
