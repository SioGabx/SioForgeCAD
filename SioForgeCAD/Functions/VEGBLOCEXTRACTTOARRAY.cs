using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsSystem;
using SioForgeCAD.Commun;
using SioForgeCAD.Commun.Drawing;
using SioForgeCAD.Commun.Extensions;
using SioForgeCAD.Commun.Mist.DrawJigs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace SioForgeCAD.Functions
{
    public static class VEGBLOCEXTRACTTOARRAY
    {
        public static void Paste()
        {
            var ed = Generic.GetEditor();
            var db = Generic.GetDatabase();

            List<VEGBLOCEXTRACT.VegInstance> rows;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                do
                {
                    var SelectionVegPSR = ed.GetSelectionRedraw("Selectionnez les végétaux à extraire", false, false, VEGBLOCEXTRACT.GetVegSelectionFilter(), new string[] { "Clipboard" });
                    if (SelectionVegPSR.Status == PromptStatus.OK)
                    {

                        ObjectId[] SelectedObjIds = SelectionVegPSR.Value.GetObjectIds();
                        rows = VEGBLOCEXTRACT.ParseSelection(SelectedObjIds).vegInstances;
                    }
                    else if (SelectionVegPSR.Status == PromptStatus.Keyword)
                    {

                        if (!Clipboard.ContainsText())
                        {
                            Generic.WriteMessage("Le presse-papiers ne contient aucune donnée texte.");
                        }

                        string clipboardText = Clipboard.GetText();
                        rows = ParseClipboardData(clipboardText);

                        if (rows.Count == 0)
                        {
                            Generic.WriteMessage("Aucune donnée valide issue de VEGBLOCEXTRACT n'a été trouvée dans le presse-papiers.");
                        }
                    }
                    else
                    {
                        tr.Commit();
                        return;
                    }
                } while (rows is null || rows.Count == 0);


                var Table = GetTables(rows);
                var TableEntities = new DBObjectCollection();
                Table.Explode(TableEntities);
                using (var GetPoint = new GetPointJig()
                {
                    Entities = TableEntities,
                    StaticEntities = new DBObjectCollection(),
                    UpdateFunction = null
                })
                {
                    var GetPointTransientResult = GetPoint.GetPoint("Spécifiez le point d'insertion de la table des végétaux :");

                    if (GetPointTransientResult.Point == null || GetPointTransientResult.PromptPointResult.Status != PromptStatus.OK)
                    {
                        Table.Erase();
                        tr.Commit();
                        return;
                    }

                    Table.Position = GetPointTransientResult.Point.SCG;
                }

                tr.Commit();
            }
            Generic.WriteMessage($"Table des végétaux insérée ({rows.Count} lignes).");
        }


        private static Table GetTables(List<VEGBLOCEXTRACT.VegInstance> rows)
        {
            var db = Generic.GetDatabase();
            var filteredRows = rows.Where(r => r.Quantity != 0).ToList();

            Table table = new Table
            {
                TableStyle = db.Tablestyle,
                Position = Point3d.Origin
            };

            // 1 ligne de titre + 1 ligne d'en-tête + lignes de données
            int numRows = filteredRows.Count + 2;
            int numCols = 2;
            table.SetSize(numRows, numCols);
            table.UniformizeStyle(.1);

            // Ligne 0 : Titre principal
            table.Cells[0, 0].TextString = "Métrés massif : ";
            table.Cells[0, 0].Alignment = CellAlignment.MiddleCenter;

            // Ligne 1 : En-têtes de colonnes
            string[] headers = { "Nom complet", "Qtés" };
            for (int c = 0; c < numCols; c++)
            {
                table.Cells[1, c].TextString = headers[c];
                table.Cells[1, c].Alignment = CellAlignment.MiddleCenter;
            }

            // Lignes 2+ : Données extraites
            for (int i = 0; i < filteredRows.Count; i++)
            {

                int rowIndex = i + 2;
                var item = filteredRows[i];

                table.Cells[rowIndex, 0].TextString = item.CompleteName + (item.Unit.ToUpper().Trim() != "U" ? " (" + item.Unit.Trim() + ")" : "");
                table.Cells[rowIndex, 0].Alignment = CellAlignment.MiddleLeft;
                table.Cells[rowIndex, 0].DataType = new DataTypeParameter(DataType.String, UnitType.Unitless);

                table.Cells[rowIndex, 1].TextString = item.Quantity.ToString();
                table.Cells[rowIndex, 1].Alignment = CellAlignment.MiddleRight;
                table.Cells[rowIndex, 1].DataType = new DataTypeParameter(DataType.Long, UnitType.Unitless);
            }

            table.AutoFitColumns();
            table.MergeCells(CellRange.Create(table, 0, 0, 0, numCols - 1));
            table.GenerateLayout();
            table.AddToDrawing();
            return table;
        }

        private static List<VEGBLOCEXTRACT.VegInstance> ParseClipboardData(string rawText)
        {
            var result = new List<VEGBLOCEXTRACT.VegInstance>();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return result;
            }

            var lines = rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                var cols = line.Split('\t');
                if (cols.Length < 4)
                {
                    continue;
                }

                var CompleteName = cols[1].Trim().Trim('"');
                var Type = cols[0].Trim().Trim('"');
                var Unit = cols[3].Trim().Trim('"');
                var QuantityStr = cols[2].Trim().Trim('"');
                if (double.TryParse(QuantityStr, out double Quantity))
                {
                    Generic.WriteMessage($"Impossible de retrouver la quantité du végétal \"{CompleteName}\". Quantités : \"{QuantityStr}\"");
                }

                var Row = new VEGBLOCEXTRACT.VegInstance(CompleteName, Type, Unit)
                {
                    Quantity = Quantity
                };

                result.Add(Row);
            }

            return result;
        }
    }
}