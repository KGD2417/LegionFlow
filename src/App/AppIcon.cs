using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LegionFanController.App
{
    /// <summary>Renders the LegionFlow app icon at runtime (dark rounded tile with the lime mark).</summary>
    internal static class AppIcon
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon Create(int size)
        {
            using (var bmp = Render(size))
            {
                IntPtr h = bmp.GetHicon();
                try
                {
                    using (var tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    DestroyIcon(h);
                }
            }
        }

        /// <summary>Renders the icon artwork at the given pixel size (caller disposes).</summary>
        public static Bitmap Render(int size)
        {
            var bmp = new Bitmap(size, size);
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    if (size >= 24)
                    {
                        var tile = new RectangleF(0.5f, 0.5f, size - 1, size - 1);
                        using (var b = new LinearGradientBrush(tile, Color.FromArgb(40, 54, 20), Color.FromArgb(12, 14, 12), LinearGradientMode.ForwardDiagonal))
                            Theme.FillRound(g, tile, size * 0.22f, b);
                        Theme.StrokeRound(g, tile, size * 0.22f, Color.FromArgb(150, Theme.Accent), Math.Max(1f, size / 32f));
                        Logo.DrawMark(g, RectangleF.Inflate(tile, -size * 0.14f, -size * 0.14f), false, null);
                    }
                    else
                    {
                        // Tray size: just the mark, as large as possible.
                        Logo.DrawMark(g, new RectangleF(0, 0, size, size), false, null);
                    }
                }
            }
            return bmp;
        }
    }
}
