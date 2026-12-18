using System;
using System.Collections.Generic;
using System.Management;

namespace LegionFanController.Core
{
    public sealed class LegionWmiException : Exception
    {
        public LegionWmiException(string message, Exception inner) : base(message, inner) { }
        public LegionWmiException(string message) : base(message) { }
    }

    /// <summary>Firmware fan table description from LENOVO_FAN_TABLE_DATA.</summary>
    public sealed class FanTableData
    {
        public int FanId { get; set; }
        public int SensorId { get; set; }
        public int[] FanSpeeds { get; set; }
        public int[] Temperatures { get; set; }
        public int MinFanSpeed { get; set; }
        public int MaxFanSpeed { get; set; }
        public int MinSensorTemp { get; set; }
        public int MaxSensorTemp { get; set; }
        public bool Active { get; set; }

        public string Kind
        {
            get
            {
                if (FanId == 0 && SensorId == 3) return "CPU fan / CPU sensor";
                if (FanId == 1 && SensorId == 4) return "GPU fan / GPU sensor";
                if (FanId == 0 && SensorId == 0) return "CPU fan / system sensor";
                return "Fan " + FanId + " / sensor " + SensorId;
            }
        }
    }

    /// <summary>
    /// Thin, thread-safe wrapper over Lenovo's WMI interface in root\WMI.
    /// All calls require administrator rights.
    /// </summary>
    public sealed class LegionWmi : ILegionDevice, IDisposable
    {
        public const string GameZone = "LENOVO_GAMEZONE_DATA";
        public const string FanMethod = "LENOVO_FAN_METHOD";
        public const string OtherMethod = "LENOVO_OTHER_METHOD";
        public const string FanTableDataClass = "LENOVO_FAN_TABLE_DATA";

        private readonly object sync = new object();
        private readonly Dictionary<string, ManagementObject> instances = new Dictionary<string, ManagementObject>();
        private readonly ManagementScope scope = new ManagementScope(@"root\WMI");

        // ---------- GameZone ----------

        public int GetCpuTemperature() { return (int)GameZoneGet("GetCPUTemp"); }
        public int GetGpuTemperature() { return (int)GameZoneGet("GetGPUTemp"); }
        public int GetFanCount() { return (int)GameZoneGet("GetFanCount"); }
        public int GetFan1Speed() { return (int)GameZoneGet("GetFan1Speed"); }
        public int GetFan2Speed() { return (int)GameZoneGet("GetFan2Speed"); }
        public int GetFanMaxSpeed() { return (int)GameZoneGet("GetFanMaxSpeed"); }
        public bool IsSupportSmartFan() { return GameZoneGet("IsSupportSmartFan") != 0; }
        public int GetSmartFanMode() { return (int)GameZoneGet("GetSmartFanMode"); }

        public void SetSmartFanMode(int mode)
        {
            var args = new Dictionary<string, object>();
            args["Data"] = (uint)mode;
            Invoke(GameZone, "SetSmartFanMode", args, false);
        }

        public uint GameZoneGet(string method)
        {
            var result = Invoke(GameZone, method, null);
            return ToUInt(result, "Data");
        }

        // ---------- Other ----------

        public uint GetSupportThermalMode() { return ToUInt(Invoke(OtherMethod, "GetSupportThermalMode", null), "mode"); }
        public uint GetCustomModeAbility() { return ToUInt(Invoke(OtherMethod, "GetCustomModeAbility", null), "Ability"); }

        // ---------- Fan method ----------

        public bool GetFullSpeed()
        {
            var result = Invoke(FanMethod, "Fan_Get_FullSpeed", null);
            return Convert.ToBoolean(result["Status"]);
        }

        public bool SetFullSpeed(bool enabled)
        {
            var args = new Dictionary<string, object>();
            args["Status"] = enabled;
            return ReturnOk(Invoke(FanMethod, "Fan_Set_FullSpeed", args, false));
        }

        public byte[] GetFanTable(byte fanId, byte sensorId)
        {
            var args = new Dictionary<string, object>();
            args["FanID"] = fanId;
            args["SensorID"] = sensorId;
            var result = Invoke(FanMethod, "Fan_Get_Table", args);
            return result["FanTable"] as byte[];
        }

        public bool SetFanTable(byte[] table)
        {
            if (table == null || table.Length != FanCurve.TableByteLength)
                throw new ArgumentException("Fan table must be " + FanCurve.TableByteLength + " bytes.");
            var args = new Dictionary<string, object>();
            args["FanTable"] = table;
            return ReturnOk(Invoke(FanMethod, "Fan_Set_Table", args, false));
        }

        public int GetCurrentFanSpeed(byte fanId)
        {
            var args = new Dictionary<string, object>();
            args["FanID"] = fanId;
            return (int)ToUInt(Invoke(FanMethod, "Fan_GetCurrentFanSpeed", args), "CurrentFanSpeed");
        }

        public int GetCurrentSensorTemperature(byte sensorId)
        {
            var args = new Dictionary<string, object>();
            args["SensorID"] = sensorId;
            return (int)ToUInt(Invoke(FanMethod, "Fan_GetCurrentSensorTemperature", args), "CurrentSensorTemperature");
        }

