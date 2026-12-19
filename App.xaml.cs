using System;
using System.Linq;
using System.Threading;
using System.Windows;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;
using ModernFlyouts.UI;

namespace ModernFlyouts
{
    public partial class App : Application
    {
        private Mutex _singleInstanceMutex;
        private AudioModule _audioModule;
        private MediaModule _mediaModule;
        private BrightnessModule _brightnessModule;
        private AirplaneModeModule _airplaneModule;
        private LockKeysModule _lockKeysModule;

        private FlyoutWindow _flyoutWindow;
        private SettingsWindow _settingsWindow;
        private TrayIconManager _trayManager;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            AppSettings.Load();
            LocalizationManager.ApplyLanguage(AppSettings.Current.Language);

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, @"Local\ModernFlyouts_FluentOSD_SingleInstance", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show(
                    LocalizationManager.Get("AlreadyRunning"),
                    "ModernFlyouts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown();
                return;
            }

            ThemeManager.Initialize();

            _audioModule = new AudioModule();
            _mediaModule = new MediaModule();
            _brightnessModule = new BrightnessModule();
            _airplaneModule = new AirplaneModeModule();
            _lockKeysModule = new LockKeysModule();

            _flyoutWindow = new FlyoutWindow(_audioModule, _mediaModule, _brightnessModule);
            _flyoutWindow.EnsureHandleReady();
            _flyoutWindow.OpenSettingsRequested += (s, args) => ShowSettingsWindow();

            _settingsWindow = new SettingsWindow(_flyoutWindow, _audioModule, _brightnessModule, _airplaneModule);

            _trayManager = new TrayIconManager();
            _trayManager.ShowFlyoutRequested += (s, args) =>
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
            _trayManager.OpenSettingsRequested += (s, args) => ShowSettingsWindow();
            _trayManager.ExitRequested += (s, args) => ExitApplication();

            WireModuleEvents();

            if (AppSettings.Current.HideDefaultWindowsOSD)
            {
                NativeMethods.SuppressLegacyNativeOsd(true);
            }

            bool startMinimized = e.Args != null && e.Args.Any(a =>
                string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

            if (!startMinimized)
            {
                ShowSettingsWindow();
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
            }
        }

        private void WireModuleEvents()
        {
            _audioModule.StateChanged += (s, args) =>
            {
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowAudioAndMediaFlyout(args.VolumePercent, args.IsMuted);
                }
                else if (_flyoutWindow.IsVisible)
                {
                    _flyoutWindow.UpdateAudioControls(args.VolumePercent, args.IsMuted);
                }
            };

            _mediaModule.MediaUpdated += (s, snap) =>
            {
                _flyoutWindow.UpdateLiveMediaIfVisible(snap);
            };

            _brightnessModule.BrightnessChanged += (s, args) =>
            {
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowBrightnessFlyout(args.BrightnessPercent);
                }
            };

            _airplaneModule.StateChanged += (s, args) =>
            {
                _flyoutWindow.ShowAirplaneFlyout(args.IsEnabled);
            };

            _lockKeysModule.LockKeyTriggered += (s, args) =>
            {
                _flyoutWindow.ShowLockKeyFlyout(args);
            };

            _lockKeysModule.VolumeOrMediaKeyTriggered += (s, args) =>
            {
                _audioModule.RefreshAndNotify(triggerFlyout: true);
            };

            _lockKeysModule.MediaOnlyKeyTriggered += async (s, args) =>
            {
                await _mediaModule.RefreshSnapshotAsync();
                bool includeVolume = AppSettings.Current.ShowVolumeOnMediaKeys;
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted, includeVolume);
            };

            _lockKeysModule.QuickSummonTriggered += async (s, args) =>
            {
                await _mediaModule.RefreshSnapshotAsync();
                _audioModule.RefreshAndNotify(triggerFlyout: true);
            };
        }

        private void ShowSettingsWindow()
        {
            if (_settingsWindow == null) return;
            if (!_settingsWindow.IsVisible)
            {
                _settingsWindow.Show();
            }
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }
            _settingsWindow.Activate();
        }

        private void ExitApplication()
        {
            try
            {
                NativeMethods.SuppressLegacyNativeOsd(false);
                ThemeManager.Shutdown();

                if (_trayManager != null) _trayManager.Dispose();
                if (_lockKeysModule != null) _lockKeysModule.Dispose();
                if (_airplaneModule != null) _airplaneModule.Dispose();
                if (_brightnessModule != null) _brightnessModule.Dispose();
                if (_mediaModule != null) _mediaModule.Dispose();
                if (_audioModule != null) _audioModule.Dispose();

                if (_singleInstanceMutex != null)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _singleInstanceMutex.Dispose();
                }
            }
            finally
            {
                Shutdown();
            }
        }
    }
}
