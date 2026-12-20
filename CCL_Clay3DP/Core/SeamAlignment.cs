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

using Rhino.Geometry;

namespace CCL_Clay3DP.Core
{
    public static class SeamAlignment
    {
        // Far outside any printable contour, so the closest point to the target
        // is the contour's extreme point in that direction.
        private const double TargetDistanceMm = 10000.0;

        /// <summary>
        /// Move a closed curve's start to its extreme point in
        /// <paramref name="direction"/> as seen from <paramref name="centre"/>.
        /// Using the same centre and direction on every layer keeps the seams
        /// stacked.
        /// </summary>
        public static void Align(Curve contour, Point3d centre, Vector3d direction)
        {
            if (contour.ClosestPoint(centre + direction * TargetDistanceMm, out double t))
                contour.ChangeClosedCurveSeam(t);
        }
    }
}
