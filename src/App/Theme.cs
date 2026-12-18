using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace LegionFanController.App
{
    /// <summary>Colours, fonts and drawing helpers for the dark lime theme.</summary>
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(13, 15, 18);
        public static readonly Color Sidebar = Color.FromArgb(19, 22, 26);
        public static readonly Color Card = Color.FromArgb(23, 27, 32);
        public static readonly Color Control = Color.FromArgb(30, 35, 41);
        public static readonly Color ControlHover = Color.FromArgb(38, 44, 51);
        public static readonly Color Inset = Color.FromArgb(17, 20, 24);
        public static readonly Color Border = Color.FromArgb(42, 48, 56);
        public static readonly Color BorderStrong = Color.FromArgb(62, 70, 80);
        public static readonly Color Grid = Color.FromArgb(38, 44, 51);

        public static readonly Color Text = Color.FromArgb(240, 243, 245);
        public static readonly Color TextDim = Color.FromArgb(150, 160, 171);
        public static readonly Color TextFaint = Color.FromArgb(96, 105, 115);

        public static readonly Color Accent = Color.FromArgb(178, 236, 52);
        public static readonly Color AccentLight = Color.FromArgb(200, 248, 90);
        public static readonly Color AccentDeep = Color.FromArgb(132, 196, 22);
        public static readonly Color AccentText = Color.FromArgb(16, 20, 8);

        public static readonly Color Warn = Color.FromArgb(245, 183, 10);
        public static readonly Color WarnBg = Color.FromArgb(38, 32, 14);
        public static readonly Color WarnBorder = Color.FromArgb(112, 88, 24);
        public static readonly Color WarnText = Color.FromArgb(240, 224, 180);
        public static readonly Color Danger = Color.FromArgb(255, 92, 92);
        public static readonly Color DangerBg = Color.FromArgb(46, 20, 22);
        public static readonly Color DangerBorder = Color.FromArgb(120, 40, 44);
        public static readonly Color Hot = Color.FromArgb(255, 160, 50);

        /// <summary>DPI factor (1.0 at 96 DPI). Set once at startup.</summary>
        public static float Scale = 1f;

        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float Sf(float v) { return v * Scale; }

        // ---------- Fonts ----------

        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();
        private static string iconFamily;

        public static Font UI(float size) { return GetFont("Segoe UI", size, FontStyle.Regular); }
        public static Font Semibold(float size) { return GetFont("Segoe UI Semibold", size, FontStyle.Regular); }
        public static Font Bold(float size) { return GetFont("Segoe UI", size, FontStyle.Bold); }
        public static Font Mono(float size) { return GetFont("Consolas", size, FontStyle.Regular); }

        private static Font GetFont(string family, float size, FontStyle style)
        {
            string key = family + "|" + size + "|" + style;
            Font f;
            if (!Fonts.TryGetValue(key, out f))
            {
                try { f = new Font(family, size, style); }
                catch (ArgumentException) { f = new Font(FontFamily.GenericSansSerif, size, style); }
                Fonts[key] = f;
            }
            return f;
        }

        public static string IconFamily
        {
            get
            {
                if (iconFamily == null)
                {
                    iconFamily = "Segoe MDL2 Assets";
                    using (var installed = new InstalledFontCollection())
                    {
                        foreach (var fam in installed.Families)
                            if (fam.Name == "Segoe Fluent Icons") { iconFamily = fam.Name; break; }
                    }
                }
                return iconFamily;
            }
        }

        public static Font IconFont(float pixelSize)
        {
            string key = "icon|" + pixelSize;
            Font f;
            if (!Fonts.TryGetValue(key, out f))
            {
                f = new Font(IconFamily, pixelSize, FontStyle.Regular, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        // ---------- Drawing ----------

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Color fill)
        {
            using (var p = Round(r, radius))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, p);
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Brush brush)
        {
            using (var p = Round(r, radius))
                g.FillPath(brush, p);
        }

        public static void StrokeRound(Graphics g, RectangleF r, float radius, Color color, float width)
        {
            var inset = RectangleF.Inflate(r, -width / 2f, -width / 2f);
            using (var p = Round(inset, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        /// <summary>A card: rounded fill plus a 1px border.</summary>
        public static void DrawCard(Graphics g, RectangleF r, float radius, Color fill, Color border)
        {
            FillRound(g, r, radius, fill);
            StrokeRound(g, r, radius, border, Math.Max(1f, Scale));
        }

        public static LinearGradientBrush AccentBrush(RectangleF r)
        {
            var rr = r.Width < 1 || r.Height < 1 ? new RectangleF(r.X, r.Y, 1, 1) : r;
            return new LinearGradientBrush(rr, AccentLight, AccentDeep, LinearGradientMode.Vertical);
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF r,
                                    StringAlignment h, StringAlignment v, bool wrap)
        {
            using (var sf = new StringFormat())
            using (var b = new SolidBrush(color))
            {
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                if (!wrap) sf.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(text ?? "", font, b, r, sf);
            }
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF r)
        {
            DrawText(g, text, font, color, r, StringAlignment.Near, StringAlignment.Center, false);
        }

        public static SizeF Measure(Graphics g, string text, Font font)
        {
            // Same (non-typographic) format DrawText uses, so measured text never gets an ellipsis.
            return g.MeasureString(text ?? "", font);
        }

        public static float MeasureHeight(Graphics g, string text, Font font, float width)
        {
            return g.MeasureString(text ?? "", font, (int)Math.Max(10, width)).Height;
        }

        public static void Dot(Graphics g, PointF center, float radius, Color color, bool glow)
        {
            if (glow)
            {
                using (var b = new SolidBrush(Color.FromArgb(60, color)))
                    g.FillEllipse(b, center.X - radius * 2, center.Y - radius * 2, radius * 4, radius * 4);
            }
            using (var b = new SolidBrush(color))
                g.FillEllipse(b, center.X - radius, center.Y - radius, radius * 2, radius * 2);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    internal enum IconKind
    {
        None, Fan, Cpu, Gpu, Layers, Bolt, Leaf, Scale, Sliders, Check, Refresh, Snow, Folder, Shield, Gear,
        Info, Warning, Close, Pulse, Doc, ChevronUp, ChevronDown, Minimize, Maximize, Restore, ChromeClose, Help, Copy
    }

    /// <summary>Icons: glyphs from Segoe Fluent Icons / MDL2 where they exist, vector drawings otherwise.</summary>
    internal static class Icons
    {
        private static char Glyph(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Cpu: return '\uE950';
                case IconKind.Gpu: return '\uE7F4';
                case IconKind.Layers: return '\uE81E';
                case IconKind.Bolt: return '\uE945';
                case IconKind.Leaf: return '\uEC0A';
                case IconKind.Sliders: return '\uE9E9';
                case IconKind.Check: return '\uE73E';
                case IconKind.Refresh: return '\uE72C';
                case IconKind.Folder: return '\uE8B7';
                case IconKind.Shield: return '\uEA18';
                case IconKind.Gear: return '\uE713';
                case IconKind.Info: return '\uE946';
                case IconKind.Warning: return '\uE7BA';
                case IconKind.Close: return '\uE711';
                case IconKind.Pulse: return '\uE9D9';
                case IconKind.Doc: return '\uE8A5';
                case IconKind.ChevronUp: return '\uE70E';
                case IconKind.ChevronDown: return '\uE70D';
                case IconKind.Minimize: return '\uE921';
                case IconKind.Maximize: return '\uE922';
                case IconKind.Restore: return '\uE923';
                case IconKind.ChromeClose: return '\uE8BB';
                case IconKind.Help: return '\uE897';
                case IconKind.Copy: return '\uE8C8';
                default: return '\0';
            }
        }

        public static void Draw(Graphics g, IconKind kind, RectangleF box, Color color)
        {
            if (kind == IconKind.None) return;
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = Math.Min(box.Width, box.Height);
            var sq = new RectangleF(box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2, size, size);
            switch (kind)
            {
                case IconKind.Fan: DrawFan(g, sq, color, false); break;
                case IconKind.Snow: DrawSnow(g, sq, color); break;
                case IconKind.Scale: DrawScale(g, sq, color); break;
                default:
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (var b = new SolidBrush(color))
                    {
                        // Icon glyphs sit on a square em box; nudge down slightly so they look optically centred.
                        var r = new RectangleF(sq.X - size, sq.Y - size + size * 0.04f, size * 3, size * 3);
                        g.DrawString(Glyph(kind).ToString(), Theme.IconFont(size * 0.92f), b, r, sf);
                    }
                    break;
            }
            g.Restore(state);
        }

        public static void DrawFan(Graphics g, RectangleF r, Color color, bool filled)
        {
            float c = r.Width / 2f;
            float stroke = Math.Max(1.2f, r.Width / 13f);
            var state = g.Save();
            g.TranslateTransform(r.X + c, r.Y + c);
            using (var pen = new Pen(color, stroke) { LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(color))
            {
                for (int i = 0; i < 4; i++)
                {
                    var s2 = g.Save();
                    g.RotateTransform(i * 90 + 25);
                    var blade = new RectangleF(-r.Width * 0.15f, -r.Width * 0.50f, r.Width * 0.30f, r.Width * 0.40f);
                    if (filled) g.FillEllipse(brush, blade); else g.DrawEllipse(pen, blade);
                    g.Restore(s2);
                }
                float hub = r.Width * 0.12f;
                if (filled) g.FillEllipse(brush, -hub, -hub, hub * 2, hub * 2);
                else g.DrawEllipse(pen, -hub, -hub, hub * 2, hub * 2);
            }
            g.Restore(state);
        }

        private static void DrawSnow(Graphics g, RectangleF r, Color color)
        {
            float c = r.Width / 2f, len = r.Width * 0.46f, tip = r.Width * 0.14f;
            using (var pen = new Pen(color, Math.Max(1.2f, r.Width / 13f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                var state = g.Save();
                g.TranslateTransform(r.X + c, r.Y + c);
                for (int i = 0; i < 6; i++)
                {
                    var s2 = g.Save();
                    g.RotateTransform(i * 60);
                    g.DrawLine(pen, 0, 0, 0, -len);
                    g.DrawLine(pen, 0, -len * 0.62f, -tip, -len * 0.62f - tip);
                    g.DrawLine(pen, 0, -len * 0.62f, tip, -len * 0.62f - tip);
                    g.Restore(s2);
                }
                g.Restore(state);
            }
        }

        private static void DrawScale(Graphics g, RectangleF r, Color color)
        {
            float w = r.Width;
            using (var pen = new Pen(color, Math.Max(1.2f, w / 13f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = r.X + w / 2;
                g.DrawLine(pen, cx, r.Y + w * 0.10f, cx, r.Y + w * 0.88f);                    // post
                g.DrawLine(pen, cx - w * 0.22f, r.Y + w * 0.88f, cx + w * 0.22f, r.Y + w * 0.88f); // base
                g.DrawLine(pen, r.X + w * 0.12f, r.Y + w * 0.24f, r.X + w * 0.88f, r.Y + w * 0.24f); // beam
                foreach (float px in new[] { r.X + w * 0.20f, r.X + w * 0.80f })
                {
                    g.DrawLine(pen, px, r.Y + w * 0.24f, px - w * 0.14f, r.Y + w * 0.56f);
                    g.DrawLine(pen, px, r.Y + w * 0.24f, px + w * 0.14f, r.Y + w * 0.56f);
                    g.DrawArc(pen, px - w * 0.15f, r.Y + w * 0.44f, w * 0.30f, w * 0.24f, 0, 180);
                }
            }
        }
    }

    /// <summary>Dark menu for the tray icon.</summary>
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextFaint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            r.Inflate(-2, -2);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(e.Graphics, r, Theme.Sf(3), Theme.Accent);
            Icons.Draw(e.Graphics, IconKind.Check, RectangleF.Inflate(r, -2, -2), Theme.AccentText);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.TextDim;
            base.OnRenderArrow(e);
        }

        private sealed class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color MenuBorder { get { return Theme.BorderStrong; } }
            public override Color MenuItemBorder { get { return Theme.ControlHover; } }
            public override Color MenuItemSelected { get { return Theme.ControlHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.ControlHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.ControlHover; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Border; } }
            public override Color CheckBackground { get { return Theme.Card; } }
            public override Color CheckSelectedBackground { get { return Theme.ControlHover; } }
            public override Color CheckPressedBackground { get { return Theme.ControlHover; } }
        }
    }
}
