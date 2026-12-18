using System;
using System.Collections.Generic;

namespace LegionFanController.Core
{
    /// <summary>
    /// Reads one metric (or a pair, such as both fans) from whichever of several firmware sources works on this BIOS.
    /// Different Legion generations answer different WMI calls; the first source that gives sane values is kept.
    /// Sources that only return zeros (e.g. a sleeping dGPU) are used as a fallback and re-checked periodically.
    /// </summary>
    public sealed class SensorReader
    {
        public sealed class Source
        {
            public string Name { get; private set; }
            public Func<int[]> Read { get; private set; }
            public Source(string name, Func<int[]> read) { Name = name; Read = read; }
        }

        private const int RediscoverMs = 30000;

        private readonly string metric;
        private readonly Source[] sources;
        private readonly int min, max;
        private readonly Func<int> clock;
        private readonly HashSet<string> logged = new HashSet<string>();

        private int active = -1;
        private bool activeIsZeroFallback;
        private int nextDiscovery = int.MinValue;
        private bool discoveryPending = true;
        private string lastError = "not read yet";

        public SensorReader(string metric, int min, int max, Func<int> clock, params Source[] sources)
        {
            this.metric = metric;
            this.min = min;
            this.max = max;
            this.clock = clock;
            this.sources = sources;
        }

        public string ActiveSource
        {
            get { return active >= 0 ? sources[active].Name : null; }
        }

        /// <summary>Returns the values, or null (and adds a message to errors) if no source works.</summary>
        public int[] Read(List<string> errors)
        {
            bool due = discoveryPending || unchecked(clock() - nextDiscovery) >= 0;

            if (active >= 0 && !(activeIsZeroFallback && due))
            {
                string problem;
                int[] v = TryRead(sources[active], out problem);
                if (v != null) return v;
                LogOnce(metric + ": source " + sources[active].Name + " stopped working: " + problem);
                active = -1;
                due = true;
            }

            if (!due)
            {
                errors.Add(metric + ": " + lastError);
                return null;
            }

            // Discovery
            int zeroIndex = -1;
            int[] zeroValues = null;
            string lastProblem = "no sources";
            for (int i = 0; i < sources.Length; i++)
            {
                string problem;
                int[] v = TryRead(sources[i], out problem);
                if (v == null)
                {
                    lastProblem = sources[i].Name + ": " + problem;
                    LogOnce(metric + ": " + lastProblem);
                    continue;
                }
                if (AllZero(v))
                {
                    if (zeroIndex < 0) { zeroIndex = i; zeroValues = v; }
                    continue;
                }
                Select(i, false);
                return v;
            }

            discoveryPending = false;
            nextDiscovery = unchecked(clock() + RediscoverMs);
            if (zeroIndex >= 0)
            {
                Select(zeroIndex, true);
                return zeroValues;
            }
            active = -1;
            lastError = lastProblem;
            errors.Add(metric + ": " + lastProblem);
            return null;
        }

        private void Select(int index, bool zeroFallback)
        {
            if (index != active)
                Log.Info(metric + ": using " + sources[index].Name + (zeroFallback ? " (currently reads 0)" : "") + ".");
            active = index;
            activeIsZeroFallback = zeroFallback;
            if (!zeroFallback) discoveryPending = false;
            if (zeroFallback) nextDiscovery = unchecked(clock() + RediscoverMs);
        }

        private int[] TryRead(Source s, out string problem)
        {
            problem = null;
            try
            {
                int[] v = s.Read();
                if (v == null || v.Length == 0) { problem = "no value"; return null; }
                foreach (int x in v)
                {
                    if (x < min || x > max) { problem = "implausible value " + x; return null; }
                }
                return v;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
                return null;
            }
        }

        private static bool AllZero(int[] v)
        {
            foreach (int x in v) if (x != 0) return false;
            return true;
        }

        private void LogOnce(string text)
        {
            if (logged.Add(text)) Log.Warn(text);
        }
    }
}
