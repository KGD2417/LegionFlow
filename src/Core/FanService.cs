using System;
using System.Collections.Generic;
using System.Threading;

namespace LegionFanController.Core
{
    public sealed class Snapshot
    {
        public int? CpuTemp { get; set; }
        public int? GpuTemp { get; set; }
        public int? Fan1Rpm { get; set; }
        public int? Fan2Rpm { get; set; }
        public int? ModeRaw { get; set; }
        public bool? FullSpeed { get; set; }
        public bool WatchdogEngaged { get; set; }
        public string Error { get; set; }

        public PowerMode Mode
        {
            get { return ModeRaw.HasValue ? PowerModes.FromRaw(ModeRaw.Value) : PowerMode.Unknown; }
        }

        /// <summary>Hottest plausible temperature, or null if none could be read.</summary>
        public int? HottestTemp
        {
            get
            {
                int? best = null;
                foreach (var t in new[] { CpuTemp, GpuTemp })
                {
                    if (t.HasValue && FanService.IsPlausibleTemp(t.Value) && (!best.HasValue || t.Value > best.Value))
                        best = t;
                }
                return best;
            }
        }
    }

    public sealed class Capabilities
    {
        public bool SmartFanSupported { get; set; }
        public int FanMaxRpm { get; set; }
        public List<FanTableData> FanTables { get; set; }
        public FanCurve DeviceCurve { get; set; }
        public string Notes { get; set; }

        /// <summary>Temperature for each of the 10 curve points (from the CPU fan table), or null if unknown.</summary>
        public int[] CurveTemperatures
        {
            get
            {
                if (FanTables == null) return null;
                FanTableData preferred = null;
                foreach (var t in FanTables)
                {
                    if (t.Temperatures == null || t.Temperatures.Length != FanCurve.PointCount) continue;
                    if (t.FanId == 0 && t.SensorId == 3) return t.Temperatures;
                    if (preferred == null) preferred = t;
                }
                return preferred == null ? null : preferred.Temperatures;
            }
        }

        public bool FanTableShapeOk
        {
            get
            {
                if (FanTables == null || FanTables.Count == 0) return false;
                foreach (var t in FanTables)
                {
                    if (t.FanSpeeds == null || t.FanSpeeds.Length != FanCurve.PointCount) return false;
                    if (t.Temperatures == null || t.Temperatures.Length != FanCurve.PointCount) return false;
                }
                return true;
            }
        }
    }

    /// <summary>
    /// All fan control logic: reading state, changing modes, applying curves and the over-temperature watchdog.
    /// Thread-safe: every hardware write goes through a single lock.
    /// </summary>
    public sealed class FanService
    {
        private readonly ILegionDevice device;
        private readonly object sync = new object();
        private readonly Action<int> sleep;

        private bool watchdogEngaged;
        private bool userFullSpeed;
        private int? modeAtStartup;
        private bool changedSomething;

        public bool WatchdogEnabled { get; set; }
        public int WatchdogTriggerC { get; set; }
        public int WatchdogReleaseC { get; set; }

        private readonly SensorReader cpuTemp, gpuTemp, fans;

        public FanService(ILegionDevice device) : this(device, Thread.Sleep, () => Environment.TickCount) { }

        public FanService(ILegionDevice device, Action<int> sleep) : this(device, sleep, () => Environment.TickCount) { }

        public FanService(ILegionDevice device, Action<int> sleep, Func<int> clock)
        {
            this.device = device;
            this.sleep = sleep;
            var d = device;
            cpuTemp = new SensorReader("CPU temperature", 0, 129, clock,
                new SensorReader.Source("GameZone GetCPUTemp", () => new[] { d.GetCpuTemperature() }),
                new SensorReader.Source("Fan_GetCurrentSensorTemperature(3)", () => new[] { d.GetCurrentSensorTemperature(3) }),
                new SensorReader.Source("Fan_GetCurrentSensorTemperature(0)", () => new[] { d.GetCurrentSensorTemperature(0) }));
            gpuTemp = new SensorReader("GPU temperature", 0, 129, clock,
                new SensorReader.Source("GameZone GetGPUTemp", () => new[] { d.GetGpuTemperature() }),
                new SensorReader.Source("Fan_GetCurrentSensorTemperature(4)", () => new[] { d.GetCurrentSensorTemperature(4) }));
            fans = new SensorReader("Fan speed", 0, 10000, clock,
                new SensorReader.Source("GameZone GetFan1Speed/GetFan2Speed", () => new[] { d.GetFan1Speed(), d.GetFan2Speed() }),
                new SensorReader.Source("Fan_GetCurrentFanSpeed(1,2)", () => new[] { d.GetCurrentFanSpeed(1), d.GetCurrentFanSpeed(2) }),
                new SensorReader.Source("Fan_GetCurrentFanSpeed(0,1)", () => new[] { d.GetCurrentFanSpeed(0), d.GetCurrentFanSpeed(1) }));
            WatchdogEnabled = true;
            WatchdogTriggerC = 92;
            WatchdogReleaseC = 80;
        }

