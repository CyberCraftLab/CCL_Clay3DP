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
using System.Linq;
using System.Text;
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.UI.Controls;
using Newtonsoft.Json.Linq;
using Rhino;
using Rhino.Geometry;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>
    /// Slices every part in many ways and describes the result in a few
    /// numbers per item, for comparing with toolpaths.txt. The numbers are sums
    /// over all points, so moving a single point changes them.
    /// </summary>
    internal static class ToolpathTests
    {
        private class Case
        {
            public string Part, Name;
            public Action<PipelineSettings> Change;
            public bool PreviewClay, FlipBracing;
        }

        private const int GroupCount = 5;

        public static readonly string[] Groups =
            Enumerable.Range(1, GroupCount).Select(i => $"toolpaths {i}").ToArray();

        private static readonly string[] Channels = { "Clay", "Robot", "Both" };

        private static IEnumerable<Case> Cases()
        {
            foreach (string part in new[] { "cylinder", "box", "vase", "sphere mesh", "L-shape", "box mesh" })
            {
                yield return new Case { Part = part, Name = "spiral", PreviewClay = part == "box" };
                yield return new Case
                {
                    Part = part, Name = "layer", PreviewClay = true,
                    Change = s => s.Helix.SpiralSlice = false,
                };
            }
            yield return new Case
            {
                Part = "vase", Name = "spiral, shrinkage, clockwise",
                Change = s =>
                {
                    s.Clay.EnableShrinkageCompensation = true;
                    s.Clay.ShrinkagePercent = 12;
                    s.Helix.DirectionCCW = false;
                },
            };
            // Rounding puts its lowest point a hair below the build plate.
            yield return new Case
            {
                Part = "vase", Name = "spiral, base, shrinkage, clockwise",
                Change = s =>
                {
                    s.Base.EnableBase = true;
                    s.Base.LayerCount = 3;
                    s.Clay.EnableShrinkageCompensation = true;
                    s.Clay.ShrinkagePercent = 12;
                    s.Helix.DirectionCCW = false;
                },
            };
            yield return new Case
            {
                Part = "sphere mesh", Name = "spiral, base",
                Change = s => s.Base.EnableBase = true,
            };
            yield return new Case
            {
                Part = "L-shape", Name = "layer, base",
                Change = s =>
                {
                    s.Helix.SpiralSlice = false;
                    s.Base.EnableBase = true;
                    s.Base.LayerCount = 4;
                },
            };
            yield return new Case
            {
                Part = "box", Name = "spiral, start angle, height offsets, dense frames",
                Change = s =>
                {
                    s.Helix.StartAngle = 70;
                    s.Height.HeightOffsetBottom = 3;
                    s.Height.HeightOffsetTop = 4;
                    s.Helix.FrameSpacingMm = 2.5;
                },
            };
            yield return new Case
            {
                Part = "cylinder", Name = "spiral, 0.4 mm layers, follows the surface",
                Change = s =>
                {
                    s.Helix.LayerHeight = 0.4;
                    s.Helix.SpiralFollowsCurveNormal = true;
                },
            };
            foreach (string part in new[] { "L-shape", "cylinder" })
                foreach (bool wave in new[] { false, true })
                    foreach (bool flip in new[] { false, true })
                        yield return new Case
                        {
                            Part = part,
                            Name = $"layer, {(wave ? "wave" : "zigzag")} bracing{(flip ? ", flipped" : "")}",
                            FlipBracing = flip,
                            Change = s =>
                            {
                                s.Helix.SpiralSlice = false;
                                s.Helix.OuterWallBracing = true;
                                s.Helix.SinusoidalBracing = wave;
                                s.Base.EnableBase = wave;
                            },
                        };
        }

        public static string Run(string group, Check check)
        {
            int number = Array.IndexOf(Groups, group);
            var doc = RhinoDoc.CreateHeadless(null);
            RhinoDoc.ActiveDoc = doc;

            var text = new StringBuilder();
            foreach (var c in Cases().Where((_, i) => i % GroupCount == number))
            {
                string title = $"{c.Part}: {c.Name}";
                foreach (var old in doc.Objects.ToList()) doc.Objects.Delete(old, true);
                var settings = new PipelineSettings();
                c.Change?.Invoke(settings);

                using (var panel = new TestPanel { Settings = settings, FlipBracing = c.FlipBracing })
                {
                    check.True($"{title}: sliced", panel.Slice(Parts.Add(doc, c.Part)));
                    if (panel.Result == null) continue;

                    text.Append($"[{title}]\n");
                    Describe(text, panel.Result);
                    for (int i = 0; i < Channels.Length; i++)
                    {
                        panel.Get<CciSegmented>("_analysisChannel").SetSelectedQuiet(i);
                        panel.Analyze();
                        Line(text, $"analysis {Channels[i]}", DescribeMeshes(doc, "3DP::Heatmap", true));
                    }
                    check.True($"{title}: sent", panel.Send());
                    check.Equal($"{title}: messages", "", string.Join(", ", panel.Messages));
                    if (panel.SentFrames != null) DescribeSent(text, panel.SentFrames);
                    if (c.PreviewClay)
                    {
                        panel.PreviewClay();
                        check.Contains($"{title}: clay preview", "Clay model preview:", panel.LastStatus);
                        check.True($"{title}: no failed clay meshes", !panel.LastStatus.Contains("failed"));
                    }
                    DescribeLayers(text, doc);
                }
            }
            return text.ToString();
        }

        private static void Line(StringBuilder text, string item, string value) =>
            text.Append($"{item}: {value}\n");

        private static void Describe(StringBuilder text, SpiralResult r)
        {
            Line(text, "layers", r.LayerCount.ToString());
            Line(text, "toolpath points", Sums(r.ToolpathPoints));
            foreach (var (name, frames) in new[]
                { ("frames", r.Frames), ("skirt frames", r.SkirtFrames), ("base frames", r.BaseFrames) })
            {
                Line(text, name, Sums(frames.Select(f => f.Origin)));
                Line(text, name + " directions",
                    Sums(frames.SelectMany(f => new[] { new Point3d(f.XAxis), new Point3d(f.YAxis) })));
            }
            Line(text, "contours", Sums(r.Contours.SelectMany(Samples)));
            Line(text, "base contours", Sums(r.BaseContourCurves.SelectMany(Samples)));
            Line(text, "infill", Sums(r.InfillCurves.SelectMany(Samples)));
        }

        // What RoboDK reads: the settings as they are, the points as sums.
        private static void DescribeSent(StringBuilder text, string json)
        {
            var sent = JObject.Parse(json);
            foreach (var p in sent.Properties().Where(p => p.Name != "points"))
                Line(text, $"sent {p.Name}", ((JValue)p.Value).ToString(CultureInfo.InvariantCulture));
            var points = sent["points"].Select(p => p.Select(v => (double)v).ToArray()).ToList();
            Line(text, "sent positions", Sums(points.Select(p => new Point3d(p[0], p[1], p[2]))));
            Line(text, "sent directions", Sums(points.Select(p => new Point3d(p[3], p[4], p[5]))));
        }

        private static void DescribeLayers(StringBuilder text, RhinoDoc doc)
        {
            foreach (var layer in doc.Layers.Where(l => !l.IsDeleted && l.FullPath.StartsWith("3DP::"))
                .OrderBy(l => l.FullPath, StringComparer.Ordinal))
            {
                if (layer.FullPath == "3DP::Heatmap") continue; // described after each analysis
                string name = $"layer {layer.FullPath.Substring(5)}";
                var geometry = doc.Objects.Where(o => o.Attributes.LayerIndex == layer.Index)
                    .Select(o => o.Geometry).ToList();
                if (geometry.Count == 0) continue; // left over from an earlier part
                var curves = geometry.OfType<Curve>().ToList();
                var points = geometry.OfType<Point>().ToList();
                Line(text, name, $"{geometry.Count} objects");
                if (curves.Count > 0) Line(text, name + " curves", Sums(curves.SelectMany(Samples)));
                if (points.Count > 0) Line(text, name + " points", Sums(points.Select(p => p.Location)));
                if (geometry.Any(g => g is Mesh))
                    Line(text, name + " meshes", DescribeMeshes(doc, layer.FullPath, false));
            }
        }

        // Independent of the order of the meshes: they are built in parallel.
        private static string DescribeMeshes(RhinoDoc doc, string layer, bool colors)
        {
            var meshes = doc.Objects.Where(o => doc.Layers[o.Attributes.LayerIndex].FullPath == layer)
                .Select(o => o.Geometry).OfType<Mesh>().ToList();
            var vertices = new Vector3d();
            long red = 0, green = 0, blue = 0;
            foreach (var mesh in meshes)
            {
                foreach (var v in mesh.Vertices) vertices += new Vector3d(v.X, v.Y, v.Z);
                foreach (var c in mesh.VertexColors) { red += c.R; green += c.G; blue += c.B; }
            }
            return $"{meshes.Count} meshes {meshes.Sum(m => m.Vertices.Count)} vertices " +
                $"{meshes.Sum(m => m.Faces.Count)} faces sum {Text(vertices.X, vertices.Y, vertices.Z)}" +
                (colors ? $" colors {red} {green} {blue}" : "");
        }

        private static IEnumerable<Point3d> Samples(Curve curve)
        {
            if (curve.TryGetPolyline(out var polyline)) return polyline;
            return curve.ToNurbsCurve().Points.Select(p => p.Location);
        }

        /// <summary>Number of points, their sum, a sum that depends on their
        /// order, and the length of the path through them.</summary>
        private static string Sums(IEnumerable<Point3d> points)
        {
            var all = points.ToList();
            Vector3d sum = new Vector3d(), ordered = new Vector3d();
            double length = 0;
            for (int i = 0; i < all.Count; i++)
            {
                sum += (Vector3d)all[i];
                ordered += (Vector3d)all[i] * ((i + 1.0) / all.Count);
                if (i > 0) length += all[i].DistanceTo(all[i - 1]);
            }
            return $"{all.Count} sum {Text(sum.X, sum.Y, sum.Z)} " +
                $"ordered {Text(ordered.X, ordered.Y, ordered.Z)} length {Text(length)}";
        }

        private static string Text(params double[] values) =>
            string.Join(" ", values.Select(v =>
                (Math.Round(v, 4) + 0.0).ToString("0.0000", CultureInfo.InvariantCulture)));
    }
}
