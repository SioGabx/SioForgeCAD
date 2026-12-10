using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SioForgeCAD.Commun.Mist.Helpers.Projections
{
    public static class DrawingProjection
    {
        public static int GetDrawingEPSG(out string drawingCsLabel)
        {
            drawingCsLabel = null;
            var db = Generic.GetDatabase();
            try
            {
                ObjectId gdId = db.GeoDataObject;
                if (!gdId.IsNull && gdId.GetNoTransactionDBObject() is GeoLocationData geoData)
                {
                    string rawCs = geoData.CoordinateSystem;
                    if (string.IsNullOrWhiteSpace(rawCs))
                    {
                        return 0;
                    }

                    // Cas 1 : rawCs est une clé Autodesk CS-MAP (ex: "RGF93.Lambert-93" ou "RGF93.CC48")
                    var cs = CoordinateLibrary.Find(rawCs);
                    if (cs != null && cs.Epsg > 0)
                    {
                        drawingCsLabel = cs.Label;
                        return cs.Epsg;
                    }

                    // Cas 2 : rawCs est un dictionnaire XML MapGuide / OSGeo
                    if (rawCs.TrimStart().StartsWith("<"))
                    {
                        try
                        {
                            XDocument doc = XDocument.Parse(rawCs);
                            XNamespace ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;

                            // 2a. Recherche de l'Alias EPSG du CoordinateSystem (ex: id="3948")
                            var epsgAlias = doc.Descendants(ns + "Alias")
                                .FirstOrDefault(a =>
                                    string.Equals((string)a.Attribute("type"), "CoordinateSystem", StringComparison.OrdinalIgnoreCase) &&
                                    string.Equals((string)a.Element(ns + "Namespace"), "EPSG Code", StringComparison.OrdinalIgnoreCase));

                            if (epsgAlias != null && int.TryParse((string)epsgAlias.Attribute("id"), out int xmlEpsg) && xmlEpsg > 0)
                            {
                                var csByEpsg = CoordinateLibrary.FindByEpsg(xmlEpsg);
                                drawingCsLabel = csByEpsg != null ? csByEpsg.Label : $"EPSG:{xmlEpsg}";
                                return xmlEpsg;
                            }

                            // 2b. Repli : récupération du nom CS-MAP (<ProjectedCoordinateSystem id="RGF93.CC48">)
                            var csElement = doc.Descendants(ns + "ProjectedCoordinateSystem").FirstOrDefault()
                                         ?? doc.Descendants(ns + "GeographicCoordinateSystem").FirstOrDefault();

                            string csName = (string)csElement?.Attribute("id") ?? (string)csElement?.Element(ns + "Name");
                            if (!string.IsNullOrWhiteSpace(csName))
                            {
                                var csFromXmlName = CoordinateLibrary.Find(csName);
                                if (csFromXmlName != null && csFromXmlName.Epsg > 0)
                                {
                                    drawingCsLabel = csFromXmlName.Label;
                                    return csFromXmlName.Epsg;
                                }
                            }
                        }
                        catch
                        {
                            // XML malformé : on laisse passer au Cas 3 (WKT)
                        }
                    }

                    // Cas 3 : rawCs contient un WKT avec AUTHORITY["EPSG","xxxx"]
                    var matches = Regex.Matches(rawCs, @"AUTHORITY\s*\[\s*""EPSG""\s*,\s*""(\d+)""\s*\]", RegexOptions.IgnoreCase);
                    if (matches.Count > 0 && int.TryParse(matches[matches.Count - 1].Groups[1].Value, out int epsg))
                    {
                        var csByEpsg = CoordinateLibrary.FindByEpsg(epsg);
                        drawingCsLabel = csByEpsg != null ? csByEpsg.Label : $"EPSG:{epsg}";
                        return epsg;
                    }
                }
            }
            catch
            {
                // Le dessin n'a pas de GeoLocationData (eNoGeoData)
            }

            return 0;
        }


        /// <summary>
        /// Définit le système de coordonnées du dessin courant à partir d'un code EPSG (ex: 2154, 3948).
        /// </summary>
        public static bool SetDrawingEPSG(int epsg, Point3d? designPoint = null)
        {
            if (epsg <= 0)
            {
                return false;
            }

            var cs = CoordinateLibrary.FindByEpsg(epsg);
            if (cs == null || string.IsNullOrWhiteSpace(cs.Key))
            {
                return false;
            }

            return SetDrawingCoordinateSystem(cs.Key, designPoint);
        }

        /// <summary>
        /// Définit le système de coordonnées du dessin courant à partir d'une clé CS-MAP Autodesk (ex: "RGF93.Lambert-93").
        /// </summary>
        public static bool SetDrawingCoordinateSystem(string csMapKey, Point3d? designPoint = null)
        {
            if (string.IsNullOrWhiteSpace(csMapKey))
            {
                return false;
            }

            var db = Generic.GetDatabase();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                GeoLocationData geoData = null;

                try
                {
                    ObjectId gdId = db.GeoDataObject;
                    if (!gdId.IsNull)
                    {
                        geoData = tr.GetObject(gdId, OpenMode.ForWrite) as GeoLocationData;
                    }
                }
                catch
                {
                    // Aucun GeoDataObject existant (eNoGeoData) -> on va le créer
                }

                if (geoData == null)
                {
                    geoData = new GeoLocationData
                    {
                        BlockTableRecordId = SymbolUtilityServices.GetBlockModelSpaceId(db)
                    };
                    geoData.PostToDb();
                }

                // Assignation du système de coordonnées CS-MAP (ex: "RGF93.Lambert-93")
                geoData.CoordinateSystem = csMapKey;
                geoData.TypeOfCoordinates = TypeOfCoordinates.CoordinateTypeGrid;
                geoData.HorizontalUnits = UnitsValue.Meters;
                geoData.VerticalUnits = UnitsValue.Meters;

                tr.Commit();
            }

            return true;
        }
    }
}
