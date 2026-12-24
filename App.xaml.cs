using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;
using ModernFlyouts.UI;

namespace ModernFlyouts
{
    public partial class App : Application
    {
        private const string PipeName = "ModernFlyouts_IPC_Pipe_v1";

        private Mutex _singleInstanceMutex;
        private bool _ipcRunning;
        private AudioModule _audioModule;
        private MediaModule _mediaModule;
        private BrightnessModule _brightnessModule;
        private AirplaneModeModule _airplaneModule;
        private MicrophoneModule _microphoneModule;
        private TouchpadModule _touchpadModule;
        private DisplayMonitorModule _displayModule;
        private EyeCareModule _eyeCareModule;
        private LockKeysModule _lockKeysModule;

        private FlyoutWindow _flyoutWindow;
        private EyeCareOverlayWindow _eyeCareOverlay;
        private SettingsWindow _settingsWindow;
        private TrayIconManager _trayManager;
        private string _lastTrackKey;
        private DispatcherTimer _updatePollTimer;
        private string _notifiedUpdateTag;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Enable .NET 4.8 Multicore JIT background compilation for faster cold boot & autostart
            try
            {
                string jitDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SwiftFlyoutsSync");
                if (!Directory.Exists(jitDir)) Directory.CreateDirectory(jitDir);
                ProfileOptimization.SetProfileRoot(jitDir);
                ProfileOptimization.StartProfile("Startup.profile");
            }
            catch { }

            base.OnStartup(e);

            DispatcherUnhandledException += (s, args) =>
            {
                Logger.Error("UI thread", args.Exception);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                Logger.Error("Unhandled", args.ExceptionObject as Exception);
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                Logger.Error("Task", args.Exception);
                args.SetObserved();
            };
            SessionEnding += OnSessionEnding;

            string launchPayload = ExtractLaunchPayload(e.Args);

            // Check single-instance mutex BEFORE loading settings/XAML so secondary launches forward IPC in <5ms
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, @"Local\ModernFlyouts_FluentOSD_SingleInstance", out createdNew);
            if (!createdNew)
            {
                string messageToSend = string.IsNullOrWhiteSpace(launchPayload) ? "OPEN_SETTINGS" : launchPayload;
                TrySendIpcMessage(messageToSend);
                Shutdown();
                return;
            }

            AppSettings.Load();
            LocalizationManager.ApplyLanguage(AppSettings.Current.Language);
            ThemeManager.Initialize();

            // Install keyboard hook & core audio first so volume/media/hotkey keys work immediately on login
            _audioModule = new AudioModule();
            _mediaModule = new MediaModule();
            _brightnessModule = new BrightnessModule();
            _airplaneModule = new AirplaneModeModule();
            _microphoneModule = new MicrophoneModule();
            _touchpadModule = new TouchpadModule();
            _displayModule = new DisplayMonitorModule();
            _eyeCareModule = new EyeCareModule();
            _lockKeysModule = new LockKeysModule();

            _eyeCareOverlay = new EyeCareOverlayWindow();
            _eyeCareOverlay.SetFilterActive(_eyeCareModule.ShouldFilterScreen);

            _flyoutWindow = new FlyoutWindow(
                _audioModule,
                _mediaModule,
                _brightnessModule,
                _airplaneModule,
                _microphoneModule,
                _touchpadModule,
                _displayModule);
            _flyoutWindow.EnsureHandleReady();
            _flyoutWindow.OpenSettingsRequested += (s, args) => ShowSettingsWindow();

            _trayManager = new TrayIconManager();
            _trayManager.ShowFlyoutRequested += (s, args) =>
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
            _trayManager.OpenSettingsRequested += (s, args) => ShowSettingsWindow();
            _trayManager.ToggleMicRequested += (s, args) => _microphoneModule.ToggleMuteAndNotifyFlyout();
            _trayManager.ToggleTouchpadRequested += async (s, args) => await _touchpadModule.ToggleAndNotifyAsync();
            _trayManager.ToggleAirplaneRequested += async (s, args) => await _airplaneModule.ToggleAirplaneModeAsync();
            _trayManager.ProjectionModeRequested += (s, mode) => _displayModule.SetProjectionMode(mode, triggerFlyout: true);
            _trayManager.ExitRequested += (s, args) => ExitApplication();
            _trayManager.UpdateBalloonClicked += (s, info) => ShowUpdateInsideSettings(info);
            RefreshTrayHardwareStates();

            WireModuleEvents();
            StartIpcServer();
            NativeMethods.StartOsdWatcher();

