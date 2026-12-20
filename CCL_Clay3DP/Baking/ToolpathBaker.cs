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
using CCL_Clay3DP.Core;
using CCL_Clay3DP.Models;
using CCL_Clay3DP.Zigzag;

namespace CCL_Clay3DP.Baking
{
    /// <summary>
    /// Adds slice results to the Rhino document, one layer per kind of output
    /// (see <see cref="GeneratedLayers"/>).
    /// </summary>
    public static class ToolpathBaker
    {
        public static void BakeSpiral(RhinoDoc doc, SpiralResult result)
        {
            // Contours are intermediate data used to compute the spiral; we
            // no longer bake them — the user doesn't need them in the layer
            // panel. The SpiralCurve is the actual toolpath output. The
            // ribbon mesh viz was retired too — frames are still computed
            // and sent to RoboDK, just not baked as a visual aid.
            int spiralLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.SpiralToolpath,
                Color.FromArgb(255, 0, 0));

            var attrs = new ObjectAttributes();

            // Bake spiral curve
            if (result.SpiralCurve != null && result.SpiralCurve.IsValid)
            {
                attrs.LayerIndex = spiralLayer;
                attrs.Name = "SpiralToolpath";
                doc.Objects.AddCurve(result.SpiralCurve, attrs);
            }

            // Bake the raw toolpath points on a dedicated layer so the
            // user can visually verify frame spacing and on-surface
            // placement. Each ToolpathPoint becomes one point object —
            // the gap between consecutive points equals FrameSpacingMm.
            if (result.ToolpathPoints != null && result.ToolpathPoints.Count > 0)
            {
                int pointsLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.SpiralPoints,
                    Color.Yellow);

                var pointAttrs = new ObjectAttributes
                {
                    LayerIndex = pointsLayer,
                    Name = "SpiralPoint",
                };
                foreach (var pt in result.ToolpathPoints)
                    doc.Objects.AddPoint(pt, pointAttrs);
            }

