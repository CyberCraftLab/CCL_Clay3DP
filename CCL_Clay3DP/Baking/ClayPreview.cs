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
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using CCL_Clay3DP.Models;

namespace CCL_Clay3DP.Baking
{
    /// <summary>
    /// Bakes the toolpath as clay beads: a tube per curve, in the color and
    /// render material of the chosen clay.
    /// </summary>
    public static class ClayPreview
    {
        /// <summary>False when the bead is not squashed (layer height equals
        /// bead diameter) and its cross-section is a circle.</summary>
        public static bool IsElliptical(double widthRadius, double heightRadius) =>
            Math.Abs(widthRadius - heightRadius) > 1e-6;

        /// <summary>
        /// Build and bake one bead per curve. Returns how many tubes were built
        /// and how many curves could not be turned into one.
        /// </summary>
        public static (int built, int failed) Bake(
            RhinoDoc doc, List<Curve> curves,
            double widthRadius, double heightRadius, string presetName)
        {
            // Layer color and render material both follow the active clay
            // preset (Porcelain / Stoneware / Earthenware) so the preview
            // reads as actual material in Wireframe, Shaded, and Rendered
            // display modes alike.
            var clayPbr = ClayPreviewMaterials.Get(presetName);
            int clayLayer = GeneratedLayers.Ensure(doc, GeneratedLayers.ClayModel, clayPbr.BaseColor);
            AssignRenderMaterial(doc, clayLayer, presetName, clayPbr);

            var attrs = new ObjectAttributes
            {
                LayerIndex = clayLayer,
                Name = "ClayModelMesh",
            };

            Rhino.UI.StatusBar.ShowProgressMeter(
                0, curves.Count, "CCL_Clay3DP: building clay preview", true, true);
            var lastUpdate = DateTime.Now;

            int pipedOk = 0, failed = 0;
            for (int i = 0; i < curves.Count; i++)
            {
                var c = curves[i];

                // Ensure a single continuous input curve. PolyCurves from
                // JoinCurves can pipe as many fragments — unnest first so
                // the pipe treats it as one sweep.
                if (c is PolyCurve pc)
                {
                    pc = (PolyCurve)pc.DuplicateCurve();
                    pc.RemoveNesting();
                    c = pc;
                }

                // Mesh.CreateFromCurvePipe can crash Rhino on smooth NURBS
                // curves with many control points — the spiral toolpath
                // (a cubic interpolation through thousands of sample points)
                // is the prime offender. Discretize non-polyline input into
                // a polyline at ~2 mm arc-length, capped at 50k vertices.
                Curve pipeInput = c;
                if (!c.TryGetPolyline(out _))
                {
                    double len = c.GetLength();
                    int n = Math.Min(50000, Math.Max(32, (int)(len / 2.0)));
                    var ts = c.DivideByCount(n, true);
                    if (ts != null && ts.Length > 1)
                    {
                        var pts = new List<Point3d>(ts.Length);
                        foreach (var t in ts) pts.Add(c.PointAt(t));
                        pipeInput = new PolylineCurve(pts);
                    }
                }

                Mesh tube = null;
                try
                {
                    if (IsElliptical(widthRadius, heightRadius))
                    {
                        // Manual elliptical sweep so the cross-section
                        // can have a different vertical (height) and
                        // horizontal (width) extent — Rhino's
                        // CreateFromCurvePipe is circular-only.
                        tube = BuildEllipticalTube(
                            pipeInput, widthRadius, heightRadius, 12);
                    }
                    else
                    {
                        tube = Mesh.CreateFromCurvePipe(
                            pipeInput, widthRadius, 12, 1,
                            MeshPipeCapStyle.Flat, false);
                    }
                }
                catch (Exception tubeEx)
                {
                    RhinoApp.WriteLine(
                        $"[CCL_Clay3DP] Bead tube failed on curve: {tubeEx.Message}");
                }

                if (tube != null && tube.IsValid)
                {
                    doc.Objects.AddMesh(tube, attrs);
                    pipedOk++;
                }
                else
                {
                    failed++;
                }

                // Mesh spheres at polyline vertices — fills the miter gap
                // at every direction change so the piped bead reads
                // continuous. pipeInput is whatever we actually swept, so
                // spheres line up with the mesh seams.
                //
                // For very long polylines (discretized spirals can hit
                // 50k points) we stride so the total sphere count stays
                // bounded. At stride N, adjacent spheres at 2 mm spacing
                // sit 2N mm apart — still well under a bead diameter for
                // reasonable strides, so the viz stays continuous.
                if (pipeInput.TryGetPolyline(out Polyline pl) && pl.Count > 0)
                {
                    int last = pl.IsClosed ? pl.Count - 1 : pl.Count;
                    const int maxSpheres = 2000;
                    int stride = Math.Max(1, (last + maxSpheres - 1) / maxSpheres);
                    for (int k = 0; k < last; k += stride)
                    {
                        var fillerMesh = MakeBeadFiller(pl[k], widthRadius, heightRadius);
                        if (fillerMesh != null && fillerMesh.IsValid)
                            doc.Objects.AddMesh(fillerMesh, attrs);
                    }
                }

                Rhino.UI.StatusBar.UpdateProgressMeter(i + 1, true);
                var now = DateTime.Now;
                if ((now - lastUpdate).TotalMilliseconds > 500)
                {
                    lastUpdate = now;
                    Rhino.UI.StatusBar.SetMessagePane(
                        $"CCL_Clay3DP: clay preview {i + 1}/{curves.Count}");
                    RhinoApp.Wait();
                }
            }
            Rhino.UI.StatusBar.HideProgressMeter();

            doc.Views.Redraw();
            return (pipedOk, failed);
        }

