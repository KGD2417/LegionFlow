using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using LegionFanController.Core;

namespace LegionFanController.App
{
    /// <summary>Base page: dark, double-buffered, never scrolls. The window's minimum size guarantees the layout fits.</summary>
    internal abstract class Page : Panel
    {
        protected readonly List<KeyValuePair<RectangleF, string>> Sections = new List<KeyValuePair<RectangleF, string>>();
        protected readonly List<CardInfo> Cards = new List<CardInfo>();

        protected sealed class CardInfo
        {
            public RectangleF Rect;
            public string Title;
            public string Hint;
            public IconKind Icon;
            public bool Dot;
        }

        protected Page()
        {
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            AutoScroll = false;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        /// <summary>The smallest size at which the page lays out without clipping.</summary>
        public Size MinimumContentSize { get { return MinimumLayoutSize; } }

        protected abstract Size MinimumLayoutSize { get; }

        /// <summary>Set by derived constructors once their controls exist (WinForms lays out during base construction).</summary>
        protected bool Ready;

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (!Ready) return;
            var min = MinimumLayoutSize;
            Sections.Clear();
            Cards.Clear();
            int w = Math.Max(min.Width, ClientSize.Width);
            int h = Math.Max(min.Height, ClientSize.Height);
            DoPageLayout(w, h);
            Invalidate();
        }

        protected abstract void DoPageLayout(int width, int height);

        /// <summary>Places a child accounting for the scroll offset.</summary>
        protected void Place(Control c, float x, float y, float w, float h)
        {
            c.SetBounds((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h));
        }

        protected void Section(float x, float y, float w, string title)
        {
            Sections.Add(new KeyValuePair<RectangleF, string>(new RectangleF(x, y, w, Theme.Sf(28)), title));
        }

        protected void AddCard(RectangleF r, string title, string hint, IconKind icon, bool dot)
        {
            Cards.Add(new CardInfo { Rect = r, Title = title, Hint = hint, Icon = icon, Dot = dot });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Prepare(g);

            foreach (var s in Sections)
            {
                var r = s.Key;
                Theme.Dot(g, new PointF(r.X + Theme.Sf(6), r.Y + r.Height / 2), Theme.Sf(4.5f), Theme.Accent, true);
                SplitTitle(g, s.Value, new RectangleF(r.X + Theme.Sf(20), r.Y, r.Width - Theme.Sf(20), r.Height), 13f);
            }

            foreach (var c in Cards)
            {
                Theme.DrawCard(g, c.Rect, Theme.Sf(14), Theme.Card, Theme.Border);
                if (c.Title == null) continue;
                float x = c.Rect.X + Theme.Sf(22);
                float y = c.Rect.Y + Theme.Sf(14);
                float th = Theme.Sf(30);
                if (c.Dot)
                {
                    Theme.Dot(g, new PointF(x + Theme.Sf(4), y + th / 2), Theme.Sf(4.5f), Theme.Accent, true);
                    x += Theme.Sf(20);
                }
                else if (c.Icon != IconKind.None)
                {
                    float ic = Theme.Sf(24);
                    Icons.Draw(g, c.Icon, new RectangleF(x, y + (th - ic) / 2, ic, ic), Theme.Text);
                    x += ic + Theme.Sf(14);
                }
                var font = Theme.Semibold(13.5f);
                float tw = Theme.Measure(g, c.Title, font).Width;
                Theme.DrawText(g, c.Title, font, Theme.Text, new RectangleF(x, y, tw + Theme.Sf(6), th));
                if (c.Hint != null)
                    Theme.DrawText(g, c.Hint, Theme.UI(10f), Theme.TextDim, new RectangleF(x + tw + Theme.Sf(16), y, c.Rect.Right - x - tw - Theme.Sf(16) - Theme.Sf(HintReserve), th));
                if (!c.Dot)
                {
                    using (var pen = new Pen(Theme.Border))
                        g.DrawLine(pen, c.Rect.X + Theme.Sf(22), y + th + Theme.Sf(10), c.Rect.Right - Theme.Sf(22), y + th + Theme.Sf(10));
                }
            }
            PaintExtra(g);
        }