        public List<FanTableData> ReadFanTableData()
        {
            var list = new List<FanTableData>();
            lock (sync)
            {
                try
                {
                    using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM " + FanTableDataClass)))
                    using (var results = searcher.Get())
                    {
                        foreach (ManagementObject o in results)
                        {
                            using (o)
                            {
                                list.Add(new FanTableData
                                {
                                    FanId = ToInt(o["Fan_Id"]),
                                    SensorId = ToInt(o["Sensor_ID"]),
                                    FanSpeeds = ToIntArray(o["FanTable_Data"]),
                                    Temperatures = ToIntArray(o["SensorTable_Data"]),
                                    MinFanSpeed = ToInt(o["CurrentFanMinSpeed"]),
                                    MaxFanSpeed = ToInt(o["CurrentFanMaxSpeed"]),
                                    MinSensorTemp = ToInt(o["MinSensorTemperature"]),
                                    MaxSensorTemp = ToInt(o["MaxSensorTemperature"]),
                                    Active = o["Active"] != null && Convert.ToBoolean(o["Active"])
                                });
                            }
                        }
                    }
                }
                catch (ManagementException ex)
                {
                    throw new LegionWmiException(FanTableDataClass + " query failed: " + ex.Message, ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new LegionWmiException(FanTableDataClass + " query failed: access denied (run as administrator).", ex);
                }
            }
            return list;
        }

        // ---------- Plumbing ----------

        private ManagementBaseObject Invoke(string className, string method, Dictionary<string, object> args, bool resultRequired = true)
        {
            lock (sync)
            {
                ManagementBaseObject inParams = null;
                try
                {
                    var instance = GetInstance(className);
                    if (args != null && args.Count > 0)
                    {
                        inParams = instance.GetMethodParameters(method);
                        foreach (var kv in args)
                            inParams[kv.Key] = kv.Value;
                    }
                    var result = instance.InvokeMethod(method, inParams, null);
                    // Lenovo's provider returns no output object for several Set methods even when they succeed.
                    if (result == null && resultRequired)
                        throw new LegionWmiException(className + "." + method + " returned nothing (not supported by this BIOS?).");
                    return result;
                }
                catch (LegionWmiException)
                {
                    throw;
                }
                catch (ManagementException ex)
                {
                    // A failed call can leave the cached instance unusable; drop it so the next call reconnects.
                    DropInstance(className);
                    string hint = ex.ErrorCode == ManagementStatus.AccessDenied ? " (run as administrator)" : "";
                    throw new LegionWmiException(className + "." + method + " failed: " + ex.Message.Trim() + hint, ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new LegionWmiException(className + "." + method + " failed: access denied (run as administrator).", ex);
                }
                catch (System.Runtime.InteropServices.COMException ex)
                {
                    DropInstance(className);
                    throw new LegionWmiException(className + "." + method + " failed: " + ex.Message, ex);
                }
                finally
                {
                    if (inParams != null) inParams.Dispose();
                }
            }
        }

        private ManagementObject GetInstance(string className)
        {
            ManagementObject cached;
            if (instances.TryGetValue(className, out cached))
                return cached;

            using (var cls = new ManagementClass(scope, new ManagementPath(className), null))
            {
                ManagementObject found = null;
                foreach (ManagementObject o in cls.GetInstances())
                {
                    if (found == null) found = o; else o.Dispose();
                }
                if (found == null)
                    throw new LegionWmiException("WMI class " + className + " has no instance on this machine. Is this a Lenovo Legion laptop?");
                instances[className] = found;
                return found;
            }
        }

        private void DropInstance(string className)
        {
            ManagementObject cached;
            if (instances.TryGetValue(className, out cached))
            {
                instances.Remove(className);
                try { cached.Dispose(); } catch { }
            }
        }

        private static bool ReturnOk(ManagementBaseObject result)
        {
            if (result == null) return true; // no output object: success is verified by reading back
            try
            {
                var rv = result["ReturnValue"];
                if (rv == null) return true;
                if (rv is bool) return (bool)rv;
                return Convert.ToInt64(rv) != 0;
            }
            catch (ManagementException)
            {
                return true; // No ReturnValue property.
            }
        }

        private static uint ToUInt(ManagementBaseObject result, string name)
        {
            object v;
            try { v = result[name]; }
            catch (ManagementException) { v = null; }
            if (v == null)
                throw new LegionWmiException("WMI result is missing '" + name + "' (has: " + PropertyNames(result) + ").");
            return Convert.ToUInt32(v);
        }

        private static string PropertyNames(ManagementBaseObject result)
        {
            var names = new List<string>();
            try { foreach (PropertyData p in result.Properties) names.Add(p.Name + "=" + p.Value); }
            catch { }
            return names.Count == 0 ? "nothing" : string.Join(", ", names.ToArray());
        }

        private static int ToInt(object v)
        {
            return v == null ? 0 : Convert.ToInt32(v);
        }

        private static int[] ToIntArray(object v)
        {
            var arr = v as Array;
            if (arr == null) return new int[0];
            var result = new int[arr.Length];
            for (int i = 0; i < arr.Length; i++)
                result[i] = Convert.ToInt32(arr.GetValue(i));
            return result;
        }

        public void Dispose()
        {
            lock (sync)
            {
                foreach (var o in instances.Values)
                {
                    try { o.Dispose(); } catch { }
                }
                instances.Clear();
            }
        }
    }
}
