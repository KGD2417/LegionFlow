using System;
using System.Collections.Generic;
using LegionFanController.Core;

namespace LegionFanController.Tests
{
    /// <summary>Fake hardware so the controller logic can be tested without touching the real fans.</summary>
    internal sealed class FakeDevice : ILegionDevice
    {
        public int Cpu = 50, Gpu = 45, Mode = 2;
        public bool FullSpeed;
        public bool AcceptCustom = true;
        public byte[] Table = FanCurve.Default().ToBytes();
        public int SetTableCalls, SetFullSpeedCalls;

        public int GetFanMaxSpeed() { return 5000; }
        public bool IsSupportSmartFan() { return true; }
        public int GetSmartFanMode() { return Mode; }
        public void SetSmartFanMode(int mode) { if (mode == 255 && !AcceptCustom) return; Mode = mode; }
        public bool GetFullSpeed() { return FullSpeed; }
        public bool SetFullSpeed(bool enabled) { SetFullSpeedCalls++; FullSpeed = enabled; return true; }
        public byte[] GetFanTable(byte fanId, byte sensorId) { return Table; }
        public bool SetFanTable(byte[] table) { SetTableCalls++; Table = (byte[])table.Clone(); return true; }
        public List<FanTableData> ReadFanTableData() { return new List<FanTableData>(); }

        // Simulates the Legion 5 Pro Gen 6 seen in the field: GameZone sensor getters fail, Fan method works.
        public bool GameZoneSensorsBroken;
        public bool DgpuAsleep;
        public int GetCurrentFanSpeed(byte fanId) { if (fanId == 1) return 2400; if (fanId == 2) return 2600; throw new Exception("Invalid object"); }
        public int GetCurrentSensorTemperature(byte sensorId) { if (sensorId == 3) return Cpu; if (sensorId == 4) return DgpuAsleep ? 0 : Gpu; throw new Exception("Invalid object"); }
        int ILegionDevice.GetCpuTemperature() { if (GameZoneSensorsBroken) throw new Exception("Invalid object"); return Cpu; }
        int ILegionDevice.GetGpuTemperature() { if (GameZoneSensorsBroken) throw new Exception("Invalid object"); return DgpuAsleep ? 0 : Gpu; }
        int ILegionDevice.GetFan1Speed() { if (GameZoneSensorsBroken) throw new Exception("Invalid object"); return 2000; }
        int ILegionDevice.GetFan2Speed() { if (GameZoneSensorsBroken) throw new Exception("Invalid object"); return 2100; }
    }

    internal static class CoreTests
    {
        private static int failures, passes;

