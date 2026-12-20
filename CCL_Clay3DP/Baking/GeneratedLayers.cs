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

namespace CCL_Clay3DP.Baking
{
    /// <summary>
    /// The Rhino layers the plugin writes to. All are sublayers of "3DP" and
    /// belong to the plugin: every new slice clears them.
    /// </summary>
    public static class GeneratedLayers
    {
        public const string SpiralToolpath = "3DP::Spiral Toolpath";
        public const string SpiralPoints = "3DP::Spiral Points";
        public const string OuterToolpath = "3DP::Outer Toolpath";
        public const string BracingToolpath = "3DP::Bracing Toolpath";
        public const string BracingOuterPoints = "3DP::Bracing Outer Points";
        public const string BracingInnerPoints = "3DP::Bracing Inner Points";
        public const string BracingVectors = "3DP::Bracing Vectors";
        public const string Skirt = "3DP::Skirt";
        public const string BaseContour = "3DP::Base Contour";
        public const string BaseInfill = "3DP::Base Infill";
        public const string Heatmap = "3DP::Heatmap";
        public const string ClayModel = "3DP::Clay Model";
        public const string PrintPosition = "3DP::Print Position";
        public const string BuildVolume = "3DP::Build Volume";

        // No longer written, but files saved with older versions contain them.
        private const string LegacyContours = "3DP::Contours";
        private const string LegacyInnerToolpath = "3DP::Inner Toolpath";

        private static readonly string[] All =
        {
            LegacyContours, SpiralToolpath, SpiralPoints, Heatmap, OuterToolpath,
            BracingOuterPoints, BracingInnerPoints, LegacyInnerToolpath,
            BracingToolpath, BracingVectors, ClayModel, PrintPosition, Skirt,
            BaseContour, BaseInfill, BuildVolume,
        };

        /// <summary>Everything the robot deposits; what the clay preview shows.</summary>
        public static readonly string[] Printed =
        {
            SpiralToolpath, OuterToolpath, LegacyInnerToolpath, BracingToolpath,
            Skirt, BaseContour, BaseInfill,
        };

        /// <summary>Find or create the layer (and its parent) and reset its color.</summary>
        public static int Ensure(RhinoDoc doc, string fullPath, Color color)
        {
            int index = -1;
            foreach (string name in fullPath.Split(new[] { "::" }, StringSplitOptions.None))
            {
                Guid parentId = index < 0 ? Guid.Empty : doc.Layers[index].Id;
                int found = FindChild(doc, name, parentId);
                if (found < 0)
                    found = doc.Layers.Add(new Layer
                    {
                        Name = name, Color = color, ParentLayerId = parentId,
                    });
                index = found;
            }

            if (index >= 0)
                doc.Layers[index].Color = color;
            return index;
        }

        private static int FindChild(RhinoDoc doc, string name, Guid parentId)
        {
            for (int i = 0; i < doc.Layers.Count; i++)
                if (doc.Layers[i].Name == name && doc.Layers[i].ParentLayerId == parentId)
                    return i;
            return -1;
        }

        public static void SetVisible(RhinoDoc doc, int layerIndex, bool visible)
        {
            if (layerIndex >= 0 && layerIndex < doc.Layers.Count)
                doc.Layers[layerIndex].IsVisible = visible;
        }

        /// <summary>Indices of those <paramref name="fullPaths"/> that exist in the document.</summary>
        public static HashSet<int> FindExisting(RhinoDoc doc, IEnumerable<string> fullPaths)
        {
            // FindByFullPath, not FindName: the latter only matches the last
            // part of a "parent::child" path.
            var indices = new HashSet<int>();
            foreach (var path in fullPaths)
            {
                int index = doc.Layers.FindByFullPath(path, -1);
                if (index >= 0) indices.Add(index);
            }
            return indices;
        }

        public static bool AnyContent(RhinoDoc doc)
        {
            var indices = FindExisting(doc, All);
            if (indices.Count == 0) return false;
            foreach (var obj in doc.Objects)
                if (obj != null && !obj.IsDeleted && indices.Contains(obj.Attributes.LayerIndex))
                    return true;
            return false;
        }

        /// <summary>Delete every object on one layer, keeping the layer.</summary>
        public static (int deleted, int failed) ClearObjects(RhinoDoc doc, string fullPath)
        {
            int index = doc.Layers.FindByFullPath(fullPath, -1);
            if (index < 0) return (0, 0);

            int deleted = 0, failed = 0;
            foreach (var obj in doc.Objects.FindByLayer(doc.Layers[index]) ?? new RhinoObject[0])
            {
                if (doc.Objects.Delete(obj, true)) deleted++;
                else failed++;
            }
            return (deleted, failed);
        }

        /// <summary>Delete all generated layers and the objects on them.</summary>
        public static void ClearAll(RhinoDoc doc)
        {
            LeaveGeneratedLayer(doc);

            int objsDeleted = 0, objsFailed = 0, layersDeleted = 0;
            var undeletable = new List<string>();
            foreach (var path in All)
            {
                int index = doc.Layers.FindByFullPath(path, -1);
                if (index < 0) continue;

                // A locked or hidden layer can't be deleted.
                var layer = doc.Layers[index];
                if (layer.IsLocked) layer.IsLocked = false;
                if (!layer.IsVisible) layer.IsVisible = true;

                var (deleted, failed) = ClearObjects(doc, path);
                objsDeleted += deleted;
                objsFailed += failed;

                if (doc.Layers.Delete(index, true)) layersDeleted++;
                else undeletable.Add(path);
            }

            doc.Views.Redraw();
            string msg = $"[CCL_Clay3DP] Cleared {objsDeleted} object(s), " +
                         $"{layersDeleted} layer(s)";
            if (objsFailed > 0) msg += $"; {objsFailed} object(s) could not be deleted";
            if (undeletable.Count > 0)
                msg += $"; could not delete layers: {string.Join(", ", undeletable)}";
            RhinoApp.WriteLine(msg);
        }

        // Rhino refuses to delete the current layer. If that is one of ours,
        // switch to the first top-level layer.
        private static void LeaveGeneratedLayer(RhinoDoc doc)
        {
            if (Array.IndexOf(All, doc.Layers.CurrentLayer?.FullPath) < 0) return;
            for (int i = 0; i < doc.Layers.Count; i++)
            {
                var layer = doc.Layers[i];
                if (layer == null || layer.IsDeleted || layer.ParentLayerId != Guid.Empty)
                    continue;
                doc.Layers.SetCurrentLayerIndex(i, true);
                return;
            }
        }
    }
}
