using System;
using System.Threading;
using System.Windows.Forms;
using LegionFanController.Core;

namespace LegionFanController.App
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
#if PREVIEW
            int assets = Array.IndexOf(args, "--assets");
            if (assets >= 0 && assets + 1 < args.Length)
            {
                LegionFanController.Preview.AssetGenerator.Run(args[assets + 1]);
                return 0;
            }
#endif
            bool created;
#if PREVIEW
            const string mutexName = @"Local\LegionFlow.Preview";
#else
            const string mutexName = @"Local\LegionFanController.SingleInstance";
#endif
            using (var mutex = new Mutex(true, mutexName, out created))
            {
                if (!created)
                {
                    MessageBox.Show("LegionFlow is already running. Look for its icon in the system tray.",
                        MainForm.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 1;
                }

                // If the app ever crashes we only log. A crash leaves the fans in their last (validated) state;
                // the firmware keeps controlling them, and max fan stays on if the watchdog had engaged it.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) =>
                {
                    Log.Crash("Unhandled UI exception", e.Exception);
                    MessageBox.Show("Unexpected error: " + e.Exception.Message + "\n\nDetails are in the log file:\n" + Log.FilePath,
                        MainForm.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Crash("Fatal exception", e.ExceptionObject as Exception);

                using (var screen = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    Theme.Scale = screen.DpiX / 96f;   // before any control is created

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool minimized = Array.Exists(args, a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
                Application.Run(new MainForm(minimized));
                return 0;
            }
        }
    }
}