        /// <summary>
        /// Create (or update) a PBR Rhino render material that matches the
        /// active clay preset, then assign it to the given layer. The material
        /// is named "CCL Clay - {PresetName}" so it's idempotent across runs:
        /// repeated calls update the existing material in place rather than
        /// piling up duplicates in the document Materials table.
        ///
        /// Sets both legacy (DiffuseColor) and PBR (BaseColor / Roughness /
        /// Subsurface) properties so the layer reads correctly in any of
        /// Rhino 8's display modes — Wireframe, Shaded, and Rendered.
        /// </summary>
        private static void AssignRenderMaterial(
            RhinoDoc doc, int layerIndex, string presetName,
            ClayPreviewMaterials.ClayPbr pbr)
        {
            if (doc == null || pbr == null) return;
            if (layerIndex < 0 || layerIndex >= doc.Layers.Count) return;

            string matName = $"CCL Clay - {presetName ?? "Stoneware"}";

            // Find existing material by name (case-sensitive, exact match) or
            // create a new one. Material.Find returns -1 if not found.
            int matIdx = doc.Materials.Find(matName, true);
            Material mat;
            if (matIdx < 0)
            {
                mat = new Material { Name = matName };
                matIdx = doc.Materials.Add(mat);
                mat = doc.Materials[matIdx];
            }
            else
            {
                mat = doc.Materials[matIdx];
            }

            // Legacy / non-PBR fallback values — used by Shaded display and
            // any renderer that doesn't honor the PBR aspect.
            mat.DiffuseColor = pbr.BaseColor;
            mat.SpecularColor = System.Drawing.Color.FromArgb(40, 40, 40);
            mat.Shine = 0.05 * Material.MaxShine; // very matte

            // PBR aspect — ensure the material is in PBR mode then write the
            // physically-based fields. Read in Rendered viewport.
            mat.ToPhysicallyBased();
            var pbrMat = mat.PhysicallyBased;
            if (pbrMat != null)
            {
                pbrMat.BaseColor = new Rhino.Display.Color4f(pbr.BaseColor);
                pbrMat.Roughness = pbr.Roughness;
                pbrMat.Metallic = 0.0;
                pbrMat.Subsurface = pbr.Subsurface;
                pbrMat.SubsurfaceScatteringColor =
                    new Rhino.Display.Color4f(pbr.SubsurfaceColor);
            }
            mat.CommitChanges();

            // Assign to layer's render material slot. Layer changes are
            // immediate in Rhino 8 — no CommitChanges call required.
            var layer = doc.Layers[layerIndex];
            if (layer != null && !layer.IsDeleted)
                layer.RenderMaterialIndex = matIdx;
        }

