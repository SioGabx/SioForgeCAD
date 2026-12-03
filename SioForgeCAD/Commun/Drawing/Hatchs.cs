using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using SioForgeCAD.Commun.Extensions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace SioForgeCAD.Commun.Drawing
{
    public static class Hatchs
    {
        private static void RestoreDrawOrder(DrawOrderTable orderTable, Hatch oldHatch, ObjectId newHatchId, Polyline outsidePolyline, IEnumerable<Curve> insideCurves)
        {
            if (orderTable == null || oldHatch == null || newHatchId.IsNull) return;

            // 1. Récupérer la pile complète du DrawOrder (index 0 = arrière-plan, index max = premier plan)
            ObjectIdCollection fullOrder = orderTable.GetFullDrawOrder(0);
            int oldHatchIndex = fullOrder.IndexOf(oldHatch.ObjectId);

            // 2. Placer la nouvelle hachure juste au-dessus de l'ancienne (elle prendra sa place quand l'ancienne sera effacée)
            if (oldHatchIndex != -1)
            {
                orderTable.MoveAbove(new ObjectIdCollection { newHatchId }, oldHatch.ObjectId);
            }

            // 3. Récupérer les anciens contours associés à l'ancienne hachure
            List<(ObjectId Id, int OrderIndex)> oldContours = new List<(ObjectId, int)>();
            if (oldHatch.Associative)
            {
                for (int i = 0; i < oldHatch.NumberOfLoops; i++)
                {
                    ObjectIdCollection assocIds = oldHatch.GetAssociatedObjectIdsAt(i);
                    if (assocIds == null) continue;

                    foreach (ObjectId id in assocIds)
                    {
                        if (!id.IsNull && !id.IsErased)
                        {
                            int idx = fullOrder.IndexOf(id);
                            if (idx != -1 && !oldContours.Any(x => x.Id == id))
                            {
                                oldContours.Add((id, idx));
                            }
                        }
                    }
                }
            }

            // Trier les anciens contours du plus bas au plus haut dans le DrawOrder
            oldContours = oldContours.OrderBy(x => x.OrderIndex).ToList();

            // Liste des nouveaux contours créés (extérieur + intérieurs)
            List<Curve> newContours = new List<Curve> { outsidePolyline };
            newContours.AddRange(insideCurves.Where(c => c != outsidePolyline));

            // 4. Aligner chaque nouveau contour sur l'ancien contour correspondant
            for (int i = 0; i < newContours.Count; i++)
            {
                Curve newCurve = newContours[i];
                if (newCurve == null || newCurve.ObjectId.IsNull) continue;

                // Cas A : Le contour n'a pas été recréé (il existait déjà dans le dessin) -> on ne touche pas à son DrawOrder !
                if (!newCurve.IsNewObject && oldContours.Any(x => x.Id == newCurve.ObjectId))
                {
                    continue;
                }

                // Cas B : On a un ancien contour correspondant (par index ou par géométrie/aire)
                if (i < oldContours.Count)
                {
                    ObjectId oldContourId = oldContours[i].Id;
                    if (!oldContourId.IsErased && oldContourId != newCurve.ObjectId)
                    {
                        // On place le nouveau contour exactement au niveau de l'ancien
                        orderTable.MoveAbove(new ObjectIdCollection { newCurve.ObjectId }, oldContourId);
                        continue;
                    }
                }

                // Cas C (Fallback) : L'ancienne hachure n'était pas associative (pas d'anciens contours liés)
                // Si au moins un ancien contour était au-dessus de l'ancienne hachure, on met le nouveau au-dessus de la nouvelle hachure
                if (oldContours.Count > 0 && oldHatchIndex != -1)
                {
                    bool wasAboveHatch = oldContours.First().OrderIndex > oldHatchIndex;
                    if (wasAboveHatch)
                        orderTable.MoveAbove(new ObjectIdCollection { newCurve.ObjectId }, newHatchId);
                    else
                        orderTable.MoveBelow(new ObjectIdCollection { newCurve.ObjectId }, newHatchId);
                }
            }
        }

        public static Hatch ApplyHatchV2(Polyline OutsidePolyline, IEnumerable<Curve> OuterMostCurves, Hatch hachure)
        {
            Database db = Generic.GetDatabase();
            Editor ed = Generic.GetEditor();

            // Ne pas utiliser "using" sur TopTransaction !
            Transaction tr = db.TransactionManager.TopTransaction;
            if (tr == null) return null;

            BlockTableRecord btr = Generic.GetCurrentSpaceBlockTableRecord(tr);
            DrawOrderTable orderTable = tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite) as DrawOrderTable;

            // Collection uniquement pour les contours (polylignes)
            ObjectIdCollection contoursCollection = new ObjectIdCollection();

            if (OutsidePolyline.IsNewObject)
            {
                OutsidePolyline.Closed = true;
                OutsidePolyline.AddToDrawingCurrentTransaction();
            }

            List<ObjectId> Inside = new List<ObjectId>();
            foreach (var InsidePolyline in OuterMostCurves)
            {
                if (InsidePolyline == OutsidePolyline) continue;

                OutsidePolyline.CopyPropertiesTo(InsidePolyline);
                ObjectId polylineObjectId = InsidePolyline.ObjectId;

                if (InsidePolyline.IsNewObject)
                {
                    if (InsidePolyline is Polyline pl) pl.Closed = true;
                    polylineObjectId = btr.AppendEntity(InsidePolyline);
                    tr.AddNewlyCreatedDBObject(InsidePolyline, true);
                }

                if (!contoursCollection.Contains(polylineObjectId))
                {
                    contoursCollection.Add(polylineObjectId);
                }
                Inside.Add(polylineObjectId);
            }

            // Ajouter le contour extérieur à la liste des entités à garder au-dessus
            if (!contoursCollection.Contains(OutsidePolyline.ObjectId))
            {
                contoursCollection.Add(OutsidePolyline.ObjectId);
            }

            ObjectIdCollection OutsideObjId = new ObjectIdCollection { OutsidePolyline.ObjectId };

            Hatch oHatch = new Hatch();
            btr.AppendEntity(oHatch);
            tr.AddNewlyCreatedDBObject(oHatch, true);
            oHatch.Associative = true;

            try
            {
                oHatch.AppendLoop(HatchLoopTypes.External, OutsideObjId);
            }
            catch (Exception ex)
            {
                (OutsidePolyline.Clone() as Entity).AddToDrawing(5);
                Generic.WriteMessage("Une erreur est survenue lors de la création de la hachure");
                Debug.WriteLine(ex.ToString());
                return null;
            }

            foreach (var item in Inside)
            {
                ObjectIdCollection InsideObjId = new ObjectIdCollection() { item };
                bool TryAppendLoop(HatchLoopTypes hatchLoopTypes)
                {
                    try
                    {
                        oHatch.AppendLoop(hatchLoopTypes, InsideObjId);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex + " hatchLoopTypes : " + hatchLoopTypes.ToString());
                    }
                    return false;
                }

                // Utilisation de | (OU binaire) au lieu de &
                _ = TryAppendLoop(HatchLoopTypes.Default | HatchLoopTypes.Polyline)
                 || TryAppendLoop(HatchLoopTypes.Outermost | HatchLoopTypes.Polyline)
                 || TryAppendLoop(HatchLoopTypes.Derived | HatchLoopTypes.Polyline)
                 || TryAppendLoop(HatchLoopTypes.Default);
            }

            oHatch.EvaluateHatch(true);
            hachure.CopyPropertiesTo(oHatch);
            oHatch.HatchStyle = HatchStyle.Normal;

            // Récupérer le tuple (Hachure clonée, ObjectId)
            var result = hachure.CopyHatchPropertiesToAndDelete(oHatch);
            if (result.Hachure == null || result.ObjectId.IsNull) return null;

            try
            {
                RestoreDrawOrder(orderTable, hachure, result.ObjectId, OutsidePolyline, OuterMostCurves);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Erreur DrawOrder : " + ex.ToString());
            }

            return result.Hachure;
        }
    }
}
}
