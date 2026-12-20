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
using System.IO;
using System.Reflection;
using CCL_Clay3DP.Settings;

namespace CCL_Clay3DP.Tests
{
    /// <summary>Points SettingsManager at another folder, so tests never touch
    /// the settings of whoever runs them. Also used by RhinoTests.</summary>
    internal static class SettingsFolder
    {
        public static void Redirect(string folder)
        {
            Set("ConfigDir", folder);
            Set("ConfigFile", Path.Combine(folder, "settings.json"));
            Set("LegacyConfigDir", Path.Combine(folder, "old"));
            Set("LegacyConfigFile", Path.Combine(folder, "old", "settings.json"));
        }

        private static void Set(string field, string path)
        {
            var info = typeof(SettingsManager).GetField(
                field, BindingFlags.NonPublic | BindingFlags.Static);
            info.SetValue(null, path);
            if ((string)info.GetValue(null) != path)
                throw new InvalidOperationException($"{field} was not redirected");
        }
    }
}
