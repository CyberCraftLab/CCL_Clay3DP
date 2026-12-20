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

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>Collects what was checked in one group and what was wrong.</summary>
    internal class Check
    {
        private int _count;
        private readonly List<string> _failures = new List<string>();

        public bool Failed => _failures.Count > 0;

        public void Equal<T>(string what, T expected, T actual)
        {
            _count++;
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                _failures.Add($"    {what}: expected {expected}, got {actual}");
        }

        public void Near(string what, double expected, double actual, double tolerance)
        {
            _count++;
            if (!(Math.Abs(expected - actual) <= tolerance))
                _failures.Add($"    {what}: expected {expected} ±{tolerance}, got {actual}");
        }

        public void True(string what, bool ok) => Equal(what, true, ok);

        public void Contains(string what, string part, string text)
        {
            _count++;
            if (text == null || !text.Contains(part))
                _failures.Add($"    {what}: expected \"{part}\" in \"{text}\"");
        }

        public void Fail(Exception ex) => _failures.Add("    " + ex);

        public string Report() =>
            $"{_count} checks" + (Failed ? "\n" + string.Join("\n", _failures) : "");
    }
}
