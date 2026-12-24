using System;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;
using ModernFlyouts.UI;
using Xunit;

namespace SwiftFlyouts.Tests
{
    public class LifecycleAndThreadSafetyTests
    {
        // ---- 1. Concurrent access to NativeMethods._clippedOemHwnds ----

        [Fact]
        public async Task NativeMethods_ClippedOemHwnds_IsThreadSafeUnderConcurrentAddAndDrain()
        {
            NativeMethods.DrainClippedOemHwnds();

            const int writers = 6;
            const int drainers = 2;
            const int iterations = 200;
            Task[] tasks = new Task[writers + drainers];

            for (int w = 0; w < writers; w++)
            {
                int writerId = w;
                tasks[w] = Task.Run(() =>
                {
                    for (int i = 1; i <= iterations; i++)
                    {
                        NativeMethods.TrackClippedOemHwnd(new IntPtr(writerId * 10000 + i));
                    }
                });
            }

            for (int d = 0; d < drainers; d++)
            {
                tasks[writers + d] = Task.Run(() =>
                {
                    for (int i = 0; i < 40; i++)
                    {
                        IntPtr[] drained = NativeMethods.DrainClippedOemHwnds();
                        Assert.NotNull(drained);
                    }
                });
            }

            await Task.WhenAll(tasks);

            // Final drain leaves collection empty with zero exceptions or corruption
            NativeMethods.DrainClippedOemHwnds();
            Assert.Equal(0, NativeMethods.GetClippedOemHwndCount());
        }

        // ---- 2. Idempotent double Dispose & post-Dispose callback safety ----

        [Fact]
        public void Modules_DoubleDisposeAndPostDisposeCalls_DoNotThrow()
        {
            // BrightnessModule
            var brightness = new BrightnessModule();
            int brightEvents = 0;
            brightness.BrightnessChanged += (s, e) => brightEvents++;
            brightness.Dispose();
            brightness.Dispose(); // Second Dispose must be idempotent
            brightness.SetBrightness(50, triggerFlyout: true); // Must be ignored after Dispose
            Assert.Equal(0, brightEvents);

            // MediaModule
            var media = new MediaModule();
            media.Dispose();
            media.Dispose();

            // EyeCareModule
            var eyeCare = new EyeCareModule();
            eyeCare.Dispose();
            eyeCare.Dispose();
        }

        [Fact]
        public void Modules_ConcurrentDisposeAcrossThreads_IsSafeAndIdempotent()
        {
            var brightness = new BrightnessModule();
            var media = new MediaModule();
            var eyeCare = new EyeCareModule();

            Parallel.For(0, 16, _ =>
            {
                brightness.Dispose();
                media.Dispose();
                eyeCare.Dispose();
            });

            // Post-dispose calls must remain safe no-ops
            brightness.SetBrightness(42, triggerFlyout: true);
        }

        // ---- 3. NamedPipeServerStream clean cancellation & close ----

        [Fact]
        public async Task NamedPipeServerStream_ClosesCleanlyWhenShutdownTokenCancels()
        {
            string pipeName = "SwiftFlyouts_TestPipe_" + Guid.NewGuid().ToString("N");
            using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(120)))
            using (var server = new NamedPipeServerStream(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                using (cts.Token.Register(() => { try { server.Dispose(); } catch { } }))
                {
                    await Assert.ThrowsAnyAsync<Exception>(() =>
                        Task.Factory.FromAsync(server.BeginWaitForConnection, server.EndWaitForConnection, null));
                }

                // Pipe is closed/disposed after cancellation
                Assert.False(server.IsConnected);
            }
        }

        // ---- 4. EyeCareOverlayWindow WndProc hook removed & double AllowClose safe (STA) ----

