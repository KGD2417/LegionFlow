using System; using System.Collections.Generic; using LegionFanController.Core;
namespace LegionFanController.Preview {
  // Simulated laptop for UI previews only (compiled with /define:PREVIEW, never in the real app).
  internal sealed class PreviewDevice : ILegionDevice {
    int mode = 255; bool full; byte[] table = new FanCurve(new[]{1,2,3,4,5,9,10,10,10,10}).ToBytes(); readonly Random r = new Random();
    public int GetCpuTemperature() { return 66 + r.Next(3); }
    public int GetGpuTemperature() { return 48; }
    public int GetFan1Speed() { return 4100 + r.Next(60); }
    public int GetFan2Speed() { return 3900 + r.Next(60); }
    public int GetFanMaxSpeed() { return 6100; }
    public bool IsSupportSmartFan() { return true; }
    public int GetSmartFanMode() { return mode; }
    public void SetSmartFanMode(int m) { mode = m; }
    public bool GetFullSpeed() { return full; }
    public bool SetFullSpeed(bool e) { full = e; return true; }
    public byte[] GetFanTable(byte f, byte s) { return table; }
    public bool SetFanTable(byte[] t) { table = t; return true; }
    public List<FanTableData> ReadFanTableData() { return new List<FanTableData> { new FanTableData { FanId = 0, SensorId = 3, FanSpeeds = new[]{0,1800,2200,2600,3000,3400,3800,4300,4800,5400}, Temperatures = new[]{40,50,55,60,65,70,75,80,85,90} } }; }
    public int GetCurrentFanSpeed(byte id) { return 4000; }
    public int GetCurrentSensorTemperature(byte id) { return 66; }
  }
}
