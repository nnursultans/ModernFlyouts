using System;
using System.IO;
using System.Text;
using ModernFlyouts.Core;
using Xunit;

namespace SwiftFlyouts.Tests
{
    public class AppSettingsSecurityTests
    {
        [Fact]
        public void DeserializeSafe_ValidXml_LoadsSuccessfully()
        {
            const string validXml =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<AppSettings>" +
                "  <Language>en</Language>" +
                "  <Theme>Dark</Theme>" +
                "  <HideTimeoutMs>2200</HideTimeoutMs>" +
                "  <FlyoutOpacity>0.9</FlyoutOpacity>" +
                "  <AutoCheckUpdatesEnabled>false</AutoCheckUpdatesEnabled>" +
                "</AppSettings>";

            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(validXml)))
            {
                AppSettings loaded = AppSettings.DeserializeSafe(ms);
                Assert.NotNull(loaded);
                Assert.Equal("en", loaded.Language);
                Assert.Equal("Dark", loaded.Theme);
                Assert.Equal(2200, loaded.HideTimeoutMs);
                Assert.Equal(0.9, loaded.FlyoutOpacity);
                Assert.False(loaded.AutoCheckUpdatesEnabled);
            }
        }

        [Fact]
        public void DeserializeSafe_RejectsDtdDeclaration()
        {
            const string dtdXml =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<!DOCTYPE AppSettings [" +
                "  <!ELEMENT AppSettings ANY>" +
                "]>" +
                "<AppSettings><Theme>Dark</Theme></AppSettings>";

            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(dtdXml)))
            {
                Assert.ThrowsAny<Exception>(() => AppSettings.DeserializeSafe(ms));
            }
        }

        [Fact]
        public void DeserializeSafe_RejectsExternalEntityXxe()
        {
            const string xxeXml =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<!DOCTYPE foo [ <!ENTITY xxe SYSTEM \"file:///C:/Windows/win.ini\"> ]>" +
                "<AppSettings><Theme>&xxe;</Theme></AppSettings>";

            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xxeXml)))
            {
                Assert.ThrowsAny<Exception>(() => AppSettings.DeserializeSafe(ms));
            }
        }

        [Fact]
        public void DeserializeSafe_RejectsBillionLaughsDtdPayload()
        {
            const string billionLaughs =
                "<?xml version=\"1.0\"?>" +
                "<!DOCTYPE lolz [" +
                " <!ENTITY lol \"lol\">" +
                " <!ENTITY lol2 \"&lol;&lol;&lol;&lol;&lol;\">" +
                "]>" +
                "<AppSettings><Theme>&lol2;</Theme></AppSettings>";

            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(billionLaughs)))
            {
                Assert.ThrowsAny<Exception>(() => AppSettings.DeserializeSafe(ms));
            }
        }

        [Fact]
        public void DeserializeSafe_AndLoadFromFileSafe_RejectOversizedXml()
        {
            // 1. Oversized Stream (> 256 KB)
            byte[] huge = new byte[AppSettings.MaxSettingsFileBytes + 1024];
            for (int i = 0; i < huge.Length; i++) huge[i] = (byte)' ';

            using (var ms = new MemoryStream(huge))
            {
                Assert.Throws<InvalidDataException>(() => AppSettings.DeserializeSafe(ms));
            }

            // 2. Oversized file on disk (> 256 KB) rejected before reading
            string tmp = Path.Combine(Path.GetTempPath(), "sf_huge_" + Guid.NewGuid().ToString("N") + ".mflyout");
            try
            {
                File.WriteAllBytes(tmp, huge);
                Assert.Throws<InvalidDataException>(() => AppSettings.LoadFromFileSafe(tmp));
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        [Fact]
        public void CorruptedXml_DoesNotCrashOrCorruptCurrentSettings()
        {
            var before = AppSettings.Current;
            string prevTheme = before.Theme;
            int prevTimeout = before.HideTimeoutMs;

            // 1. Corrupted stream in ApplyXmlStream returns false and leaves Current intact
            using (var corrupt = new MemoryStream(Encoding.UTF8.GetBytes("<AppSettings><Theme>Dark")))
            {
                bool ok = AppSettings.ApplyXmlStream(corrupt, preserveStartup: true, saveToDisk: false);
                Assert.False(ok);
            }

            // 2. Corrupted file in ImportPreset returns false and leaves Current intact
            string badFile = Path.Combine(Path.GetTempPath(), "sf_corrupt_" + Guid.NewGuid().ToString("N") + ".mflyout");
            try
            {
                File.WriteAllText(badFile, "not valid xml at all <<>>");
                bool imported = AppSettings.ImportPreset(badFile);
                Assert.False(imported);
            }
            finally
            {
                if (File.Exists(badFile)) File.Delete(badFile);
            }

            Assert.Same(before, AppSettings.Current);
            Assert.Equal(prevTheme, AppSettings.Current.Theme);
            Assert.Equal(prevTimeout, AppSettings.Current.HideTimeoutMs);
        }

        [Fact]
        public void ExportAndLoadFromFileSafe_ValidPreset_RoundTripsCleanly()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "swiftflyouts_test_" + Guid.NewGuid().ToString("N") + ".mflyout");
            try
            {
                var original = new AppSettings
                {
                    Language = "ru",
                    Theme = "Dark",
                    HideTimeoutMs = 2400,
                    FlyoutOpacity = 0.78,
                    AutoCheckUpdatesEnabled = false,
                    GoogleAutoSyncEnabled = false
                };

                original.ExportPreset(tempFile);
                AppSettings loaded = AppSettings.LoadFromFileSafe(tempFile);

                Assert.NotNull(loaded);
                Assert.Equal("ru", loaded.Language);
                Assert.Equal("Dark", loaded.Theme);
                Assert.Equal(2400, loaded.HideTimeoutMs);
                Assert.Equal(0.78, loaded.FlyoutOpacity);
                Assert.False(loaded.AutoCheckUpdatesEnabled);
                Assert.False(loaded.GoogleAutoSyncEnabled);

                // Also verify ApplyXmlStream applies valid preset while preserving RunAtStartup
                bool prevStartup = AppSettings.Current.RunAtStartup;
                using (var fs = File.OpenRead(tempFile))
                {
                    bool applied = AppSettings.ApplyXmlStream(fs, preserveStartup: true, saveToDisk: false);
                    Assert.True(applied);
                    Assert.Equal(prevStartup, AppSettings.Current.RunAtStartup);
                    Assert.Equal(2400, AppSettings.Current.HideTimeoutMs);
                }
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void TryRestoreLocalMirrorFromPath_ValidAndInvalidMirror_DoesNotBreakCurrentSettings()
        {
            var currentBefore = AppSettings.Current;
            string validMirror = Path.Combine(Path.GetTempPath(), "sf_mirror_ok_" + Guid.NewGuid().ToString("N") + ".xml");
            string xxeMirror = Path.Combine(Path.GetTempPath(), "sf_mirror_xxe_" + Guid.NewGuid().ToString("N") + ".xml");

            try
            {
                var expected = new AppSettings { Theme = "Light", HideTimeoutMs = 1850, Language = "en" };
                expected.ExportPreset(validMirror);

                // Valid mirror restores cleanly without mutating AppSettings.Current
                AppSettings restored = GoogleAccountSync.TryRestoreLocalMirrorFromPath(validMirror);
                Assert.NotNull(restored);
                Assert.Equal("Light", restored.Theme);
                Assert.Equal(1850, restored.HideTimeoutMs);
                Assert.Same(currentBefore, AppSettings.Current);

                // Malicious XXE mirror returns null safely and does not break AppSettings.Current
                File.WriteAllText(
                    xxeMirror,
                    "<?xml version=\"1.0\"?><!DOCTYPE x [ <!ENTITY e SYSTEM \"file:///C:/Windows/win.ini\"> ]><AppSettings><Theme>&e;</Theme></AppSettings>");

                AppSettings rejected = GoogleAccountSync.TryRestoreLocalMirrorFromPath(xxeMirror);
                Assert.Null(rejected);
                Assert.Same(currentBefore, AppSettings.Current);
            }
            finally
            {
                if (File.Exists(validMirror)) File.Delete(validMirror);
                if (File.Exists(xxeMirror)) File.Delete(xxeMirror);
            }
        }

        [Fact]
        public void ClampValues_NormalizesOutOfRangeAndInvalidValues()
        {
            var s = new AppSettings
            {
                Language = "invalid-lang",
                Theme = "NeonPurple",
                CornerStyle = "Hexagon",
                EyeCareScreenFilterMode = "InvalidMode",
                EyeCareTone = "Ultraviolet",
                TopBarMode = "Floating",
                AlignmentPreset = "MiddleEarth",
                TargetMonitor = "Projector99",
                AccentColorMode = new string('A', 100),
                FlyoutOpacity = double.NaN,
                FlyoutScale = 5.0,
                CustomLeft = double.PositiveInfinity,
                CustomTop = -999999,
                HideTimeoutMs = 50,
                EyeCareIntensityPercent = 999,
                VolumeWheelStep = 0,
                VolumeKeyStep = 99
            };

            s.ClampValues();

            Assert.Equal("Auto", s.Language);
            Assert.Equal("System", s.Theme);
            Assert.Equal("Auto", s.CornerStyle);
            Assert.Equal("Off", s.EyeCareScreenFilterMode);
            Assert.Equal("Amber", s.EyeCareTone);
            Assert.Equal("Hover", s.TopBarMode);
            Assert.Equal("TopLeft", s.AlignmentPreset);
            Assert.Equal("Primary", s.TargetMonitor);
            Assert.Equal("Windows", s.AccentColorMode);
            Assert.Equal(0.86, s.FlyoutOpacity);
            Assert.Equal(1.25, s.FlyoutScale);
            Assert.Equal(48.0, s.CustomLeft);
            Assert.Equal(48.0, s.CustomTop);
            Assert.Equal(100, s.HideTimeoutMs);
            Assert.Equal(55, s.EyeCareIntensityPercent);
            Assert.Equal(1, s.VolumeWheelStep);
            Assert.Equal(10, s.VolumeKeyStep);
        }

        [Fact]
        public void ClampValues_PreservesValidScreenTargetAndAccentModes_AndRejectsInvalid()
        {
            var valid = new AppSettings
            {
                TargetMonitor = "Screen:1",
                AccentColorMode = "GradientAurora",
                EyeCareScreenFilterMode = "Browser",
                EyeCareTone = "Sage",
                AutoCheckUpdatesEnabled = false,
                GoogleAutoSyncEnabled = false
            };
            valid.ClampValues();

            Assert.Equal("Screen:1", valid.TargetMonitor);
            Assert.Equal("GradientAurora", valid.AccentColorMode);
            Assert.Equal("Browser", valid.EyeCareScreenFilterMode);
            Assert.Equal("Sage", valid.EyeCareTone);
            Assert.False(valid.AutoCheckUpdatesEnabled);
            Assert.False(valid.GoogleAutoSyncEnabled);

            var invalid = new AppSettings
            {
                TargetMonitor = "Screen:-1",
                AccentColorMode = "UnknownAccent"
            };
            invalid.ClampValues();
            Assert.Equal("Primary", invalid.TargetMonitor);
            Assert.Equal("Windows", invalid.AccentColorMode);
        }

        [Fact]
        public void SaveAtomicWithBackup_CreatesBackupAndRecoversWhenPrimaryIsCorrupted()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sf_cfg_bak_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string primary = Path.Combine(dir, "settings.xml");
                string backup = Path.Combine(dir, "settings.xml.bak");

                // Save v1 -> primary
                var v1 = new AppSettings { Theme = "Light", HideTimeoutMs = 1700, Language = "en" };
                v1.SaveAtomicWithBackup(primary, backup);
                Assert.True(File.Exists(primary));

                // Save v2 -> primary, v1 moves to backup
                var v2 = new AppSettings { Theme = "Dark", HideTimeoutMs = 3200, Language = "ru" };
                v2.SaveAtomicWithBackup(primary, backup);
                Assert.True(File.Exists(primary));
                Assert.True(File.Exists(backup));

                // Corrupt primary settings.xml
                File.WriteAllText(primary, "<AppSettings><Theme>BROKEN");

                bool recovered;
                AppSettings loaded = AppSettings.LoadWithBackupRecovery(primary, backup, out recovered);

                Assert.NotNull(loaded);
                Assert.True(recovered);
                Assert.Equal("Light", loaded.Theme);
                Assert.Equal(1700, loaded.HideTimeoutMs);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void App_IsFatalException_DistinguishesFatalFromRecoverable()
        {
            Assert.True(ModernFlyouts.App.IsFatalException(new OutOfMemoryException()));
            Assert.True(ModernFlyouts.App.IsFatalException(new AccessViolationException()));
            Assert.True(ModernFlyouts.App.IsFatalException(new AggregateException(new InvalidOperationException(), new OutOfMemoryException())));
            Assert.False(ModernFlyouts.App.IsFatalException(new InvalidOperationException("recoverable")));
            Assert.False(ModernFlyouts.App.IsFatalException(new IOException("disk busy")));
            Assert.False(ModernFlyouts.App.IsFatalException(null));
        }
    }
}