        public bool WatchdogEngaged
        {
            get { lock (sync) return watchdogEngaged; }
        }

        public static bool IsPlausibleTemp(int t)
        {
            return t > 5 && t < 130;
        }

        // ---------- Read ----------

        public Capabilities Detect()
        {
            var caps = new Capabilities();
            var notes = new List<string>();
            lock (sync)
            {
                try { caps.SmartFanSupported = device.IsSupportSmartFan(); }
                catch (Exception ex) { notes.Add("IsSupportSmartFan: " + ex.Message); }

                try { caps.FanMaxRpm = device.GetFanMaxSpeed(); }
                catch (Exception ex) { notes.Add("GetFanMaxSpeed: " + ex.Message); }

                try { caps.FanTables = device.ReadFanTableData(); }
                catch (Exception ex) { notes.Add("Fan table data: " + ex.Message); caps.FanTables = new List<FanTableData>(); }

                try
                {
                    FanCurve curve;
                    if (FanCurve.TryParse(device.GetFanTable(0, 3), out curve))
                        caps.DeviceCurve = curve;
                }
                catch (Exception ex) { notes.Add("Fan_Get_Table: " + ex.Message); }

                try
                {
                    if (!modeAtStartup.HasValue)
                        modeAtStartup = device.GetSmartFanMode();
                }
                catch (Exception ex) { notes.Add("GetSmartFanMode: " + ex.Message); }
            }
            caps.Notes = string.Join(Environment.NewLine, notes.ToArray());
            foreach (var n in notes) Log.Warn("Detect: " + n);
            return caps;
        }

        /// <summary>Reads the current state and runs the watchdog.</summary>
        public Snapshot Poll()
        {
            var s = new Snapshot();
            var errors = new List<string>();
            lock (sync)
            {
                var cpu = cpuTemp.Read(errors);
                var gpu = gpuTemp.Read(errors);
                var fanRpm = fans.Read(errors);
                if (cpu != null) s.CpuTemp = cpu[0];
                if (gpu != null) s.GpuTemp = gpu[0];
                if (fanRpm != null) { s.Fan1Rpm = fanRpm[0]; s.Fan2Rpm = fanRpm[1]; }
                s.ModeRaw = TryRead(device.GetSmartFanMode, "Mode", errors);
                try { s.FullSpeed = device.GetFullSpeed(); }
                catch (Exception ex) { errors.Add("Max fan: " + ex.Message); }

                RunWatchdog(s);
                s.WatchdogEngaged = watchdogEngaged;
            }
            if (errors.Count > 0) s.Error = string.Join("; ", errors.ToArray());
            return s;
        }

        private static int? TryRead(Func<int> read, string name, List<string> errors)
        {
            try { return read(); }
            catch (Exception ex) { errors.Add(name + ": " + ex.Message); return null; }
        }

        // ---------- Watchdog ----------

        private void RunWatchdog(Snapshot s)
        {
            int? hottest = s.HottestTemp;

            if (!watchdogEngaged)
            {
                if (!WatchdogEnabled || !hottest.HasValue || hottest.Value < WatchdogTriggerC)
                    return;
                if (s.FullSpeed == true)
                    return; // Already at full speed; nothing to do.
                try
                {
                    device.SetFullSpeed(true);
                    watchdogEngaged = true;
                    changedSomething = true;
                    s.FullSpeed = true;
                    Log.Warn("Watchdog: " + hottest.Value + " °C >= " + WatchdogTriggerC + " °C, fans forced to maximum.");
                }
                catch (Exception ex)
                {
                    Log.Error("Watchdog could not force maximum fan speed", ex);
                }
                return;
            }

            // Engaged: release once cool (or if the watchdog was disabled), unless the user wants max fan anyway.
            bool cool = hottest.HasValue && hottest.Value <= WatchdogReleaseC;
            if (cool || !WatchdogEnabled)
            {
                try
                {
                    if (!userFullSpeed)
                    {
                        device.SetFullSpeed(false);
                        s.FullSpeed = false;
                    }
                    watchdogEngaged = false;
                    Log.Info("Watchdog released" + (hottest.HasValue ? " at " + hottest.Value + " °C." : "."));
                }
                catch (Exception ex)
                {
                    Log.Error("Watchdog could not release maximum fan speed", ex);
                }
            }
        }

        // ---------- Write ----------

