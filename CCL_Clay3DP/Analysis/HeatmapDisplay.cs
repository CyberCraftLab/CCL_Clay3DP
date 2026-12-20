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
using System.Drawing;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using CCL_Clay3DP.Baking;
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.Analysis
{
    /// <summary>What the heatmap found.</summary>
    public class HeatmapResult
    {
        /// <summary>Share (0-1) of the printed surface steeper than the
        /// clay's max overhang.</summary>
        public double TooSteep { get; set; }

        public string DescribeTooSteep(double maxOverhangDeg)
        {
            string share = TooSteep < 0.01 ? "Less than 1%" : $"{TooSteep * 100:0}%";
            return $"{share} of the surface is steeper than {maxOverhangDeg:0.#}°.";
        }
    }

    /// <summary>Printability heatmap baked onto the sliced geometry.</summary>
    public static class HeatmapDisplay
    {
        // Every 10th toolpath point is enough to score a vertex by its
        // nearest point, and keeps the search fast on long spirals.
        private const int NearestPointStride = 10;

        /// <summary>
        /// Color the sliced geometry's mesh by printability, red (risky) to
        /// green (safe), and bake it on the heatmap layer.
        ///   Clay     - overhang of the surface itself at each vertex.
        ///   Robot    - wrist velocity at the toolpath point nearest the vertex.
        ///   Combined - the worse of the two.
        /// Returns null when the geometry can't be meshed.
        /// </summary>
        public static HeatmapResult Show(
            RhinoDoc doc,
            AnalysisChannel channel,
            GeometrySelection geometry,
            SpiralResult toolpath,
            ClayMaterialSettings clay,
            RobotSettings robot,
            HeightParameters height)
        {
            GeneratedLayers.ClearObjects(doc, GeneratedLayers.Heatmap);

            Mesh mesh = CreateMesh(geometry);
            if (mesh == null) return null;

            mesh.Normals.ComputeNormals();
            mesh.VertexColors.Clear();
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                double score = 1.0;
                if (channel != AnalysisChannel.Robot)
                    score = ScoreVertexOverhang(mesh.Normals[i], clay.MaxOverhangAngle);
                if (channel != AnalysisChannel.Clay)
                    score = Math.Min(score, ScoreNearestToolpathPoint(
                        mesh.Vertices[i], toolpath.ToolpathPoints, toolpath.Frames, robot));
                mesh.VertexColors.Add(ScoreToColor(score));
            }

            var attrs = new ObjectAttributes
            {
                LayerIndex = GeneratedLayers.Ensure(
                    doc, GeneratedLayers.Heatmap, Color.FromArgb(255, 200, 0)),
                Name = $"Heatmap ({channel})",
                ColorSource = ObjectColorSource.ColorFromObject,
            };
            doc.Objects.AddMesh(mesh, attrs);
            doc.Views.Redraw();

            return new HeatmapResult
            {
                TooSteep = ShareTooSteep(mesh, clay.MaxOverhangAngle, height),
            };
        }

        // Surface at the very bottom and top is left out: the bottom lies on
        // the plate, and a closed top is not printed.
        private static double ShareTooSteep(
            Mesh mesh, double maxOverhangDeg, HeightParameters height)
        {
            const double tolerance = 0.01;
            var box = mesh.GetBoundingBox(true);
            double bottom = box.Min.Z + height.HeightOffsetBottom + tolerance;
            double top = box.Max.Z - height.HeightOffsetTop - tolerance;

            double total = 0, steep = 0;
            foreach (var face in mesh.Faces)
            {
                Point3d a = mesh.Vertices[face.A], b = mesh.Vertices[face.B],
                        c = mesh.Vertices[face.C], d = mesh.Vertices[face.D];
                if (Math.Max(Math.Max(a.Z, b.Z), Math.Max(c.Z, d.Z)) < bottom) continue;
                if (Math.Min(Math.Min(a.Z, b.Z), Math.Min(c.Z, d.Z)) > top) continue;

                // Works for triangles too, where D repeats C.
                var normal = Vector3d.CrossProduct(c - a, d - b);
                double area = normal.Length / 2;
                if (!normal.Unitize()) continue;
                total += area;
                // 1 degree of margin: flat mesh facets are off by about that
                // much on curved walls close to the limit.
                if (OverhangDegrees(normal) > maxOverhangDeg + 1) steep += area;
            }
            return total > 0 ? steep / total : 0;
        }

        private static Mesh CreateMesh(GeometrySelection geometry)
        {
            if (geometry?.Mesh != null) return geometry.Mesh.DuplicateMesh();
            if (geometry?.Brep == null) return null;

            var parts = Mesh.CreateFromBrep(geometry.Brep, MeshingParameters.Default);
            if (parts == null || parts.Length == 0) return null;
            var mesh = new Mesh();
            foreach (var part in parts) mesh.Append(part);
            return mesh;
        }

        private static double ScoreNearestToolpathPoint(
            Point3d vertex, List<Point3d> points, List<Plane> frames, RobotSettings robot)
        {
            double minDist = double.MaxValue;
            int nearest = -1;
            for (int j = 0; j < points.Count; j += NearestPointStride)
            {
                double d = vertex.DistanceToSquared(points[j]);
                if (d < minDist)
                {
                    minDist = d;
                    nearest = j;
                }
            }
            if (nearest < 0 || nearest >= frames.Count) return 1.0;
            return ScoreWristVelocity(frames, points, nearest,
                robot.FeedRate, robot.MaxWristAngularVelocity);
        }

        /// <summary>
        /// Score overhang from a mesh vertex normal.
        ///
        /// For clay printing, the key question is: how far is this surface
        /// from being vertical? A vertical wall can always be printed.
        /// Any deviation from vertical — whether tilting outward (normal
        /// points up) or inward (normal points down) — is overhang.
        ///
        /// Normal pointing horizontally (Z=0) → vertical wall → 0° overhang → safe
        /// Normal pointing up at 45° → surface tilts 45° from vertical → 45° overhang
        /// Normal pointing straight up → horizontal surface (ceiling/floor) → 90° overhang
        /// Normal pointing down → underside → 90°+ overhang → worst
        /// </summary>
        private static double ScoreVertexOverhang(Vector3d normal, double maxOverhangDeg)
        {
            if (!normal.Unitize())
                return 1.0;

            double overhangDeg = OverhangDegrees(normal);
            if (overhangDeg <= 0)
                return 1.0;
            if (overhangDeg >= maxOverhangDeg * 1.5)
                return 0.0;

            return Math.Max(0, 1.0 - overhangDeg / (maxOverhangDeg * 1.5));
        }

        // Angle between normal and horizontal plane = how far from vertical the surface is.
        // |normal.Z| = cos(angle from vertical) = sin(angle from horizontal)
        // A perfectly vertical wall has normal.Z = 0 → overhang = 0°
        // A horizontal surface has |normal.Z| = 1 → overhang = 90°
        private static double OverhangDegrees(Vector3d unitNormal) =>
            Math.Abs(Math.Asin(Math.Max(-1, Math.Min(1, unitNormal.Z)))) * 180.0 / Math.PI;

        private static double ScoreWristVelocity(List<Plane> frames,
            List<Point3d> points, int i, double feedRate, double maxAngVel)
        {
            if (i <= 0 || i >= frames.Count - 1)
                return 1.0;

            double angleZ = Vector3d.VectorAngle(frames[i - 1].ZAxis, frames[i].ZAxis);
            double angleX = Vector3d.VectorAngle(frames[i - 1].XAxis, frames[i].XAxis);
            double angle = Math.Max(angleZ, angleX);
            double angleDeg = angle * 180.0 / Math.PI;

            double dist = points[i].DistanceTo(points[i - 1]);
            if (dist < 1e-6) return 1.0;

            double time = dist / feedRate;
            double angularVelocity = angleDeg / time;

            if (angularVelocity <= maxAngVel * 0.5) return 1.0;
            if (angularVelocity >= maxAngVel) return 0.0;

            return 1.0 - (angularVelocity - maxAngVel * 0.5) / (maxAngVel * 0.5);
        }

        private static Color ScoreToColor(double score)
        {
            score = Math.Max(0, Math.Min(1, score));

            int r, g, b;
            if (score < 0.5)
            {
                double t = score / 0.5;
                r = 255;
                g = (int)(220 * t);
                b = 0;
            }
            else
            {
                double t = (score - 0.5) / 0.5;
                r = (int)(255 * (1 - t));
                g = (int)(180 + 20 * t);
                b = 0;
            }

            return Color.FromArgb(r, g, b);
        }
    }
}
