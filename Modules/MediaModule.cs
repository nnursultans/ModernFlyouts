using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;
using ModernFlyouts.Core;

namespace ModernFlyouts.Modules
{
    public sealed class MediaSessionSnapshot
    {
        public MediaSessionSnapshot()
        {
            Title = string.Empty;
            Artist = string.Empty;
            SourceApp = string.Empty;
            RepeatMode = "None";
            TimelineCapturedUtc = DateTime.UtcNow;
        }

        public bool HasActiveSession { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string SourceApp { get; set; }
        public int SessionCount { get; set; }
        public int ActiveSessionIndex { get; set; }
        public bool IsPlaying { get; set; }
        public bool CanPlayPause { get; set; }
        public bool CanSkipNext { get; set; }
        public bool CanSkipPrevious { get; set; }
        public bool CanSeek { get; set; }
        public bool IsShuffleActive { get; set; }
        public string RepeatMode { get; set; }
        public double PositionSeconds { get; set; }
        public double DurationSeconds { get; set; }
        public DateTime TimelineCapturedUtc { get; set; }
        public BitmapImage AlbumArt { get; set; }

        public double GetEstimatedPositionSeconds()
        {
            if (DurationSeconds <= 0) return 0;
            if (!IsPlaying) return Math.Max(0, Math.Min(DurationSeconds, PositionSeconds));
            double elapsed = (DateTime.UtcNow - TimelineCapturedUtc).TotalSeconds;
            return Math.Max(0, Math.Min(DurationSeconds, PositionSeconds + Math.Max(0, elapsed)));
        }
    }

    public sealed class MediaModule : IDisposable
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private GlobalSystemMediaTransportControlsSession _activeSession;
        private int _selectedIndex = -1;
        private bool _disposed;
        private long _refreshGeneration;

        public MediaSessionSnapshot LatestSnapshot { get; private set; }
        public event EventHandler<MediaSessionSnapshot> MediaUpdated;

        public MediaModule()
        {
            LatestSnapshot = new MediaSessionSnapshot();
            if (NativeMethods.SupportsSmtcMediaControls)
            {
                try
                {
                    StartSmtcBridge();
                }
                catch
                {
                }
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void StartSmtcBridge()
        {
            var initTask = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            try
            {
                _manager = await WinRtBridge.ToTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()).ConfigureAwait(false);
                if (_manager == null || _disposed) return;

                _manager.CurrentSessionChanged += OnCurrentSessionChanged;
                _manager.SessionsChanged += OnSessionsChanged;
                AttachTargetSession(followSystemCurrent: true);
                await RefreshSnapshotAsync().ConfigureAwait(false);
            }
            catch
            {
            }
        }

        private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            AttachTargetSession(followSystemCurrent: true);
            var refreshTask = RefreshSnapshotAsync();
        }

        private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        {
            AttachTargetSession(followSystemCurrent: false);
            var refreshTask = RefreshSnapshotAsync();
        }

        private IReadOnlyList<GlobalSystemMediaTransportControlsSession> GetAllSessionsSafe()
        {
            try
            {
                if (_manager != null) return _manager.GetSessions();
            }
            catch { }
            return null;
        }

        private void AttachTargetSession(bool followSystemCurrent)
        {
            DetachSession();
            try
            {
                if (_manager == null) return;
                var sessions = GetAllSessionsSafe();
                int count = sessions != null ? sessions.Count : 0;

                if (count == 0)
                {
                    _selectedIndex = -1;
                    _activeSession = null;
                    return;
                }

                if (followSystemCurrent || _selectedIndex < 0 || _selectedIndex >= count)
                {
                    var sysCur = _manager.GetCurrentSession();
                    _selectedIndex = 0;
                    if (sysCur != null)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            if (string.Equals(sessions[i].SourceAppUserModelId, sysCur.SourceAppUserModelId, StringComparison.OrdinalIgnoreCase))
                            {
                                _selectedIndex = i;
                                break;
                            }
                        }
                    }
                    _activeSession = sysCur ?? sessions[0];
                }
                else
                {
                    _activeSession = sessions[_selectedIndex];
                }

