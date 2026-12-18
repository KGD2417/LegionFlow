using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LegionFanController.Core
{
    /// <summary>Simple key=value settings stored in %LOCALAPPDATA%\LegionFanController\settings.ini.</summary>
    public sealed class Settings
    {
        public FanCurve Curve { get; set; }
        public bool WatchdogEnabled { get; set; }
        public int WatchdogTriggerC { get; set; }
        public int WatchdogReleaseC { get; set; }
        public bool ApplyCurveOnStart { get; set; }
        public bool RestoreModeOnExit { get; set; }
        public bool MinimizeToTray { get; set; }

        public const int MinTrigger = 70;
        public const int MaxTrigger = 100;

        public Settings()
        {
            Curve = FanCurve.Default();
            WatchdogEnabled = true;
            WatchdogTriggerC = 92;
            WatchdogReleaseC = 80;
            ApplyCurveOnStart = true;
            RestoreModeOnExit = false;
            MinimizeToTray = true;
        }

        public static string FilePath
        {
            get { return Path.Combine(AppPaths.DataDirectory, "settings.ini"); }
        }

        /// <summary>Keeps values inside safe ranges no matter what is in the file.</summary>
        public void Normalize()
        {
            if (Curve == null || !Curve.IsValid)
                Curve = (Curve ?? FanCurve.Default()).Sanitized();
            WatchdogTriggerC = Math.Max(MinTrigger, Math.Min(MaxTrigger, WatchdogTriggerC));
            if (WatchdogReleaseC > WatchdogTriggerC - 5)
                WatchdogReleaseC = WatchdogTriggerC - 5;
            WatchdogReleaseC = Math.Max(50, WatchdogReleaseC);
        }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath))
                    return s;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                string v;
                FanCurve curve;
                if (map.TryGetValue("Curve", out v) && FanCurve.TryDeserialize(v, out curve)) s.Curve = curve;
                s.WatchdogEnabled = ReadBool(map, "WatchdogEnabled", s.WatchdogEnabled);
                s.WatchdogTriggerC = ReadInt(map, "WatchdogTriggerC", s.WatchdogTriggerC);
                s.WatchdogReleaseC = ReadInt(map, "WatchdogReleaseC", s.WatchdogReleaseC);
                s.ApplyCurveOnStart = ReadBool(map, "ApplyCurveOnStart", s.ApplyCurveOnStart);
                s.RestoreModeOnExit = ReadBool(map, "RestoreModeOnExit", s.RestoreModeOnExit);
                s.MinimizeToTray = ReadBool(map, "MinimizeToTray", s.MinimizeToTray);
            }
            catch (Exception ex)
            {
                Log.Error("Could not read settings, using defaults", ex);
                s = new Settings();
            }
            s.Normalize();
            return s;
        }

        public void Save()
        {
            try
            {
                Normalize();
                Directory.CreateDirectory(AppPaths.DataDirectory);
                var lines = new[]
                {
                    "# LegionFlow settings",
                    "Curve=" + Curve.Serialize(),
                    "WatchdogEnabled=" + WatchdogEnabled,
                    "WatchdogTriggerC=" + WatchdogTriggerC.ToString(CultureInfo.InvariantCulture),
                    "WatchdogReleaseC=" + WatchdogReleaseC.ToString(CultureInfo.InvariantCulture),
                    "ApplyCurveOnStart=" + ApplyCurveOnStart,
                    "RestoreModeOnExit=" + RestoreModeOnExit,
                    "MinimizeToTray=" + MinimizeToTray
                };
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, lines);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                Log.Error("Could not save settings", ex);
            }
        }

        private static bool ReadBool(Dictionary<string, string> map, string key, bool fallback)
        {
            string v;
            bool b;
            return map.TryGetValue(key, out v) && bool.TryParse(v, out b) ? b : fallback;
        }

        private static int ReadInt(Dictionary<string, string> map, string key, int fallback)
        {
            string v;
            int i;
            return map.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : fallback;
        }
    }
}
