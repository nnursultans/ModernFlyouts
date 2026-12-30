using System;
using System.Collections.Generic;
using System.Windows;

namespace ModernFlyouts.Core
{
    public sealed class MonitorLayoutTile
    {
        public int Index { get; set; }
        public string DisplayNumber { get; set; }
        public string ResolutionText { get; set; }
        public bool IsPrimary { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    public struct RawMonitorBounds
    {
        public int Left;
        public int Top;
        public int Width;
        public int Height;
        public bool IsPrimary;
    }

    /// <summary>
    /// Computes proportionally scaled monitor rectangles inside a target canvas
    /// for the visual DisplayMonitorPicker (inspired by ModernFlyouts AutoScaleCanvas, MIT License).
    /// </summary>
    public static class DisplayMonitorLayoutCalculator
    {
        public static List<MonitorLayoutTile> ComputeTiles(
            IList<RawMonitorBounds> monitors,
            double canvasWidth,
            double canvasHeight,
            double padding)
        {
            var result = new List<MonitorLayoutTile>();
            if (monitors == null || monitors.Count == 0 || canvasWidth <= 0 || canvasHeight <= 0)
            {
                return result;
            }

            int minLeft = int.MaxValue;
            int minTop = int.MaxValue;
            int maxRight = int.MinValue;
            int maxBottom = int.MinValue;

            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                if (m.Width <= 0 || m.Height <= 0) continue;
                if (m.Left < minLeft) minLeft = m.Left;
                if (m.Top < minTop) minTop = m.Top;
                if (m.Left + m.Width > maxRight) maxRight = m.Left + m.Width;
                if (m.Top + m.Height > maxBottom) maxBottom = m.Top + m.Height;
            }

            double totalW = maxRight - minLeft;
            double totalH = maxBottom - minTop;
            if (totalW <= 0 || totalH <= 0) return result;

            double availW = Math.Max(20.0, canvasWidth - padding * 2.0);
            double availH = Math.Max(20.0, canvasHeight - padding * 2.0);
            double scale = Math.Min(availW / totalW, availH / totalH);

            double scaledTotalW = totalW * scale;
            double scaledTotalH = totalH * scale;
            double offsetX = (canvasWidth - scaledTotalW) / 2.0;
            double offsetY = (canvasHeight - scaledTotalH) / 2.0;

            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                if (m.Width <= 0 || m.Height <= 0) continue;

                double w = Math.Max(36.0, m.Width * scale - 4.0);
                double h = Math.Max(28.0, m.Height * scale - 4.0);
                double x = offsetX + (m.Left - minLeft) * scale + 2.0;
                double y = offsetY + (m.Top - minTop) * scale + 2.0;

                result.Add(new MonitorLayoutTile
                {
                    Index = i,
                    DisplayNumber = (i + 1).ToString(),
                    ResolutionText = m.Width + "x" + m.Height,
                    IsPrimary = m.IsPrimary,
                    Left = Math.Round(x),
                    Top = Math.Round(y),
                    Width = Math.Round(w),
                    Height = Math.Round(h)
                });
            }

            return result;
        }
    }
}
