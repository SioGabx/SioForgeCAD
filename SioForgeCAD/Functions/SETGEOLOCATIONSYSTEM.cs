using SioForgeCAD.Commun;
using SioForgeCAD.Commun.Mist.Helpers.Projections;
using SioForgeCAD.Forms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SioForgeCAD.Functions
{
    internal class SETGEOLOCATIONSYSTEM
    {
        public static void Define()
        {
            if (!CoordinateLibrary.IsAvailable)
            {
                Generic.WriteMessage("Aucune bibliothèque de systèmes de coordonnées Autodesk n'a été trouvée.");
                return;
            }

            // 1. Préparer les suggestions (on exclut les projections obsolètes IsLegacy)
            // On inclut la clé, l'EPSG et la description pour que l'utilisateur puisse taper l'un ou l'autre
            var suggestions = CoordinateLibrary.All
                .Select(cs => cs.Epsg > 0
                    ? $"{cs.Key} | EPSG:{cs.Epsg} - {cs.Label}"
                    : $"{cs.Key} - {cs.Label}")
                .ToList();


            using (var dialog = new InputDialogBox(suggestions))
            {
                dialog.SetPrompt("Choisissez une projection (Code CS-MAP, EPSG ou nom) :");

                dialog.SelectAll();

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                string input = dialog.GetUserInput()?.Trim();
                if (string.IsNullOrEmpty(input))
                {
                    return;
                }

                // 2. Résoudre la projection saisie
                CoordinateLibrary.CoordSystem selectedCs = ResolveCoordSystem(input);

                if (selectedCs == null)
                {
                    Generic.WriteMessage($"Projection introuvable pour : '{input}'.");
                    return;
                }

                Generic.WriteMessage($"Projection sélectionnée : {selectedCs.Key} (EPSG:{selectedCs.Epsg}) - {selectedCs.Description}");

                SioForgeCAD.Commun.Mist.Helpers.Projections.DrawingProjection.SetDrawingCoordinateSystem(selectedCs.Key);
            }
        }

        private static CoordinateLibrary.CoordSystem ResolveCoordSystem(string input)
        {
            // Cas 1 : L'utilisateur a cliqué sur une suggestion formatée ("RGF93.Lambert-93 | EPSG:2154 - ...")
            string rawKey = input.Split(new[] { " | ", " - " }, StringSplitOptions.None)[0].Trim();
            var byKey = CoordinateLibrary.Find(rawKey);
            if (byKey != null)
            {
                return byKey;
            }

            // Cas 2 : L'utilisateur a tapé un code EPSG directement ("2154" ou "EPSG:2154")
            string epsgText = input.StartsWith("epsg:", StringComparison.OrdinalIgnoreCase)
                ? input.Substring(5).Trim()
                : input;

            if (int.TryParse(epsgText, out int epsgCode))
            {
                var byEpsg = CoordinateLibrary.FindByEpsg(epsgCode);
                if (byEpsg != null)
                {
                    return byEpsg;
                }
            }

            // Cas 3 : Recherche textuelle libre via la méthode Search intégrée
            return CoordinateLibrary.Search(input, maxResults: 1).FirstOrDefault();
        }
    }
}
