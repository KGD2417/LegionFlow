using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LegionFanController.App
{
    /// <summary>Base for owner-drawn controls. BackColor is the colour of the surface behind the control.</summary>
    internal abstract class Widget : Control
    {
        protected bool Hovered, Pressed;

        protected Widget()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.UI(10f);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; Pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected bool ShowFocus { get { return Focused && ShowFocusCues; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Prepare(g);
            Draw(g);
        }

        protected abstract void Draw(Graphics g);
    }

    internal enum PillStyle { Primary, Secondary, Mode }

    /// <summary>Rounded button with an optional icon. Mode buttons light up lime when Active.</summary>
    internal sealed class PillButton : Widget
    {
        private bool active;
        public IconKind Icon { get; set; }
        public PillStyle Style { get; set; }

        public bool Active
        {
            get { return active; }
            set { if (active != value) { active = value; Invalidate(); } }
        }

        public PillButton(string text, IconKind icon, PillStyle style)
        {
            Text = text;
            Icon = icon;
            Style = style;
            Font = Theme.Semibold(10f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(Theme.S(140), Theme.S(42));
        }

        public int PreferredWidth()
        {
            int text = TextRenderer.MeasureText(Text, Font).Width;
            return text + Theme.S(Icon == IconKind.None ? 36 : 62);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float radius = Theme.Sf(Style == PillStyle.Mode ? 12 : 10);
            bool lime = Enabled && (Style == PillStyle.Primary || (Style == PillStyle.Mode && active));
            Color text;

            if (lime)
            {
                if (Style == PillStyle.Mode)
                {
                    using (var glow = new SolidBrush(Color.FromArgb(28, Theme.Accent)))
                        g.FillPath(glow, Theme.Round(RectangleF.Inflate(r, 0, 0), radius));
                }
                using (var b = Theme.AccentBrush(r))
                    Theme.FillRound(g, r, radius, b);
                if (Hovered && !Pressed)
                    Theme.FillRound(g, r, radius, Color.FromArgb(30, 255, 255, 255));
                if (Pressed)
                    Theme.FillRound(g, r, radius, Color.FromArgb(40, 0, 0, 0));
                text = Theme.AccentText;
            }
            else
            {
                Color fill = !Enabled ? Theme.Card : Pressed ? Theme.Control : Hovered ? Theme.ControlHover : Theme.Control;
                Theme.DrawCard(g, r, radius, fill, Enabled && Hovered ? Theme.BorderStrong : Theme.Border);
                text = Enabled ? Theme.Text : Theme.TextFaint;
            }

            if (ShowFocus)
                Theme.StrokeRound(g, RectangleF.Inflate(r, -Theme.Sf(2), -Theme.Sf(2)), radius - 2, lime ? Theme.AccentText : Theme.Accent, Theme.Sf(1.5f));

            float iconSize = Theme.Sf(18);
            float textWidth = Theme.Measure(g, Text, Font).Width;
            float gap = Icon == IconKind.None ? 0 : Theme.Sf(10);
            float total = (Icon == IconKind.None ? 0 : iconSize) + gap + textWidth;
            float x = Math.Max(Theme.Sf(10), (Width - total) / 2f);
            if (Icon != IconKind.None)
            {
                Icons.Draw(g, Icon, new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize), text);
                x += iconSize + gap;
            }
            Theme.DrawText(g, Text, Font, text, new RectangleF(x, 0, Width - x, Height));
        }
    }

    /// <summary>Lime check box.</summary>
    internal sealed class CheckToggle : Widget
    {
        private bool isChecked;
        public event EventHandler CheckedChanged;

        public CheckToggle(string text)
        {
            Text = text;
            Font = Theme.UI(10.5f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(Theme.S(320), Theme.S(30));
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                var h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public int PreferredWidth()
        {
            return TextRenderer.MeasureText(Text, Font).Width + Theme.S(40);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Checked = !Checked;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space) Checked = !Checked;
        }

        protected override void Draw(Graphics g)
        {
            float box = Theme.Sf(20);
            var r = new RectangleF(Theme.Sf(1), (Height - box) / 2f, box, box);
            if (isChecked && Enabled)
            {
                using (var b = Theme.AccentBrush(r)) Theme.FillRound(g, r, Theme.Sf(5), b);
                Icons.Draw(g, IconKind.Check, RectangleF.Inflate(r, -Theme.Sf(3), -Theme.Sf(3)), Theme.AccentText);
            }
            else if (isChecked)
            {
                Theme.FillRound(g, r, Theme.Sf(5), Theme.BorderStrong);
                Icons.Draw(g, IconKind.Check, RectangleF.Inflate(r, -Theme.Sf(3), -Theme.Sf(3)), Theme.TextFaint);
            }
            else
            {
                Theme.DrawCard(g, r, Theme.Sf(5), Hovered ? Theme.ControlHover : Theme.Inset, Hovered ? Theme.Accent : Theme.BorderStrong);
            }
            if (ShowFocus) Theme.StrokeRound(g, RectangleF.Inflate(r, Theme.Sf(3), Theme.Sf(3)), Theme.Sf(7), Theme.Accent, Theme.Sf(1));
            float tx = r.Right + Theme.Sf(12);
            Theme.DrawText(g, Text, Font, Enabled ? Theme.Text : Theme.TextFaint, new RectangleF(tx, 0, Width - tx, Height));
        }
    }

    /// <summary>Dark numeric input with up/down chevrons. Supports wheel, arrow keys, typing and press-and-hold.</summary>
    internal sealed class Stepper : Widget
    {
        private int value, minimum, maximum = 100;
        private string typed;
        private readonly Timer repeat = new Timer();
        private readonly Timer commitTyped = new Timer { Interval = 900 };
        private int repeatDir;

        public event EventHandler ValueChanged;

        public Stepper()
        {
            Font = Theme.UI(10.5f);
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(Theme.S(96), Theme.S(40));
            repeat.Tick += delegate { repeat.Interval = 70; Step(repeatDir); };
            commitTyped.Tick += delegate { CommitTyped(); };
        }

        public int Minimum { get { return minimum; } set { minimum = value; Value = this.value; } }
        public int Maximum { get { return maximum; } set { maximum = value; Value = this.value; } }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(minimum, Math.Min(maximum, value));
                if (v == this.value) { Invalidate(); return; }
                this.value = v;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        /// <summary>Sets the value without raising ValueChanged.</summary>
        public void SetSilently(int v)
        {
            value = Math.Max(minimum, Math.Min(maximum, v));
            Invalidate();
        }

        private RectangleF ButtonArea { get { return new RectangleF(Width - Theme.Sf(30), 0, Theme.Sf(30), Height); } }

        private void Step(int dir) { Value = value + dir; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            CommitTyped();
            if (e.Button != MouseButtons.Left || !ButtonArea.Contains(e.Location)) return;
            repeatDir = e.Y < Height / 2 ? 1 : -1;
            Step(repeatDir);
            repeat.Interval = 400;
            repeat.Start();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); repeat.Stop(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); repeat.Stop(); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Cursor = ButtonArea.Contains(e.Location) ? Cursors.Hand : Cursors.IBeam; }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Focused || Hovered) Step(e.Delta > 0 ? 1 : -1); }
        protected override void OnLostFocus(EventArgs e) { CommitTyped(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Up) { CommitTyped(); Step(1); }
            else if (e.KeyCode == Keys.Down) { CommitTyped(); Step(-1); }
            else if (e.KeyCode == Keys.Enter) CommitTyped();
            else if (e.KeyCode == Keys.Escape) { typed = null; commitTyped.Stop(); Invalidate(); }
            else if (e.KeyCode == Keys.Back && typed != null && typed.Length > 0) { typed = typed.Substring(0, typed.Length - 1); Invalidate(); }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (!char.IsDigit(e.KeyChar)) return;
            typed = (typed ?? "") + e.KeyChar;
            if (typed.Length > 3) typed = typed.Substring(typed.Length - 3);
            commitTyped.Stop();
            commitTyped.Start();
            Invalidate();
        }

        private void CommitTyped()
        {
            commitTyped.Stop();
            if (string.IsNullOrEmpty(typed)) { typed = null; return; }
            int v;
            string t = typed;
            typed = null;
            if (int.TryParse(t, out v)) Value = v; else Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { repeat.Dispose(); commitTyped.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.DrawCard(g, r, Theme.Sf(8), Theme.Inset, Focused ? Theme.Accent : Hovered ? Theme.BorderStrong : Theme.Border);
            string shown = typed ?? value.ToString();
            Theme.DrawText(g, shown, Font, typed != null ? Theme.Accent : (Enabled ? Theme.Text : Theme.TextFaint),
                new RectangleF(Theme.Sf(12), 0, Width - Theme.Sf(42), Height));
            var b = ButtonArea;
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, b.X, Theme.Sf(6), b.X, Height - Theme.Sf(6));
            float ic = Theme.Sf(11);
            Icons.Draw(g, IconKind.ChevronUp, new RectangleF(b.X + (b.Width - ic) / 2, Height / 2f - ic - Theme.Sf(1), ic, ic), Theme.TextDim);
            Icons.Draw(g, IconKind.ChevronDown, new RectangleF(b.X + (b.Width - ic) / 2, Height / 2f + Theme.Sf(1), ic, ic), Theme.TextDim);
        }
    }

    internal enum StatTone { Normal, Good, Warm, Danger }

    /// <summary>Live status tile: icon, caption and a big value.</summary>
    internal sealed class StatCard : Widget
    {
        private string caption, value = "–";
        private StatTone tone;
        public IconKind Icon { get; set; }

        public StatCard(string caption, IconKind icon)
        {
            this.caption = caption;
            Icon = icon;
        }

        public void SetValue(string text, StatTone newTone)
        {
            if (text == value && newTone == tone) return;
            value = text;
            tone = newTone;
            Invalidate();
        }

        private Color ToneColor
        {
            get
            {
                switch (tone)
                {
                    case StatTone.Good: return Theme.Accent;
                    case StatTone.Warm: return Theme.Hot;
                    case StatTone.Danger: return Theme.Danger;
                    default: return Theme.Text;
                }
            }
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float radius = Theme.Sf(12);
            Color border = tone == StatTone.Normal ? Theme.Border : Color.FromArgb(110, ToneColor);
            if (tone == StatTone.Normal)
            {
                Theme.DrawCard(g, r, radius, Theme.Card, border);
            }
            else
            {
                using (var b = new LinearGradientBrush(r, Theme.Mix(Theme.Card, ToneColor, 0.13f), Theme.Card, LinearGradientMode.ForwardDiagonal))
                    Theme.FillRound(g, r, radius, b);
                Theme.StrokeRound(g, r, radius, border, Theme.Sf(1));
            }

            float icon = Theme.Sf(26);
            float pad = Theme.Sf(18);
            Color iconColor = tone == StatTone.Normal ? Theme.TextDim : ToneColor;
            if (Icon == IconKind.Cpu || Icon == IconKind.Gpu) iconColor = tone == StatTone.Normal ? Theme.Accent : ToneColor;
            Icons.Draw(g, Icon, new RectangleF(pad, (Height - icon) / 2f, icon, icon), iconColor);

            float tx = pad + icon + Theme.Sf(14);
            float tw = Width - tx - Theme.Sf(8);
            Theme.DrawText(g, caption, Theme.UI(9.5f), Theme.TextDim, new RectangleF(tx, Height * 0.16f, tw, Height * 0.30f));
            Theme.DrawText(g, value, Theme.Semibold(15f), ToneColor, new RectangleF(tx, Height * 0.42f, tw, Height * 0.44f));
        }
    }

    internal enum BannerKind { Warning, Danger }

    /// <summary>Dismissable notice at the top of the page.</summary>
    internal sealed class Banner : Widget
    {
        public BannerKind Kind { get; set; }
        public event EventHandler Dismissed;
        private bool closeHover;

        public Banner()
        {
            Font = Theme.UI(10.5f);
            Visible = false;
        }

        public void ShowMessage(string text, BannerKind kind)
        {
            Kind = kind;
            Text = text;
            Visible = true;
            if (Parent != null) Parent.PerformLayout();
        }

        public int HeightFor(int width)
        {
            using (var g = CreateGraphics())
            {
                float textWidth = width - Theme.Sf(110);
                float h = Theme.MeasureHeight(g, Text, Font, textWidth);
                return (int)Math.Max(Theme.Sf(48), h + Theme.Sf(26));
            }
        }

        private RectangleF CloseRect { get { return new RectangleF(Width - Theme.Sf(44), (Height - Theme.Sf(28)) / 2f, Theme.Sf(28), Theme.Sf(28)); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool h = CloseRect.Contains(e.Location);
            if (h != closeHover) { closeHover = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!CloseRect.Contains(e.Location)) return;
            Visible = false;
            var h = Dismissed;
            if (h != null) h(this, EventArgs.Empty);
            if (Parent != null) Parent.PerformLayout();
        }

        protected override void Draw(Graphics g)
        {
            bool danger = Kind == BannerKind.Danger;
            Color fill = danger ? Theme.DangerBg : Theme.WarnBg;
            Color border = danger ? Theme.DangerBorder : Theme.WarnBorder;
            Color accent = danger ? Theme.Danger : Theme.Warn;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var b = new LinearGradientBrush(r, Theme.Mix(fill, accent, 0.10f), fill, LinearGradientMode.Horizontal))
                Theme.FillRound(g, r, Theme.Sf(12), b);
            Theme.StrokeRound(g, r, Theme.Sf(12), border, Theme.Sf(1));
            float ic = Theme.Sf(22);
            Icons.Draw(g, IconKind.Info, new RectangleF(Theme.Sf(18), (Height - ic) / 2f, ic, ic), accent);
            float tx = Theme.Sf(54);
            Theme.DrawText(g, Text, Font, danger ? Theme.Text : Theme.WarnText,
                new RectangleF(tx, 0, Width - tx - Theme.Sf(56), Height), StringAlignment.Near, StringAlignment.Center, true);
            var cr = CloseRect;
            if (closeHover) Theme.FillRound(g, cr, Theme.Sf(6), Color.FromArgb(30, 255, 255, 255));
            Icons.Draw(g, IconKind.Close, RectangleF.Inflate(cr, -Theme.Sf(7), -Theme.Sf(7)), Theme.WarnText);
        }
    }

    /// <summary>Bottom status bar.</summary>
    internal sealed class StatusStripBar : Widget
    {
        private bool error;

        public StatusStripBar() { Font = Theme.UI(10f); }

        public void SetStatus(string text, bool isError)
        {
            error = isError;
            Text = text;
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.DrawCard(g, r, Theme.Sf(10), Theme.Card, Theme.Border);
            float ic = Theme.Sf(18);
            Icons.Draw(g, error ? IconKind.Warning : IconKind.Info, new RectangleF(Theme.Sf(18), (Height - ic) / 2f, ic, ic), error ? Theme.Danger : Theme.TextDim);
            Theme.DrawText(g, Text, Font, error ? Theme.Danger : Theme.TextDim, new RectangleF(Theme.Sf(50), 0, Width - Theme.Sf(60), Height));
        }
    }

    /// <summary>Coloured dot followed by a short status text (e.g. "Active (Custom mode)").</summary>
    internal sealed class DotLabel : Widget
    {
        private Color dot = Theme.Accent;

        public DotLabel() { Font = Theme.UI(10f); }

        public void Set(string text, Color color)
        {
            dot = color;
            Text = text;
            Invalidate();
        }

        protected override void Draw(Graphics g)
        {
            float rr = Theme.Sf(4.5f);
            Theme.Dot(g, new PointF(rr + Theme.Sf(4), Height / 2f), rr, dot, true);
            Theme.DrawText(g, Text, Font, dot, new RectangleF(Theme.Sf(22), 0, Width - Theme.Sf(22), Height));
        }
    }

    /// <summary>Plain static text drawn in the theme (avoids WinForms Label's grey background quirks).</summary>
    internal sealed class TextLine : Widget
    {
        public bool Wrap { get; set; }

        public TextLine(string text, Font font, Color color)
        {
            Text = text;
            Font = font;
            ForeColor = color;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int PreferredWidth() { return TextRenderer.MeasureText(Text, Font).Width + Theme.S(4); }

        public int HeightFor(int width)
        {
            using (var g = CreateGraphics())
                return (int)Math.Ceiling(Theme.MeasureHeight(g, Text, Font, width)) + Theme.S(2);
        }

        protected override void Draw(Graphics g)
        {
            Theme.DrawText(g, Text, Font, ForeColor, new RectangleF(0, 0, Width, Height),
                StringAlignment.Near, Wrap ? StringAlignment.Near : StringAlignment.Center, Wrap);
        }
    }
}
