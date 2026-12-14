using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.BoundaryRepresentation;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using SioForgeCAD.Commun;
using SioForgeCAD.Commun.Drawing;
using SioForgeCAD.Commun.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SioForgeCAD.Functions
{
    public static class COLORERTERRAIN
    {
        private class TriangleData
        {
            public List<Point3d> Vertices { get; set; }
            public Vector3d Normal { get; set; }
            public double SlopeDeg { get; set; }
            public double AspectDeg { get; set; }
        }

        public static void Execute()
        {
            Document doc = Generic.GetDocument();
            Database db = Generic.GetDatabase();
            Editor ed = Generic.GetEditor();

            TypedValue[] filter = { new TypedValue((int)DxfCode.Start, "REGION") };
            var selRes = ed.GetSelectionRedraw(selectionFilter: new SelectionFilter(filter));
            if (selRes.Status != PromptStatus.OK)
            {
                return;
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                List<TriangleData> triangles = new List<TriangleData>();

                foreach (var selObj in selRes.Value.GetObjectIds())
                {
                    if (selObj == null)
                    {
                        continue;
                    }

                    Region region = selObj.GetDBObject(OpenMode.ForRead) as Region;
                    if (region == null)
                    {
                        continue;
                    }

                    List<Point3d> pts = GetRegionVertices(region);
                    if (pts.Count < 3)
                    {
                        continue;
                    }

                    Vector3d v1 = pts[1] - pts[0];
                    Vector3d v2 = pts[2] - pts[0];
                    Vector3d normal = v1.CrossProduct(v2);

                    if (normal.Length < 1e-6)
                    {
                        continue;
                    }

                    normal = normal.GetNormal();
                    if (normal.Z < 0)
                    {
                        normal = -normal;
                    }

                    double slopeRad = Math.Acos(Math.Min(1.0, Math.Max(-1.0, normal.Z)));
                    double slopeDeg = slopeRad * (180.0 / Math.PI);

                    double aspectRad = Math.Atan2(normal.Y, normal.X);
                    double aspectDeg = (aspectRad * (180.0 / Math.PI) + 360.0) % 360.0;

                    triangles.Add(new TriangleData
                    {
                        Vertices = pts,
                        Normal = normal,
                        SlopeDeg = slopeDeg,
                        AspectDeg = aspectDeg
                    });
                }

                if (triangles.Count == 0)
                {
                    return;
                }

                List<double> sortedSlopes = triangles
                    .Select(t => t.SlopeDeg)
                    .Where(s => s > 0.1)
                    .OrderBy(s => s)
                    .ToList();

                double minSlope = sortedSlopes.Count > 0 ? sortedSlopes.First() : 0.0;
                double maxSlope = sortedSlopes.Count > 0 ? sortedSlopes.Last() : 1.0;

                double maxSlopeRef = 1.0;
                if (sortedSlopes.Count > 0)
                {
                    int p95Index = (int)Math.Floor((sortedSlopes.Count - 1) * 0.95);
                    maxSlopeRef = Math.Max(0.5, sortedSlopes[p95Index]);
                }

                double flatThreshold = maxSlopeRef * 0.02;

                foreach (TriangleData tri in triangles)
                {
                    Color rgbColor;
                    if (tri.SlopeDeg <= flatThreshold)
                    {
                        rgbColor = Color.FromRgb(210, 210, 210);
                    }
                    else
                    {
                        double ratio = Math.Min(1.0, (tri.SlopeDeg - flatThreshold) / (maxSlopeRef - flatThreshold));
                        double saturation = 0.40 + 0.60 * Math.Sqrt(ratio);
                        double value = 0.92 - 0.20 * ratio;

                        rgbColor = ColorFromHSV(tri.AspectDeg, saturation, value);
                    }

                    CreateSolidTriangleHatch(tri.Vertices, tri.Normal, rgbColor);

                    if (tri.SlopeDeg > flatThreshold)
                    {
                        Point3d centroid = new Point3d(
                            (tri.Vertices[0].X + tri.Vertices[1].X + tri.Vertices[2].X) / 3.0,
                            (tri.Vertices[0].Y + tri.Vertices[1].Y + tri.Vertices[2].Y) / 3.0,
                            (tri.Vertices[0].Z + tri.Vertices[1].Z + tri.Vertices[2].Z) / 3.0
                        );

                        Vector3d down = new Vector3d(0, 0, -1);
                        Vector3d slopeDir = (down - down.DotProduct(tri.Normal) * tri.Normal).GetNormal();

                        double e1 = (tri.Vertices[1] - tri.Vertices[0]).Length;
                        double e2 = (tri.Vertices[2] - tri.Vertices[0]).Length;
                        double e3 = (tri.Vertices[2] - tri.Vertices[1]).Length;
                        double arrowLen = Math.Min(e1, Math.Min(e2, e3)) * 0.30;

                        DrawSlopeArrow(centroid, slopeDir, tri.Normal, arrowLen);

                        double slopePct = Math.Tan(tri.SlopeDeg * Math.PI / 180.0) * 100.0;
                        DrawSlopeText(centroid, slopeDir, tri.Normal, arrowLen, slopePct);
                    }
                }

                tr.Commit();

                double maxPct = Math.Tan(maxSlopeRef * Math.PI / 180.0) * 100.0;
                ed.WriteMessage($"\n{triangles.Count} triangles traités. Pente min: {minSlope:F1}° | Pente max: {maxSlope:F1}° | Référence pleine couleur (P95): {maxSlopeRef:F1}° ({maxPct:F1}%).");
            }
        }

        private static void CreateSolidTriangleHatch(List<Point3d> pts, Vector3d normal, Color color)
        {
            Matrix3d wcsToEcs = Matrix3d.WorldToPlane(normal);

            Point2dCollection loopPts = new Point2dCollection();
            DoubleCollection bulges = new DoubleCollection();

            double elevation = 0.0;
            for (int i = 0; i < 3; i++)
            {
                Point3d pEcs = pts[i].TransformBy(wcsToEcs);
                if (i == 0)
                {
                    elevation = pEcs.Z;
                }

                loopPts.Add(new Point2d(pEcs.X, pEcs.Y));
                bulges.Add(0.0);
            }

            loopPts.Add(loopPts[0]);
            bulges.Add(0.0);

            Hatch hatch = new Hatch();
            hatch.AddToDrawingCurrentTransaction();
            hatch.SetDatabaseDefaults();
            hatch.Color = color;
            hatch.Normal = normal;
            hatch.Elevation = elevation;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
            hatch.Associative = false;
            hatch.AppendLoop(HatchLoopTypes.External, loopPts, bulges);
            hatch.EvaluateHatch(true);
        }

        private static void DrawSlopeArrow(Point3d center, Vector3d dir, Vector3d normal, double length)
        {
            Point3d c = center + normal * 0.002;

            Point3d pStart = c - dir * (length * 0.5);
            Point3d pEnd = c + dir * (length * 0.5);

            Vector3d side = dir.CrossProduct(normal).GetNormal();
            double headSize = length * 0.35;

            Point3d pLeft = pEnd - dir * headSize + side * (headSize * 0.6);
            Point3d pRight = pEnd - dir * headSize - side * (headSize * 0.6);

            Line shaft = new Line(pStart, pEnd);
            Line wingL = new Line(pEnd, pLeft);
            Line wingR = new Line(pEnd, pRight);
            shaft.AddToDrawingCurrentTransaction();
            wingL.AddToDrawingCurrentTransaction();
            wingR.AddToDrawingCurrentTransaction();
        }

        private static void DrawSlopeText(Point3d center, Vector3d dir, Vector3d normal, double arrowLen, double slopePct)
        {
            double textHeight = arrowLen * 0.25;
            if (textHeight < 1e-4)
            {
                return;
            }

            // Décalage latéral pour placer le texte à côté de la flèche sans la recouvrir
            Vector3d side = dir.CrossProduct(normal).GetNormal();
            Point3d posWcs = center + normal * 0.003 + side * (textHeight * 0.9);

            // Conversion de la direction de pente dans le repère ECS de la normale
            Matrix3d wcsToEcs = Matrix3d.WorldToPlane(normal);
            Vector3d dirEcs = dir.TransformBy(wcsToEcs);
            double rotation = Math.Atan2(dirEcs.Y, dirEcs.X);

            // Garde le texte lisible à l'endroit (évite le texte renversé entre 90° et 270°)
            if (rotation > Math.PI * 0.5 || rotation <= -Math.PI * 0.5)
            {
                rotation += Math.PI;
            }

            DBText txt = new DBText();
            txt.SetDatabaseDefaults();
            txt.Normal = normal;
            txt.Height = textHeight;
            txt.Rotation = rotation;
            txt.TextString = $"{slopePct:F1}%";
            txt.HorizontalMode = TextHorizontalMode.TextCenter;
            txt.VerticalMode = TextVerticalMode.TextVerticalMid;
            txt.AlignmentPoint = posWcs;
            txt.AdjustAlignment(Generic.GetDatabase());
            txt.AddToDrawingCurrentTransaction();
        }

        private static List<Point3d> GetRegionVertices(Region region)
        {
            List<Point3d> vertices = new List<Point3d>();
            using (Brep brep = new Brep(region))
            {
                foreach (Autodesk.AutoCAD.BoundaryRepresentation.Vertex v in brep.Vertices)
                {
                    vertices.Add(v.Point);
                }
            }
            return vertices;
        }

        private static Color ColorFromHSV(double hue, double saturation, double value)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            double f = hue / 60 - Math.Floor(hue / 60);

            value *= 255;
            byte v = Convert.ToByte(value);
            byte p = Convert.ToByte(value * (1 - saturation));
            byte q = Convert.ToByte(value * (1 - f * saturation));
            byte t = Convert.ToByte(value * (1 - (1 - f) * saturation));

            switch (hi)
            {
                case 0: return Color.FromRgb(v, t, p);
                case 1: return Color.FromRgb(q, v, p);
                case 2: return Color.FromRgb(p, v, t);
                case 3: return Color.FromRgb(p, q, v);
                case 4: return Color.FromRgb(t, p, v);
                default: return Color.FromRgb(v, p, q);
            }
        }
    }
}