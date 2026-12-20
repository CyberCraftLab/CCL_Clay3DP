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
using System.Text;
using Rhino.Geometry;
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.Analysis
{
    /// <summary>
    /// Checks geometry / toolpath bounding boxes against the configured
    /// build volume. Used by the panel to block Send-to-RoboDK and warn
    /// the user when a part won't fit (most commonly after shrinkage
    /// compensation enlarges a borderline part past the workspace).
    /// </summary>
    public static class BuildVolumeCheck
    {
        // Rounding puts points up to a tiny fraction of a millimetre outside,
        // mostly below the build plate, where every print starts.
        private const double ToleranceMm = 0.01;

        /// <summary>
        /// Per-axis overflow distances (mm). A value > 0 means the bbox
        /// extends beyond the build volume on that side, by more than
        /// rounding. The lower Z limit is the build plate at Z=0.
        /// </summary>
        public class Overflow
        {
            public double XMinUnder { get; set; }   // bbox.MinX < volume.XMin → positive
            public double XMaxOver  { get; set; }   // bbox.MaxX > volume.XMax → positive
            public double YMinUnder { get; set; }   // bbox.MinY < volume.YMin → positive
            public double YMaxOver  { get; set; }   // bbox.MaxY > volume.YMax → positive
            public double ZMinUnder { get; set; }   // bbox.MinZ < 0 → positive
            public double ZMaxOver  { get; set; }   // bbox.MaxZ > volume.Height → positive

            public bool HasOverflow =>
                XMinUnder > 0.0 || XMaxOver > 0.0 ||
                YMinUnder > 0.0 || YMaxOver > 0.0 ||
                ZMinUnder > 0.0 || ZMaxOver > 0.0;

            /// <summary>
            /// Human-readable per-axis description, one line per overflowing
            /// side. Empty string if no overflow.
            /// </summary>
            public string Describe()
            {
                if (!HasOverflow) return string.Empty;
                var sb = new StringBuilder();
                if (XMinUnder > 0.0) sb.AppendLine($"  • X-min:  {XMinUnder:F1} mm past the left wall");
                if (XMaxOver  > 0.0) sb.AppendLine($"  • X-max:  {XMaxOver:F1} mm past the right wall");
                if (YMinUnder > 0.0) sb.AppendLine($"  • Y-min:  {YMinUnder:F1} mm past the front wall");
                if (YMaxOver  > 0.0) sb.AppendLine($"  • Y-max:  {YMaxOver:F1} mm past the back wall");
                if (ZMinUnder > 0.0) sb.AppendLine($"  • Z-min:  {ZMinUnder:F1} mm below the build plate");
                if (ZMaxOver  > 0.0) sb.AppendLine($"  • Z-max:  {ZMaxOver:F1} mm above the height limit");
                return sb.ToString().TrimEnd();
            }
        }

        /// <summary>
        /// Check a bounding box against the build volume. Returns an
        /// Overflow with all-zero values when the bbox fits.
        /// </summary>
        public static Overflow Check(BoundingBox bbox, BuildVolumeSettings volume)
        {
            var o = new Overflow();
            if (!bbox.IsValid || volume == null) return o;

            o.XMinUnder = Beyond(volume.XMin - bbox.Min.X);
            o.XMaxOver  = Beyond(bbox.Max.X - volume.XMax);
            o.YMinUnder = Beyond(volume.YMin - bbox.Min.Y);
            o.YMaxOver  = Beyond(bbox.Max.Y - volume.YMax);
            o.ZMinUnder = Beyond(-bbox.Min.Z);
            o.ZMaxOver  = Beyond(bbox.Max.Z - volume.Height);
            return o;
        }

        private static double Beyond(double distance) =>
            distance > ToleranceMm ? distance : 0.0;

        /// <summary>
        /// Bounding box of every robot-visited point in the result —
        /// SkirtFrames + BaseFrames + part Frames combined. This is the
        /// authoritative post-slice check: catches base raft footprints
        /// extending beyond the part, skirt offsets, etc.
        /// </summary>
        public static BoundingBox FrameStreamBoundingBox(SpiralResult result)
        {
            var bbox = BoundingBox.Unset;
            if (result == null) return bbox;
            AddFrameOrigins(ref bbox, result.SkirtFrames);
            AddFrameOrigins(ref bbox, result.BaseFrames);
            AddFrameOrigins(ref bbox, result.Frames);
            return bbox;
        }

        private static void AddFrameOrigins(ref BoundingBox bbox, List<Plane> frames)
        {
            if (frames == null) return;
            foreach (var f in frames)
                bbox.Union(f.Origin);
        }
    }
}