        /// <summary>
        /// Build a tube mesh of elliptical cross-section along a polyline.
        /// The ellipse's vertical (Z) semi-axis is fixed in world Z; the
        /// horizontal semi-axis lies in the XY plane,
        /// perpendicular to the local curve tangent. This matches the
        /// physical reality of a clay bead squashed by the build plate
        /// or previous layer:
        ///   * heightRadius = layer height / 2  (vertical squash extent)
        ///   * widthRadius  = D² / (2H) / 2  (lateral spread, area-
        ///     conserved with the original D-diameter circular bead)
        ///
        /// segments = number of vertices around each ellipse ring.
        /// 12 matches what Mesh.CreateFromCurvePipe uses by default.
        ///
        /// Closed input polylines (skirt, contour loops) connect last
        /// ring → first ring with no caps. Open polylines (spirals,
        /// infill zigzags) get fan-triangulated end caps so the tube
        /// reads as solid.
        /// </summary>
        private static Mesh BuildEllipticalTube(
            Curve curve,
            double widthRadius,
            double heightRadius,
            int segments)
        {
            if (curve == null) return null;
            if (!curve.TryGetPolyline(out Polyline pl) || pl.Count < 2) return null;
            if (segments < 3) segments = 3;

            int n = pl.Count;
            bool closed = pl.IsClosed;
            // Closed polylines from Rhino include a duplicated last
            // vertex equal to the first. Drop it so the ring math
            // doesn't generate a degenerate sliver.
            if (closed && n > 2 && pl[0].DistanceTo(pl[n - 1]) < 1e-9)
                n -= 1;

            var mesh = new Mesh();

            // Build one ring of `segments` vertices around each polyline
            // vertex. Tangent uses central differences for interior
            // vertices and end-of-segment for endpoints / closed-loop
            // wraparound.
            for (int i = 0; i < n; i++)
            {
                Point3d p = pl[i];

                Vector3d tangent;
                if (closed)
                {
                    int prev = (i - 1 + n) % n;
                    int next = (i + 1) % n;
                    tangent = pl[next] - pl[prev];
                }
                else if (i == 0)
                {
                    tangent = pl[1] - pl[0];
                }
                else if (i == n - 1)
                {
                    tangent = pl[i] - pl[i - 1];
                }
                else
                {
                    tangent = pl[i + 1] - pl[i - 1];
                }
                if (!tangent.Unitize())
                    tangent = Vector3d.XAxis;

                // Cross-section frame: horizontal-perp axis lies in
                // world XY (tangent × Z); vertical axis is world Z.
                Vector3d zUp = Vector3d.ZAxis;
                Vector3d horiz = Vector3d.CrossProduct(zUp, tangent);
                if (!horiz.Unitize())
                {
                    // Tangent is purely vertical (rare — spiral going
                    // straight up at a singular point). Fall back to
                    // world X so the ring is at least non-degenerate.
                    horiz = Vector3d.XAxis;
                }

                for (int s = 0; s < segments; s++)
                {
                    double angle = 2.0 * Math.PI * s / segments;
                    Vector3d offset =
                        widthRadius  * Math.Cos(angle) * horiz +
                        heightRadius * Math.Sin(angle) * zUp;
                    mesh.Vertices.Add(p + offset);
                }
            }

            // Connect adjacent rings with quad faces. Closed: every
            // ring has a successor (last → first). Open: skip the last.
            int ringCount = closed ? n : n - 1;
            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % n;
                int baseI = i * segments;
                int baseN = next * segments;
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    mesh.Faces.AddFace(
                        baseI + s,
                        baseI + s1,
                        baseN + s1,
                        baseN + s);
                }
            }

            // End caps for open polylines — fan triangles from a centre
            // vertex at each endpoint to that ring's perimeter.
            if (!closed)
            {
                int firstCentre = mesh.Vertices.Add(pl[0]);
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    mesh.Faces.AddFace(firstCentre, s1, s);
                }

                int lastRingStart = (n - 1) * segments;
                int lastCentre = mesh.Vertices.Add(pl[n - 1]);
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    mesh.Faces.AddFace(
                        lastCentre,
                        lastRingStart + s,
                        lastRingStart + s1);
                }
            }

            mesh.Normals.ComputeNormals();
            mesh.Compact();
            return mesh;
        }

        /// <summary>
        /// Build a single bead-shaped filler mesh at <paramref name="centre"/>
        /// matching the cross-section of the surrounding tube. When the
        /// cross-section is circular (widthRadius == heightRadius) this is
        /// just a sphere; otherwise it's a unit sphere scaled non-uniformly
        /// to (W, W, H). Used to fill miter gaps at polyline vertices in
        /// the Preview Clay Model bake.
        /// </summary>
        private static Mesh MakeBeadFiller(
            Point3d centre, double widthRadius, double heightRadius)
        {
            if (Math.Abs(widthRadius - heightRadius) < 1e-6)
                return Mesh.CreateFromSphere(new Sphere(centre, widthRadius), 8, 6);

            var m = Mesh.CreateFromSphere(new Sphere(Point3d.Origin, 1.0), 8, 6);
            if (m == null) return null;
            m.Transform(Transform.Scale(
                Plane.WorldXY, widthRadius, widthRadius, heightRadius));
            m.Translate(centre - Point3d.Origin);
            return m;
        }
    }
}