        public void SetFullSpeed(bool enabled)
        {
            lock (sync)
            {
                userFullSpeed = enabled;
                if (!enabled && watchdogEngaged)
                {
                    Log.Info("Max fan stays on until the watchdog releases (system is hot).");
                    return;
                }
                device.SetFullSpeed(enabled);
                changedSomething = true;
                bool now = enabled;
                try
                {
                    now = device.GetFullSpeed();
                    for (int i = 0; i < 5 && now != enabled; i++) { sleep(200); now = device.GetFullSpeed(); }
                }
                catch (Exception ex) { Log.Warn("Could not read max fan state back: " + ex.Message); }
                if (now != enabled)
                    throw new LegionWmiException("The firmware did not " + (enabled ? "enable" : "disable") + " max fan speed.");
                Log.Info("Max fan " + (enabled ? "enabled" : "disabled") + ".");
            }
        }

        /// <summary>Sets the power mode and verifies the firmware accepted it.</summary>
        public void SetMode(PowerMode mode)
        {
            if (mode == PowerMode.Unknown)
                throw new ArgumentException("Unknown mode.");
            lock (sync)
            {
                int previous = device.GetSmartFanMode();
                if (previous == (int)mode)
                    return;
                device.SetSmartFanMode((int)mode);
                changedSomething = true;
                int now = ReadModeAfterChange((int)mode);
                if (now != (int)mode)
                {
                    Log.Warn("Firmware did not accept mode " + mode + " (reports " + PowerModes.Describe(now) + "). Restoring " + PowerModes.Describe(previous) + ".");
                    try { device.SetSmartFanMode(previous); } catch (Exception ex) { Log.Error("Could not restore previous mode", ex); }
                    throw new LegionWmiException(mode == PowerMode.Custom
                        ? "This laptop's BIOS did not accept Custom mode, so custom fan curves aren't available. Try updating the BIOS."
                        : "The firmware did not accept " + mode + " mode.");
                }
                Log.Info("Power mode set to " + mode + ".");
            }
        }

        private int ReadModeAfterChange(int expected)
        {
            int now = device.GetSmartFanMode();
            for (int i = 0; i < 5 && now != expected; i++)
            {
                sleep(200);
                now = device.GetSmartFanMode();
            }
            return now;
        }

        /// <summary>
        /// Switches to Custom mode (if needed) and writes the curve. The curve is validated first;
        /// an invalid curve is never sent. Returns a human-readable result.
        /// </summary>
        public string ApplyCurve(FanCurve curve)
        {
            if (curve == null) throw new ArgumentNullException("curve");
            string problem = curve.Validate();
            if (problem != null)
                throw new ArgumentException("Curve rejected: " + problem);

            lock (sync)
            {
                SetMode(PowerMode.Custom);

                if (!userFullSpeed && !watchdogEngaged)
                {
                    try { device.SetFullSpeed(false); } catch (Exception ex) { Log.Error("Could not clear max fan before applying curve", ex); }
                }

                bool ok = device.SetFanTable(curve.ToBytes());
                changedSomething = true;
                Log.Info("Fan curve " + curve + " sent to firmware (return=" + ok + ").");

                FanCurve readBack = null;
                try
                {
                    sleep(150);
                    FanCurve.TryParse(device.GetFanTable(0, 3), out readBack);
                }
                catch (Exception ex)
                {
                    Log.Warn("Could not read the curve back: " + ex.Message);
                }

                if (readBack != null && readBack.SameAs(curve))
                    return "Fan curve applied and verified.";
                if (readBack != null)
                {
                    Log.Warn("Read-back differs: " + readBack);
                    return "Fan curve sent. The firmware reports " + readBack + ". It may have adjusted values.";
                }
                return ok ? "Fan curve applied (the firmware does not support reading it back)." : "Fan curve sent, but the firmware reported failure.";
            }
        }

        /// <summary>Called on exit: never leave the watchdog's forced max fan on; optionally restore the startup mode.</summary>
        public void Shutdown(bool restoreMode)
        {
            lock (sync)
            {
                if (watchdogEngaged && !userFullSpeed)
                {
                    try { device.SetFullSpeed(false); Log.Info("Released watchdog max fan on exit."); }
                    catch (Exception ex) { Log.Error("Could not release max fan on exit", ex); }
                    watchdogEngaged = false;
                }
                if (restoreMode && changedSomething && modeAtStartup.HasValue && PowerModes.FromRaw(modeAtStartup.Value) != PowerMode.Unknown)
                {
                    try
                    {
                        if (device.GetSmartFanMode() != modeAtStartup.Value)
                        {
                            device.SetSmartFanMode(modeAtStartup.Value);
                            Log.Info("Restored startup power mode " + PowerModes.Describe(modeAtStartup.Value) + ".");
                        }
                    }
                    catch (Exception ex) { Log.Error("Could not restore startup mode", ex); }
                }
            }
        }
    }
}