            // Defer non-critical shell registration & temp cleanup to a background thread so boot stays instant
            Task.Run(() =>
            {
                if (!NativeMethods.IsPackagedMsix)
                {
                    ShellRegistration.RegisterDefaultAppCapabilities(null, null);
                }
                UpdateChecker.CleanupOldUpdateInstallers();
            });

            StartBackgroundUpdateCheck();

            bool startMinimized = e.Args != null && e.Args.Any(a =>
                string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(launchPayload))
            {
                HandleIncomingPayload(launchPayload);
            }
            else if (!startMinimized)
            {
                ShowSettingsWindow();
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
            }
        }

        private static string ExtractLaunchPayload(string[] args)
        {
            if (args == null || args.Length == 0) return string.Empty;
            foreach (string arg in args)
            {
                if (string.IsNullOrWhiteSpace(arg)) continue;
                if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase)) continue;
                return arg.Trim();
            }
            return string.Empty;
        }

        private static void TrySendIpcMessage(string payload)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(800);
                    byte[] bytes = Encoding.UTF8.GetBytes(payload);
                    client.Write(bytes, 0, bytes.Length);
                    client.Flush();
                }
            }
            catch
            {
            }
        }

        private void StartIpcServer()
        {
            _ipcRunning = true;
            var ipcTask = Task.Run(async () =>
            {
                while (_ipcRunning)
                {
                    bool hadError = false;
                    try
                    {
                        using (var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                        {
                            await Task.Factory.FromAsync(server.BeginWaitForConnection, server.EndWaitForConnection, null).ConfigureAwait(false);
                            if (!_ipcRunning) break;

                            using (var ms = new MemoryStream())
                            {
                                byte[] buf = new byte[1024];
                                int read;
                                while ((read = server.Read(buf, 0, buf.Length)) > 0)
                                {
                                    ms.Write(buf, 0, read);
                                }
                                string msg = Encoding.UTF8.GetString(ms.ToArray()).Trim();
                                if (!string.IsNullOrWhiteSpace(msg))
                                {
                                    var disp = Dispatcher.BeginInvoke(new Action(() => HandleIncomingPayload(msg)));
                                }
                            }
                        }
                    }
                    catch
                    {
                        hadError = true;
                    }

                    if (hadError && _ipcRunning)
                    {
                        await Task.Delay(300).ConfigureAwait(false);
                    }
                }
            });
        }

        private void HandleIncomingPayload(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return;

            if (string.Equals(payload, "OPEN_SETTINGS", StringComparison.OrdinalIgnoreCase))
            {
                ShowSettingsWindow();
                return;
            }

            // Handle modernflyouts:// protocol links
            if (payload.StartsWith("modernflyouts://", StringComparison.OrdinalIgnoreCase))
            {
                string action = payload.Substring("modernflyouts://".Length).Trim('/').ToLowerInvariant();
                if (action == "show" || action == "audio" || action == "flyout")
                {
                    _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
                }
                else if (action == "brightness")
                {
                    _flyoutWindow.ShowBrightnessFlyout(_brightnessModule.CurrentBrightness);
                }
                else if (action == "mic" || action == "microphone")
                {
                    _microphoneModule.ToggleMuteAndNotifyFlyout();
                }
                else if (action == "touchpad")
                {
                    var tpTask = _touchpadModule.ToggleAndNotifyAsync();
                }
                else if (action == "airplane")
                {
                    var airTask = _airplaneModule.ToggleAirplaneModeAsync();
                }
                else if (action == "display" || action == "monitors" || action == "project")
                {
                    _flyoutWindow.ShowDisplayProjectionFlyout();
                }
                else if (action == "pause")
                {
                    AppSettings.Current.FlyoutsPaused = true;
                    AppSettings.Current.Save(notify: true);
                }
                else if (action == "resume")
                {
                    AppSettings.Current.FlyoutsPaused = false;
                    AppSettings.Current.Save(notify: true);
                    _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
                }
                else if (action.StartsWith("settings/"))
                {
                    ShowSettingsWindow();
                    _settingsWindow.NavigateTo(action.Substring("settings/".Length));
                }
                else
                {
                    ShowSettingsWindow();
                }
                return;
            }

            // Handle .mflyout preset file open
            string cleanPath = payload.Trim('"');
            if (File.Exists(cleanPath) && cleanPath.EndsWith(".mflyout", StringComparison.OrdinalIgnoreCase))
            {
                if (AppSettings.ImportPreset(cleanPath))
                {
                    ShowSettingsWindow();
                    _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
                    MessageBox.Show(
                        _settingsWindow,
                        LocalizationManager.Get("PresetImportedOk"),
                        "ModernFlyouts",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
        }

        private void WireModuleEvents()
        {
            _lockKeysModule.CanInterceptAudioKeys = () => _audioModule != null && _audioModule.IsAvailable;
            _lockKeysModule.CanInterceptMediaKeys = () =>
                _mediaModule != null && _mediaModule.LatestSnapshot != null && _mediaModule.LatestSnapshot.HasActiveSession;

            _lockKeysModule.VolumeKeyIntercepted += (s, args) =>
            {
                if (args.IsMuteToggle)
                {
                    _audioModule.ToggleMuteAndNotifyFlyout();
                }
                else
                {
                    _audioModule.StepVolume(args.DeltaPercent);
                }
            };

            _lockKeysModule.MediaKeyIntercepted += async (s, args) =>
            {
                if (args.VirtualKey == NativeMethods.VK_MEDIA_PLAY_PAUSE || args.VirtualKey == NativeMethods.VK_MEDIA_STOP)
                {
                    await _mediaModule.TogglePlayPauseAsync();
                }
                else if (args.VirtualKey == NativeMethods.VK_MEDIA_NEXT_TRACK)
                {
                    await _mediaModule.SkipNextAsync();
                }
                else if (args.VirtualKey == NativeMethods.VK_MEDIA_PREV_TRACK)
                {
                    await _mediaModule.SkipPreviousAsync();
                }
                await _mediaModule.RefreshSnapshotAsync();
                bool includeVolume = AppSettings.Current.ShowVolumeOnMediaKeys;
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted, includeVolume);
            };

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
                string key = snap.HasActiveSession
                    ? snap.SourceApp + "|" + snap.Title + "|" + snap.Artist
                    : string.Empty;
                string previous = _lastTrackKey;
                if (key.Length > 0) _lastTrackKey = key;

                bool trackChanged = key.Length > 0
                    && !string.IsNullOrEmpty(previous)
                    && key != previous
                    && snap.IsPlaying;

                if (trackChanged && AppSettings.Current.ShowOnTrackChange && !AppSettings.Current.FlyoutsPaused)
                {
                    _flyoutWindow.ShowAudioAndMediaFlyout(
                        _audioModule.CurrentVolumePercent,
                        _audioModule.IsMuted,
                        AppSettings.Current.ShowVolumeOnMediaKeys);
                }
                else
                {
                    _flyoutWindow.UpdateLiveMediaIfVisible(snap);
                }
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
                RefreshTrayHardwareStates();
                _flyoutWindow.ShowAirplaneFlyout(args.IsEnabled);
            };

            _microphoneModule.StateChanged += (s, args) =>
            {
                RefreshTrayHardwareStates();
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowMicrophoneFlyout(args.VolumePercent, args.IsMuted);
                }
                else if (_flyoutWindow.IsVisible)
                {
                    _flyoutWindow.UpdateMicControls(args.VolumePercent, args.IsMuted);
                    _flyoutWindow.RefreshQuickControlsState();
                }
            };

            _touchpadModule.StateChanged += (s, args) =>
            {
                RefreshTrayHardwareStates();
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowTouchpadFlyout(args.IsEnabled);
                }
                else if (_flyoutWindow.IsVisible)
                {
                    _flyoutWindow.RefreshQuickControlsState();
                }
            };

            _displayModule.DisplayChanged += (s, args) =>
            {
                RefreshTrayHardwareStates();
                if (_eyeCareOverlay != null) _eyeCareOverlay.SyncVirtualScreenBounds();
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowDisplayFlyout(args);
                }
                else if (_flyoutWindow.IsVisible)
                {
                    _flyoutWindow.RefreshQuickControlsState();
                }
            };

            _eyeCareModule.ContextChanged += (s, args) =>
            {
                if (_eyeCareOverlay != null)
                {
                    _eyeCareOverlay.SetFilterActive(args.ShouldActivateBrowserEyeFilter);
                }
            };

            AppSettings.SettingsChanged += (s, args) =>
            {
                if (_eyeCareOverlay != null && _eyeCareModule != null)
                {
                    _eyeCareOverlay.UpdateTintBrush();
                    _eyeCareOverlay.SetFilterActive(_eyeCareModule.ShouldFilterScreen);
                }
            };

            _lockKeysModule.MicMuteHotkeyTriggered += (s, args) =>
            {
                _microphoneModule.ToggleMuteAndNotifyFlyout();
            };

            _lockKeysModule.TouchpadToggleHotkeyTriggered += async (s, args) =>
            {
                await _touchpadModule.ToggleAndNotifyAsync();
            };

            _lockKeysModule.TouchpadHardwareKeyTriggered += async (s, vk) =>
            {
                await _touchpadModule.HandleHardwareTouchpadKeyAsync(vk);
            };

            NativeMethods.OemHotkeyOsdDetected += (s, args) =>
            {
                if (_touchpadModule != null)
                {
                    _touchpadModule.NotifyOemOsdDetected();
                }
            };

            _lockKeysModule.ProjectHotkeyTriggered += (s, args) =>
            {
                _flyoutWindow.HandleProjectHotkeyPress();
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

        private void StartBackgroundUpdateCheck()
        {
            if (NativeMethods.IsPackagedMsix) return;

            CheckForUpdateInBackground(initialDelayMs: 3000);

            _updatePollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromHours(4)
            };
            _updatePollTimer.Tick += (s, e) => CheckForUpdateInBackground(initialDelayMs: 0);
            _updatePollTimer.Start();
        }

        private void CheckForUpdateInBackground(int initialDelayMs)
        {
            Task.Run(async () =>
            {
                try
                {
                    if (initialDelayMs > 0)
                    {
                        await Task.Delay(initialDelayMs).ConfigureAwait(false);
                    }
                    var info = await UpdateChecker.CheckForUpdateAsync().ConfigureAwait(false);
                    if (info != null && !string.Equals(info.TagName, _notifiedUpdateTag, StringComparison.OrdinalIgnoreCase))
                    {
                        _notifiedUpdateTag = info.TagName;
                        var op = Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (_trayManager != null)
                            {
                                _trayManager.ShowUpdateBalloon(info);
                            }
                            ShowUpdateInsideSettings(info);
                        }));
                        if (op == null) return;
                    }
                }
                catch { }
            });
        }

        private SettingsWindow EnsureSettingsWindow()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(
                    _flyoutWindow,
                    _audioModule,
                    _brightnessModule,
                    _airplaneModule,
                    _microphoneModule,
                    _touchpadModule,
                    _displayModule,
                    _lockKeysModule,
                    _eyeCareModule);
                _settingsWindow.UpdateInstallerLaunched += (s, args) => ExitApplication();
            }
            return _settingsWindow;
        }

        private void ShowUpdateInsideSettings(ReleaseUpdateInfo info)
        {
            if (info == null || NativeMethods.IsPackagedMsix) return;

            var win = EnsureSettingsWindow();
            win.ShowAvailableUpdate(info, navigateToAbout: true);
            ShowSettingsWindow();
        }

        private void ShowSettingsWindow()
        {
            var win = EnsureSettingsWindow();
            if (!win.IsVisible)
            {
                win.Show();
            }
            if (win.WindowState == WindowState.Minimized)
            {
                win.WindowState = WindowState.Normal;
            }
            win.Activate();
        }

        private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            CleanupResources();
        }

        private void RefreshTrayHardwareStates()
        {
            if (_trayManager == null) return;
            _trayManager.UpdateHardwareStates(
                _microphoneModule != null && _microphoneModule.IsMicrophoneActive,
                _touchpadModule != null && _touchpadModule.IsEnabled,
                _airplaneModule != null && _airplaneModule.IsAirplaneModeOn,
                _displayModule != null ? _displayModule.CurrentProjectionMode : DisplayProjectionMode.Internal);
        }

        private void CleanupResources()
        {
            _ipcRunning = false;
            if (_updatePollTimer != null)
            {
                _updatePollTimer.Stop();
                _updatePollTimer = null;
            }
            AppSettings.FlushPendingSave();
            NativeMethods.StopOsdWatcher();
            ThemeManager.Shutdown();

            if (_trayManager != null) { _trayManager.Dispose(); _trayManager = null; }
            if (_lockKeysModule != null) { _lockKeysModule.Dispose(); _lockKeysModule = null; }
            if (_eyeCareModule != null) { _eyeCareModule.Dispose(); _eyeCareModule = null; }
            if (_eyeCareOverlay != null) { _eyeCareOverlay.AllowClose(); _eyeCareOverlay = null; }
            if (_displayModule != null) { _displayModule.Dispose(); _displayModule = null; }
            if (_touchpadModule != null) { _touchpadModule.Dispose(); _touchpadModule = null; }
            if (_microphoneModule != null) { _microphoneModule.Dispose(); _microphoneModule = null; }
            if (_airplaneModule != null) { _airplaneModule.Dispose(); _airplaneModule = null; }
            if (_brightnessModule != null) { _brightnessModule.Dispose(); _brightnessModule = null; }
            if (_mediaModule != null) { _mediaModule.Dispose(); _mediaModule = null; }
            if (_audioModule != null) { _audioModule.Dispose(); _audioModule = null; }
            if (_settingsWindow != null) { _settingsWindow.AllowClose(); }

            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
        }

        private void ExitApplication()
        {
            try
            {
                CleanupResources();
            }
            finally
            {
                Shutdown();
            }
        }
    }
}
