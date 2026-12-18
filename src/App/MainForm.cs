using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using LegionFanController.Core;

namespace LegionFanController.App
{
    internal sealed class MainForm : Form
    {
        public const string AppName = Logo.Name;

        private readonly LegionWmi wmi = new LegionWmi();
        private readonly FanService service;
        private readonly Settings settings;
        private readonly bool startMinimized;

        private Capabilities caps;
        private int polling;              // 0/1, Interlocked
        private bool busy;                // a write is running
        private bool updatingUi;          // suppress change events while we sync controls
        private bool exiting;
        private bool trayHintShown;
        private bool started;
        private bool isAdmin = true;
        private PowerMode lastMode = PowerMode.Unknown;

        private readonly System.Windows.Forms.Timer pollTimer = new System.Windows.Forms.Timer();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Sidebar sidebar = new Sidebar();
        private readonly HeaderBar header = new HeaderBar();
        private readonly ControlPage page = new ControlPage();
        private readonly TextPage diagPage = new TextPage("Diagnostics",
            "A read-only report of everything this app can see on your laptop. Nothing is changed. If something doesn't work, copy this report and share it.");
        private readonly TextPage logPage = new TextPage("Log",
            "Every change this app makes to your fans, and every problem it runs into. It's also saved to the data folder.");
        private ToolStripMenuItem trayMaxFan;
        private ToolStripMenuItem[] trayModes;

        public MainForm(bool startMinimized)
        {
            this.startMinimized = startMinimized;

            settings = Settings.Load();
#if PREVIEW
            ILegionDevice device = new LegionFanController.Preview.PreviewDevice();
#else
            ILegionDevice device = wmi;
#endif
            service = new FanService(device)
            {
                WatchdogEnabled = settings.WatchdogEnabled,
                WatchdogTriggerC = settings.WatchdogTriggerC,
                WatchdogReleaseC = settings.WatchdogReleaseC
            };

            Text = AppName;
            Icon = AppIcon.Create(32);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.UI(10f);
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.Sizable; // keeps snap/resize/shadow; the frame itself is removed in WM_NCCALCSIZE
            var work = Screen.PrimaryScreen.WorkingArea;
            // Fixed proportions: the window can never get smaller than the page layout needs (so nothing scrolls or clips).
            var need = page.MinimumContentSize;
            var min = new Size(Theme.S(12 + 236 + 30 + 26) + need.Width, Theme.S(100 + 16) + Theme.S(760) - Theme.S(700) + need.Height);
            MinimumSize = new Size(Math.Min(min.Width, work.Width), Math.Min(min.Height, work.Height));
            Size = new Size(Math.Max(MinimumSize.Width, Math.Min(Theme.S(1440), (int)(work.Width * 0.92))),
                            Math.Max(MinimumSize.Height, Math.Min(Theme.S(980), (int)(work.Height * 0.94))));
            StartPosition = FormStartPosition.CenterScreen;
#if PREVIEW
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--snapshot") >= 0)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(-8000, 0);   // render off-screen; never steals focus
                ShowInTaskbar = false;
                Size = new Size(1420, 970);
            }
#endif

            Controls.Add(sidebar);
            Controls.Add(header);
            Controls.Add(page);
            Controls.Add(diagPage);
            Controls.Add(logPage);
            diagPage.Visible = false;
            logPage.Visible = false;
            sidebar.SelectedChanged += delegate { ShowPage(sidebar.SelectedIndex); };

            WireControlPage();
            WireTextPages();
            BuildTray();

            pollTimer.Interval = 2000;
            pollTimer.Tick += delegate { PollAsync(); };
            Log.Message += OnLogMessage;
        }

        // =====================================================================
        // Window chrome (borderless but with native resize, snap, shadow and maximize)
        // =====================================================================

