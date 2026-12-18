using System.Collections.Generic;

namespace LegionFanController.Core
{
    /// <summary>The hardware operations the controller needs. Implemented by LegionWmi; faked in tests.</summary>
    public interface ILegionDevice
    {
        int GetCpuTemperature();
        int GetGpuTemperature();
        int GetFan1Speed();
        int GetFan2Speed();
        int GetFanMaxSpeed();
        bool IsSupportSmartFan();
        int GetSmartFanMode();
        void SetSmartFanMode(int mode);
        bool GetFullSpeed();
        bool SetFullSpeed(bool enabled);
        byte[] GetFanTable(byte fanId, byte sensorId);
        bool SetFanTable(byte[] table);
        List<FanTableData> ReadFanTableData();
        int GetCurrentFanSpeed(byte fanId);
        int GetCurrentSensorTemperature(byte sensorId);
    }
}
