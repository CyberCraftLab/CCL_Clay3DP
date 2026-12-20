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
using Rhino.Geometry;

namespace CCL_Clay3DP.Core
{
    /// <summary>
    /// Robot frames for everything printed flat on the build plate (skirt and
    /// base): X = horizontal travel direction, Y = world +Z.
    ///
    /// FrameSerializer writes frame.YAxis as the plate normal when the spiral
    /// follows the curve normal. Skirt, base and part are sent as one curve, so
    /// these frames keep Y = +Z to hold the plate level whatever the part does.
    /// </summary>
    public static class FlatFrames
    {
        /// <summary>
        /// Sample a closed loop at uniform arc length close to
        /// <paramref name="frameSpacingMm"/>. The last frame repeats the first
        /// so the robot closes the loop.
        /// </summary>
        public static List<Plane> SampleLoop(Curve loop, double frameSpacingMm)
        {
            var frames = new List<Plane>();
            if (loop == null || frameSpacingMm <= 0.0) return frames;

            double perimeter = loop.GetLength();
            if (perimeter <= 0.0) return frames;

            // Never below 4: a loop needs at least four corners to mean anything.
            int sampleCount = Math.Max(4, (int)Math.Ceiling(perimeter / frameSpacingMm));
            double[] ts = loop.DivideByCount(sampleCount, true);
            if (ts == null) return frames;

            foreach (var t in ts)
                frames.Add(At(loop.PointAt(t), loop.TangentAt(t)));
            return frames;
        }

        /// <summary>
        /// One frame per polyline vertex. Infill corners are direction changes
        /// the robot must hit exactly; resampling would round them off.
        /// </summary>
        public static List<Plane> AtVertices(PolylineCurve polyline)
        {
            var frames = new List<Plane>();
            if (polyline == null || polyline.PointCount < 2) return frames;

            int last = polyline.PointCount - 1;
            for (int i = 0; i <= last; i++)
            {
                Vector3d tangent = i < last
                    ? polyline.Point(i + 1) - polyline.Point(i)
                    : polyline.Point(i) - polyline.Point(i - 1);
                frames.Add(At(polyline.Point(i), tangent));
            }
            return frames;
        }

        private static Plane At(Point3d point, Vector3d tangent)
        {
            var xAxis = new Vector3d(tangent.X, tangent.Y, 0.0);
            if (!xAxis.Unitize()) xAxis = Vector3d.XAxis;
            return new Plane(point, xAxis, Vector3d.ZAxis);
        }
    }
}