        private const int WM_NCCALCSIZE = 0x83, WM_NCACTIVATE = 0x86;
        private const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14,
                          HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NCCALCSIZE_PARAMS { public RECT R0, R1, R2; public IntPtr Pos; }

        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1, round = 2, border = ColorTranslator.ToWin32(Theme.Border);
                DwmSetWindowAttribute(Handle, 20, ref dark, 4);    // DWMWA_USE_IMMERSIVE_DARK_MODE
                DwmSetWindowAttribute(Handle, 33, ref round, 4);   // DWMWA_WINDOW_CORNER_PREFERENCE = round
                DwmSetWindowAttribute(Handle, 34, ref border, 4);  // DWMWA_BORDER_COLOR (Windows 11)
            }
            catch { }
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020); // FRAMECHANGED
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                if (IsZoomed(Handle))
                {
                    // A maximised window hangs over the screen edge by its frame; pull the client area back in.
                    var p = (NCCALCSIZE_PARAMS)Marshal.PtrToStructure(m.LParam, typeof(NCCALCSIZE_PARAMS));
                    int fx = GetSystemMetrics(32) + GetSystemMetrics(92);
                    int fy = GetSystemMetrics(33) + GetSystemMetrics(92);
                    p.R0.Left += fx; p.R0.Top += fy; p.R0.Right -= fx; p.R0.Bottom -= fy;
                    Marshal.StructureToPtr(p, m.LParam, false);
                }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == WM_NCACTIVATE)
            {
                m.LParam = new IntPtr(-1); // don't let Windows repaint a (hidden) caption
            }
            base.WndProc(ref m);
            if (m.Msg == HitTest.WM_NCHITTEST && (int)m.Result == HTCLIENT)
            {
                var pt = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                int b = Theme.S(7);
                if (!IsZoomed(Handle))
                {
                    bool l = pt.X < b, r = pt.X >= ClientSize.Width - b, t = pt.Y < b, bo = pt.Y >= ClientSize.Height - b;
                    if (t && l) { m.Result = (IntPtr)HTTOPLEFT; return; }
                    if (t && r) { m.Result = (IntPtr)HTTOPRIGHT; return; }
                    if (bo && l) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                    if (bo && r) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                    if (l) { m.Result = (IntPtr)HTLEFT; return; }
                    if (r) { m.Result = (IntPtr)HTRIGHT; return; }
                    if (t) { m.Result = (IntPtr)HTTOP; return; }
                    if (bo) { m.Result = (IntPtr)HTBOTTOM; return; }
                }
                if (pt.Y < header.Bottom) m.Result = (IntPtr)HTCAPTION;
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (sidebar == null || page == null) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            int m = Theme.S(12);
            sidebar.SetBounds(m, m, Theme.S(236), Math.Max(10, h - 2 * m));
            int cx = sidebar.Right + Theme.S(30);
            int headerH = Theme.S(100);
            header.SetBounds(cx, 0, Math.Max(10, w - cx), headerH);
            var pageRect = new Rectangle(cx, headerH, Math.Max(10, w - cx - Theme.S(26)), Math.Max(10, h - headerH - Theme.S(16)));
            foreach (var p in new Control[] { page, diagPage, logPage }) p.Bounds = pageRect;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (header != null) header.Invalidate();
            if (WindowState == FormWindowState.Minimized && settings != null && settings.MinimizeToTray)
                HideToTray();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
        }

        private void ShowPage(int index)
        {
            page.Visible = index == 0;
            diagPage.Visible = index == 1;
            logPage.Visible = index == 2;
            header.Subtitle = index == 0 ? "Take full control of your laptop's cooling performance."
                            : index == 1 ? "See exactly what your laptop's firmware reports."
                            : "A record of everything that changed.";
            header.Invalidate();
            if (index == 1 && diagPage.Box.TextLength == 0) RunDiagnosticsAsync();
        }

        // =====================================================================
        // Wiring
        // =====================================================================

        private void WireControlPage()
        {
            foreach (var b in page.ModeButtons)
            {
                var mode = (PowerMode)b.Tag;
                b.Click += delegate { OnModeClicked(mode); };
            }
            page.MaxFanCheck.CheckedChanged += OnMaxFanChanged;

            page.Editor.Curve = settings.Curve;
            page.Editor.CurveChanged += delegate { UpdateCurveStatus(); };
            page.Apply.Click += delegate { ApplyCurveAsync(); };
            page.QuietPreset.Click += delegate { page.Editor.Curve = new FanCurve(new[] { 0, 0, 0, 1, 2, 3, 4, 6, 8, 10 }); UpdateCurveStatus(); };
            page.DefaultPreset.Click += delegate { page.Editor.Curve = FanCurve.Default(); UpdateCurveStatus(); };
            page.CoolPreset.Click += delegate { page.Editor.Curve = new FanCurve(new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 10 }); UpdateCurveStatus(); };
            page.LoadFromLaptop.Enabled = false;
            page.LoadFromLaptop.Click += delegate { if (caps != null && caps.DeviceCurve != null) { page.Editor.Curve = caps.DeviceCurve; UpdateCurveStatus(); } };
            page.HowItWorks.Click += delegate { using (var d = new HelpDialog()) d.ShowDialog(this); };

            page.Trigger.Minimum = Settings.MinTrigger;
            page.Trigger.Maximum = Settings.MaxTrigger;
            page.Release.Minimum = 50;
            page.Release.Maximum = Settings.MaxTrigger - 5;
            updatingUi = true;
            page.Watchdog.Checked = settings.WatchdogEnabled;
            page.Trigger.SetSilently(settings.WatchdogTriggerC);
            page.Release.SetSilently(settings.WatchdogReleaseC);
            page.ApplyOnStart.Checked = settings.ApplyCurveOnStart;
            page.RestoreOnExit.Checked = settings.RestoreModeOnExit;
            page.Tray.Checked = settings.MinimizeToTray;
            updatingUi = false;
            page.Watchdog.CheckedChanged += OnSafetyChanged;
            page.Trigger.ValueChanged += OnSafetyChanged;
            page.Release.ValueChanged += OnSafetyChanged;
            page.StartWithWindows.CheckedChanged += OnStartupChanged;
            page.ApplyOnStart.CheckedChanged += OnOptionChanged;
            page.RestoreOnExit.CheckedChanged += OnOptionChanged;
            page.Tray.CheckedChanged += OnOptionChanged;

            page.Cpu.SetValue("–", StatTone.Normal);
            SetStatus("Starting...", false);
            UpdateCurveStatus();
        }

        private void WireTextPages()
        {
            diagPage.AddButton("Run diagnostics", IconKind.Pulse, true).Click += delegate { RunDiagnosticsAsync(); };
            diagPage.AddButton("Copy report", IconKind.Copy, false).Click += delegate { if (diagPage.Box.TextLength > 0) Clipboard.SetText(diagPage.Box.Text); };
            diagPage.AddButton("Open data folder", IconKind.Folder, false).Click += delegate { OpenDataFolder(); };
            logPage.AddButton("Copy log", IconKind.Copy, false).Click += delegate { if (logPage.Box.TextLength > 0) Clipboard.SetText(logPage.Box.Text); };
            logPage.AddButton("Open data folder", IconKind.Folder, false).Click += delegate { OpenDataFolder(); };
            logPage.Box.WordWrap = true;
            logPage.Box.ScrollBars = ScrollBars.Vertical;
        }

        private static void OpenDataFolder()
        {
            System.IO.Directory.CreateDirectory(AppPaths.DataDirectory);
            Process.Start("explorer.exe", "\"" + AppPaths.DataDirectory + "\"");
        }

        private async void RunDiagnosticsAsync()
        {
            diagPage.Box.Text = "Reading...";
            try { diagPage.Box.Text = await Task.Run(() => Diagnostics.BuildReport(wmi)); }
            catch (Exception ex) { diagPage.Box.Text = "Diagnostics failed: " + ex.Message; }
        }

        private void BuildTray()
        {
            tray.Icon = AppIcon.Create(16);
            tray.Text = AppName;
            var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, ShowCheckMargin = true };
            menu.Font = Theme.UI(9.5f);
            var show = new ToolStripMenuItem("Open " + AppName, null, delegate { ShowFromTray(); });
            show.Font = Theme.Semibold(9.5f);
            menu.Items.Add(show);
            menu.Items.Add(new ToolStripSeparator());
            trayModes = new[]
            {
                TrayMode("Quiet", PowerMode.Quiet),
                TrayMode("Balanced", PowerMode.Balanced),
                TrayMode("Performance", PowerMode.Performance),
                TrayMode("Custom (my curve)", PowerMode.Custom)
            };
            menu.Items.AddRange(trayModes);
            menu.Items.Add(new ToolStripSeparator());
            trayMaxFan = new ToolStripMenuItem("Max fan speed", null, delegate { page.MaxFanCheck.Checked = !page.MaxFanCheck.Checked; });
            menu.Items.Add(trayMaxFan);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitApp(); }));
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowFromTray(); };
            tray.Visible = true;
        }

        private ToolStripMenuItem TrayMode(string text, PowerMode mode)
        {
            var item = new ToolStripMenuItem(text) { Tag = mode };
            item.Click += delegate { OnModeClicked(mode); };
            return item;
        }

        private void OnModeClicked(PowerMode mode)
        {
            if (mode == PowerMode.Custom) ApplyCurveAsync();
            else RunWriteAsync("Switching to " + mode + "...", () => { service.SetMode(mode); return mode + " mode set."; });
        }

        // =====================================================================
        // Lifecycle
        // =====================================================================

        protected override void SetVisibleCore(bool value)
        {
            // Start hidden in the tray without flashing the window.
            if (startMinimized && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
                BeginInvoke(new Action(StartupAsync));
            }
            base.SetVisibleCore(value);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!startMinimized) StartupAsync();
        }

        private async void StartupAsync()
        {
            if (started) return;
            started = true;
            Log.Info(AppName + " started. Data folder: " + AppPaths.DataDirectory);
            isAdmin = Diagnostics.IsAdministrator();
#if PREVIEW
            isAdmin = true;
#endif

            bool startupEnabled = false;
            try { startupEnabled = await Task.Run(() => StartupTask.IsEnabled()); }
            catch (Exception ex) { Log.Error("Could not query startup task", ex); }
            updatingUi = true;
            page.StartWithWindows.Checked = startupEnabled;
            updatingUi = false;

            if (!isAdmin)
            {
                page.Banner.ShowMessage("Not running as administrator. Lenovo's fan controls only respond to administrators. Restart the app and accept the UAC prompt.", BannerKind.Danger);
                sidebar.SetStatus("Not elevated", "Run as administrator", Theme.Danger);
                SetControlsEnabled(false);
                SetStatus("Needs administrator rights.", true);
                return;
            }

            if (startupEnabled)
            {
                // Keep the logon task pointing at this exe (e.g. after a rename or move).
                string exe = Application.ExecutablePath;
                try { await Task.Run(() => StartupTask.Enable(exe)); }
                catch (Exception ex) { Log.Error("Could not refresh startup task", ex); }
            }

            SetStatus("Detecting hardware...", false);
            caps = await Task.Run(() => service.Detect());
            page.Editor.SetTemperatures(caps.CurveTemperatures);
            page.LoadFromLaptop.Enabled = caps.DeviceCurve != null;

            var conflicts = await Task.Run(() => Diagnostics.FindConflictingApps());
            if (!caps.SmartFanSupported && !string.IsNullOrEmpty(caps.Notes))
                page.Banner.ShowMessage("Could not talk to the Lenovo fan interface. See the Diagnostics page. " + FirstLine(caps.Notes), BannerKind.Danger);
            else if (conflicts.Length > 0)
                page.Banner.ShowMessage("Other fan-control software is running (" + string.Join(", ", conflicts) + "). It may override these settings.", BannerKind.Warning);

            await PollOnceAsync();
            SetStatus("Ready.", false);

            if (settings.ApplyCurveOnStart && lastMode == PowerMode.Custom)
            {
                Log.Info("Re-applying saved curve because the laptop is in Custom mode.");
                ApplyCurveAsync();
            }
            pollTimer.Start();
#if PREVIEW
            PreviewSnapshot();
#endif
        }

