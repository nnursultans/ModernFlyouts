using System.Collections.Generic;
using ModernFlyouts.Core;
using ModernFlyouts.Modules;
using Xunit;

namespace SwiftFlyouts.Tests
{
    public sealed class ModernFlyoutsFeaturesTests
    {
        [Theory]
        [InlineData("/settings", JumpListHelper.ArgSettings)]
        [InlineData("--settings", JumpListHelper.ArgSettings)]
        [InlineData(" /SHOW ", JumpListHelper.ArgShow)]
        [InlineData("/restore", JumpListHelper.ArgRestore)]
        [InlineData("/exit-safe", JumpListHelper.ArgExit)]
        [InlineData("--exit-safe", JumpListHelper.ArgExit)]
        [InlineData("unknown", "")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void JumpListHelper_NormalizesCommandArguments(string input, string expected)
        {
            Assert.Equal(expected, JumpListHelper.NormalizeCommandArgument(input));
        }

        [Fact]
        public void DisplayMonitorLayoutCalculator_HandlesSingleAndMultiMonitorLayoutsWithNegativeCoordinates()
        {
            var monitors = new List<RawMonitorBounds>
            {
                new RawMonitorBounds { Left = -1920, Top = 0, Width = 1920, Height = 1080, IsPrimary = false },
                new RawMonitorBounds { Left = 0, Top = 0, Width = 2560, Height = 1440, IsPrimary = true }
            };

            var tiles = DisplayMonitorLayoutCalculator.ComputeTiles(monitors, 360, 114, 6);

            Assert.Equal(2, tiles.Count);
            Assert.Equal("1", tiles[0].DisplayNumber);
            Assert.Equal("1920x1080", tiles[0].ResolutionText);
            Assert.False(tiles[0].IsPrimary);

            Assert.Equal("2", tiles[1].DisplayNumber);
            Assert.Equal("2560x1440", tiles[1].ResolutionText);
            Assert.True(tiles[1].IsPrimary);

            // Left monitor sits to the left of primary monitor and both fit inside canvas bounds
            Assert.True(tiles[0].Left < tiles[1].Left);
            Assert.True(tiles[0].Left >= 0 && tiles[0].Top >= 0);
            Assert.True(tiles[1].Left + tiles[1].Width <= 360);
            Assert.True(tiles[1].Top + tiles[1].Height <= 114);
        }

        [Fact]
        public void DisplayMonitorLayoutCalculator_EmptyOrNull_ReturnsEmpty()
        {
            Assert.Empty(DisplayMonitorLayoutCalculator.ComputeTiles(null, 360, 114, 6));
            Assert.Empty(DisplayMonitorLayoutCalculator.ComputeTiles(new List<RawMonitorBounds>(), 360, 114, 6));
        }

        [Fact]
        public void MediaSessionSnapshot_DefaultsAreSafeForMultiSessionUi()
        {
            var snap = new MediaSessionSnapshot();
            Assert.NotNull(snap.SessionNames);
            Assert.Empty(snap.SessionNames);
            Assert.False(snap.CanStop);
        }
    }
}