        private static int Main()
        {
            Log.WriteToFile = false;
            Run("FanCurve serializes to the firmware layout", SerializesLayout);
            Run("FanCurve round-trips through TryParse", RoundTrip);
            Run("FanCurve.Validate rejects unsafe curves", ValidateRejects);
            Run("FanCurve.Sanitized always produces a valid curve", SanitizeFuzz);
            Run("FanCurve text serialization round-trips", TextRoundTrip);
            Run("ApplyCurve switches to Custom and writes the table", ApplyWrites);
            Run("ApplyCurve never sends an invalid curve", ApplyRejectsInvalid);
            Run("Custom mode refused by BIOS -> error, previous mode restored, no table write", CustomRefused);
            Run("Watchdog forces max fan when hot and releases when cool", WatchdogCycle);
            Run("Watchdog keeps max fan on when the user asked for it", WatchdogRespectsUser);
            Run("User cannot turn off max fan while watchdog is engaged", UserCannotDisableWhileHot);
            Run("Shutdown releases watchdog max fan and restores mode", ShutdownCleanup);
            Run("Implausible temperatures never trigger the watchdog", ImplausibleTemps);
            Run("GameZone sensors broken -> falls back to Fan method sensors", SensorFallback);
            Run("Sleeping dGPU (0 °C) is shown as no reading and never trips the watchdog", SleepingGpu);
            Run("Sensor source that starts failing is replaced", SourceStopsWorking);
            Run("Watchdog works with fallback sensors", WatchdogWithFallback);

            Console.WriteLine();
            Console.WriteLine(passes + " passed, " + failures + " failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try { test(); passes++; Console.WriteLine("PASS  " + name); }
            catch (Exception ex) { failures++; Console.WriteLine("FAIL  " + name + " :: " + ex.Message); }
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static FanService NewService(FakeDevice d)
        {
            return new FanService(d, ms => { });
        }

        private static void SerializesLayout()
        {
            var b = new FanCurve(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }).ToBytes();
            Assert(b.Length == 64, "length " + b.Length);
            Assert(b[0] == 1 && b[1] == 0, "header FSTM/FSID");
            Assert(b[2] == 0 && b[3] == 0 && b[4] == 0 && b[5] == 0, "FSTL must be 0");
            Assert(b[6] == 1 && b[7] == 0, "FSS0");
            Assert(b[24] == 10 && b[25] == 0, "FSS9");
            for (int i = 26; i < 64; i++) Assert(b[i] == 0, "padding at " + i);
        }

        private static void RoundTrip()
        {
            var c = new FanCurve(new[] { 0, 1, 1, 2, 3, 5, 6, 8, 9, 10 });
            FanCurve parsed;
            Assert(FanCurve.TryParse(c.ToBytes(), out parsed), "parse failed");
            Assert(parsed.SameAs(c), "mismatch " + parsed);
            Assert(!FanCurve.TryParse(new byte[64], out parsed), "all-zero table must not parse");
            Assert(!FanCurve.TryParse(null, out parsed), "null must not parse");
            var bad = c.ToBytes(); bad[6] = 200;
            Assert(!FanCurve.TryParse(bad, out parsed), "out-of-range level must not parse");
        }

        private static void ValidateRejects()
        {
            Assert(FanCurve.Default().IsValid, "default must be valid");
            Assert(!new FanCurve(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }).IsValid, "all zero (fans off when hot) must be invalid");
            Assert(!new FanCurve(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11 }).IsValid, "above max must be invalid");
            Assert(!new FanCurve(new[] { 5, 4, 4, 4, 5, 6, 7, 8, 9, 10 }).IsValid, "decreasing must be invalid");
            Assert(!new FanCurve(new[] { 0, 0, 0, 0, 0, 0, 0, 1, 3, 4 }).IsValid, "below last-point minimum must be invalid");
            Assert(new FanCurve(new[] { 0, 0, 0, 0, 0, 0, 0, 1, 3, 5 }).IsValid, "exact minimum must be valid");
        }

        private static void SanitizeFuzz()
        {
            var rnd = new Random(1234);
            for (int n = 0; n < 5000; n++)
            {
                var v = new int[10];
                for (int i = 0; i < 10; i++) v[i] = rnd.Next(-5, 20);
                var s = new FanCurve(v).Sanitized();
                Assert(s.IsValid, "sanitized curve invalid: " + s + " from " + string.Join(",", Array.ConvertAll(v, x => x.ToString())));
            }
        }

        private static void TextRoundTrip()
        {
            var c = new FanCurve(new[] { 0, 1, 2, 2, 3, 4, 6, 7, 9, 10 });
            FanCurve d;
            Assert(FanCurve.TryDeserialize(c.Serialize(), out d) && d.SameAs(c), "round trip");
            Assert(!FanCurve.TryDeserialize("1,2,3", out d), "short list must fail");
            Assert(!FanCurve.TryDeserialize("a,b,c,d,e,f,g,h,i,j", out d), "garbage must fail");
        }

        private static void ApplyWrites()
        {
            var d = new FakeDevice();
            var svc = NewService(d);
            var curve = new FanCurve(new[] { 0, 0, 1, 2, 3, 4, 5, 7, 9, 10 });
            string msg = svc.ApplyCurve(curve);
            Assert(d.Mode == 255, "mode should be Custom, was " + d.Mode);
            Assert(d.SetTableCalls == 1, "table writes " + d.SetTableCalls);
            Assert(msg.Contains("verified"), msg);
        }

        private static void ApplyRejectsInvalid()
        {
            var d = new FakeDevice();
            var svc = NewService(d);
            bool threw = false;
            try { svc.ApplyCurve(new FanCurve(new int[10])); } catch (ArgumentException) { threw = true; }
            Assert(threw, "should throw");
            Assert(d.SetTableCalls == 0, "must not write");
            Assert(d.Mode == 2, "must not change mode");
        }

        private static void CustomRefused()
        {
            var d = new FakeDevice { AcceptCustom = false, Mode = 3 };
            var svc = NewService(d);
            bool threw = false;
            try { svc.ApplyCurve(FanCurve.Default()); } catch (LegionWmiException) { threw = true; }
            Assert(threw, "should throw");
            Assert(d.SetTableCalls == 0, "must not write table");
            Assert(d.Mode == 3, "mode should be restored to Performance");
        }

