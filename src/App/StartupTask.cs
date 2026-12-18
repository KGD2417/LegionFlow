using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using LegionFanController.Core;

namespace LegionFanController.App
{
    /// <summary>
    /// "Start with Windows" for an app that needs admin rights: a Task Scheduler logon task with highest privileges
    /// (a Run registry key would trigger a UAC prompt, or be skipped, at every logon).
    /// </summary>
    internal static class StartupTask
    {
        private const string TaskName = "LegionFanController";

        public static bool IsEnabled()
        {
            string output;
            return RunSchtasks("/Query /TN \"" + TaskName + "\"", out output) == 0;
        }

        public static void Enable(string exePath)
        {
            string user;
            using (var id = WindowsIdentity.GetCurrent()) user = id.Name;

            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Starts LegionFlow at logon.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exePath) + "</Command><Arguments>--minimized</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";

            string tmp = Path.Combine(Path.GetTempPath(), "LegionFanController-task.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            try
            {
                string output;
                int code = RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F", out output);
                if (code != 0) throw new InvalidOperationException("schtasks failed (" + code + "): " + output.Trim());
                Log.Info("Start-with-Windows task created.");
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        public static void Disable()
        {
            string output;
            int code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", out output);
            if (code != 0 && IsEnabled()) throw new InvalidOperationException("schtasks failed (" + code + "): " + output.Trim());
            Log.Info("Start-with-Windows task removed.");
        }

        private static int RunSchtasks(string args, out string output)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                var errTask = p.StandardError.ReadToEndAsync();
                output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                output += errTask.Result;
                return p.HasExited ? p.ExitCode : -1;
            }
        }
    }
}
