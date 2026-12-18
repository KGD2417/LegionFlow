using System;
using System.Globalization;
using System.Text;

namespace LegionFanController.Core
{
    /// <summary>
    /// A 10-point fan curve as understood by the Lenovo Legion firmware (LENOVO_FAN_METHOD.Fan_Set_Table).
    /// Each point is a fan "level" from 0 to 10; point i corresponds to the i-th temperature step
    /// reported by LENOVO_FAN_TABLE_DATA.SensorTable_Data.
    /// </summary>
    public sealed class FanCurve
    {
        public const int PointCount = 10;
        public const int MaxLevel = 10;
        public const int TableByteLength = 64;

        /// <summary>Per-point minimum levels enforced by the firmware for Gen 6/7 (matches Legion Toolkit's minimum table).</summary>
        public static readonly int[] MinimumLevels = { 0, 0, 0, 0, 0, 0, 0, 1, 3, 5 };

        /// <summary>The firmware default curve.</summary>
        public static readonly int[] DefaultLevels = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

        private readonly int[] levels;

        public FanCurve(int[] levels)
        {
            if (levels == null || levels.Length != PointCount)
                throw new ArgumentException("A fan curve must have exactly " + PointCount + " points.", "levels");
            this.levels = (int[])levels.Clone();
        }

        public static FanCurve Default()
        {
            return new FanCurve(DefaultLevels);
        }

        public int this[int index]
        {
            get { return levels[index]; }
        }

        public int[] ToArray()
        {
            return (int[])levels.Clone();
        }

        /// <summary>Returns null if the curve is safe to send to the firmware, otherwise a reason.</summary>
        public string Validate()
        {
            for (int i = 0; i < PointCount; i++)
            {
                if (levels[i] < 0 || levels[i] > MaxLevel)
                    return "Point " + (i + 1) + " is outside the range 0-" + MaxLevel + ".";
                if (levels[i] < MinimumLevels[i])
                    return "Point " + (i + 1) + " is below the safe minimum of " + MinimumLevels[i] + ".";
                if (i > 0 && levels[i] < levels[i - 1])
                    return "Point " + (i + 1) + " is lower than point " + i + " (the curve must not go down as temperature rises).";
            }
            return null;
        }

        public bool IsValid
        {
            get { return Validate() == null; }
        }

        /// <summary>Clamps every point into the safe range and makes the curve non-decreasing.</summary>
        public FanCurve Sanitized()
        {
            var result = new int[PointCount];
            int running = 0;
            for (int i = 0; i < PointCount; i++)
            {
                int v = Math.Max(MinimumLevels[i], Math.Min(MaxLevel, levels[i]));
                running = Math.Max(running, v);
                result[i] = running;
            }
            return new FanCurve(result);
        }

        /// <summary>
        /// Serializes to the firmware layout: FSTM(byte)=1, FSID(byte)=0, FSTL(uint32)=0, FSS0..FSS9 (uint16 LE),
        /// zero-padded to 64 bytes.
        /// </summary>
        public byte[] ToBytes()
        {
            var bytes = new byte[TableByteLength];
            bytes[0] = 1; // FSTM
            bytes[1] = 0; // FSID
            // bytes[2..5] FSTL = 0
            for (int i = 0; i < PointCount; i++)
            {
                ushort v = (ushort)levels[i];
                bytes[6 + i * 2] = (byte)(v & 0xFF);
                bytes[7 + i * 2] = (byte)(v >> 8);
            }
            return bytes;
        }

        /// <summary>Parses a table returned by Fan_Get_Table. Returns false if it does not look like a valid curve.</summary>
        public static bool TryParse(byte[] data, out FanCurve curve)
        {
            curve = null;
            if (data == null || data.Length < 6 + PointCount * 2)
                return false;
            var values = new int[PointCount];
            bool anyNonZero = false;
            for (int i = 0; i < PointCount; i++)
            {
                int v = data[6 + i * 2] | (data[7 + i * 2] << 8);
                if (v > MaxLevel)
                    return false;
                if (v != 0)
                    anyNonZero = true;
                values[i] = v;
            }
            if (!anyNonZero)
                return false;
            curve = new FanCurve(values);
            return true;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < PointCount; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(levels[i].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static bool TryDeserialize(string text, out FanCurve curve)
        {
            curve = null;
            if (string.IsNullOrEmpty(text))
                return false;
            var parts = text.Split(',');
            if (parts.Length != PointCount)
                return false;
            var values = new int[PointCount];
            for (int i = 0; i < PointCount; i++)
            {
                int v;
                if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                    return false;
                values[i] = v;
            }
            curve = new FanCurve(values);
            return true;
        }

        public bool SameAs(FanCurve other)
        {
            if (other == null) return false;
            for (int i = 0; i < PointCount; i++)
                if (levels[i] != other.levels[i]) return false;
            return true;
        }

        public override string ToString()
        {
            return "[" + Serialize() + "]";
        }
    }
}