#if PREVIEW
        /// <summary>Preview builds only: --snapshot file.png [page] renders the window off-screen to a PNG and exits.</summary>
        private async void PreviewSnapshot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--snapshot");
            if (i < 0 || i + 1 >= args.Length) return;
            if (i + 2 < args.Length) sidebar.SelectedIndex = int.Parse(args[i + 2]);
            if (Array.IndexOf(args, "--help") >= 0) { BeginInvoke(new Action(() => { var d = new HelpDialog(); d.Show(this); d.Location = new Point(-8000, 0); })); }
            await Task.Delay(2500);
            Form target = this;
            foreach (Form f in Application.OpenForms) if (f is HelpDialog) target = f;
            using (var bmp = new Bitmap(target.ClientSize.Width, target.ClientSize.Height))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(target.BackColor);
                    if (target is HelpDialog)
                        target.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    else
                    {
                        // Compose the client area from the child controls (back-most first) for a frame-free capture.
                        for (int c = target.Controls.Count - 1; c >= 0; c--)
                        {
                            var child = target.Controls[c];
                            if (child.Visible) child.DrawToBitmap(bmp, child.Bounds);
                        }
                        using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, 0, 0, bmp.Width - 1, bmp.Height - 1);
                    }
                }
                bmp.Save(args[i + 1]);
            }
            exiting = true;
            Close();
        }