                if (_activeSession != null)
                {
                    _activeSession.MediaPropertiesChanged += OnSessionMediaChanged;
                    _activeSession.PlaybackInfoChanged += OnSessionPlaybackChanged;
                    _activeSession.TimelinePropertiesChanged += OnSessionTimelineChanged;
                }
            }
            catch
            {
                _activeSession = null;
            }
        }

        public async Task SwitchSessionAsync(int delta)
        {
            try
            {
                var sessions = GetAllSessionsSafe();
                int count = sessions != null ? sessions.Count : 0;
                if (count <= 1) return;

                if (_selectedIndex < 0) _selectedIndex = 0;
                _selectedIndex = (_selectedIndex + delta) % count;
                if (_selectedIndex < 0) _selectedIndex += count;

                AttachTargetSession(followSystemCurrent: false);
                await RefreshSnapshotAsync().ConfigureAwait(false);
            }
            catch { }
        }

        private void DetachSession()
        {
            if (_activeSession != null)
            {
                try
                {
                    _activeSession.MediaPropertiesChanged -= OnSessionMediaChanged;
                    _activeSession.PlaybackInfoChanged -= OnSessionPlaybackChanged;
                    _activeSession.TimelinePropertiesChanged -= OnSessionTimelineChanged;
                }
                catch { }
                _activeSession = null;
            }
        }

        private void OnSessionMediaChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        {
            var refreshTask = RefreshSnapshotAsync();
        }

        private void OnSessionPlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        {
            var refreshTask = RefreshSnapshotAsync();
        }

        private void OnSessionTimelineChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        {
            var refreshTask = RefreshSnapshotAsync();
        }

        public async Task RefreshSnapshotAsync()
        {
            if (_disposed) return;

            long generation = Interlocked.Increment(ref _refreshGeneration);

            try
            {
                var sessions = GetAllSessionsSafe();
                int count = sessions != null ? sessions.Count : 0;

                var session = _activeSession;
                if (session == null && _manager != null)
                {
                    session = _manager.GetCurrentSession();
                }

                if (session == null)
                {
                    if (generation == Interlocked.Read(ref _refreshGeneration) && !_disposed)
                    {
                        PublishSnapshot(new MediaSessionSnapshot { HasActiveSession = false, SessionCount = 0 });
                    }
                    return;
                }

                var props = await WinRtBridge.ToTask(session.TryGetMediaPropertiesAsync()).ConfigureAwait(false);
                if (generation != Interlocked.Read(ref _refreshGeneration) || _disposed) return;

                var playback = session.GetPlaybackInfo();
                var timeline = session.GetTimelineProperties();

                BitmapImage artwork = null;
                if (props != null && props.Thumbnail != null)
                {
                    artwork = await DecodeThumbnailAsync(props.Thumbnail).ConfigureAwait(false);
                }
                if (generation != Interlocked.Read(ref _refreshGeneration) || _disposed) return;

                string rawSource = session.SourceAppUserModelId ?? string.Empty;
                string cleanSource = FormatSourceAppName(rawSource);

                string repeatMode = "None";
                if (playback != null && playback.AutoRepeatMode.HasValue)
                {
                    if (playback.AutoRepeatMode.Value == MediaPlaybackAutoRepeatMode.Track) repeatMode = "Track";
                    else if (playback.AutoRepeatMode.Value == MediaPlaybackAutoRepeatMode.List) repeatMode = "List";
                }

                bool hasInfo = props != null && (!string.IsNullOrWhiteSpace(props.Title) || !string.IsNullOrWhiteSpace(props.Artist));
                string title = (props == null || string.IsNullOrWhiteSpace(props.Title)) ? LocalizationManager.Get("UnknownTrack") : props.Title;
                string artist = (props == null || string.IsNullOrWhiteSpace(props.Artist)) ? cleanSource : props.Artist;

                bool isPlaying = playback != null && playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                bool canPlayPause = (playback == null || playback.Controls == null) ? true : playback.Controls.IsPlayPauseToggleEnabled;
                bool canNext = (playback == null || playback.Controls == null) ? true : playback.Controls.IsNextEnabled;
                bool canPrev = (playback == null || playback.Controls == null) ? true : playback.Controls.IsPreviousEnabled;
                bool canSeek = (playback == null || playback.Controls == null) ? true : playback.Controls.IsPlaybackPositionEnabled;
                bool shuffle = playback != null && playback.IsShuffleActive.HasValue && playback.IsShuffleActive.Value;

                double startSec = timeline != null ? timeline.StartTime.TotalSeconds : 0;
                double endSec = timeline != null ? timeline.EndTime.TotalSeconds : 0;
                double durationSec = Math.Max(0, endSec - startSec);
                double posSec = timeline != null ? Math.Max(0, timeline.Position.TotalSeconds - startSec) : 0;

                var snap = new MediaSessionSnapshot
                {
                    HasActiveSession = hasInfo,
                    Title = title,
                    Artist = artist,
                    SourceApp = cleanSource,
                    SessionCount = Math.Max(1, count),
                    ActiveSessionIndex = _selectedIndex >= 0 && _selectedIndex < Math.Max(1, count) ? _selectedIndex : 0,
                    IsPlaying = isPlaying,
                    CanPlayPause = canPlayPause,
                    CanSkipNext = canNext,
                    CanSkipPrevious = canPrev,
                    CanSeek = canSeek && durationSec > 1.0,
                    IsShuffleActive = shuffle,
                    RepeatMode = repeatMode,
                    PositionSeconds = posSec,
                    DurationSeconds = durationSec,
                    TimelineCapturedUtc = DateTime.UtcNow,
                    AlbumArt = artwork
                };

                PublishSnapshot(snap);
            }
            catch
            {
                if (generation == Interlocked.Read(ref _refreshGeneration) && !_disposed)
                {
                    PublishSnapshot(new MediaSessionSnapshot { HasActiveSession = false, SessionCount = 0 });
                }
            }
        }

        private static string FormatSourceAppName(string appId)
        {
            if (string.IsNullOrWhiteSpace(appId)) return LocalizationManager.Get("MediaPlayer");
            string trimmed = appId;
            int bang = trimmed.IndexOf('!');
            if (bang > 0) trimmed = trimmed.Substring(0, bang);
            if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(0, trimmed.Length - 4);

            int dot = trimmed.LastIndexOf('.');
            if (dot >= 0 && dot < trimmed.Length - 1)
                trimmed = trimmed.Substring(dot + 1);

            if (trimmed.Length > 0)
                return char.ToUpper(trimmed[0]) + trimmed.Substring(1);
            return LocalizationManager.Get("MediaPlayer");
        }

        private static async Task<BitmapImage> DecodeThumbnailAsync(IRandomAccessStreamReference streamRef)
        {
            try
            {
                using (IRandomAccessStreamWithContentType winrtStream = await WinRtBridge.ToTask(streamRef.OpenReadAsync()).ConfigureAwait(false))
                {
                    if (winrtStream == null || winrtStream.Size == 0) return null;
                    uint size = (uint)Math.Min(2097152UL, winrtStream.Size);
                    using (var reader = new DataReader(winrtStream.GetInputStreamAt(0)))
                    {
                        await WinRtBridge.ToTask(reader.LoadAsync(size)).ConfigureAwait(false);
                        byte[] bytes = new byte[size];
                        reader.ReadBytes(bytes);

                        using (var mem = new MemoryStream(bytes))
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.DecodePixelWidth = 140;
                            bmp.StreamSource = mem;
                            bmp.EndInit();
                            bmp.Freeze();
                            return bmp;
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void PublishSnapshot(MediaSessionSnapshot snapshot)
        {
            LatestSnapshot = snapshot;
            if (Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var handler = MediaUpdated;
                    if (handler != null)
                    {
                        handler(this, snapshot);
                    }
                }));
            }
        }

        private GlobalSystemMediaTransportControlsSession ResolveSession()
        {
            if (_activeSession != null) return _activeSession;
            return _manager != null ? _manager.GetCurrentSession() : null;
        }

        public async Task TogglePlayPauseAsync()
        {
            try
            {
                var s = ResolveSession();
                if (s != null) await WinRtBridge.ToTask(s.TryTogglePlayPauseAsync()).ConfigureAwait(false);
                await RefreshSnapshotAsync().ConfigureAwait(false);
            }
            catch { }
        }

        public async Task SkipNextAsync()
        {
            try
            {
                var s = ResolveSession();
                if (s != null) await WinRtBridge.ToTask(s.TrySkipNextAsync()).ConfigureAwait(false);
            }
            catch { }
        }

        public async Task SkipPreviousAsync()
        {
            try
            {
                var s = ResolveSession();
                if (s != null) await WinRtBridge.ToTask(s.TrySkipPreviousAsync()).ConfigureAwait(false);
            }
            catch { }
        }

        public async Task SeekToSecondsAsync(double seconds)
        {
            try
            {
                var s = ResolveSession();
                if (s != null)
                {
                    long ticks = TimeSpan.FromSeconds(Math.Max(0, seconds)).Ticks;
                    await WinRtBridge.ToTask(s.TryChangePlaybackPositionAsync(ticks)).ConfigureAwait(false);
                    await RefreshSnapshotAsync().ConfigureAwait(false);
                }
            }
            catch { }
        }

        public async Task ToggleShuffleAsync()
        {
            try
            {
                var s = ResolveSession();
                if (s != null)
                {
                    bool target = !LatestSnapshot.IsShuffleActive;
                    await WinRtBridge.ToTask(s.TryChangeShuffleActiveAsync(target)).ConfigureAwait(false);
                    await RefreshSnapshotAsync().ConfigureAwait(false);
                }
            }
            catch { }
        }

        public async Task CycleRepeatAsync()
        {
            try
            {
                var s = ResolveSession();
                if (s != null)
                {
                    MediaPlaybackAutoRepeatMode next = MediaPlaybackAutoRepeatMode.None;
                    if (LatestSnapshot.RepeatMode == "None") next = MediaPlaybackAutoRepeatMode.List;
                    else if (LatestSnapshot.RepeatMode == "List") next = MediaPlaybackAutoRepeatMode.Track;

                    await WinRtBridge.ToTask(s.TryChangeAutoRepeatModeAsync(next)).ConfigureAwait(false);
                    await RefreshSnapshotAsync().ConfigureAwait(false);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _disposed = true;
            DetachSession();
            if (_manager != null)
            {
                try { _manager.CurrentSessionChanged -= OnCurrentSessionChanged; } catch { }
                try { _manager.SessionsChanged -= OnSessionsChanged; } catch { }
                _manager = null;
            }
        }
    }
}