        protected virtual void PaintExtra(Graphics g) { }

        /// <summary>Space kept free at the right of card headers (for a button).</summary>
        protected virtual float HintReserve { get { return 20; } }

        /// <summary>"Power Mode (same as Fn+Q)": bold head, lighter parenthetical.</summary>
        protected static void SplitTitle(Graphics g, string title, RectangleF r, float size)
        {
            int paren = title.IndexOf(" (", StringComparison.Ordinal);
            string head = paren > 0 ? title.Substring(0, paren) : title;
            var bold = Theme.Semibold(size);
            Theme.DrawText(g, head, bold, Theme.Text, r);
            if (paren > 0)
            {
                float w = Theme.Measure(g, head, bold).Width;
                Theme.DrawText(g, title.Substring(paren), Theme.UI(size - 1), Theme.TextDim, new RectangleF(r.X + w, r.Y, r.Width - w, r.Height));
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        /// <summary>Dark scroll bars for a text box (Windows 10 1809+).</summary>
        protected static void DarkScrollbars(Control c)
        {
            c.HandleCreated += delegate { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
        }
    }

    internal sealed class ControlPage : Page
    {
        public readonly Banner Banner = new Banner();
        public readonly StatCard Cpu = new StatCard("CPU", IconKind.Cpu);
        public readonly StatCard Gpu = new StatCard("GPU", IconKind.Gpu);
        public readonly StatCard Fan1 = new StatCard("Fan 1", IconKind.Fan);
        public readonly StatCard Fan2 = new StatCard("Fan 2", IconKind.Fan);
        public readonly StatCard Mode = new StatCard("Mode", IconKind.Layers);
        public readonly StatCard MaxFan = new StatCard("Max Fan", IconKind.Bolt);

        public readonly PillButton Quiet = new PillButton("Quiet", IconKind.Leaf, PillStyle.Mode) { Tag = PowerMode.Quiet };
        public readonly PillButton Balanced = new PillButton("Balanced", IconKind.Scale, PillStyle.Mode) { Tag = PowerMode.Balanced };
        public readonly PillButton Performance = new PillButton("Performance", IconKind.Bolt, PillStyle.Mode) { Tag = PowerMode.Performance };
        public readonly PillButton Custom = new PillButton("Custom (my curve)", IconKind.Sliders, PillStyle.Mode) { Tag = PowerMode.Custom };
        public readonly CheckToggle MaxFanCheck = new CheckToggle("Max fan speed");

        public readonly FanCurveEditor Editor = new FanCurveEditor();
        public readonly TextLine CurveExplain = new TextLine(
            "Each dot is a temperature step. As the laptop heats up, the fans follow the line. " +
            "Drag a dot up for faster, cooler and louder fans, or down for quieter ones.",
            Theme.UI(10f), Theme.TextDim);
        public readonly PillButton HowItWorks = new PillButton("How does this work?", IconKind.Help, PillStyle.Secondary);
        public readonly PillButton Apply = new PillButton("Apply Curve", IconKind.Check, PillStyle.Primary);
        public readonly PillButton QuietPreset = new PillButton("Quiet Preset", IconKind.Leaf, PillStyle.Secondary);
        public readonly PillButton DefaultPreset = new PillButton("Default", IconKind.Refresh, PillStyle.Secondary);
        public readonly PillButton CoolPreset = new PillButton("Cool Preset", IconKind.Snow, PillStyle.Secondary);
        public readonly PillButton LoadFromLaptop = new PillButton("Load from Laptop", IconKind.Folder, PillStyle.Secondary);
        public readonly DotLabel CurveStatus = new DotLabel();

        public readonly CheckToggle Watchdog = new CheckToggle("Force max fan when CPU/GPU gets too hot");
        public readonly TextLine WatchdogExplain = new TextLine(
            "Safety net: if it gets too hot, the fans go to full speed until it cools down.",
            Theme.UI(9.5f), Theme.TextDim);
        public readonly TextLine TriggerLabel = new TextLine("Trigger at", Theme.UI(10.5f), Theme.Text);
        public readonly Stepper Trigger = new Stepper();
        public readonly TextLine ReleaseLabel = new TextLine("°C,  release below", Theme.UI(10.5f), Theme.Text);
        public readonly Stepper Release = new Stepper();
        public readonly TextLine CLabel = new TextLine("°C", Theme.UI(10.5f), Theme.Text);

        public readonly CheckToggle StartWithWindows = new CheckToggle("Start with Windows (in the tray)");
        public readonly CheckToggle ApplyOnStart = new CheckToggle("Re-apply my curve on start when in Custom mode");
        public readonly CheckToggle RestoreOnExit = new CheckToggle("Restore the original power mode on exit");
        public readonly CheckToggle Tray = new CheckToggle("Close/minimize to tray (keeps watchdog running)");

        public readonly StatusStripBar Status = new StatusStripBar();

        private RectangleF dividerLine;

        public PillButton[] ModeButtons { get { return new[] { Quiet, Balanced, Performance, Custom }; } }

        public ControlPage()
        {
            foreach (var c in new Control[] { Cpu, Gpu, Fan1, Fan2, Mode, MaxFan, Quiet, Balanced, Performance, Custom, MaxFanCheck, Status, Banner })
                c.BackColor = Theme.Bg;
            foreach (var c in new Control[] { Editor, CurveExplain, HowItWorks, Apply, QuietPreset, DefaultPreset, CoolPreset, LoadFromLaptop, CurveStatus,
                                              Watchdog, WatchdogExplain, TriggerLabel, Trigger, ReleaseLabel, Release, CLabel,
                                              StartWithWindows, ApplyOnStart, RestoreOnExit, Tray })
                c.BackColor = Theme.Card;
            HowItWorks.Font = Theme.UI(9.5f);
            Controls.AddRange(new Control[] { Banner, Cpu, Gpu, Fan1, Fan2, Mode, MaxFan, Quiet, Balanced, Performance, Custom, MaxFanCheck,
                                              Editor, CurveExplain, HowItWorks, Apply, QuietPreset, DefaultPreset, CoolPreset, LoadFromLaptop, CurveStatus,
                                              Watchdog, WatchdogExplain, TriggerLabel, Trigger, ReleaseLabel, Release, CLabel,
                                              StartWithWindows, ApplyOnStart, RestoreOnExit, Tray, Status });
            Banner.Dismissed += delegate { PerformLayout(); };
            Ready = true;
            PerformLayout();
        }

        protected override Size MinimumLayoutSize
        {
            // The curve card absorbs any extra height; this is the smallest size where everything still fits comfortably.
            get { return new Size(Theme.S(960), Theme.S(Banner.Visible ? 760 : 700)); }
        }

        protected override void DoPageLayout(int w, int h)
        {
            float y = 0;
            float gap = Theme.Sf(14);

            if (Banner.Visible)
            {
                float bh = Banner.HeightFor(w);
                Place(Banner, 0, y, w, bh);
                y += bh + Theme.Sf(12);
            }

            // Live status
            Section(0, y, w, "Live Status");
            y += Theme.Sf(32);
            var stats = new[] { Cpu, Gpu, Fan1, Fan2, Mode, MaxFan };
            float sw = (w - gap * (stats.Length - 1)) / stats.Length;
            float sh = Theme.Sf(78);
            for (int i = 0; i < stats.Length; i++) Place(stats[i], i * (sw + gap), y, sw, sh);
            y += sh + Theme.Sf(16);

            // Power mode
            Section(0, y, w, "Power Mode (same as Fn+Q)");
            y += Theme.Sf(32);
            float mh = Theme.Sf(44);
            float checkW = MaxFanCheck.PreferredWidth();
            float modesW = w - checkW - Theme.Sf(60);
            var modes = ModeButtons;
            float mw = Math.Min(Theme.Sf(230), (modesW - gap * 3) / 4);
            for (int i = 0; i < modes.Length; i++) Place(modes[i], i * (mw + gap), y, mw, mh);
            float dx = 4 * (mw + gap) + Theme.Sf(18);
            dividerLine = new RectangleF(dx, y + Theme.Sf(6), 1, mh - Theme.Sf(12));
            Place(MaxFanCheck, dx + Theme.Sf(30), y + (mh - Theme.Sf(30)) / 2, checkW, Theme.Sf(30));
            y += mh + Theme.Sf(16);

            // Bottom part, measured from the bottom up
            float statusH = Theme.Sf(40);
            float bottomH = Theme.Sf(162);
            float statusY = h - statusH - Theme.Sf(2);
            float bottomY = statusY - Theme.Sf(14) - bottomH;

            // Curve card
            var curve = new RectangleF(0, y, w, bottomY - Theme.Sf(14) - y);
            AddCard(curve, "Custom Fan Curve", "Each dot is a temperature step. Drag one up for faster, cooler and louder fans, or down for quieter ones.", IconKind.None, true);
            float cx = curve.X + Theme.Sf(22), cw = curve.Width - Theme.Sf(44);
            float hw = HowItWorks.PreferredWidth();
            Place(HowItWorks, curve.Right - Theme.Sf(18) - hw, curve.Y + Theme.Sf(13), hw, Theme.Sf(34));
            CurveExplain.Visible = false;
            float buttonsY = curve.Bottom - Theme.Sf(16) - Theme.Sf(42);
            float chartY = curve.Y + Theme.Sf(58);
            Place(Editor, cx, chartY, cw, buttonsY - Theme.Sf(14) - chartY);
            float bx = cx;
            foreach (var b in new[] { Apply, QuietPreset, DefaultPreset, CoolPreset, LoadFromLaptop })
            {
                float bw = Math.Max(Theme.Sf(130), b.PreferredWidth());
                Place(b, bx, buttonsY, bw, Theme.Sf(42));
                bx += bw + Theme.Sf(12);
            }
            Place(CurveStatus, bx + Theme.Sf(12), buttonsY, Math.Max(Theme.Sf(100), curve.Right - Theme.Sf(22) - bx - Theme.Sf(12)), Theme.Sf(42));
            // Watchdog + options cards
            float half = (w - Theme.Sf(16)) / 2;
            var wd = new RectangleF(0, bottomY, half, bottomH);
            var op = new RectangleF(half + Theme.Sf(16), bottomY, w - half - Theme.Sf(16), bottomH);
            AddCard(wd, "Overheat Watchdog", null, IconKind.Shield, false);
            AddCard(op, "Options", null, IconKind.Gear, false);

            float ix = wd.X + Theme.Sf(24), iy = wd.Y + Theme.Sf(64);
            Place(Watchdog, ix, iy, wd.Width - Theme.Sf(48), Theme.Sf(28));
            Place(WatchdogExplain, ix + Theme.Sf(32), iy + Theme.Sf(26), wd.Width - Theme.Sf(80), Theme.Sf(22));
            float ry = iy + Theme.Sf(52);
            float rx = ix + Theme.Sf(32);
            float lw = TriggerLabel.PreferredWidth();
            Place(TriggerLabel, rx, ry, lw, Theme.Sf(36)); rx += lw + Theme.Sf(10);
            Place(Trigger, rx, ry, Theme.Sf(96), Theme.Sf(36)); rx += Theme.Sf(96) + Theme.Sf(12);
            lw = ReleaseLabel.PreferredWidth();
            Place(ReleaseLabel, rx, ry, lw, Theme.Sf(36)); rx += lw + Theme.Sf(10);
            Place(Release, rx, ry, Theme.Sf(96), Theme.Sf(36)); rx += Theme.Sf(96) + Theme.Sf(12);
            Place(CLabel, rx, ry, CLabel.PreferredWidth(), Theme.Sf(36));

            float ox = op.X + Theme.Sf(24), oy = op.Y + Theme.Sf(60);
            foreach (var c in new[] { StartWithWindows, ApplyOnStart, RestoreOnExit, Tray })
            {
                Place(c, ox, oy, op.Width - Theme.Sf(48), Theme.Sf(25));
                oy += Theme.Sf(24);
            }

            Place(Status, 0, statusY, w, statusH);
        }

        protected override float HintReserve { get { return HowItWorks.PreferredWidth() / Theme.Scale + 40; } }

        protected override void PaintExtra(Graphics g)
        {
            using (var pen = new Pen(Theme.Border))
                g.DrawLine(pen, dividerLine.X, dividerLine.Y, dividerLine.X, dividerLine.Bottom);
        }
    }

    /// <summary>Diagnostics / Log pages: title, explanation, buttons and a dark text area.</summary>
    internal sealed class TextPage : Page
    {
        private readonly string title, description;
        public readonly TextBox Box = new TextBox();
        public readonly List<PillButton> Buttons = new List<PillButton>();
        private RectangleF boxCard;
        private readonly TextLine descriptionLine;

        public TextPage(string title, string description)
        {
            this.title = title;
            this.description = description;
            Box.Multiline = true;
            Box.ReadOnly = true;
            Box.ScrollBars = ScrollBars.Both;
            Box.WordWrap = false;
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Inset;
            Box.ForeColor = Theme.Text;
            Box.Font = Theme.Mono(9.5f);
            DarkScrollbars(Box);
            descriptionLine = new TextLine(description, Theme.UI(10.5f), Theme.TextDim) { Wrap = true, BackColor = Theme.Bg };
            Controls.Add(Box);
            Controls.Add(descriptionLine);
            Ready = true;
            PerformLayout();
        }

        public PillButton AddButton(string text, IconKind icon, bool primary)
        {
            var b = new PillButton(text, icon, primary ? PillStyle.Primary : PillStyle.Secondary) { BackColor = Theme.Bg };
            Buttons.Add(b);
            Controls.Add(b);
            PerformLayout();
            return b;
        }

        protected override Size MinimumLayoutSize { get { return new Size(Theme.S(600), Theme.S(400)); } }

        protected override void DoPageLayout(int w, int h)
        {
            Section(0, 0, w, title);
            int dh = descriptionLine.IsHandleCreated ? descriptionLine.HeightFor(w) : Theme.S(24);
            Place(descriptionLine, 0, Theme.Sf(38), w, dh);
            float y = Theme.Sf(46) + dh;
            float x = 0;
            foreach (var b in Buttons)
            {
                float bw = Math.Max(Theme.Sf(120), b.PreferredWidth());
                Place(b, x, y, bw, Theme.Sf(42));
                x += bw + Theme.Sf(12);
            }
            y += Theme.Sf(60);
            boxCard = new RectangleF(0, y, w, h - y - Theme.Sf(4));
            Place(Box, boxCard.X + Theme.Sf(16), boxCard.Y + Theme.Sf(14), boxCard.Width - Theme.Sf(24), boxCard.Height - Theme.Sf(24));
        }

        protected override void PaintExtra(Graphics g)
        {
            Theme.DrawCard(g, boxCard, Theme.Sf(14), Theme.Inset, Theme.Border);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PerformLayout();
        }
    }

    /// <summary>Plain-language explanation of the fan curve.</summary>
    internal sealed class HelpDialog : Form
    {
        private static readonly string[][] Steps =
        {
            new[] { "The bottom of the chart is temperature",
                    "Left is cool and right is hot. Each dot (P1 to P10) is one temperature step. Once the laptop reports them, the real °C values appear under the dots." },
            new[] { "Each dot's height is how fast the fans spin at that temperature",
                    "Higher means faster fans: cooler but louder. Lower means slower fans: quieter but warmer. Level 0 lets the fans stop and 10 is full speed. The white \"Now\" line shows where your laptop is right now." },
            new[] { "The line can only stay flat or go up",
                    "The fans never slow down as the laptop gets hotter. The striped red area is the minimum the laptop's firmware requires at high temperatures, so you can't make it dangerously quiet." },
            new[] { "Click Apply Curve",
                    "This switches the laptop to Custom mode and stores the curve in the laptop itself, so it keeps working after you close this app." }
        };

        private const string Tip = "Tip: start from a preset (Quiet for browsing, Default for everyday use, Cool for gaming), then fine-tune the right-hand dots. Those are the ones that matter under load. The Overheat Watchdog is a safety net while this app is running.";

        private readonly PillButton close = new PillButton("Got it", IconKind.Check, PillStyle.Primary) { BackColor = Theme.Card };

        public HelpDialog()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Theme.Card;
            DoubleBuffered = true;
            Font = Theme.UI(10f);
            Width = Theme.S(620);
            Height = Theme.S(600);
            Controls.Add(close);
            close.Click += delegate { Close(); };
            AcceptButton = null;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Fit height to content.
            using (var g = CreateGraphics()) Height = (int)LayoutContent(g, false) + Theme.S(90);
            if (Owner != null)
                Location = new Point(Owner.Left + (Owner.Width - Width) / 2, Owner.Top + (Owner.Height - Height) / 2);
            close.SetBounds(Width - Theme.S(150), Height - Theme.S(70), Theme.S(126), Theme.S(44));
            close.Focus();
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(Theme.Card);
            using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            LayoutContent(g, true);
        }

        /// <summary>Lays out (and optionally draws) the content; returns the bottom.</summary>
        private float LayoutContent(Graphics g, bool draw)
        {
            float pad = Theme.Sf(28);
            float y = Theme.Sf(24);
            float w = Width - pad * 2;
            if (draw)
            {
                Icons.Draw(g, IconKind.Help, new RectangleF(pad, y + Theme.Sf(4), Theme.Sf(26), Theme.Sf(26)), Theme.Accent);
                Theme.DrawText(g, "How the fan curve works", Theme.Semibold(15f), Theme.Text, new RectangleF(pad + Theme.Sf(40), y, w, Theme.Sf(34)));
            }
            y += Theme.Sf(54);
            for (int i = 0; i < Steps.Length; i++)
            {
                float numSize = Theme.Sf(28);
                float tx = pad + numSize + Theme.Sf(16);
                float tw = w - numSize - Theme.Sf(16);
                float th = Theme.MeasureHeight(g, Steps[i][0], Theme.Semibold(11f), tw);
                float bh = Theme.MeasureHeight(g, Steps[i][1], Theme.UI(10f), tw);
                if (draw)
                {
                    var nr = new RectangleF(pad, y, numSize, numSize);
                    using (var b = Theme.AccentBrush(nr)) g.FillEllipse(b, nr);
                    Theme.DrawText(g, (i + 1).ToString(), Theme.Bold(10.5f), Theme.AccentText, nr, StringAlignment.Center, StringAlignment.Center, false);
                    Theme.DrawText(g, Steps[i][0], Theme.Semibold(11f), Theme.Text, new RectangleF(tx, y + Theme.Sf(2), tw, th + 2), StringAlignment.Near, StringAlignment.Near, true);
                    Theme.DrawText(g, Steps[i][1], Theme.UI(10f), Theme.TextDim, new RectangleF(tx, y + th + Theme.Sf(6), tw, bh + 2), StringAlignment.Near, StringAlignment.Near, true);
                }
                y += th + bh + Theme.Sf(26);
            }
            float tipH = Theme.MeasureHeight(g, Tip, Theme.UI(10f), w - Theme.Sf(32));
            if (draw)
            {
                var tr = new RectangleF(pad, y, w, tipH + Theme.Sf(24));
                Theme.DrawCard(g, tr, Theme.Sf(10), Theme.Mix(Theme.Card, Theme.Accent, 0.07f), Color.FromArgb(80, Theme.Accent));
                Theme.DrawText(g, Tip, Theme.UI(10f), Theme.Text, RectangleF.Inflate(tr, -Theme.Sf(16), -Theme.Sf(12)), StringAlignment.Near, StringAlignment.Near, true);
            }
            return y + tipH + Theme.Sf(24);
        }
    }
}
