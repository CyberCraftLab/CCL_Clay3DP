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
using CCL_Clay3DP.Analysis;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.RoboDK;
using CCL_Clay3DP.Settings;
using CCL_Clay3DP.UI.Controls;
using Eto.Forms;
using Rhino;
using Rhino.Geometry;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>What the panel and the Settings window do, above all: never
    /// send a toolpath that does not match the part and the settings.</summary>
    internal static class WorkflowTests
    {
        private const int Porcelain = 0, Earthenware = 2; // preset chips
        private const int Spiral = 0, Layer = 1;          // mode switch

        public static readonly string[] Groups = { "send and run all", "panel and settings" };

        private static Check _check;
        private static RhinoDoc _doc;
        private static string _settingsFile;

        public static void Run(string group, Check check, string folder)
        {
            _check = check;
            _doc = RhinoDoc.CreateHeadless(null);
            RhinoDoc.ActiveDoc = _doc;
            _settingsFile = Path.Combine(folder, "settings.json");

            if (group == Groups[0])
            {
                SendOnlyWhatMatches();
                RoboDKsAnswer();
                BuildVolumeLimits();
                EditedPart();
                RunAllOnlySendsThePickedPart();
                Summary();
            }
            else
            {
                StartUp();
                ModeAndPreset();
                OwnClayValues();
                NothingChangesWhileSlicing();
                SettingsThatCannotBeSaved();
                SettingsWindow();
            }
        }

        // ---- send and run all ---------------------------------------------

        private static TestPanel Sliced(string part)
        {
            var panel = new TestPanel { Settings = new PipelineSettings() };
            _check.True($"{part}: sliced", panel.Slice(Parts.Add(_doc, part)));
            return panel;
        }

        private static void SendOnlyWhatMatches()
        {
            using (var panel = Sliced("box"))
            {
                _check.True("just sliced: sent", panel.Send());
                _check.True("second time: sent", panel.Send());

                var robot = panel.Settings.Robot;
                robot.FeedRate = 44;
                robot.SpindleSpeed = 55;
                robot.NozzleTool = "T12";
                _check.True("speeds and nozzle don't change the toolpath: sent", panel.Send());
                _check.Contains("new print speed is sent", "\"feed_rate\":44.0", panel.SentFrames);

                panel.Settings.Helix.SpiralSlice = false;
                _check.True("other mode: not sent", !panel.Send());
                _check.Equal("other mode: told",
                    "Send blocked — toolpath out of date", panel.Messages.LastOrDefault());
                panel.Settings.Helix.SpiralSlice = true;
                _check.True("back to the sliced mode: sent", panel.Send());

                panel.Settings.Helix.LayerHeight = 9;
                _check.True("layer above bead: not sliced", !panel.Slice(panel.SlicedPart));
                _check.True("layer above bead: not sent", !panel.Send());
                panel.Settings.Helix.LayerHeight = 2;
                _check.True("repaired and sliced: sent", panel.Slice(panel.SlicedPart) && panel.Send());

                panel.Settings.Base.EnableBase = true;
                _check.True("base turned on: not sent", !panel.Send());
            }
            using (var panel = new TestPanel())
                _check.True("nothing sliced: not sent", !panel.Send());

            using (var panel = new TestPanel())
            {
                panel.Settings.BuildVolume.Height = 20;
                _check.True("part too tall: not ready to send", !panel.Slice(Parts.Add(_doc, "box")));
                _check.True("part too tall: not sent", !panel.Send());
                _check.Equal("part too tall: told",
                    "Send blocked — toolpath out of bounds", panel.Messages.LastOrDefault());
            }
        }

        private static void RoboDKsAnswer()
        {
            using (var panel = Sliced("box"))
            {
                CciRailNode.NodeState Step3() => panel.Get<CciRailNode>("_node3").State;
                var ready = SendResult.FromLog(0, "RESULT ready");
                var incomplete = SendResult.FromLog(0, "RESULT incomplete");

                panel.Send();
                _check.Contains("sent: says", "RoboDK is building the program", panel.LastStatus);
                _check.True("sent: step 3 not done yet", Step3() != CciRailNode.NodeState.Done);
                panel.Answer(ready);
                _check.Equal("ready: says", "RoboDK: the program is ready", panel.LastStatus);
                _check.Equal("ready: step 3", CciRailNode.NodeState.Done, Step3());
                _check.Equal("ready: messages", 0, panel.Messages.Count);

                panel.Send();
                _check.True("sent again: step 3 not done yet", Step3() != CciRailNode.NodeState.Done);
                panel.Answer(incomplete);
                _check.Contains("incomplete: says", "Don't print it", panel.LastStatus);
                _check.True("incomplete: step 3 not done", Step3() != CciRailNode.NodeState.Done);
                _check.Equal("incomplete: messages", 1, panel.Messages.Count);

                panel.Send();
                var first = panel.Answer;
                panel.Send();
                first(ready);
                _check.True("answer to an earlier send: ignored", Step3() != CciRailNode.NodeState.Done);
            }
        }

        // Rounding must not block a part; anything the robot could notice must.
        private static void BuildVolumeLimits()
        {
            var volume = new BuildVolumeSettings { Width = 400, Depth = 300, Height = 500 };
            var low = new Point3d(-200, -150, 0);
            var high = new Point3d(200, 150, 500);
            bool Blocked(Point3d min, Point3d max) =>
                BuildVolumeCheck.Check(new BoundingBox(min, max), volume).HasOverflow;

            _check.True("exactly full: fits", !Blocked(low, high));
            foreach (var axis in new[] { Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis })
                foreach (var (beyond, blocked) in new[] { (1e-18, false), (0.009, false), (0.011, true), (5.0, true) })
                {
                    _check.Equal($"{beyond} mm below the minimum along {axis}: blocked",
                        blocked, Blocked(low - axis * beyond, high));
                    _check.Equal($"{beyond} mm above the maximum along {axis}: blocked",
                        blocked, Blocked(low, high + axis * beyond));
                }
        }

        // Rhino does not report edits in a document without a window, so this
        // starts where the panel has been told about the edit.
        private static void EditedPart()
        {
            using (var panel = Sliced("box"))
            {
                _doc.Objects.Transform(
                    panel.SlicedPart.SourceObjectId, Transform.Scale(Point3d.Origin, 1.5), true);
                panel.Set("_partChangedSinceSlice", true);
                _check.True("edited part: not sent", !panel.Send());
                panel.PartEditSettled();
                _check.Near("edited part: sliced again at its new height",
                    48, panel.SlicedPart.GetBoundingBox().Max.Z, 0.01);
                _check.True("edited part, sliced again: sent", panel.Send());

                _doc.Objects.Delete(panel.SlicedPart.SourceObjectId, true);
                panel.PartEditSettled();
                _check.Contains("deleted part: told", "Source geometry deleted", panel.LastStatus);
            }
        }

        private static void RunAllOnlySendsThePickedPart()
        {
            using (var panel = new TestPanel())
            {
                int Sends(GeometrySelection pick)
                {
                    int before = panel.Sent;
                    panel.Pick = pick;
                    panel.Summary = null;
                    panel.RunAll();
                    return panel.Sent - before;
                }

                _check.Equal("run all: sent", 1, Sends(Parts.Add(_doc, "box")));
                _check.Equal("cancelled pick: sent", 0, Sends(null));
                _check.Equal("cancelled pick: told",
                    "Run all stopped — nothing was sent to RoboDK", panel.LastStatus);

                panel.Settings.Helix.LayerHeight = 9;
                _check.Equal("layer above bead: sent", 0, Sends(Parts.Add(_doc, "box")));
                _check.True("layer above bead: no summary", panel.Summary == null);
                panel.Settings.Helix.LayerHeight = 2;

                panel.Settings.Helix.SpiralSlice = false;
                panel.Settings.Helix.OuterWallBracing = true;
                _check.Equal("bracing on a curved part: sent", 0, Sends(Parts.Add(_doc, "vase")));
                _check.Equal("bracing on a box: sent", 1, Sends(Parts.Add(_doc, "box")));
                panel.BracingDepth = null;
                _check.Equal("bracing depth cancelled: sent", 0, Sends(Parts.Add(_doc, "box")));
                panel.BracingDepth = 7;
                panel.FlipBracing = null;
                _check.Equal("bracing side cancelled: sent", 0, Sends(Parts.Add(_doc, "box")));
                panel.Settings.Helix.SpiralSlice = true;

                panel.Settings.BuildVolume.Height = 20;
                _check.Equal("part too tall: sent", 0, Sends(Parts.Add(_doc, "box")));
                panel.SliceOversized = false;
                _check.Equal("part too tall, not sliced: sent", 0, Sends(Parts.Add(_doc, "box")));
                panel.Settings.BuildVolume.Height = 1000;

                panel.SendSummary = false;
                _check.Equal("summary closed: sent", 0, Sends(Parts.Add(_doc, "box")));
                _check.True("summary closed: it was shown", panel.Summary != null);
                _check.True("summary closed: toolpath can still be sent", panel.Send());
            }
        }

        private static void Summary()
        {
            using (var panel = new TestPanel())
            {
                // Radius 25, 40 high, 2 mm layers: 20 rounds of 157 mm and a skirt.
                panel.Pick = Parts.AddCone(_doc, 25, 40, 0.001);
                panel.RunAll();
                _check.Near("width", 50, panel.Summary.PartSize.X, 0.01);
                _check.Near("height", 40, panel.Summary.PartSize.Z, 0.01);
                _check.Equal("layers", 20, panel.Summary.PartLayers);
                _check.Near("toolpath length", 20 * Math.PI * 50, panel.Summary.ToolpathLengthMm, 200);
                _check.Near("print time", panel.Summary.ToolpathLengthMm / panel.Settings.Robot.FeedRate,
                    panel.Summary.PrintTime.Value.TotalSeconds, 0.01);
                _check.Equal("upright wall: warnings", "", string.Join("|", panel.Summary.Warnings));

                // The default clay, Stoneware, stands up to 20°.
                foreach (var (degrees, tooSteep) in new[]
                    { (15.0, false), (19.9, false), (35.0, true), (-35.0, true) })
                {
                    panel.Pick = Parts.AddCone(_doc, degrees > 0 ? 40 : 15, 40, degrees);
                    panel.RunAll();
                    _check.Equal($"wall at {degrees}°: warnings",
                        tooSteep ? "100% of the surface is steeper than 20°." : "",
                        string.Join("|", panel.Summary.Warnings));
                }

                panel.Settings.Robot.FeedRate = 0;
                panel.Pick = Parts.Add(_doc, "box");
                panel.RunAll();
                _check.True("print speed 0: no time", panel.Summary.PrintTime == null);
                _check.Equal("print speed 0: warnings",
                    "The print speed in Settings is not above 0.",
                    string.Join("|", panel.Summary.Warnings));
            }
        }

        // ---- panel and settings -------------------------------------------

        private static TestPanel OpenWith(Action<PipelineSettings> change = null)
        {
            var settings = new PipelineSettings();
            change?.Invoke(settings);
            SettingsManager.Save(settings);
            return new TestPanel();
        }

        private static void StartUp()
        {
            void Opens(string what, bool ready, string says)
            {
                using (var panel = new TestPanel())
                {
                    _check.Equal($"{what}: ready", ready, panel.Get<CciButton>("_sliceBtn").Enabled);
                    _check.Contains($"{what}: says", says, panel.LastStatus);
                }
            }

            File.Delete(_settingsFile);
            Opens("fresh install", false, "Open Settings to begin");

            SettingsManager.Save(new PipelineSettings());
            Opens("saved settings", true, "Ready");

            SettingsManager.Save(new PipelineSettings { Helix = { LayerHeight = 4 } });
            Opens("layer above bead", false, "Layer height is larger than the bead");

            File.WriteAllText(_settingsFile, "{ broken");
            Opens("damaged settings", false, "could not be read");
            _check.Equal("damaged settings: kept", "{ broken", File.ReadAllText(_settingsFile));
            File.Delete(_settingsFile);
            SettingsManager.Load(); // forget the problem
        }

        private static string Describe(PipelineSettings s) =>
            $"{s.Clay.PresetName}, {(s.Helix.SpiralSlice ? "spiral" : "layer")}";

        private static void Switch(TestPanel panel, string selector, int index) =>
            panel.Get<CciSegmented>(selector).SelectedIndex = index;

        private static void ModeAndPreset()
        {
            using (var panel = OpenWith())
            {
                int objects = _doc.Objects.Count;
                Switch(panel, "_presetChips", Porcelain);
                Switch(panel, "_modeSeg", Layer);
                _check.Equal("switched: saved", "Porcelain, layer", Describe(SettingsManager.Load()));
                _check.Equal("switched, nothing sliced: messages", 0, panel.Messages.Count);
                _check.Equal("switched, nothing sliced: objects", objects, _doc.Objects.Count);
            }
            using (var panel = new TestPanel())
                _check.Equal("reopened", "Porcelain, layer", Describe(panel.Settings));

            using (var panel = OpenWith())
            {
                _check.True("before switching: sent", panel.Slice(Parts.Add(_doc, "box")) && panel.Send());
                Switch(panel, "_modeSeg", Layer);
                _check.True("to layer: sliced again",
                    panel.Result != null && panel.Result.SpiralCurve == null);
                _check.Equal("to layer: told that RoboDK is out of date",
                    "CCL_Clay3DP — RoboDK out of sync", string.Join("|", panel.Messages));
                _check.True("to layer: can be sent", panel.Send());

                Switch(panel, "_presetChips", Earthenware);
                _check.True("new preset: can be sent", panel.Send());

                Switch(panel, "_modeSeg", Spiral);
                _check.True("to spiral: sliced again", panel.Result?.SpiralCurve != null);
                panel.Settings.Helix.OuterWallBracing = true;
                Switch(panel, "_modeSeg", Layer);
                _check.True("to layer with bracing: waits for Slice", panel.Result == null);
                _check.True("to layer with bracing: says",
                    panel.Status.Any(t => t.Contains("click Slice to regenerate")));
            }

            using (var panel = OpenWith(s => s.Helix.LayerHeight = 3))
            {
                _check.True("3 mm layers: sliced", panel.Slice(Parts.Add(_doc, "box")));
                Switch(panel, "_presetChips", Porcelain); // 2 mm bead
                _check.True("preset too thin for the layers: not sent", !panel.Send());
            }
        }

        private static void OwnClayValues()
        {
            using (var panel = OpenWith(s =>
            {
                s.Clay.BeadDiameter = 1.5;
                s.Helix.LayerHeight = 1.5;
                s.Clay.WaterPercent = 10;
            }))
            {
                panel.Yes = false;
                Switch(panel, "_presetChips", Porcelain);
                _check.Equal("own values: asked",
                    "Replace your clay values?", string.Join("|", panel.Messages));
                _check.Near("own values, no: bead", 1.5, SettingsManager.Load().Clay.BeadDiameter, 0);
                _check.Equal("own values, no: chip", 1,
                    panel.Get<CciSegmented>("_presetChips").SelectedIndex);

                panel.Yes = true;
                Switch(panel, "_presetChips", Porcelain);
                _check.Near("own values, yes: bead", 2, SettingsManager.Load().Clay.BeadDiameter, 0);
                _check.Near("own values, yes: water", 10, SettingsManager.Load().Clay.WaterPercent, 0);
            }
        }

        private static void NothingChangesWhileSlicing()
        {
            using (var panel = OpenWith())
            {
                var part = Parts.Add(_doc, "box");
                panel.Set("_slicing", true);
                Switch(panel, "_modeSeg", Layer);
                Switch(panel, "_presetChips", Earthenware);
                _check.Equal("while slicing: settings", "Stoneware, spiral", Describe(panel.Settings));
                _check.Equal("while slicing: saved", "Stoneware, spiral", Describe(SettingsManager.Load()));
                _check.True("while slicing: no second slice", !panel.Slice(part));
                panel.Set("_slicing", false);
                _check.True("afterwards: slices", panel.Slice(part));
            }
        }

        private static void SettingsThatCannotBeSaved()
        {
            using (var panel = OpenWith())
            {
                using (File.Open(_settingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Switch(panel, "_modeSeg", Layer);
                _check.True("file in use: told",
                    panel.Status.Any(t => t.Contains("but it could not be saved")));
            }
        }

        // ---- the Settings window, filled in but not shown -----------------

        private class TestSettingsDialog : SettingsDialog
        {
            public string Import;

            public TestSettingsDialog(PipelineSettings settings) : base(settings) { }
            protected override string AskImportFile() => Import;

            private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

            public T Get<T>(string field) => (T)(
                typeof(SettingsDialog).GetField(field, Private)
                ?? throw new MissingFieldException($"The Settings window no longer has {field}."))
                .GetValue(this);

            public void Call(string name, params object[] args) => (
                typeof(SettingsDialog).GetMethod(name, Private)
                ?? throw new MissingMethodException($"The Settings window no longer has {name}."))
                .Invoke(this, args);

            public string Note(string field) => Get<Label>(field).Text ?? "";
        }

        private static void SettingsWindow()
        {
            var live = new PipelineSettings();
            using (var window = new TestSettingsDialog(live))
            {
                var layer = window.Get<NumericStepper>("_layerHeight");
                var ok = window.Get<Button>("_okButton");
                _check.True("defaults: OK", ok.Enabled);
                layer.Value = 5;
                _check.True("layer above bead: OK blocked", !ok.Enabled);
                _check.Contains("layer above bead: says",
                    "Larger than the bead", window.Note("_layerHeightNote"));
                window.Get<NumericStepper>("_beadDiameter").Value = 6;
                _check.True("larger bead: OK", ok.Enabled);
                _check.Equal("larger bead: says", "", window.Note("_layerHeightNote"));

                window.Get<NumericStepper>("_spindleSpeed").Value = 40;
                _check.Contains("S40: says", "below S50", window.Note("_spindleNote"));
                window.Get<TextBox>("_roboDKExePath").Text = @"C:\missing\RoboDK.exe";
                _check.Equal("missing RoboDK: says", "File not found", window.Note("_roboDKExeNote"));
                _check.True("warnings only: OK", ok.Enabled);

                string file = Path.Combine(Path.GetDirectoryName(_settingsFile), "import.json");
                SettingsManager.SaveTo(new PipelineSettings
                {
                    Clay = { BeadDiameter = 7 },
                    Helix = { LayerHeight = 0.7 },
                }, file);
                window.Import = file;
                window.Call("OnImportClick", null, EventArgs.Empty);
                _check.Near("imported: shown", 0.7, layer.Value, 1e-9);
                _check.Near("imported, not confirmed: panel's bead", 3, live.Clay.BeadDiameter, 0);
                window.Call("SaveValues");
                _check.Near("imported and confirmed: saved bead",
                    7, SettingsManager.Load().Clay.BeadDiameter, 1e-9);
            }
        }
    }
}
