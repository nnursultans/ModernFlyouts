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
        private volatile bool _ipcRunning;
        private readonly object _ipcGate = new object();
        private NamedPipeServerStream _activeIpcServer;
        private readonly CancellationTokenSource _appShutdownCts = new CancellationTokenSource();
        private int _cleanedUp;
        private bool _isPrimaryInstance;
        private bool _oemOsdSuppressed;
        private EventHandler _appSettingsChangedHandler;
        private EventHandler _oemHotkeyOsdHandler;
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
                try
                {
                    if (IsFatalException(args.Exception))
                    {
                        Logger.Critical("Fatal UI thread exception", args.Exception);
                        args.Handled = false;
                        return;
                    }
                    Logger.Error("UI thread exception", args.Exception);
                    args.Handled = true;
                }
                catch
                {
                    // Never allow the unhandled exception handler itself to throw
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                try
                {
                    Logger.Critical("Unhandled AppDomain exception", args.ExceptionObject as Exception);
                }
                catch { }
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                try
                {
                    Logger.Error("Unobserved background task exception", args.Exception);
                    args.SetObserved();
                }
                catch { }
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

            _isPrimaryInstance = true;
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
            _trayManager.ToggleTouchpadRequested += async (s, args) =>
            {
                try { if (_touchpadModule != null) await _touchpadModule.ToggleAndNotifyAsync(); }
                catch (Exception ex) { Logger.Warning("Tray.ToggleTouchpad", ex); }
            };
            _trayManager.ToggleAirplaneRequested += async (s, args) =>
            {
                try { if (_airplaneModule != null) await _airplaneModule.ToggleAirplaneModeAsync(); }
                catch (Exception ex) { Logger.Warning("Tray.ToggleAirplane", ex); }
            };
            _trayManager.ProjectionModeRequested += (s, mode) => _displayModule.SetProjectionMode(mode, triggerFlyout: true);
            _trayManager.ExitRequested += (s, args) => ExitApplication();
            _trayManager.UpdateBalloonClicked += (s, info) => ShowUpdateInsideSettings(info);
            RefreshTrayHardwareStates();

            WireModuleEvents();
            StartIpcServer();
            NativeMethods.StartOsdWatcher();
            JumpListHelper.CreateJumpList();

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
            if (_ipcRunning || _appShutdownCts.IsCancellationRequested) return;
            _ipcRunning = true;
            CancellationToken ct = _appShutdownCts.Token;
            var ipcTask = Task.Run(async () =>
            {
                while (_ipcRunning && !ct.IsCancellationRequested)
                {
                    bool hadError = false;
                    try
                    {
                        using (var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                        {
                            lock (_ipcGate)
                            {
                                if (!_ipcRunning || ct.IsCancellationRequested) break;
                                _activeIpcServer = server;
                            }
                            try
                            {
                                using (ct.Register(() => { try { server.Dispose(); } catch { } }))
                                {
                                    await Task.Factory.FromAsync(server.BeginWaitForConnection, server.EndWaitForConnection, null).ConfigureAwait(false);
                                }
                                if (!_ipcRunning || ct.IsCancellationRequested) break;

                                using (var ms = new MemoryStream())
                                {
                                    byte[] buf = new byte[1024];
                                    int read;
                                    while ((read = server.Read(buf, 0, buf.Length)) > 0)
                                    {
                                        if (ms.Length + read > 8192) break;
                                        ms.Write(buf, 0, read);
                                    }
                                    string msg = Encoding.UTF8.GetString(ms.ToArray()).Trim();
                                    if (!string.IsNullOrWhiteSpace(msg) && !_appShutdownCts.IsCancellationRequested)
                                    {
                                        var disp = Dispatcher.BeginInvoke(new Action(() => HandleIncomingPayload(msg)));
                                    }
                                }
                            }
                            finally
                            {
                                lock (_ipcGate)
                                {
                                    if (ReferenceEquals(_activeIpcServer, server))
                                    {
                                        _activeIpcServer = null;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (_ipcRunning && !ct.IsCancellationRequested)
                        {
                            Logger.Warning("IPC server loop error (" + ex.GetType().Name + ")");
                        }
                        hadError = true;
                    }

                    if (hadError && _ipcRunning && !ct.IsCancellationRequested)
                    {
                        try { await Task.Delay(300, ct).ConfigureAwait(false); }
                        catch (OperationCanceledException) { break; }
                    }
                }
            });
        }

        private void HandleIncomingPayload(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return;

            string jumpCmd = JumpListHelper.NormalizeCommandArgument(payload);
            if (jumpCmd == JumpListHelper.ArgSettings)
            {
                ShowSettingsWindow();
                return;
            }
            if (jumpCmd == JumpListHelper.ArgShow)
            {
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
                return;
            }
            if (jumpCmd == JumpListHelper.ArgRestore)
            {
                AppSettings.Current.AlignmentPreset = "TopLeft";
                AppSettings.Current.TargetMonitor = "Primary";
                AppSettings.Current.Save(notify: true);
                _flyoutWindow.ApplyPositionFromSettings();
                _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted);
                return;
            }
            if (jumpCmd == JumpListHelper.ArgExit)
            {
                ExitApplication();
                return;
            }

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
                try
                {
                    if (_mediaModule == null) return;
                    if (args.VirtualKey == NativeMethods.VK_MEDIA_PLAY_PAUSE)
                    {
                        await _mediaModule.TogglePlayPauseAsync();
                    }
                    else if (args.VirtualKey == NativeMethods.VK_MEDIA_STOP)
                    {
                        await _mediaModule.StopAsync();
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
                    if (_flyoutWindow != null && _audioModule != null)
                    {
                        _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted, includeVolume);
                    }
                }
                catch (Exception ex) { Logger.Warning("MediaKeyIntercepted", ex); }
            };

            _audioModule.StateChanged += (s, args) =>
            {
                if (args.TriggerFlyout)
                {
                    _flyoutWindow.ShowAudioAndMediaFlyout(args.VolumePercent, args.IsMuted);
                }
                else if (_flyoutWindow.IsFlyoutVisible)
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
                else if (_flyoutWindow.IsFlyoutVisible)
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
                else if (_flyoutWindow.IsFlyoutVisible)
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
                else if (_flyoutWindow.IsFlyoutVisible)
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

            _oemOsdSuppressed = ShouldSuppressOemOsd();
            _appSettingsChangedHandler = (s, args) =>
            {
                bool suppressOsd = ShouldSuppressOemOsd();
                if (suppressOsd != _oemOsdSuppressed)
                {
                    _oemOsdSuppressed = suppressOsd;
                    NativeMethods.SuppressOemOsdWindows(suppressOsd);
                }

                if (_eyeCareOverlay != null && _eyeCareModule != null)
                {
                    _eyeCareOverlay.UpdateTintBrush();
                    _eyeCareOverlay.SetFilterActive(_eyeCareModule.ShouldFilterScreen);
                }
            };
            AppSettings.SettingsChanged += _appSettingsChangedHandler;

            _lockKeysModule.MicMuteHotkeyTriggered += (s, args) =>
            {
                if (_microphoneModule != null) _microphoneModule.ToggleMuteAndNotifyFlyout();
            };

            _lockKeysModule.TouchpadToggleHotkeyTriggered += async (s, args) =>
            {
                try
                {
                    if (_touchpadModule != null) await _touchpadModule.ToggleAndNotifyAsync();
                }
                catch (Exception ex) { Logger.Warning("TouchpadToggleHotkeyTriggered", ex); }
            };

            _lockKeysModule.TouchpadHardwareKeyTriggered += async (s, vk) =>
            {
                try
                {
                    if (_touchpadModule != null) await _touchpadModule.HandleHardwareTouchpadKeyAsync(vk);
                }
                catch (Exception ex) { Logger.Warning("TouchpadHardwareKeyTriggered", ex); }
            };

            _oemHotkeyOsdHandler = (s, args) =>
            {
                if (_touchpadModule != null)
                {
                    _touchpadModule.NotifyOemOsdDetected();
                }
            };
            NativeMethods.OemHotkeyOsdDetected += _oemHotkeyOsdHandler;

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
                try
                {
                    if (_mediaModule != null) await _mediaModule.RefreshSnapshotAsync();
                    bool includeVolume = AppSettings.Current.ShowVolumeOnMediaKeys;
                    if (_flyoutWindow != null && _audioModule != null)
                    {
                        _flyoutWindow.ShowAudioAndMediaFlyout(_audioModule.CurrentVolumePercent, _audioModule.IsMuted, includeVolume);
                    }
                }
                catch (Exception ex) { Logger.Warning("MediaOnlyKeyTriggered", ex); }
            };

            _lockKeysModule.QuickSummonTriggered += async (s, args) =>
            {
                try
                {
                    if (_mediaModule != null) await _mediaModule.RefreshSnapshotAsync();
                    if (_audioModule != null) _audioModule.RefreshAndNotify(triggerFlyout: true);
                }
                catch (Exception ex) { Logger.Warning("QuickSummonTriggered", ex); }
            };
        }

        private static bool ShouldSuppressOemOsd()
        {
            return AppSettings.Current.HideDefaultWindowsOSD && !AppSettings.Current.FlyoutsPaused;
        }

        public static bool IsFatalException(Exception ex)
        {
            if (ex == null) return false;
            if (ex is OutOfMemoryException ||
                ex is StackOverflowException ||
                ex is AccessViolationException ||
                ex is AppDomainUnloadedException ||
                ex is BadImageFormatException ||
                ex is CannotUnloadAppDomainException ||
                ex is ThreadAbortException)
            {
                return true;
            }

            var agg = ex as AggregateException;
            if (agg != null)
            {
                foreach (var inner in agg.InnerExceptions)
                {
                    if (IsFatalException(inner)) return true;
                }
            }

            return ex.InnerException != null && IsFatalException(ex.InnerException);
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
            if (!AppSettings.Current.AutoCheckUpdatesEnabled || _appShutdownCts.IsCancellationRequested) return;
            CancellationToken ct = _appShutdownCts.Token;

            Task.Run(async () =>
            {
                try
                {
                    if (initialDelayMs > 0)
                    {
                        await Task.Delay(initialDelayMs, ct).ConfigureAwait(false);
                    }
                    if (!AppSettings.Current.AutoCheckUpdatesEnabled || ct.IsCancellationRequested) return;

                    var info = await UpdateChecker.CheckForUpdateAsync(isAutomatic: true, ct: ct).ConfigureAwait(false);
                    if (info != null && !ct.IsCancellationRequested && !string.Equals(info.TagName, _notifiedUpdateTag, StringComparison.OrdinalIgnoreCase))
                    {
                        _notifiedUpdateTag = info.TagName;
                        var op = Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (_appShutdownCts.IsCancellationRequested) return;
                            if (_trayManager != null)
                            {
                                _trayManager.ShowUpdateBalloon(info);
                            }
                            ShowUpdateInsideSettings(info);
                        }));
                        if (op == null) return;
                    }
                }
                catch (OperationCanceledException)
                {
                    // Expected on application shutdown
                }
                catch (Exception ex)
                {
                    Logger.Warning("Background update check failed", ex);
                }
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

        public void CleanupResources()
        {
            // Idempotent guard: safe to invoke multiple times (ExitApplication, OnExit, OnSessionEnding)
            if (Interlocked.Exchange(ref _cleanedUp, 1) != 0)
            {
                return;
            }

            // A second launch only forwards its message; the running instance owns the OSD state
            if (!_isPrimaryInstance)
            {
                if (_singleInstanceMutex != null)
                {
                    _singleInstanceMutex.Dispose();
                    _singleInstanceMutex = null;
                }
                try { _appShutdownCts.Dispose(); } catch { }
                return;
            }

            _ipcRunning = false;
            try { _appShutdownCts.Cancel(); } catch { }

            lock (_ipcGate)
            {
                if (_activeIpcServer != null)
                {
                    try { _activeIpcServer.Dispose(); } catch { }
                    _activeIpcServer = null;
                }
            }

            // Unsubscribe static & app-level event handlers so no closed references are retained
            SessionEnding -= OnSessionEnding;
            if (_appSettingsChangedHandler != null)
            {
                AppSettings.SettingsChanged -= _appSettingsChangedHandler;
                _appSettingsChangedHandler = null;
            }
            if (_oemHotkeyOsdHandler != null)
            {
                NativeMethods.OemHotkeyOsdDetected -= _oemHotkeyOsdHandler;
                _oemHotkeyOsdHandler = null;
            }

            if (_updatePollTimer != null)
            {
                _updatePollTimer.Stop();
                _updatePollTimer = null;
            }
            AppSettings.FlushPendingSave();
            GoogleAccountSync.Shutdown();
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
            if (_settingsWindow != null) { _settingsWindow.AllowClose(); _settingsWindow = null; }

            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }

            try { _appShutdownCts.Dispose(); } catch { }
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

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                CleanupResources();
            }
            catch { }
            base.OnExit(e);
        }
    }
}
