using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace SioForgeCAD.Commun.Extensions
{
    public static class TableExtensions
    {
        public static bool FixNormal(this Table table)
        {
            if (!table.Normal.IsEqualTo(Vector3d.ZAxis))
            {
                table.Normal = Vector3d.ZAxis;
                return true;
            }
            return false;
        }

        public static void UniformizeStyle(this Table table, double size)
        {
            for (int r = 0; r < table.Rows.Count; r++)
            {
                for (int c = -1; c < table.Columns.Count; c++)
                {
                    var cell = table.Cells[r, c] as Autodesk.AutoCAD.DatabaseServices.Cell;
                    cell.DataType = new DataTypeParameter(DataType.General, UnitType.Unitless);
                    cell.IsMergeAllEnabled = false;
                    cell.Style = ""; //To "suppress" the title and header, style of "Title" or "Header" -> set it to ""
                    cell.TextHeight = size;
                    cell.Borders.Horizontal.Margin = size;
                    cell.Borders.Vertical.Margin = size;

                    cell.Borders.Top.Margin = size;
                    cell.Borders.Bottom.Margin = size;
                    cell.Borders.Left.Margin = size;
                    cell.Borders.Right.Margin = size;
                    cell.Borders.Left.Margin = size;
                    cell.Borders.Right.Margin = size;
                }
            }
        }

        public static void AutoFitColumns(this Table table)
        {
            for (int c = 0; c < table.Columns.Count; c++)
            {
                table.Columns[c].Width = 10000.0;
            }
            table.GenerateLayout();

            // Calculer les bornes X de chaque colonne (avec la largeur de 10000)
            double[] colStartX = new double[table.Columns.Count];
            double currentX = table.Position.X;
            for (int c = 0; c < table.Columns.Count; c++)
            {
                colStartX[c] = currentX;
                currentX += table.Columns[c].Width;
            }

            double[] maxWidths = new double[table.Columns.Count];

            // Décomposer la table en mémoire sans l'ajouter à la base de données
            DBObjectCollection explodedObjs = new DBObjectCollection();
            table.Explode(explodedObjs);

            foreach (DBObject obj in explodedObjs)
            {
                if (obj is Entity ent && (ent is MText || ent is DBText))
                {
                    Extents3d ext = ent.GeometricExtents;
                    double objX = ext.MinPoint.X;
                    double objWidth = ext.MaxPoint.X - ext.MinPoint.X;
                    if (ent is MText entMText)
                    {
                        objWidth = entMText.ActualWidth;
                    }
                    if (ent is DBText entDBText)
                    {
                    }


                    // Identifier à quelle colonne appartient ce texte selon sa position X
                    for (int c = table.Columns.Count - 1; c >= 0; c--)
                    {
                        if (objX >= colStartX[c] - 0.01)
                        {
                            var cell = table.Cells[1, c]; // Récupérer les marges de la colonne
                            double marginLeft = cell.Borders.Left.Margin ?? 0.25;
                            double marginRight = cell.Borders.Right.Margin ?? 0.25;

                            double requiredWidth = objWidth + marginLeft + marginRight + 0.15;
                            if (requiredWidth > maxWidths[c])
                            {
                                maxWidths[c] = requiredWidth;
                            }
                            break;
                        }
                    }
                }
                obj.Dispose();
            }

            for (int c = 0; c < table.Columns.Count; c++)
            {
                if (maxWidths[c] > 0.0)
                {
                    table.Columns[c].Width = maxWidths[c];
                }
            }

            table.GenerateLayout();
        }
    }
}
