using System;
using System.Diagnostics;
using System.Management;
using System.Security.Principal;
using System.Text;

namespace LegionFanController.Core
{
    /// <summary>Builds a read-only report of everything the app can see. Never writes to the hardware.</summary>
    public static class Diagnostics
    {
        private static readonly string[] ConflictingProcessHints = { "LegionZone", "LenovoLegionToolkit", "GamingSystemAddin" };

        public static bool IsAdministrator()
        {
            using (var identity = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>Names of running apps that may also control the fans and override our settings.</summary>
        public static string[] FindConflictingApps()
        {
            var found = new System.Collections.Generic.List<string>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    foreach (var hint in ConflictingProcessHints)
                    {
                        if (p.ProcessName.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0 && !found.Contains(p.ProcessName))
                            found.Add(p.ProcessName);
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
            return found.ToArray();
        }

        public static string BuildReport(LegionWmi wmi)
        {
            var sb = new StringBuilder();
            sb.AppendLine("LegionFlow diagnostics, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            var entry = System.Reflection.Assembly.GetEntryAssembly();
            sb.AppendLine("App version: " + (entry == null ? "?" : entry.GetName().Version.ToString()));
            sb.AppendLine("Administrator: " + IsAdministrator());
            sb.AppendLine("Model: " + QueryFirst("Win32_ComputerSystemProduct", "Version") + " (" + QueryFirst("Win32_ComputerSystemProduct", "Name") + ")");
            sb.AppendLine("BIOS: " + QueryFirst("Win32_BIOS", "SMBIOSBIOSVersion"));
            sb.AppendLine("OS: " + Environment.OSVersion);
            var conflicts = FindConflictingApps();
            sb.AppendLine("Possibly conflicting apps running: " + (conflicts.Length == 0 ? "none" : string.Join(", ", conflicts)));
            sb.AppendLine();

            sb.AppendLine("== LENOVO_GAMEZONE_DATA ==");
            foreach (var m in new[] { "GetVersion", "IsSupportSmartFan", "GetSmartFanMode", "GetSmartFanSetting", "GetThermalMode",
                                      "GetFanCount", "GetFan1Speed", "GetFan2Speed", "GetFanMaxSpeed", "GetCPUTemp", "GetGPUTemp",
                                      "GetIRTemp", "IsSupportFanCooling", "GetFanCoolingStatus" })
            {
                sb.AppendLine("  " + m + " = " + Safe(() => wmi.GameZoneGet(m).ToString()));
            }
            sb.AppendLine();

            sb.AppendLine("== LENOVO_OTHER_METHOD ==");
            sb.AppendLine("  GetSupportThermalMode = " + Safe(() => "0x" + wmi.GetSupportThermalMode().ToString("X")));
            sb.AppendLine("  GetCustomModeAbility = " + Safe(() => "0x" + wmi.GetCustomModeAbility().ToString("X")));
            sb.AppendLine();

            sb.AppendLine("== LENOVO_FAN_METHOD ==");
            sb.AppendLine("  Fan_Get_FullSpeed = " + Safe(() => wmi.GetFullSpeed().ToString()));
            for (byte f = 0; f < 3; f++)
            {
                byte fan = f;
                sb.AppendLine("  Fan_GetCurrentFanSpeed(" + fan + ") = " + Safe(() => wmi.GetCurrentFanSpeed(fan).ToString()));
            }
            for (byte s = 0; s < 5; s++)
            {
                byte sensor = s;
                sb.AppendLine("  Fan_GetCurrentSensorTemperature(" + sensor + ") = " + Safe(() => wmi.GetCurrentSensorTemperature(sensor).ToString()));
            }
            foreach (var pair in new[] { new byte[] { 0, 3 }, new byte[] { 1, 4 }, new byte[] { 0, 0 } })
            {
                byte fan = pair[0], sensor = pair[1];
                sb.AppendLine("  Fan_Get_Table(" + fan + "," + sensor + ") = " + Safe(() =>
                {
                    var bytes = wmi.GetFanTable(fan, sensor);
                    FanCurve curve;
                    string parsed = FanCurve.TryParse(bytes, out curve) ? " => curve " + curve : " => (not a recognisable curve)";
                    return Hex(bytes) + parsed;
                }));
            }
            sb.AppendLine();

            sb.AppendLine("== LENOVO_FAN_TABLE_DATA ==");
            try
            {
                var tables = wmi.ReadFanTableData();
                if (tables.Count == 0) sb.AppendLine("  (no entries)");
                foreach (var t in tables)
                {
                    sb.AppendLine("  " + t.Kind + " (fan " + t.FanId + ", sensor " + t.SensorId + ", active " + t.Active + ")");
                    sb.AppendLine("    fan speeds:   " + string.Join(", ", Array.ConvertAll(t.FanSpeeds, x => x.ToString())));
                    sb.AppendLine("    temperatures: " + string.Join(", ", Array.ConvertAll(t.Temperatures, x => x.ToString())));
                    sb.AppendLine("    fan min/max: " + t.MinFanSpeed + "/" + t.MaxFanSpeed + ", sensor min/max: " + t.MinSensorTemp + "/" + t.MaxSensorTemp);
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("  ERROR: " + ex.Message);
            }
            return sb.ToString();
        }

        private static string Safe(Func<string> read)
        {
            try { return read(); }
            catch (Exception ex) { return "ERROR: " + ex.Message; }
        }

        private static string Hex(byte[] bytes)
        {
            if (bytes == null) return "(null)";
            var sb = new StringBuilder();
            int last = bytes.Length;
            while (last > 0 && bytes[last - 1] == 0) last--; // trim zero padding for readability
            for (int i = 0; i < Math.Max(last, Math.Min(bytes.Length, 26)); i++)
                sb.Append(bytes[i].ToString("X2")).Append(' ');
            return sb.ToString().Trim() + " (" + bytes.Length + " bytes)";
        }

        private static string QueryFirst(string cls, string prop)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT " + prop + " FROM " + cls))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject o in results)
                    {
                        using (o)
                        {
                            var v = o[prop];
                            return v == null ? "?" : v.ToString();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return "ERROR: " + ex.Message;
            }
            return "?";
        }
    }
}
