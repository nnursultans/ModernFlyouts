using System;
using ModernFlyouts.Modules;
using Xunit;

namespace SwiftFlyouts.Tests
{
    public class VolumeKeyTimingTests
    {
        private static bool Active(bool held, int elapsedMs)
        {
            long start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
            return LockKeysModule.IsVolumeInputActive(held, start, start + elapsedMs * TimeSpan.TicksPerMillisecond);
        }

        [Theory]
        [InlineData(true, 0, true)]
        [InlineData(true, 1000, true)]   // longest Windows repeat delay
        [InlineData(true, 1101, false)]  // lost key-up must not pin the flyout
        [InlineData(false, 300, true)]   // quick taps keep the same window
        [InlineData(false, 600, true)]
        [InlineData(false, 601, false)]  // normal auto-hide resumes
        public void VolumeInputWindow(bool held, int elapsedMs, bool expected)
        {
            Assert.Equal(expected, Active(held, elapsedMs));
        }

        [Fact]
        public void NoVolumeKeyYetIsInactive()
        {
            Assert.False(LockKeysModule.IsVolumeInputActive(false, 0, DateTime.UtcNow.Ticks));
        }
    }
}
