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
using System.Linq;
using CCL_Clay3DP.Models;
using Rhino;
using Rhino.Geometry;

namespace CCL_Clay3DP.RhinoTests
{
    /// <summary>Small parts that together cover what the slicer handles:
    /// flat and curved walls, corners, overhangs, Breps and meshes.</summary>
    internal static class Parts
    {
        /// <summary>Adds the part to the document, as if the user had drawn
        /// and picked it.</summary>
        public static GeometrySelection Add(RhinoDoc doc, string name)
        {
            switch (name)
            {
                case "cylinder": // off the origin, so it has to be moved
                    return Add(doc, new Cylinder(
                        new Circle(new Point3d(30, -20, 5), 40), 60).ToBrep(true, true));
                case "box":
                    return Add(doc, new Box(Plane.WorldXY, new Interval(0, 80),
                        new Interval(0, 50), new Interval(0, 32)).ToBrep());
                case "L-shape":
                    var corners = new Polyline(new[]
                    {
                        new Point3d(0, 0, 0), new Point3d(90, 0, 0), new Point3d(90, 30, 0),
                        new Point3d(30, 30, 0), new Point3d(30, 80, 0), new Point3d(0, 80, 0),
                        new Point3d(0, 0, 0),
                    });
                    return Add(doc, Surface.CreateExtrusion(
                        corners.ToNurbsCurve(), new Vector3d(0, 0, 40)).ToBrep());
                case "vase":
                    return Add(doc, Vase());
                case "sphere mesh":
                    return Add(doc, Mesh.CreateFromSphere(
                        new Sphere(new Point3d(5, 5, 0), 30), 40, 30));
                case "box mesh":
                    return Add(doc, Mesh.CreateFromBox(
                        new BoundingBox(-30, -20, 0, 30, 20, 24), 4, 4, 4));
                default:
                    throw new ArgumentException(name);
            }
        }

        /// <summary>A capped cone; wider at the top when <paramref name="degrees"/>
        /// is negative.</summary>
        public static GeometrySelection AddCone(
            RhinoDoc doc, double bottomRadius, double height, double degrees)
        {
            double topRadius = bottomRadius - height * Math.Tan(degrees * Math.PI / 180);
            var top = new Plane(new Point3d(0, 0, height), Vector3d.ZAxis);
            var wall = Brep.CreateFromLoft(
                new Curve[]
                {
                    new Circle(Plane.WorldXY, bottomRadius).ToNurbsCurve(),
                    new Circle(top, topRadius).ToNurbsCurve(),
                },
                Point3d.Unset, Point3d.Unset, LoftType.Straight, false)[0];
            return Add(doc, wall.CapPlanarHoles(0.01));
        }

        private static Brep Vase()
        {
            var rings = new List<Curve>();
            for (int ring = 0; ring < 4; ring++)
            {
                var points = Enumerable.Range(0, 24).Select(k =>
                {
                    double angle = k * Math.PI * 2 / 24 + ring * 0.15;
                    double radius = 35 + 8 * Math.Cos(6 * angle) + 6 * Math.Sin(ring * 1.3);
                    return new Point3d(radius * Math.Cos(angle) + ring * 2,
                        radius * Math.Sin(angle), ring * 18);
                }).ToList();
                points.Add(points[0]);
                rings.Add(Curve.CreateInterpolatedCurve(points, 3, CurveKnotStyle.ChordPeriodic));
            }
            return Brep.CreateFromLoft(
                rings, Point3d.Unset, Point3d.Unset, LoftType.Normal, false)[0];
        }

        private static GeometrySelection Add(RhinoDoc doc, Brep brep) =>
            new GeometrySelection { Brep = brep, SourceObjectId = doc.Objects.AddBrep(brep) };

        private static GeometrySelection Add(RhinoDoc doc, Mesh mesh) =>
            new GeometrySelection { Mesh = mesh, SourceObjectId = doc.Objects.AddMesh(mesh) };
    }
}
