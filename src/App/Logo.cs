using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LegionFanController.App
{
    /// <summary>
    /// The LegionFlow mark: three swept, faceted blades (120° apart) inside a broken ring, drawn as vectors so it is
    /// crisp at every size, plus the two-tone "LegionFlow" wordmark.
    /// </summary>
    internal static class Logo
    {
        public const string Name = "LegionFlow";
        public const string Tagline = "Precision cooling. Maximum control.";

        private static readonly float[] BladeAngles = { 210f, 330f, 90f }; // upper-left, upper-right, down (screen degrees)

        /// <summary>Draws the mark centred in r. mono = single flat colour (for light backgrounds / tiny sizes).</summary>
        public static void DrawMark(Graphics g, RectangleF r, bool glow, Color? mono)
        {
            float size = Math.Min(r.Width, r.Height);
            float rad = size / 2f;
            var c = new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f);
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            bool tiny = size < 24;

            if (glow && !mono.HasValue)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(c.X - rad * 1.15f, c.Y - rad * 1.15f, rad * 2.3f, rad * 2.3f);
                    using (var pg = new PathGradientBrush(path) { CenterColor = Color.FromArgb(45, Theme.Accent), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) } })
                        g.FillPath(pg, path);
                }
            }

            // Broken ring: three arcs between the blades, brighter on the right like the artwork.
            float ringR = rad * 0.70f;
            float ringW = Math.Max(tiny ? 1.6f : 1.2f, rad * (tiny ? 0.12f : 0.055f));
            var ringRect = new RectangleF(c.X - ringR, c.Y - ringR, ringR * 2, ringR * 2);
            float gapHalf = tiny ? 24f : 17f;
            for (int i = 0; i < 3; i++)
            {
                float a0 = BladeAngles[i] + gapHalf;
                float a1 = BladeAngles[(i + 1) % 3];
                float sweep = ((a1 - a0) % 360 + 360) % 360 - gapHalf;
                Color ringColor;
                if (mono.HasValue) ringColor = mono.Value;
                else ringColor = i == 1 ? Theme.Accent : i == 2 ? Theme.Mix(Theme.Accent, Theme.Bg, 0.25f) : Theme.Mix(Theme.AccentDeep, Theme.Bg, 0.45f);
                if (glow && !mono.HasValue && !tiny)
                {
                    using (var gp = new Pen(Color.FromArgb(i == 1 ? 60 : 25, Theme.Accent), ringW * 3f))
                        g.DrawArc(gp, ringRect, a0, sweep);
                }
                using (var pen = new Pen(ringColor, ringW))
                    g.DrawArc(pen, ringRect, a0, sweep);
            }

            // Blades
            foreach (float angle in BladeAngles)
            {
                var s2 = g.Save();
                g.TranslateTransform(c.X, c.Y);
                g.RotateTransform(angle);
                g.ScaleTransform(rad, rad);
                DrawBlade(g, mono, glow && !tiny);
                g.Restore(s2);
            }
            g.Restore(state);
        }

        /// <summary>One blade in unit space, pointing along +X from the hub: a straight-edged, faceted wedge with a sharp tip.</summary>
        private static void DrawBlade(Graphics g, Color? mono, bool glow)
        {
            var hub = new PointF(0.06f, 0.04f);
            var tip = new PointF(1.10f, -0.07f);
            var outer = new PointF(0.74f, 0.19f);   // widest point, on the trailing edge near the outside
            var inner = new PointF(0.30f, 0.13f);   // bend back toward the hub
            var fold = new PointF(0.70f, 0.045f);    // where the light and dark facets meet

            var whole = new[] { hub, tip, outer, inner };
            var lightFacet = new[] { hub, tip, fold };
            var darkFacet = new[] { fold, tip, outer, inner, hub };

            if (glow)
            {
                using (var pen = new Pen(Color.FromArgb(45, Theme.Accent), 0.05f) { LineJoin = LineJoin.Miter })
                    g.DrawPolygon(pen, whole);
            }
            if (mono.HasValue)
            {
                using (var b = new SolidBrush(mono.Value)) g.FillPolygon(b, whole);
                return;
            }

            var bounds = new RectangleF(0, -0.1f, 1.12f, 0.28f);
            using (var dark = new LinearGradientBrush(bounds, Color.FromArgb(112, 165, 12), Color.FromArgb(160, 220, 30), LinearGradientMode.Horizontal))
                g.FillPolygon(dark, darkFacet);
            using (var light = new LinearGradientBrush(bounds, Color.FromArgb(200, 248, 70), Color.FromArgb(240, 255, 160), LinearGradientMode.Horizontal))
                g.FillPolygon(light, lightFacet);
            using (var edge = new Pen(Color.FromArgb(110, 255, 255, 215), 0.012f))
                g.DrawLine(edge, hub, tip);
        }
        /// <summary>"Legion" in white + "Flow" in lime, bold italic. Returns the drawn width.</summary>
        public static float DrawWordmark(Graphics g, PointF origin, float fontSize, float height)
        {
            var font = WordFont(fontSize);
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
            using (var white = new SolidBrush(Theme.Text))
            using (var lime = new SolidBrush(Theme.Accent))
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                float lineH = font.GetHeight(g);
                float y = origin.Y + Math.Max(0, (height - lineH) / 2);
                float w1 = g.MeasureString("Legion", font, PointF.Empty, sf).Width;
                float w2 = g.MeasureString("Flow", font, PointF.Empty, sf).Width;
                g.DrawString("Legion", font, white, origin.X, y, sf);
                g.DrawString("Flow", font, lime, origin.X + w1 + fontSize * 0.08f, y, sf);
                return w1 + w2;
            }
        }
        private static Font WordFont(float size)
        {
            return WordFonts.Get(size);
        }

        private static class WordFonts
        {
            private static readonly System.Collections.Generic.Dictionary<float, Font> Cache = new System.Collections.Generic.Dictionary<float, Font>();
            public static Font Get(float size)
            {
                Font f;
                if (!Cache.TryGetValue(size, out f))
                {
                    try { f = new Font("Bahnschrift", size, FontStyle.Bold | FontStyle.Italic); }
                    catch (ArgumentException) { f = null; }
                    if (f == null || f.Name != "Bahnschrift") f = new Font("Segoe UI", size, FontStyle.Bold | FontStyle.Italic);
                    Cache[size] = f;
                }
                return f;
            }
        }
    }
}
