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

using System.Collections.Generic;
using Rhino.Geometry;

namespace CCL_Clay3DP.Core
{
    /// <summary>Points and frames for layer-by-layer (non-spiral) printing.</summary>
    public static class LayerToolpath
    {
        /// <summary>
        /// Walk a Layer-mode toolpath curve and emit points at uniform
        /// <paramref name="spacingMm"/> arc-length intervals (Issue #22).
        /// Applies to slice contours, bracing zigzag, and any other
        /// per-layer curve — every closed loop prints at the same bead
        /// density as the spiral mode. For closed curves the seam tick
        /// is de-duplicated so frame tangents don't degenerate where the
        /// polyline returns to its start.
        /// </summary>
        public static void AddCurvePoints(Curve c, List<Point3d> acc, double spacingMm)
        {
            if (c == null || spacingMm <= 0.0) return;
            double len = c.GetLength();
            if (len <= 0.0) return;

            var local = new List<Point3d>();
            if (len <= spacingMm)
            {
                local.Add(c.PointAtStart);
                if (!c.IsClosed) local.Add(c.PointAtEnd);
            }
            else
            {
                double[] ts = c.DivideByLength(spacingMm, true);
                if (ts != null)
                    foreach (var t in ts) local.Add(c.PointAt(t));

                if (!c.IsClosed)
                {
                    Point3d end = c.PointAtEnd;
                    if (local.Count == 0 || local[local.Count - 1].DistanceTo(end) > 1e-3)
                        local.Add(end);
                }
                else if (local.Count >= 2 &&
                    local[0].DistanceTo(local[local.Count - 1]) < 1e-3)
                {
                    // Some Rhino builds include both T0 and T1 for closed
                    // curves; they coincide spatially.
                    local.RemoveAt(local.Count - 1);
                }
            }

            acc.AddRange(local);
        }

        /// <summary>
        /// Build tool frames for Layer-mode toolpaths: Z is always world +Z
        /// (tool points straight up), X is the horizontal tangent, Y fills
        /// the frame orthogonally. Used by the Robot / Both Analyze channels.
        /// </summary>
        public static List<Plane> ComputeLayerFrames(List<Point3d> pts)
        {
            var frames = new List<Plane>(pts.Count);
            if (pts.Count < 2) return frames;

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3d tangent;
                if (i == 0) tangent = pts[1] - pts[0];
                else if (i == pts.Count - 1) tangent = pts[i] - pts[i - 1];
                else tangent = pts[i + 1] - pts[i - 1];

                tangent.Z = 0;
                if (!tangent.Unitize())
                {
                    // Degenerate — fall back to a world-aligned frame at this point.
                    var fallback = Plane.WorldXY;
                    fallback.Origin = pts[i];
                    frames.Add(fallback);
                    continue;
                }

                // Y = 90° CCW rotation of tangent in the XY plane. Z of the
                // resulting Plane(origin, X, Y) is +Z by construction.
                var yAxis = new Vector3d(-tangent.Y, tangent.X, 0);
                frames.Add(new Plane(pts[i], tangent, yAxis));
            }
            return frames;
        }
    }
}
