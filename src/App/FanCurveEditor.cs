using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LegionFanController.Core;

namespace LegionFanController.App
{
    /// <summary>
    /// Drag-to-edit fan curve. Points can be dragged with the mouse or adjusted with the arrow keys.
    /// The editor enforces the firmware minimums and a non-decreasing curve, so it can never produce an invalid curve.
    /// It also shows where the laptop is right now ("Now" marker) so the curve is easy to relate to reality.
    /// </summary>
    internal sealed class FanCurveEditor : Control
    {
        private const int N = FanCurve.PointCount;
        private int[] levels = (int[])FanCurve.DefaultLevels.Clone();
        private int[] temperatures;
        private int? currentTemp;
        private int dragIndex = -1;
        private int hoverIndex = -1;
        private int selectedIndex = -1;

        public event EventHandler CurveChanged;

        public FanCurveEditor()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Card;
            Font = Theme.UI(9.5f);
            TabStop = true;
        }

        public FanCurve Curve
        {
            get { return new FanCurve(levels); }
            set
            {
                levels = (value ?? FanCurve.Default()).Sanitized().ToArray();
                Invalidate();
            }
        }

        public bool HasTemperatures { get { return temperatures != null; } }

        public void SetTemperatures(int[] temps)
        {
            temperatures = temps != null && temps.Length == N && IsRising(temps) ? (int[])temps.Clone() : null;
            Invalidate();
        }

        /// <summary>The live temperature the firmware compares against the curve (hottest of CPU/GPU).</summary>
        public void SetCurrentTemperature(int? t)
        {
            if (t == currentTemp) return;
            currentTemp = t;
            Invalidate();
        }

        private static bool IsRising(int[] t)
        {
            for (int i = 1; i < t.Length; i++) if (t[i] < t[i - 1]) return false;
            return t[t.Length - 1] > 0;
        }

        private Rectangle Plot
        {
            get
            {
                int l = Theme.S(74), r = Theme.S(28), t = Theme.S(40), b = Theme.S(52);
                return new Rectangle(l, t, Math.Max(10, Width - l - r), Math.Max(10, Height - t - b));
            }
        }

        private PointF PointAt(int i, float level)
        {
            var p = Plot;
            return new PointF(p.Left + p.Width * i / (float)(N - 1), p.Bottom - p.Height * level / FanCurve.MaxLevel);
        }

        private string XLabel(int i)
        {
            return temperatures != null ? temperatures[i] + "°C" : "P" + (i + 1);
        }

        /// <summary>Plain-language description of a point, used for the tooltip.</summary>
        private string Describe(int i)
        {
            string where = temperatures != null ? "At " + temperatures[i] + " °C" : "At step P" + (i + 1);
            return where + ": fan level " + levels[i] + " of " + FanCurve.MaxLevel + " (" + LevelWord(levels[i]) + ")";
        }

        public static string LevelWord(int level)
        {
            if (level <= 0) return "fans may stop";
            if (level <= 2) return "very quiet";
            if (level <= 4) return "quiet";
            if (level <= 6) return "medium";
            if (level <= 8) return "fast";
            if (level <= 9) return "very fast";
            return "full speed";
        }

        // ---------- Editing ----------

