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

namespace CCL_Clay3DP.Models
{
    public class PipelineSettings
    {
        public ClayMaterialSettings Clay { get; set; } = new ClayMaterialSettings();
        public HeightParameters Height { get; set; } = new HeightParameters();
        public HelixParameters Helix { get; set; } = new HelixParameters();
        public RobotSettings Robot { get; set; } = new RobotSettings();
        public BuildVolumeSettings BuildVolume { get; set; } = new BuildVolumeSettings();
        // Issue #10 — opt-in multi-layer base (skirt + contour + infill)
        // for closed-loop / vase-style parts.
        public BaseSettings Base { get; set; } = new BaseSettings();

        /// <summary>Such a slice is refused: the bead would not bond to the
        /// layer below. Equal is fine (layer == bead).</summary>
        public static bool LayerExceedsBead(double layerHeight, double beadDiameter) =>
            layerHeight > beadDiameter + 1e-6;
    }
}
