using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LegionFanController.App
{
    internal static class HitTest
    {
        public const int WM_NCHITTEST = 0x84;
        public const int HTTRANSPARENT = -1;
    }

    /// <summary>Left navigation: logo, page buttons, illustration and a status chip.</summary>
    internal sealed class Sidebar : Widget
    {
        private readonly string[] items = { "Control", "Diagnostics", "Log" };
        private readonly IconKind[] icons = { IconKind.Fan, IconKind.Pulse, IconKind.Doc };
        private int selected;
        private int hover = -1;
        private string statusTitle = "Starting", statusDetail = "";
        private Color statusColor = Theme.TextDim;

        public event EventHandler SelectedChanged;

        public Sidebar()
        {
            BackColor = Theme.Bg;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value == selected) return;
                selected = value;
                Invalidate();
                var h = SelectedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public void SetStatus(string title, string detail, Color color)
        {
            if (title == statusTitle && detail == statusDetail && color == statusColor) return;
            statusTitle = title;
            statusDetail = detail;
            statusColor = color;
            Invalidate();
        }

        private RectangleF ItemRect(int i)
        {
            float pad = Theme.Sf(16);
            return new RectangleF(pad, Theme.Sf(138) + i * Theme.Sf(60), Width - pad * 2, Theme.Sf(50));
        }

        private int ItemAt(Point pt)
        {
            for (int i = 0; i < items.Length; i++) if (ItemRect(i).Contains(pt)) return i;
            return -1;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == HitTest.WM_NCHITTEST)
            {
                // The logo area drags the window (handled by the form).
                var pt = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                if (pt.Y < Theme.S(118)) m.Result = (IntPtr)HitTest.HTTRANSPARENT;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = ItemAt(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = ItemAt(e.Location);
            if (i >= 0) SelectedIndex = i;
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var b = new LinearGradientBrush(r, Theme.Sidebar, Theme.Mix(Theme.Sidebar, Theme.Bg, 0.6f), LinearGradientMode.Vertical))
                Theme.FillRound(g, r, Theme.Sf(16), b);
            Theme.StrokeRound(g, r, Theme.Sf(16), Theme.Border, Theme.Sf(1));

            // Logo
            float logo = Theme.Sf(54);
            var lr = new RectangleF(Theme.Sf(16), Theme.Sf(28), logo, logo);
            Logo.DrawMark(g, lr, true, null);
            float tx = lr.Right + Theme.Sf(8);
            Logo.DrawWordmark(g, new PointF(tx, Theme.Sf(30)), 15.5f, Theme.Sf(32));
            Theme.DrawText(g, "Fan Controller", Theme.UI(10f), Theme.TextDim, new RectangleF(tx + Theme.Sf(2), Theme.Sf(62), Width - tx, Theme.Sf(22)));

            // Navigation
            for (int i = 0; i < items.Length; i++)
            {
                var ir = ItemRect(i);
                bool sel = i == selected;
                Color fg;
                if (sel)
                {
                    using (var glow = new SolidBrush(Color.FromArgb(36, Theme.Accent)))
                        g.FillPath(glow, Theme.Round(RectangleF.Inflate(ir, Theme.Sf(3), Theme.Sf(3)), Theme.Sf(14)));
                    using (var b = new LinearGradientBrush(ir, Theme.AccentLight, Theme.AccentDeep, LinearGradientMode.ForwardDiagonal))
                        Theme.FillRound(g, ir, Theme.Sf(12), b);
                    fg = Theme.AccentText;
                }
                else
                {
                    if (i == hover) Theme.FillRound(g, ir, Theme.Sf(12), Theme.ControlHover);
                    fg = i == hover ? Theme.Text : Theme.TextDim;
                }
                float ic = Theme.Sf(22);
                Icons.Draw(g, icons[i], new RectangleF(ir.X + Theme.Sf(20), ir.Y + (ir.Height - ic) / 2, ic, ic), fg);
                Theme.DrawText(g, items[i], sel ? Theme.Semibold(12f) : Theme.UI(12f), fg,
                               new RectangleF(ir.X + Theme.Sf(58), ir.Y, ir.Width - Theme.Sf(60), ir.Height));
            }

            // Status chip
            var chip = new RectangleF(Theme.Sf(16), Height - Theme.Sf(88), Width - Theme.Sf(32), Theme.Sf(66));
            Theme.DrawCard(g, chip, Theme.Sf(12), Theme.Card, Theme.Border);
            Theme.Dot(g, new PointF(chip.X + Theme.Sf(24), chip.Y + chip.Height / 2), Theme.Sf(6), statusColor, true);
            Theme.DrawText(g, statusTitle, Theme.Semibold(11f), Theme.Text, new RectangleF(chip.X + Theme.Sf(44), chip.Y + Theme.Sf(10), chip.Width - Theme.Sf(50), Theme.Sf(24)));
            Theme.DrawText(g, statusDetail, Theme.UI(9f), Theme.TextDim, new RectangleF(chip.X + Theme.Sf(44), chip.Y + Theme.Sf(34), chip.Width - Theme.Sf(50), Theme.Sf(20)));

            // Illustration: a stylised laptop with the fan logo, only if there's room
            float artTop = ItemRect(items.Length - 1).Bottom + Theme.Sf(40);
            float artBottom = chip.Y - Theme.Sf(24);
            if (artBottom - artTop > Theme.Sf(150)) DrawLaptop(g, new RectangleF(Theme.Sf(10), artBottom - Theme.Sf(190), Width - Theme.Sf(20), Theme.Sf(190)));
        }

        private void DrawLaptop(Graphics g, RectangleF area)
        {
            var state = g.Save();
            g.SetClip(new RectangleF(1, area.Y, Width - 2, area.Height));
            // Glow
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(area.X - area.Width * 0.2f, area.Y + area.Height * 0.25f, area.Width * 1.4f, area.Height * 0.9f);
                using (var pg = new PathGradientBrush(path) { CenterColor = Color.FromArgb(70, Theme.Accent), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) } })
                    g.FillPath(pg, path);
            }
            // Lid (tilted parallelogram)
            var lid = new[]
            {
                new PointF(area.X + area.Width * 0.18f, area.Y + area.Height * 0.10f),
                new PointF(area.X + area.Width * 0.95f, area.Y + area.Height * 0.02f),
                new PointF(area.X + area.Width * 0.90f, area.Y + area.Height * 0.70f),
                new PointF(area.X + area.Width * 0.12f, area.Y + area.Height * 0.78f)
            };
            using (var b = new LinearGradientBrush(area, Color.FromArgb(34, 40, 47), Color.FromArgb(18, 21, 25), LinearGradientMode.ForwardDiagonal))
                g.FillPolygon(b, lid);
            using (var pen = new Pen(Color.FromArgb(70, 80, 92), Theme.Sf(1)))
                g.DrawPolygon(pen, lid);
            // Base
            var bottom = new[]
            {
                lid[3], lid[2],
                new PointF(area.X + area.Width * 1.02f, area.Y + area.Height * 0.86f),
                new PointF(area.X + area.Width * 0.02f, area.Y + area.Height * 0.96f)
            };
            using (var b = new SolidBrush(Color.FromArgb(26, 30, 36))) g.FillPolygon(b, bottom);
            using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), Theme.Sf(1.5f)))
                g.DrawLine(pen, bottom[3], bottom[2]);
            // Logo on the lid
            float s = area.Width * 0.22f;
            var c = new PointF((lid[0].X + lid[2].X) / 2, (lid[0].Y + lid[2].Y) / 2);
            Logo.DrawMark(g, new RectangleF(c.X - s / 2, c.Y - s / 2, s, s), true, null);
            g.Restore(state);
        }
    }

    /// <summary>Title, subtitle, decorative glow and window buttons. Empty areas drag the window.</summary>
    internal sealed class HeaderBar : Widget
    {
        private int hoverButton = -1, pressedButton = -1;
        public string Title { get; set; }
        public string Subtitle { get; set; }

        public HeaderBar()
        {
            BackColor = Theme.Bg;
            Title = Logo.Name;
            Subtitle = "Take full control of your laptop's cooling performance.";
        }

        private Form HostForm { get { return FindForm(); } }

        private RectangleF ButtonRect(int i) // 0 min, 1 max, 2 close
        {
            float w = Theme.Sf(48), h = Theme.Sf(40);
            return new RectangleF(Width - w * (3 - i), 0, w, h);
        }

        private int ButtonAt(Point pt)
        {
            for (int i = 0; i < 3; i++) if (ButtonRect(i).Contains(pt)) return i;
            return -1;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == HitTest.WM_NCHITTEST)
            {
                var pt = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                if (ButtonAt(pt) < 0) m.Result = (IntPtr)HitTest.HTTRANSPARENT;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = ButtonAt(e.Location);
            if (h != hoverButton) { hoverButton = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverButton = -1;
            pressedButton = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressedButton = ButtonAt(e.Location);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int b = ButtonAt(e.Location);
            int was = pressedButton;
            pressedButton = -1;
            Invalidate();
            if (b < 0 || b != was || e.Button != MouseButtons.Left) return;
            var f = HostForm;
            if (f == null) return;
            if (b == 0) f.WindowState = FormWindowState.Minimized;
            else if (b == 1) f.WindowState = f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            else f.Close();
        }

        protected override void Draw(Graphics g)
        {
            // Decorative lime streaks in the top-right corner
            var state = g.Save();
            float w = Width, h = Height;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(w * 0.62f, -h * 1.6f, w * 0.5f, h * 2.2f);
                using (var pg = new PathGradientBrush(path) { CenterColor = Color.FromArgb(46, Theme.Accent), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) } })
                    g.FillPath(pg, path);
            }
            for (int i = 0; i < 5; i++)
            {
                float o = i * Theme.Sf(9);
                using (var pen = new Pen(Color.FromArgb(70 - i * 12, Theme.AccentLight), Theme.Sf(i == 0 ? 2.2f : 1.2f)))
                    g.DrawBezier(pen, w * 0.60f + o, -2, w * 0.70f + o, h * 0.35f, w * 0.80f + o, h * 0.05f, w * 0.88f + o, -2);
            }
            g.Restore(state);

            Logo.DrawWordmark(g, new PointF(0, Theme.Sf(14)), 24f, Theme.Sf(48));
            Theme.DrawText(g, Subtitle, Theme.UI(12f), Theme.TextDim, new RectangleF(Theme.Sf(2), Theme.Sf(58), w * 0.7f, Theme.Sf(26)));

            // Window buttons
            var form = HostForm;
            bool max = form != null && form.WindowState == FormWindowState.Maximized;
            for (int i = 0; i < 3; i++)
            {
                var r = ButtonRect(i);
                if (i == hoverButton)
                {
                    Color fill = i == 2 ? Color.FromArgb(pressedButton == 2 ? 170 : 196, 43, 28) : Color.FromArgb(pressedButton == i ? 26 : 40, 255, 255, 255);
                    using (var b = new SolidBrush(fill)) g.FillRectangle(b, r);
                }
                var kind = i == 0 ? IconKind.Minimize : i == 1 ? (max ? IconKind.Restore : IconKind.Maximize) : IconKind.ChromeClose;
                float ic = Theme.Sf(11);
                Icons.Draw(g, kind, new RectangleF(r.X + (r.Width - ic) / 2, r.Y + (r.Height - ic) / 2, ic, ic), Theme.Text);
            }
        }
    }
}