        private void SetLevel(int index, int value)
        {
            value = Math.Max(FanCurve.MinimumLevels[index], Math.Min(FanCurve.MaxLevel, value));
            var next = (int[])levels.Clone();
            next[index] = value;
            for (int j = index + 1; j < N; j++) if (next[j] < value) next[j] = value;    // keep rising
            for (int j = index - 1; j >= 0; j--) if (next[j] > value) next[j] = value;   // never above a later point
            bool changed = false;
            for (int j = 0; j < N; j++) if (next[j] != levels[j]) changed = true;
            if (!changed) return;
            levels = next;
            Invalidate();
            var h = CurveChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private int HitTest(Point pt)
        {
            var p = Plot;
            if (pt.Y < p.Top - Theme.S(24) || pt.Y > p.Bottom + Theme.S(16)) return -1;
            int best = -1;
            double bestDist = p.Width / (double)(N - 1) / 2 + 1;
            for (int i = 0; i < N; i++)
            {
                double d = Math.Abs(PointAt(i, 0).X - pt.X); // grab anywhere in the column
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        private int LevelFromY(int y)
        {
            var p = Plot;
            return (int)Math.Round((p.Bottom - y) / (double)p.Height * FanCurve.MaxLevel);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left || !Enabled) return;
            dragIndex = HitTest(e.Location);
            if (dragIndex >= 0)
            {
                selectedIndex = dragIndex;
                Capture = true;
                SetLevel(dragIndex, LevelFromY(e.Y));
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragIndex >= 0)
            {
                SetLevel(dragIndex, LevelFromY(e.Y));
                return;
            }
            int h = Enabled ? HitTest(e.Location) : -1;
            if (h != hoverIndex) { hoverIndex = h; Invalidate(); }
            Cursor = h >= 0 ? Cursors.SizeNS : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragIndex = -1;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1) { hoverIndex = -1; Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (selectedIndex < 0) selectedIndex = 0;
            switch (e.KeyCode)
            {
                case Keys.Left: selectedIndex = Math.Max(0, selectedIndex - 1); Invalidate(); break;
                case Keys.Right: selectedIndex = Math.Min(N - 1, selectedIndex + 1); Invalidate(); break;
                case Keys.Up: SetLevel(selectedIndex, levels[selectedIndex] + 1); Invalidate(); break;
                case Keys.Down: SetLevel(selectedIndex, levels[selectedIndex] - 1); Invalidate(); break;
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        /// <summary>X position of a temperature on the axis, interpolated between curve points (null if off-scale/unknown).</summary>
        private float? XForTemperature(int t, out float level)
        {
            level = 0;
            if (temperatures == null) return null;
            if (t <= temperatures[0]) { level = levels[0]; return PointAt(0, 0).X; }
            if (t >= temperatures[N - 1]) { level = levels[N - 1]; return PointAt(N - 1, 0).X; }
            for (int i = 1; i < N; i++)
            {
                if (t <= temperatures[i])
                {
                    float span = Math.Max(1, temperatures[i] - temperatures[i - 1]);
                    float f = (t - temperatures[i - 1]) / span;
                    level = levels[i - 1] + (levels[i] - levels[i - 1]) * f;
                    return PointAt(i - 1, 0).X + (PointAt(i, 0).X - PointAt(i - 1, 0).X) * f;
                }
            }
            return null;
        }

        // ---------- Painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Prepare(g);
            var p = Plot;
            bool on = Enabled;
            Color accent = on ? Theme.Accent : Theme.TextFaint;
            var small = Theme.UI(9f);
            var label = Theme.UI(9.5f);

            // Chart surface
            Theme.DrawCard(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.Sf(12), Theme.Inset, Theme.Border);

            // Legend (top)
            float lx = p.Left;
            float ly = Theme.Sf(10);
            float lh = Theme.Sf(18);
            using (var pen = new Pen(accent, Theme.Sf(2.5f)))
                g.DrawLine(pen, lx, ly + lh / 2, lx + Theme.Sf(18), ly + lh / 2);
            lx += Theme.Sf(24);
            lx = LegendText(g, "Your curve", lx, ly, lh) + Theme.Sf(22);
            using (var hatch = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(150, 230, 80, 70), Color.FromArgb(25, 230, 80, 70)))
                g.FillRectangle(hatch, lx, ly + Theme.Sf(3), Theme.Sf(16), lh - Theme.Sf(6));
            lx += Theme.Sf(22);
            lx = LegendText(g, "Safety minimum (can't go lower)", lx, ly, lh) + Theme.Sf(22);
            if (temperatures != null)
            {
                using (var pen = new Pen(Theme.Text, Theme.Sf(1.5f)) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, lx + Theme.Sf(6), ly + Theme.Sf(2), lx + Theme.Sf(6), ly + lh - Theme.Sf(2));
                lx += Theme.Sf(16);
                LegendText(g, "Laptop temperature right now", lx, ly, lh);
            }

            // Grid + Y labels
            using (var grid = new Pen(Theme.Grid) { DashStyle = DashStyle.Dash })
            using (var axis = new Pen(Theme.BorderStrong))
            {
                for (int lv = 0; lv <= FanCurve.MaxLevel; lv += 2)
                {
                    float y = PointAt(0, lv).Y;
                    g.DrawLine(lv == 0 ? axis : grid, p.Left, y, p.Right, y);
                    Theme.DrawText(g, lv.ToString(), small, Theme.TextDim, new RectangleF(p.Left - Theme.Sf(30), y - Theme.Sf(10), Theme.Sf(22), Theme.Sf(20)),
                                   StringAlignment.Far, StringAlignment.Center, false);
                }
                g.DrawLine(axis, p.Left, p.Top, p.Left, p.Bottom);
                for (int i = 0; i < N; i++)
                {
                    float x = PointAt(i, 0).X;
                    if (i > 0) g.DrawLine(grid, x, p.Top, x, p.Bottom);
                    bool hot = i == hoverIndex || i == dragIndex;
                    Theme.DrawText(g, XLabel(i), hot ? Theme.Semibold(9.5f) : label, hot ? Theme.Accent : Theme.TextDim,
                                   new RectangleF(x - Theme.Sf(32), p.Bottom + Theme.Sf(6), Theme.Sf(64), Theme.Sf(20)),
                                   StringAlignment.Center, StringAlignment.Center, false);
                }
            }

            // Axis titles
            Theme.DrawText(g, temperatures != null ? "Temperature  →  hotter" : "Temperature steps, cool → hot (the laptop hasn't reported its °C values yet)",
                           small, Theme.TextFaint, new RectangleF(p.Left, p.Bottom + Theme.Sf(28), p.Width, Theme.Sf(18)),
                           StringAlignment.Center, StringAlignment.Center, false);
            var state = g.Save();
            g.TranslateTransform(Theme.Sf(14), p.Top + p.Height / 2f);
            g.RotateTransform(-90);
            Theme.DrawText(g, "Fan speed  (0 silent · 10 max)", small, Theme.TextFaint,
                           new RectangleF(-p.Height / 2f - Theme.Sf(40), -Theme.Sf(9), p.Height + Theme.Sf(80), Theme.Sf(18)),
                           StringAlignment.Center, StringAlignment.Center, false);
            g.Restore(state);

            // Safety minimum (unsafe zone)
            var minPts = new PointF[N + 2];
            for (int i = 0; i < N; i++) minPts[i] = PointAt(i, FanCurve.MinimumLevels[i]);
            minPts[N] = new PointF(p.Right, p.Bottom);
            minPts[N + 1] = new PointF(p.Left, p.Bottom);
            using (var hatch = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(70, 230, 80, 70), Color.FromArgb(14, 230, 80, 70)))
                g.FillPolygon(hatch, minPts);

            // Curve fill + line
            var pts = new PointF[N];
            for (int i = 0; i < N; i++) pts[i] = PointAt(i, levels[i]);
            var fill = new PointF[N + 2];
            Array.Copy(pts, fill, N);
            fill[N] = new PointF(p.Right, p.Bottom);
            fill[N + 1] = new PointF(p.Left, p.Bottom);
            using (var fb = new LinearGradientBrush(new RectangleF(p.Left, p.Top - 1, p.Width, p.Height + 2),
                                                     Color.FromArgb(on ? 90 : 40, accent), Color.FromArgb(8, accent), LinearGradientMode.Vertical))
                g.FillPolygon(fb, fill);
            using (var glow = new Pen(Color.FromArgb(50, accent), Theme.Sf(7)) { LineJoin = LineJoin.Round })
                g.DrawLines(glow, pts);
            using (var line = new Pen(accent, Theme.Sf(2.5f)) { LineJoin = LineJoin.Round })
                g.DrawLines(line, pts);

            // "Now" marker
            if (currentTemp.HasValue && FanService.IsPlausibleTemp(currentTemp.Value))
            {
                float lvl;
                float? x = XForTemperature(currentTemp.Value, out lvl);
                if (x.HasValue)
                {
                    using (var pen = new Pen(Color.FromArgb(200, Theme.Text), Theme.Sf(1.5f)) { DashStyle = DashStyle.Dash })
                        g.DrawLine(pen, x.Value, p.Top, x.Value, p.Bottom);
                    var dot = new PointF(x.Value, PointAt(0, lvl).Y);
                    Theme.Dot(g, dot, Theme.Sf(5), Theme.Text, true);
                    string text = "Now " + currentTemp.Value + " °C";
                    var size = Theme.Measure(g, text, Theme.Semibold(9f));
                    var chip = new RectangleF(Math.Max(p.Left, Math.Min(p.Right - size.Width - Theme.Sf(14), x.Value - size.Width / 2 - Theme.Sf(7))),
                                              p.Top + Theme.Sf(4), size.Width + Theme.Sf(14), Theme.Sf(22));
                    Theme.FillRound(g, chip, Theme.Sf(11), Theme.Text);
                    Theme.DrawText(g, text, Theme.Semibold(9f), Theme.Inset, chip, StringAlignment.Center, StringAlignment.Center, false);
                }
            }

            // Points
            float r = Theme.Sf(7);
            for (int i = 0; i < N; i++)
            {
                bool hot = i == hoverIndex || i == dragIndex || (Focused && i == selectedIndex);
                float rr = hot ? r + Theme.Sf(2) : r;
                if (hot && on) Theme.Dot(g, pts[i], rr + Theme.Sf(5), Color.FromArgb(50, accent), false);
                using (var b = new SolidBrush(hot ? accent : Color.White))
                using (var pen = new Pen(accent, Theme.Sf(2.5f)))
                {
                    g.FillEllipse(b, pts[i].X - rr, pts[i].Y - rr, rr * 2, rr * 2);
                    g.DrawEllipse(pen, pts[i].X - rr, pts[i].Y - rr, rr * 2, rr * 2);
                }
            }

            // Tooltip for the active point
            int active = dragIndex >= 0 ? dragIndex : hoverIndex >= 0 ? hoverIndex : (Focused ? selectedIndex : -1);
            if (active >= 0)
            {
                string tip = Describe(active);
                var font = Theme.UI(9.5f);
                var size = Theme.Measure(g, tip, font);
                float w = size.Width + Theme.Sf(20), h = Theme.Sf(30);
                float tx = Math.Max(p.Left, Math.Min(p.Right - w, pts[active].X - w / 2));
                float ty = pts[active].Y - h - Theme.Sf(16);
                if (ty < p.Top) ty = pts[active].Y + Theme.Sf(16);
                var box = new RectangleF(tx, ty, w, h);
                Theme.DrawCard(g, box, Theme.Sf(8), Theme.Control, Theme.BorderStrong);
                Theme.DrawText(g, tip, font, Theme.Text, box, StringAlignment.Center, StringAlignment.Center, false);
            }

            if (Focused && ShowFocusCues)
                Theme.StrokeRound(g, new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), Theme.Sf(11), Color.FromArgb(120, Theme.Accent), Theme.Sf(1));
        }

        private float LegendText(Graphics g, string text, float x, float y, float h)
        {
            var font = Theme.UI(9f);
            float w = Theme.Measure(g, text, font).Width + Theme.Sf(4);
            Theme.DrawText(g, text, font, Theme.TextDim, new RectangleF(x, y, w, h));
            return x + w;
        }
    }
}