        private static void WatchdogCycle()
        {
            var d = new FakeDevice();
            var svc = NewService(d);
            svc.WatchdogTriggerC = 90; svc.WatchdogReleaseC = 80;
            d.Cpu = 85; svc.Poll();
            Assert(!d.FullSpeed, "should not engage at 85");
            d.Cpu = 91; var s = svc.Poll();
            Assert(d.FullSpeed && s.WatchdogEngaged, "should engage at 91");
            d.Cpu = 84; svc.Poll();
            Assert(d.FullSpeed, "hysteresis: should stay on at 84");
            d.Cpu = 79; s = svc.Poll();
            Assert(!d.FullSpeed && !s.WatchdogEngaged, "should release at 79");
        }

        private static void WatchdogRespectsUser()
        {
            var d = new FakeDevice();
            var svc = NewService(d);
            svc.WatchdogTriggerC = 90; svc.WatchdogReleaseC = 80;
            d.Gpu = 95; svc.Poll();
            Assert(d.FullSpeed, "engaged");
            svc.SetFullSpeed(true);
            d.Gpu = 60; svc.Poll();
            Assert(d.FullSpeed, "user wanted max fan, must stay on");
        }

        private static void UserCannotDisableWhileHot()
        {
            var d = new FakeDevice();
            var svc = NewService(d);
            svc.WatchdogTriggerC = 90; svc.WatchdogReleaseC = 80;
            d.Cpu = 96; svc.Poll();
            svc.SetFullSpeed(false);
            Assert(d.FullSpeed, "must stay on while hot");
            d.Cpu = 70; svc.Poll();
            Assert(!d.FullSpeed, "released when cool");
        }

        private static void ShutdownCleanup()
        {
            var d = new FakeDevice { Mode = 1 };
            var svc = NewService(d);
            svc.Detect();
            svc.ApplyCurve(FanCurve.Default());
            d.Cpu = 99; svc.Poll();
            Assert(d.FullSpeed, "engaged");
            svc.Shutdown(true);
            Assert(!d.FullSpeed, "max fan released on exit");
            Assert(d.Mode == 1, "startup mode restored, got " + d.Mode);
        }

        private static void SensorFallback()
        {
            var d = new FakeDevice { GameZoneSensorsBroken = true, Cpu = 61, Gpu = 55 };
            var s = NewService(d).Poll();
            Assert(s.CpuTemp == 61 && s.GpuTemp == 55, "temps " + s.CpuTemp + "/" + s.GpuTemp);
            Assert(s.Fan1Rpm == 2400 && s.Fan2Rpm == 2600, "fans " + s.Fan1Rpm + "/" + s.Fan2Rpm);
            Assert(s.Error == null, "unexpected error: " + s.Error);
        }

        private static void SleepingGpu()
        {
            var d = new FakeDevice { DgpuAsleep = true, Cpu = 60 };
            var svc = NewService(d);
            var s = svc.Poll();
            Assert(s.GpuTemp == 0 && s.Error == null, "gpu " + s.GpuTemp + " err " + s.Error);
            Assert(!s.HottestTemp.HasValue || s.HottestTemp.Value == 60, "hottest should be the CPU");
            Assert(!d.FullSpeed, "must not trigger");
        }

        private static void SourceStopsWorking()
        {
            var d = new FakeDevice { Cpu = 70 };
            var svc = NewService(d);
            Assert(svc.Poll().CpuTemp == 70, "first read");
            d.GameZoneSensorsBroken = true;
            d.Cpu = 72;
            var s = svc.Poll();
            Assert(s.CpuTemp == 72, "should switch to the fallback source, got " + s.CpuTemp);
        }

        private static void WatchdogWithFallback()
        {
            var d = new FakeDevice { GameZoneSensorsBroken = true, Cpu = 97 };
            var svc = NewService(d);
            svc.Poll();
            Assert(d.FullSpeed, "watchdog must engage using fallback sensors");
        }

        private static void ImplausibleTemps()
        {
            var d = new FakeDevice { Cpu = 0, Gpu = 255 };
            var svc = NewService(d);
            svc.Poll();
            Assert(!d.FullSpeed && d.SetFullSpeedCalls == 0, "should ignore 0 and 255");
        }
    }
}