            doc.Views.Redraw();
        }

        /// <summary>
        /// Bake outer contours only (Layer Slice without bracing). Uses the
        /// Outer Toolpath layer so Preview Clay Model can pick them up uniformly.
        /// </summary>
        public static void BakeLayerContours(RhinoDoc doc, List<Curve> contours)
        {
            int contourLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.OuterToolpath,
                Color.FromArgb(180, 180, 180));
            var attrs = new ObjectAttributes
            {
                LayerIndex = contourLayer,
                Name = "LayerContour",
            };
            foreach (var c in contours)
            {
                if (c == null || !c.IsValid) continue;
                doc.Objects.AddCurve(c, attrs);
            }
            // Unlike the bracing bake, keep the contour layer visible — it
            // is the only output of this mode.
            GeneratedLayers.SetVisible(doc, contourLayer, true);
            doc.Views.Redraw();
        }

        /// <summary>
        /// Bake the braced layers: wall contour, bracing path, and (hidden)
        /// the contact points and arrows the bracing was built from.
        /// </summary>
        public static void BakeZigzagStack(
            RhinoDoc doc,
            List<SimpleZigzagResult> layers,
            bool flipInward)
        {
            int outerToolpathLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.OuterToolpath,
                Color.FromArgb(180, 180, 180));
            int outerPtsLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.BracingOuterPoints,
                Color.FromArgb(40, 40, 40));
            int innerPtsLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.BracingInnerPoints,
                Color.FromArgb(40, 80, 200));
            int zzLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.BracingToolpath,
                Color.FromArgb(0, 200, 255));
            int arrowLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.BracingVectors,
                Color.FromArgb(220, 40, 40));

            // We only bake the outer toolpath (and bracing); the projected
            // inner curve is computed for bracing geometry but not printed
            // and not baked. Flip swaps which underlying curve is the
            // geometrically outer one, and which set of points is which.
            int slicePointsTarget = flipInward ? innerPtsLayer : outerPtsLayer;
            int projectedPointsTarget = flipInward ? outerPtsLayer : innerPtsLayer;
            string slicePointsName = flipInward ? "BracingInnerPoint" : "BracingOuterPoint";
            string projectedPointsName = flipInward ? "BracingOuterPoint" : "BracingInnerPoint";

            var attrs = new ObjectAttributes();

            foreach (var r in layers)
            {
                // The Outer Wall is ALWAYS the slice contour (= the input
                // Brep/Mesh's actual outline at this Z). Flip only changes
                // which side the bracing extends to (inward by default,
                // outward when flipped) — it doesn't change which curve
                // is the outer wall.
                if (r.Contour.IsValid)
                {
                    attrs.LayerIndex = outerToolpathLayer;
                    attrs.Name = "OuterToolpath";
                    doc.Objects.AddCurve(r.Contour, attrs);
                }

                attrs.LayerIndex = slicePointsTarget;
                attrs.Name = slicePointsName;
                foreach (var p in r.OuterPoints) doc.Objects.AddPoint(p, attrs);

                attrs.LayerIndex = projectedPointsTarget;
                attrs.Name = projectedPointsName;
                foreach (var p in r.InnerPoints) doc.Objects.AddPoint(p, attrs);

                AddArrows(doc, r, arrowLayer, "BracingInwardArrow");

                if (r.Zigzag != null && r.Zigzag.IsValid)
                {
                    attrs.LayerIndex = zzLayer;
                    attrs.Name = "BracingToolpath";
                    doc.Objects.AddCurve(r.Zigzag, attrs);
                }
            }

            // Outer toolpath visible — real print path. Point and arrow
            // helpers hidden by default.
            GeneratedLayers.SetVisible(doc, outerToolpathLayer, true);
            GeneratedLayers.SetVisible(doc, outerPtsLayer, false);
            GeneratedLayers.SetVisible(doc, innerPtsLayer, false);
            GeneratedLayers.SetVisible(doc, arrowLayer, false);

            doc.Views.Redraw();
        }

        /// <summary>
        /// Arrows showing which side of the wall the bracing will go to, baked
        /// before the user is asked to flip it.
        /// </summary>
        public static void BakePreviewArrows(RhinoDoc doc, List<SimpleZigzagResult> layers)
        {
            int arrowLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.BracingVectors,
                Color.FromArgb(220, 40, 40));
            GeneratedLayers.SetVisible(doc, arrowLayer, true);

            foreach (var layer in layers)
                AddArrows(doc, layer, arrowLayer, "BracingInwardArrowPreview");
            doc.Views.Redraw();
        }

        // One arrow per sample, from the wall side to the anchor side.
        private static void AddArrows(
            RhinoDoc doc, SimpleZigzagResult layer, int layerIndex, string name)
        {
            var attrs = new ObjectAttributes
            {
                LayerIndex = layerIndex,
                Name = name,
                ObjectDecoration = ObjectDecoration.EndArrowhead,
            };
            int count = Math.Min(layer.OuterPoints.Count, layer.InnerPoints.Count);
            for (int k = 0; k < count; k++)
            {
                var line = new LineCurve(layer.OuterPoints[k], layer.InnerPoints[k]);
                if (line.IsValid) doc.Objects.AddCurve(line, attrs);
            }
        }

        // Bake the skirt curve on its own layer so the user can verify
        // the offset before sending to the robot. The skirt is always
        // produced from the lowest contour (15 mm outward, fixed) and
        // is the first path the robot follows.
        public static void BakeSkirt(RhinoDoc doc, Curve skirt)
        {
            if (skirt == null) return;
            int layerIdx = GeneratedLayers.Ensure(
                doc, GeneratedLayers.Skirt, Color.Blue);
            GeneratedLayers.SetVisible(doc, layerIdx, true);

            var attrs = new ObjectAttributes
            {
                LayerIndex = layerIdx,
                Name = "Skirt",
            };
            doc.Objects.AddCurve(skirt, attrs);
            doc.Views.Redraw();
        }

        /// <summary>
        /// Bake the per-layer base contours and infill polylines onto
        /// dedicated sublayers so the user can preview the base before
        /// sending to RoboDK. One contour curve and (usually) one infill
        /// polyline per base layer; nulls in InfillCurves are skipped
        /// silently — they mean infill failed for that layer (e.g.,
        /// scan returned no segments) but the contour still printed.
        /// </summary>
        public static void BakeBaseLayers(RhinoDoc doc, BaseResult baseResult)
        {
            if (baseResult == null) return;

            int contourLayer = GeneratedLayers.Ensure(
                doc, GeneratedLayers.BaseContour, Color.SteelBlue);
            int infillLayer = GeneratedLayers.Ensure(
                doc, GeneratedLayers.BaseInfill, Color.Teal);

            GeneratedLayers.SetVisible(doc, contourLayer, true);
            GeneratedLayers.SetVisible(doc, infillLayer, true);

            for (int i = 0; i < baseResult.ContourCurves.Count; i++)
            {
                var c = baseResult.ContourCurves[i];
                if (c == null || contourLayer < 0) continue;
                doc.Objects.AddCurve(c, new ObjectAttributes
                {
                    LayerIndex = contourLayer,
                    Name = $"Base Contour L{i}",
                });
            }
            for (int i = 0; i < baseResult.InfillCurves.Count; i++)
            {
                var c = baseResult.InfillCurves[i];
                if (c == null || infillLayer < 0) continue;
                doc.Objects.AddCurve(c, new ObjectAttributes
                {
                    LayerIndex = infillLayer,
                    Name = $"Base Infill L{i}",
                });
            }
            doc.Views.Redraw();
        }

        // Bake a small RGB axis cross at the world origin so the user
        // can see where the print will physically land.
        public static void BakePrintPositionMarker(
            RhinoDoc doc, GeometrySelection part)
        {
            var bbox = part.GetBoundingBox();
            if (!bbox.IsValid) return;

            int layerIdx = GeneratedLayers.Ensure(
                doc, GeneratedLayers.PrintPosition, Color.DimGray);
            GeneratedLayers.SetVisible(doc, layerIdx, true);

            // RGB axis cross. Length scales with the part bbox so it
            // stays visible on both small and large prints, with a 20mm
            // floor.
            double diag = bbox.Diagonal.Length;
            double axisLen = Math.Max(20.0, diag * 0.1);
            var origin = Point3d.Origin;
            var axes = new[]
            {
                new { Dir = new Vector3d(axisLen, 0, 0),
                      Name = "PrintPositionAxisX",
                      Color = Color.Red },
                new { Dir = new Vector3d(0, axisLen, 0),
                      Name = "PrintPositionAxisY",
                      Color = Color.Green },
                new { Dir = new Vector3d(0, 0, axisLen),
                      Name = "PrintPositionAxisZ",
                      Color = Color.Blue },
            };
            foreach (var ax in axes)
            {
                var attrs = new ObjectAttributes
                {
                    LayerIndex = layerIdx,
                    Name = ax.Name,
                    ObjectDecoration = ObjectDecoration.EndArrowhead,
                    ColorSource = ObjectColorSource.ColorFromObject,
                    ObjectColor = ax.Color,
                };
                var line = new LineCurve(origin, origin + ax.Dir);
                if (line.IsValid) doc.Objects.AddCurve(line, attrs);
            }

            doc.Views.Redraw();
        }

        // Bake a wireframe box showing the cell's printable space:
        // 12 edges from (XMin, YMin, 0) to (XMax, YMax, Height). The
        // box always sits on the build plate (Z starts at 0). Bounds
        // come from PipelineSettings.BuildVolume so the user can adjust
        // them in Settings if they have a different cell.
        public static void BakeBuildVolume(
            RhinoDoc doc, BuildVolumeSettings bv)
        {
            if (bv == null) return;
            // Validate ranges — silently skip on degenerate input rather
            // than throw mid-slice.
            if (bv.XMin >= bv.XMax) return;
            if (bv.YMin >= bv.YMax) return;
            if (bv.Height <= 0) return;

            int layerIdx = GeneratedLayers.Ensure(
                doc, GeneratedLayers.BuildVolume, Color.DarkCyan);
            GeneratedLayers.SetVisible(doc, layerIdx, true);

            var c = new Point3d[8]
            {
                new Point3d(bv.XMin, bv.YMin, 0.0),       // 0
                new Point3d(bv.XMax, bv.YMin, 0.0),       // 1
                new Point3d(bv.XMax, bv.YMax, 0.0),       // 2
                new Point3d(bv.XMin, bv.YMax, 0.0),       // 3
                new Point3d(bv.XMin, bv.YMin, bv.Height), // 4
                new Point3d(bv.XMax, bv.YMin, bv.Height), // 5
                new Point3d(bv.XMax, bv.YMax, bv.Height), // 6
                new Point3d(bv.XMin, bv.YMax, bv.Height), // 7
            };
            int[,] edges = new int[,]
            {
                { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 }, // bottom rect
                { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 }, // top rect
                { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, // verticals
            };
            var attrs = new ObjectAttributes
            {
                LayerIndex = layerIdx,
                Name = "BuildVolumeEdge",
            };
            for (int i = 0; i < edges.GetLength(0); i++)
            {
                var line = new LineCurve(c[edges[i, 0]], c[edges[i, 1]]);
                if (line.IsValid) doc.Objects.AddCurve(line, attrs);
            }
            doc.Views.Redraw();
        }
    }
}
