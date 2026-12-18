using System;
using System.IO;

namespace LegionFanController.Core
{
    public static class Log
    {
        private static readonly object Sync = new object();
        private const long MaxBytes = 1024 * 1024;

        public static event Action<string> Message;

        /// <summary>Set to false (tests) to keep messages out of the real log file.</summary>
        public static bool WriteToFile = true;

        public static string FilePath
        {
            get { return Path.Combine(AppPaths.DataDirectory, "log.txt"); }
        }

        public static void Info(string text)
        {
            Write("INFO ", text);
        }

        public static void Warn(string text)
        {
            Write("WARN ", text);
        }

        public static void Error(string text, Exception ex)
        {
            Write("ERROR", ex == null ? text : text + " :: " + ex.GetType().Name + ": " + ex.Message);
        }

        /// <summary>Logs an exception with its full stack trace (for crashes).</summary>
        public static void Crash(string text, Exception ex)
        {
            Write("FATAL", text + " :: " + (ex == null ? "(no exception)" : ex.ToString()));
        }

        private static void Write(string level, string text)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + level + " " + text;
            if (WriteToFile)
            lock (Sync)
            {
                try
                {
                    Directory.CreateDirectory(AppPaths.DataDirectory);
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > MaxBytes)
                    {
                        string old = FilePath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, line + Environment.NewLine, new System.Text.UTF8Encoding(true));
                }
                catch
                {
                    // Logging must never crash the app.
                }
            }
            var handler = Message;
            if (handler != null)
            {
                try { handler(line); } catch { }
            }
        }
    }

    public static class AppPaths
    {
        public static string DataDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
#if PREVIEW
                    "LegionFlow-preview");
#else
                    "LegionFanController");
#endif
            }
        }
    }
}