#endif

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing && settings.MinimizeToTray)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            pollTimer.Stop();
            Log.Message -= OnLogMessage;
            try { service.Shutdown(settings.RestoreModeOnExit); } catch (Exception ex) { Log.Error("Shutdown", ex); }
            settings.Curve = page.Editor.Curve;
            settings.Save();
            tray.Visible = false;
            tray.Dispose();
            wmi.Dispose();
            Log.Info("Exited.");
            base.OnFormClosed(e);
        }

        private void HideToTray()
        {
            Hide();
            if (!trayHintShown)
            {
                trayHintShown = true;
                tray.ShowBalloonTip(3000, AppName, "Still running in the tray. Right-click the icon to exit.", ToolTipIcon.Info);
            }
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ExitApp()
        {
            exiting = true;
            Close();
        }

        // =====================================================================
        // Polling
        // =====================================================================

        private async void PollAsync()
        {
            await PollOnceAsync();
        }

        private async Task PollOnceAsync()
        {
            if (Interlocked.Exchange(ref polling, 1) == 1) return;
            try
            {
                var snap = await Task.Run(() => service.Poll());
                if (!IsDisposed) ShowSnapshot(snap);
            }
            catch (Exception ex)
            {
                Log.Error("Poll failed", ex);
            }
            finally
            {
                Interlocked.Exchange(ref polling, 0);
            }
        }

        private void ShowSnapshot(Snapshot s)
        {
            updatingUi = true;
            try
            {
                page.Cpu.SetValue(Temp(s.CpuTemp), TempTone(s.CpuTemp));
                page.Gpu.SetValue(s.GpuTemp == 0 ? "Idle" : Temp(s.GpuTemp), TempTone(s.GpuTemp));
                page.Fan1.SetValue(s.Fan1Rpm.HasValue ? s.Fan1Rpm.Value + " rpm" : "–", StatTone.Normal);
                page.Fan2.SetValue(s.Fan2Rpm.HasValue ? s.Fan2Rpm.Value + " rpm" : "–", StatTone.Normal);
                page.Mode.SetValue(s.ModeRaw.HasValue ? PowerModes.Describe(s.ModeRaw.Value) : "–", StatTone.Normal);
                if (!s.FullSpeed.HasValue) page.MaxFan.SetValue("–", StatTone.Normal);
                else if (s.WatchdogEngaged) page.MaxFan.SetValue("ON (hot!)", StatTone.Danger);
                else page.MaxFan.SetValue(s.FullSpeed.Value ? "ON" : "Off", s.FullSpeed.Value ? StatTone.Good : StatTone.Normal);

                page.Editor.SetCurrentTemperature(s.CpuTemp);

                if (s.FullSpeed.HasValue && !busy) page.MaxFanCheck.Checked = s.FullSpeed.Value;
                trayMaxFan.Checked = s.FullSpeed == true;

                lastMode = s.Mode;
                foreach (var b in page.ModeButtons) b.Active = (PowerMode)b.Tag == lastMode;
                foreach (var item in trayModes) item.Checked = (PowerMode)item.Tag == lastMode;

                string tip = AppName + ": CPU " + Temp(s.CpuTemp) + "  GPU " + Temp(s.GpuTemp);
                tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

                if (s.WatchdogEngaged) sidebar.SetStatus("Cooling down", "Watchdog: max fan", Theme.Danger);
                else if (s.Error != null) sidebar.SetStatus("Limited", "Some readings failed", Theme.Warn);
                else sidebar.SetStatus("Active", (s.ModeRaw.HasValue ? PowerModes.Describe(s.ModeRaw.Value) : "Unknown") + " Mode", Theme.Accent);

                if (s.Error != null && !busy) SetStatus("Some readings failed: " + s.Error, true);
                UpdateCurveStatus();
            }
            finally
            {
                updatingUi = false;
            }
        }

        private static string Temp(int? t)
        {
            return t.HasValue && FanService.IsPlausibleTemp(t.Value) ? t.Value + " °C" : "–";
        }

        private StatTone TempTone(int? t)
        {
            if (!t.HasValue || !FanService.IsPlausibleTemp(t.Value)) return StatTone.Normal;
            if (t.Value >= service.WatchdogTriggerC) return StatTone.Danger;
            if (t.Value >= 80) return StatTone.Warm;
            return StatTone.Normal;
        }

        // =====================================================================
        // Writes
        // =====================================================================

        private async void RunWriteAsync(string progress, Func<string> action)
        {
            if (busy) return;
            busy = true;
            SetControlsEnabled(false);
            SetStatus(progress, false);
            try
            {
                string result = await Task.Run(action);
                SetStatus(result, false);
            }
            catch (Exception ex)
            {
                Log.Error(progress.TrimEnd('.'), ex);
                SetStatus("Error: " + ex.Message, true);
                MessageBox.Show(this, ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                busy = false;
                SetControlsEnabled(true);
            }
            await PollOnceAsync();
        }

        private void ApplyCurveAsync()
        {
            var curve = page.Editor.Curve;
            string problem = curve.Validate();
            if (problem != null)
            {
                SetStatus("Curve not applied: " + problem, true);
                return;
            }
            settings.Curve = curve;
            settings.Save();
            RunWriteAsync("Applying fan curve...", () => service.ApplyCurve(curve));
        }

        private void OnMaxFanChanged(object sender, EventArgs e)
        {
            if (updatingUi) return;
            bool on = page.MaxFanCheck.Checked;
            RunWriteAsync(on ? "Enabling max fan..." : "Disabling max fan...", () =>
            {
                service.SetFullSpeed(on);
                if (!on && service.WatchdogEngaged) return "Max fan stays on until the system cools down (watchdog).";
                return on ? "Max fan enabled." : "Max fan disabled.";
            });
        }

        private void OnSafetyChanged(object sender, EventArgs e)
        {
            if (updatingUi) return;
            if (page.Release.Value > page.Trigger.Value - 5)
                page.Release.SetSilently(Math.Max(page.Release.Minimum, page.Trigger.Value - 5));

            if (!page.Watchdog.Checked && sender == page.Watchdog)
            {
                var answer = MessageBox.Show(this, "Without the watchdog, nothing in this app protects against overheating if your curve is too quiet. Turn it off anyway?",
                    AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    updatingUi = true;
                    page.Watchdog.Checked = true;
                    updatingUi = false;
                    return;
                }
            }

            settings.WatchdogEnabled = page.Watchdog.Checked;
            settings.WatchdogTriggerC = page.Trigger.Value;
            settings.WatchdogReleaseC = page.Release.Value;
            settings.Normalize();
            service.WatchdogEnabled = settings.WatchdogEnabled;
            service.WatchdogTriggerC = settings.WatchdogTriggerC;
            service.WatchdogReleaseC = settings.WatchdogReleaseC;
            settings.Save();
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (updatingUi) return;
            settings.ApplyCurveOnStart = page.ApplyOnStart.Checked;
            settings.RestoreModeOnExit = page.RestoreOnExit.Checked;
            settings.MinimizeToTray = page.Tray.Checked;
            settings.Save();
        }

        private async void OnStartupChanged(object sender, EventArgs e)
        {
            if (updatingUi) return;
            bool enable = page.StartWithWindows.Checked;
            page.StartWithWindows.Enabled = false;
            try
            {
                string exe = Application.ExecutablePath;
                await Task.Run(() => { if (enable) StartupTask.Enable(exe); else StartupTask.Disable(); });
                SetStatus(enable ? "Will start with Windows." : "Will not start with Windows.", false);
            }
            catch (Exception ex)
            {
                Log.Error("Start with Windows", ex);
                SetStatus("Error: " + ex.Message, true);
                updatingUi = true;
                page.StartWithWindows.Checked = !enable;
                updatingUi = false;
            }
            finally
            {
                page.StartWithWindows.Enabled = true;
            }
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void UpdateCurveStatus()
        {
            var curve = page.Editor.Curve;
            string problem = curve.Validate();
            if (problem != null)
                page.CurveStatus.Set(problem, Theme.Danger);
            else if (!curve.SameAs(settings.Curve))
                page.CurveStatus.Set("Unsaved changes: click Apply Curve", Theme.Hot);
            else if (lastMode == PowerMode.Custom)
                page.CurveStatus.Set("Active (Custom Mode)", Theme.Accent);
            else
                page.CurveStatus.Set("Saved: click Apply Curve or Custom to use it", Theme.TextDim);
        }

        private void SetControlsEnabled(bool enabled)
        {
            if (!isAdmin) enabled = false;
            foreach (var c in new Control[] { page.Quiet, page.Balanced, page.Performance, page.Custom, page.MaxFanCheck, page.Apply, page.Editor })
                c.Enabled = enabled;
            foreach (var item in trayModes) item.Enabled = enabled;
            trayMaxFan.Enabled = enabled;
        }

        private void SetStatus(string text, bool error)
        {
            page.Status.SetStatus(text, error);
        }

        private static string FirstLine(string s)
        {
            int i = s.IndexOfAny(new[] { '\r', '\n' });
            return i < 0 ? s : s.Substring(0, i);
        }

        private void OnLogMessage(string line)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    var box = logPage.Box;
                    if (box.TextLength > 200000) box.Text = box.Text.Substring(100000);
                    box.AppendText(line + Environment.NewLine);
                }));
            }
            catch (InvalidOperationException) { }
        }
    }
}
