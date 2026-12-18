namespace LegionFanController.Core
{
    /// <summary>Values used by LENOVO_GAMEZONE_DATA.GetSmartFanMode / SetSmartFanMode.</summary>
    public enum PowerMode
    {
        Unknown = 0,
        Quiet = 1,
        Balanced = 2,
        Performance = 3,
        Custom = 255
    }

    public static class PowerModes
    {
        public static PowerMode FromRaw(int raw)
        {
            switch (raw)
            {
                case 1: return PowerMode.Quiet;
                case 2: return PowerMode.Balanced;
                case 3: return PowerMode.Performance;
                case 255: return PowerMode.Custom;
                default: return PowerMode.Unknown;
            }
        }

        public static string Describe(int raw)
        {
            var mode = FromRaw(raw);
            if (mode == PowerMode.Unknown)
                return "Unknown (" + raw + ")";
            return mode.ToString();
        }
    }
}
