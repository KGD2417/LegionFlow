using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using LegionFanController.App;

namespace LegionFanController.Preview
{
    /// <summary>
    /// Generates the repository's image assets from the vector logo (preview build only):
    /// the multi-size LegionFlow.ico embedded in the exe, and the README / social-preview banner.
    /// </summary>
    internal static class AssetGenerator
    {
        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            WriteIco(Path.Combine(dir, "LegionFlow.ico"), new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 });
            using (var b = AppIcon.Render(256)) b.Save(Path.Combine(dir, "icon-256.png"), ImageFormat.Png);
            using (var b = Banner(1280, 640)) b.Save(Path.Combine(dir, "banner.png"), ImageFormat.Png);
        }

        /// <summary>Writes a PNG-compressed multi-resolution .ico.</summary>
        private static void WriteIco(string path, int[] sizes)
        {
            var pngs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using (var bmp = AppIcon.Render(sizes[i]))
                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngs[i] = ms.ToArray();
                }
            }
            using (var fs = File.Create(path))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((ushort)0);            // reserved
                w.Write((ushort)1);            // type: icon
                w.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0);          // palette
                    w.Write((byte)0);          // reserved
                    w.Write((ushort)1);        // planes
                    w.Write((ushort)32);       // bpp
                    w.Write(pngs[i].Length);
                    w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }

        private static Bitmap Banner(int width, int height)
        {
            var bmp = new Bitmap(width, height);
            using (var g = Graphics.FromImage(bmp))
            {
                Theme.Prepare(g);
                g.Clear(Color.FromArgb(7, 8, 7));

                // Background glows and light streaks
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(width * 0.25f, height * 0.05f, width * 0.5f, height * 0.75f);
                    using (var pg = new PathGradientBrush(path) { CenterColor = Color.FromArgb(38, Theme.Accent), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) } })
                        g.FillPath(pg, path);
                }
                for (int i = 0; i < 4; i++)
                {
                    using (var pen = new Pen(Color.FromArgb(110 - i * 25, Theme.Accent), i == 0 ? 3f : 1.5f))
                    {
                        float o = i * 14;
                        g.DrawBezier(pen, -20, height * 0.42f + o, width * 0.10f, height * 0.20f + o, width * 0.20f, height * 0.05f + o, width * 0.30f, -10 + o);
                        g.DrawBezier(pen, width * 0.70f - o, height + 10, width * 0.86f - o, height * 0.78f, width * 0.95f - o, height * 0.55f, width + 20, height * 0.30f - o);
                    }
                }

                float mark = height * 0.42f;
                Logo.DrawMark(g, new RectangleF((width - mark) / 2, height * 0.08f, mark, mark), true, null);

                // Wordmark centred: measure first, then draw.
                float fontSize = 54f;
                float wordWidth;
                using (var probe = new Bitmap(1, 1))
                using (var pg = Graphics.FromImage(probe))
                    wordWidth = Logo.DrawWordmark(pg, new PointF(0, 0), fontSize, 100);
                Logo.DrawWordmark(g, new PointF((width - wordWidth) / 2, height * 0.56f), fontSize, 100);

                string tag = Spaced(Logo.Tagline.ToUpperInvariant());
                var tagFont = Theme.UI(15f);
                var size = g.MeasureString(tag, tagFont);
                float ty = height * 0.78f;
                Theme.DrawText(g, tag, tagFont, Theme.TextDim, new RectangleF((width - size.Width) / 2, ty, size.Width + 4, size.Height + 4));
                using (var pen = new Pen(Color.FromArgb(180, Theme.Accent), 2f))
                {
                    float mid = ty + size.Height / 2 + 1;
                    g.DrawLine(pen, (width - size.Width) / 2 - 110, mid, (width - size.Width) / 2 - 24, mid);
                    g.DrawLine(pen, (width + size.Width) / 2 + 24, mid, (width + size.Width) / 2 + 110, mid);
                }
            }
            return bmp;
        }

        private static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s) { sb.Append(c); if (c != ' ') sb.Append('\u200A'); }
            return sb.ToString();
        }
    }
}
