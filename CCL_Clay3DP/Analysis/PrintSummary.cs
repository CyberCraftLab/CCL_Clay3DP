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
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.Analysis
{
    /// <summary>What Run all shows before anything is sent to RoboDK.</summary>
    public class PrintSummary
    {
        public Vector3d PartSize { get; private set; }
        public int PartLayers { get; private set; }
        public int BaseLayers { get; private set; }
        public double ToolpathLengthMm { get; private set; }

        /// <summary>Toolpath length at print speed. A lower bound: slowing down
        /// in corners, approach and retract are not included. Null when the
        /// print speed is not usable.</summary>
        public TimeSpan? PrintTime { get; private set; }

        public List<string> Warnings { get; } = new List<string>();

        /// <param name="frames">All frames in print order, as sent to RoboDK.</param>
        /// <param name="analysis">Null when the analysis failed.</param>
        public static PrintSummary Create(
            GeometrySelection part, SpiralResult result, List<Plane> frames,
            HeatmapResult analysis, PipelineSettings settings)
        {
            var summary = new PrintSummary
            {
                PartSize = part.GetBoundingBox().Diagonal,
                PartLayers = result.LayerCount,
                BaseLayers = result.BaseContourCurves.Count,
            };

            for (int i = 1; i < frames.Count; i++)
                summary.ToolpathLengthMm += frames[i].Origin.DistanceTo(frames[i - 1].Origin);
            if (settings.Robot.FeedRate > 0)
                summary.PrintTime = TimeSpan.FromSeconds(
                    summary.ToolpathLengthMm / settings.Robot.FeedRate);

            if (analysis == null)
                summary.Warnings.Add("The analysis failed, so steep areas were not checked.");
            else if (analysis.TooSteep > 0)
                summary.Warnings.Add(analysis.DescribeTooSteep(settings.Clay.MaxOverhangAngle));
            if (settings.Robot.FeedRate <= 0)
                summary.Warnings.Add("The print speed in Settings is not above 0.");
            return summary;
        }

        public static string FormatTime(TimeSpan time)
        {
            int minutes = (int)Math.Ceiling(time.TotalMinutes);
            return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";
        }
    }
}
