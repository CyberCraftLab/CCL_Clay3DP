// Copyright 2026 CyberCraft Lab, OTH Regensburg, Prof. Christophe Barlieb
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>The saved toolpaths that every run is compared with.</summary>
    internal static class Reference
    {
        /// <summary>In mm. Below what the robot can do, above rounding.</summary>
        private const double Tolerance = 0.01;

        public const string Header =
            "# What RhinoTests sliced when this file was saved. Not edited by hand:\n" +
            "# dotnet run --accept (in RhinoTests) writes it anew.\n" +
            "# Sums are over all points: plain, weighted by order, and the path length.\n";

        public static readonly string File = Path.Combine(SourceFolder(), "toolpaths.txt");

        private static string SourceFolder([CallerFilePath] string path = null) =>
            Path.GetDirectoryName(path);

        /// <summary>Compares part by part and line by line; numbers may differ
        /// by rounding, everything else must be the same.</summary>
        public static List<string> Compare(string expected, string actual)
        {
            var changes = new List<string>();
            var before = Parts(expected);
            var now = Parts(actual);
            foreach (string part in before.Keys.Union(now.Keys))
            {
                if (!before.ContainsKey(part)) { changes.Add($"    {part}: not in the reference"); continue; }
                if (!now.ContainsKey(part)) { changes.Add($"    {part}: no longer checked"); continue; }
                foreach (string item in before[part].Keys.Union(now[part].Keys))
                {
                    before[part].TryGetValue(item, out string a);
                    now[part].TryGetValue(item, out string b);
                    if (a == null || b == null || !Same(a, b))
                        changes.Add($"    {part}, {item}:\n      was {a ?? "missing"}\n      now {b ?? "missing"}");
                }
            }
            return changes;
        }

        private static Dictionary<string, Dictionary<string, string>> Parts(string text)
        {
            var parts = new Dictionary<string, Dictionary<string, string>>();
            Dictionary<string, string> current = null;
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] == '[')
                {
                    parts.Add(line.Trim('[', ']'), current = new Dictionary<string, string>());
                    continue;
                }
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                current.Add(line.Substring(0, colon), line.Substring(colon + 2));
            }
            return parts;
        }

        private static bool Same(string a, string b)
        {
            string[] x = a.Split(' '), y = b.Split(' ');
            return x.Length == y.Length && x.Zip(y, SameWord).All(same => same);
        }

        private static bool SameWord(string a, string b) =>
            a == b
            || (a.Contains(".") && b.Contains(".")
                && double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
                && Math.Abs(x - y) <= Tolerance);
    }
}