        [Fact]
        public void EyeCareOverlayWindow_RemovesWndProcHookOnClose_AndHandlesDoubleClose()
        {
            Exception threadEx = null;
            bool hookBeforeClose = false;
            bool hookAfterClose = true;
            bool closedAfterClose = false;

            var sta = new Thread(() =>
            {
                try
                {
                    var win = new EyeCareOverlayWindow();
                    var helper = new WindowInteropHelper(win);
                    helper.EnsureHandle();

                    hookBeforeClose = win.IsHookInstalled;

                    win.AllowClose();
                    win.AllowClose(); // Second close must be safe no-op

                    hookAfterClose = win.IsHookInstalled;
                    closedAfterClose = win.IsWindowClosed;

                    // Post-close UI methods must safely no-op
                    win.SetFilterActive(true);
                    win.UpdateTintBrush();
                    win.SyncVirtualScreenBounds();
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
            });
            sta.SetApartmentState(ApartmentState.STA);
            sta.Start();
            Assert.True(sta.Join(TimeSpan.FromSeconds(10)));

            Assert.Null(threadEx);
            Assert.True(hookBeforeClose);
            Assert.False(hookAfterClose);
            Assert.True(closedAfterClose);
        }

        // ---- 5. Idempotent CleanupResources guard pattern ----

        [Fact]
        public void IdempotentCleanupGuard_ExecutesCleanupExactlyOnceAcrossThreads()
        {
            int cleanedUpFlag = 0;
            int actualExecutions = 0;

            Action cleanup = () =>
            {
                if (Interlocked.Exchange(ref cleanedUpFlag, 1) != 0) return;
                Interlocked.Increment(ref actualExecutions);
            };

            Parallel.For(0, 16, _ => cleanup());
            cleanup();

            Assert.Equal(1, actualExecutions);
        }

        // ---- 6. Fake WMI Watcher lifecycle & post-Dispose callback guard ----

        private sealed class FakeWmiWatcher : IDisposable
        {
            public event EventHandler EventArrived;
            public int StopCount { get; private set; }
            public int DisposeCount { get; private set; }
            public void Fire() { var h = EventArrived; if (h != null) h(this, EventArgs.Empty); }
            public void Stop() { StopCount++; }
            public void Dispose() { DisposeCount++; }
        }

        [Fact]
        public void WmiWatcherLifecycle_IgnoresCallbacksAfterDispose_AndDisposesOnce()
        {
            var gate = new object();
            int disposedInt = 0;
            bool disposed = false;
            int handledEvents = 0;
            var watcher = new FakeWmiWatcher();

            EventHandler handler = (s, e) =>
            {
                if (Volatile.Read(ref disposedInt) != 0) return;
                Interlocked.Increment(ref handledEvents);
            };
            watcher.EventArrived += handler;

            watcher.Fire();
            Assert.Equal(1, handledEvents);

            Action disposeWatcher = () =>
            {
                if (Interlocked.Exchange(ref disposedInt, 1) != 0) return;
                FakeWmiWatcher w;
                lock (gate)
                {
                    disposed = true;
                    w = watcher;
                    watcher = null;
                }
                if (w != null)
                {
                    w.Stop();
                    w.EventArrived -= handler;
                    w.Dispose();
                }
            };

            var refBeforeDispose = watcher;
            disposeWatcher();
            disposeWatcher(); // Second call is a no-op

            Assert.True(disposed);
            Assert.Equal(1, refBeforeDispose.StopCount);
            Assert.Equal(1, refBeforeDispose.DisposeCount);

            // Firing after Dispose must not invoke handler
            refBeforeDispose.Fire();
            Assert.Equal(1, handledEvents);
        }

        // ---- 7. Fake MediaSession atomic swap & post-Dispose isolation ----

        private sealed class FakeMediaSession
        {
            public event EventHandler Changed;
            public int SubscriberCount { get { return Changed == null ? 0 : Changed.GetInvocationList().Length; } }
            public void RaiseChanged() { var h = Changed; if (h != null) h(this, EventArgs.Empty); }
        }

        [Fact]
        public void MediaSessionSwap_DetachesOldSession_AndBlocksCallbacksAfterDispose()
        {
            var gate = new object();
            FakeMediaSession active = null;
            int disposedInt = 0;
            int updates = 0;

            EventHandler onChanged = (s, e) =>
            {
                if (Volatile.Read(ref disposedInt) != 0) return;
                Interlocked.Increment(ref updates);
            };

            Action<FakeMediaSession> swap = next =>
            {
                lock (gate)
                {
                    if (active != null)
                    {
                        active.Changed -= onChanged;
                        active = null;
                    }
                    if (Volatile.Read(ref disposedInt) != 0) return;
                    active = next;
                    if (active != null) active.Changed += onChanged;
                }
            };

            var s1 = new FakeMediaSession();
            var s2 = new FakeMediaSession();

            swap(s1);
            Assert.Equal(1, s1.SubscriberCount);
            s1.RaiseChanged();
            Assert.Equal(1, updates);

            // Replace s1 with s2 -> s1 must be detached
            swap(s2);
            Assert.Equal(0, s1.SubscriberCount);
            Assert.Equal(1, s2.SubscriberCount);
            s1.RaiseChanged(); // Must not fire
            s2.RaiseChanged();
            Assert.Equal(2, updates);

            // Dispose -> s2 detached and subsequent callbacks ignored
            Interlocked.Exchange(ref disposedInt, 1);
            swap(null);
            Assert.Equal(0, s2.SubscriberCount);
            s2.RaiseChanged();
            Assert.Equal(2, updates);
        }

        // ---- 8. Static event unsubscription does not retain closed subscribers ----

        private sealed class DummyStaticSubscriber : IDisposable
        {
            private readonly EventHandler _handler;
            public DummyStaticSubscriber()
            {
                _handler = (s, e) => { };
                AppSettings.SettingsChanged += _handler;
            }
            public void Dispose()
            {
                AppSettings.SettingsChanged -= _handler;
            }
        }

        [Fact]
        public void StaticEvents_DoNotRetainUnsubscribedObjects()
        {
            WeakReference weakRef = CreateAndDisposeSubscriber();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(weakRef.IsAlive);
        }

        private static WeakReference CreateAndDisposeSubscriber()
        {
            var sub = new DummyStaticSubscriber();
            var wr = new WeakReference(sub);
            sub.Dispose();
            return wr;
        }
    }
}
