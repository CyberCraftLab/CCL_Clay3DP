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
using System.Linq;
using System.Reflection;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.Settings;
using Newtonsoft.Json;
using Xunit;

namespace CCL_Clay3DP.Tests
{
    public class SettingsTests : IDisposable
    {
        private readonly string _folder = Path.Combine(
            Path.GetTempPath(), "ccl_clay3dp_tests_" + Guid.NewGuid().ToString("N"));
        private string SettingsFile => Path.Combine(_folder, "settings.json");

        // SettingsManager is pointed at a temporary folder, so the tests never
        // touch the settings of whoever runs them.
        public SettingsTests()
        {
            Directory.CreateDirectory(_folder);
            Redirect("ConfigDir", _folder);
            Redirect("ConfigFile", SettingsFile);
            Redirect("LegacyConfigDir", Path.Combine(_folder, "old"));
            Redirect("LegacyConfigFile", Path.Combine(_folder, "old", "settings.json"));
        }

        public void Dispose() => Directory.Delete(_folder, true);

        private static void Redirect(string field, string path)
        {
            var info = typeof(SettingsManager).GetField(
                field, BindingFlags.NonPublic | BindingFlags.Static);
            info.SetValue(null, path);
            if ((string)info.GetValue(null) != path)
                throw new InvalidOperationException($"{field} was not redirected");
        }

        [Fact]
        public void DefaultSettingsCanBeSliced()
        {
            var settings = new PipelineSettings();
            Assert.False(PipelineSettings.LayerExceedsBead(
                settings.Helix.LayerHeight, settings.Clay.BeadDiameter));
        }

        [Theory]
        [InlineData(2.0, 3.0, false)]
        [InlineData(1.5, 1.5, false)]
        [InlineData(1.6, 1.5, true)]
        public void LayerMayBeAsHighAsTheBead(double layer, double bead, bool tooHigh) =>
            Assert.Equal(tooHigh, PipelineSettings.LayerExceedsBead(layer, bead));

        [Fact]
        public void EverySettingSurvivesSaveAndLoad()
        {
            var settings = new PipelineSettings();
            int changed = ChangeEveryValue(settings);
            Assert.True(changed > 20, $"only {changed} values were changed");

            SettingsManager.Save(settings);
            Assert.Equal(Json(settings), Json(SettingsManager.Load()));
            Assert.Null(SettingsManager.LoadProblem);
            Assert.NotEqual(Json(new PipelineSettings()), Json(settings));
        }

        [Fact]
        public void FreshInstallUsesDefaults()
        {
            Assert.False(SettingsManager.HasSavedSettings);
            Assert.Equal(Json(new PipelineSettings()), Json(SettingsManager.Load()));
            Assert.Null(SettingsManager.LoadProblem);
        }

        [Theory]
        [InlineData("{ broken")]
        [InlineData("")]
        public void UnreadableSettingsAreKept(string content)
        {
            File.WriteAllText(SettingsFile, content);

            var settings = SettingsManager.Load();
            Assert.NotNull(SettingsManager.LoadProblem);
            Assert.Equal(content, File.ReadAllText(SettingsFile));

            SettingsManager.Save(settings);
            Assert.Null(SettingsManager.LoadProblem);
            string kept = Assert.Single(Directory.GetFiles(_folder, "settings.unreadable-*.json"));
            Assert.Equal(content, File.ReadAllText(kept));
        }

        // Files from before v1.2.0-alpha hold the volume's edges, not its size.
        [Fact]
        public void OldBuildVolumeIsConvertedOnceAndThenEditable()
        {
            File.WriteAllText(SettingsFile,
                @"{""BuildVolume"":{""XMin"":-150,""XMax"":150,""YMin"":-100,""YMax"":100,""Height"":500}}");

            var settings = SettingsManager.Load();
            Assert.Equal(300, settings.BuildVolume.Width);
            Assert.Equal(200, settings.BuildVolume.Depth);
            Assert.Equal(500, settings.BuildVolume.Height);

            settings.BuildVolume.Width = 350;
            SettingsManager.Save(settings);
            Assert.Equal(350, SettingsManager.Load().BuildVolume.Width);
        }

        [Fact]
        public void ChangingACopyLeavesTheOriginalAlone()
        {
            var settings = new PipelineSettings();
            string before = Json(settings);
            ChangeEveryValue(SettingsManager.Copy(settings));
            Assert.Equal(before, Json(settings));
        }

        [Fact]
        public void EveryPresetNameHasValues()
        {
            foreach (string name in ClayPresets.Names.Where(n => n != "Custom"))
            {
                Assert.Equal(name, ClayPresets.Get(name).PresetName);
                Assert.True(ClayPresets.Get(name).BeadDiameter > 0, name);
            }
        }

        private static string Json(object value) => JsonConvert.SerializeObject(value);

        // Covers settings added later without touching this test.
        private static int ChangeEveryValue(object group)
        {
            int changed = 0;
            foreach (var p in group.GetType().GetProperties(
                BindingFlags.Public | BindingFlags.Instance))
            {
                object value = p.GetValue(group);
                if (p.PropertyType.Namespace == typeof(PipelineSettings).Namespace
                    && p.PropertyType.IsClass)
                {
                    changed += ChangeEveryValue(value);
                    continue;
                }
                if (!p.CanWrite) continue;

                if (value is double d) p.SetValue(group, d + 1.25);
                else if (value is int i) p.SetValue(group, i + 1);
                else if (value is bool b) p.SetValue(group, !b);
                else if (value is string s) p.SetValue(group, s + " it's \"ü\" \\ {x}");
                else throw new NotSupportedException(
                    $"{group.GetType().Name}.{p.Name}: teach this test about {p.PropertyType}");
                changed++;
            }
            return changed;
        }
    }
}
