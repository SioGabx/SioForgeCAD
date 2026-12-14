using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.BoundaryRepresentation;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.DatabaseServices.Filters;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows.Data;
using Autodesk.Windows.Themes;
using SioForgeCAD.Commun;
using SioForgeCAD.Commun.Extensions;
using SioForgeCAD.Commun.Mist;
using SioForgeCAD.Commun.Mist.Helpers;
using SioForgeCAD.Commun.Mist.Helpers.Projections;
using SioForgeCAD.Forms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Controls;
using System.Windows.Forms;

[assembly: CommandClass(typeof(SioForgeCAD.Commands))]

namespace SioForgeCAD
{
    public class Commands
    {
        //https://forums.autodesk.com/t5/net/net-ribbon-persistance/td-p/12803033
        // Displays the SioForgeCAD main menu and executes the selected option.
        [CommandMethod("SIOFORGECAD")]
        public static void SIOFORGECAD()
        {
            var ed = Generic.GetEditor();
            PromptKeywordOptions promptKeywordOptions = new PromptKeywordOptions("Veuillez selectionner une option")
            {
                AppendKeywordsToMessage = true
            };
            promptKeywordOptions.Keywords.Add("About");
            promptKeywordOptions.Keywords.Add("Settings");
            if (PluginRegister.IsAlreadyRegister())
            {
                promptKeywordOptions.Keywords.Add("Unregister");
            }
            else
            {
                promptKeywordOptions.Keywords.Add("Register");
            }

            promptKeywordOptions.Keywords.Add("LoadCUIX");

            var result = ed.GetKeywords(promptKeywordOptions);
            switch (result.StringResult)
            {
                case "About":
                    Assembly ExAssembly = Assembly.GetExecutingAssembly();

                    string[] About = new string[]
                    {
                        $"{Settings.CopyrightMessage}",
                        $"Build version : {ExAssembly.GetName().Version}",
                        $"Build date    : {ExAssembly.GetLinkerTime()}",
                        $"Plugin path   : \"{ExAssembly.Location}\""
                    };
                    Generic.WriteMessage("\n");
                    Generic.WriteMessage(string.Join("\n", About));
                    break;
                case "Settings":
                    Settings.CreateAllRegistryKeys();
                    Registries.OpenRegEditAtKey(Settings.RegistryPath);
                    break;
                case "Register":
                    PluginRegister.Register();
                    break;
                case "Unregister":
                    PluginRegister.Unregister();
                    break;
                case "LoadCUIX":
                    var doc = Generic.GetDocument();
                    var cs = doc.CreatePartialCui("SIOFORGECAD");
                    cs.AddMacro("Mesurer", "^C^C_MEASUREGEOM _distance", "SFC_Dist", "Mesure la distance entre deux point ou le long d'une polyligne.", "RCDATA_32_QUICKMEASURE", "_MEASUREGEOM", true);
                    cs.AddMacro("Précédente sélection", "(if (wcmatch (getvar 'cmdnames) \"\") (sssetfirst nil (ssget \"_P\")) (ssget \"_P\"))", "SFC_PSelectLast", "Récupère la dernière sélection", "RCDATA_16_SELWIN", "_PSELECT", true);
                    cs.AddPermanentKeyboardShortcut("F1", "Cancel F1", "^C^C", "ID_Cancel_F1");
                    cs.AddPermanentKeyboardShortcut("F4", "Cancel F4", "^P'_.osmode $M=$(if,$(and,$(getvar,osmode),16384),$(-,$(getvar,osmode),16384),$(+,$(getvar,osmode),16384))", "ID_Cancel_F4");
                    cs.AddPermanentKeyboardShortcut("CTRL+Q", "Toggle QPMODE", "'_setvar;pickstyle;$M=$(if,$(eq,$(getvar,pickstyle),2),1,2)", "Toggle_QPMODE");
                    cs.LoadCui();
                    Debug.WriteLine(System.IO.File.Exists(cs.CUIFileName));
                    break;
            }
        }

        //Compute an intermediate point between two elevation points.
        [CommandMethod("SIOFORGECAD", "CCI", CommandFlags.Modal)]
        public static void CCI() => Functions.CCI.Compute();

        //Compute slope value between two elevation points.
        [CommandMethod("SIOFORGECAD", "CCP", CommandFlags.Modal)]
        public static void CCP() => Functions.CCP.Compute();

        //Calculate a point from a known elevation point using a slope.
        [CommandMethod("SIOFORGECAD", "CCD", CommandFlags.Modal)]
        public static void CCD() => Functions.CCD.Compute();

        //Add or subtract an elevation value to/from a point.
        [CommandMethod("SIOFORGECAD", "CCA", CommandFlags.Modal)]
        public static void CCA() => Functions.CCA.Compute();

        //Compute the elevation difference between two points.
        [CommandMethod("SIOFORGECAD", "CCDIF", CommandFlags.Modal)]
        public static void CCDIF() => Functions.CCDIF.Compute();

        //Create a block from a text-based elevation value
        [CommandMethod("SIOFORGECAD", "CCFROMTEXT", CommandFlags.Modal)]
        public static void CCFROMTEXT() => Functions.CCFROMTEXT.CreateCotationBlocFromText();

        //Create a block from a point-based elevation value
        [CommandMethod("SIOFORGECAD", "CCFROMPOINT", CommandFlags.Redraw)]
        public static void CCFROMPOINT() => Functions.CCFROMPOINT.CreateCotationBlocFromDbPoint();

        //Create a block from a block Z elevation value
        [CommandMethod("SIOFORGECAD", "CCFROMBLOCKZ", CommandFlags.Modal)]
        public static void CCFROMBLOCKZ() => Functions.CCFROMZBLK.CreateCotationBlocFromBlockZ();

        //Move a XREF elevation point into the drawing.
        [CommandMethod("SIOFORGECAD", "CCXREF", CommandFlags.Redraw)]
        public static void CCXREF() => Functions.CCXREF.MoveCotationFromXrefToCurrentDrawing();

        //Allow user to rename a block
        [CommandMethod("SIOFORGECAD", "RENBLK", CommandFlags.Redraw)]
        public static void RENBLK() => Functions.RENBLK.RenameBloc();

        //Makes the block instance unique. If several of the selected blocks have the same name, they will then share a new common instance
        [CommandMethod("SIOFORGECAD", "BLKMAKEUNIQUE", CommandFlags.Redraw)]
        public static void BLKMAKEUNIQUE() => new Functions.BLKMAKEUNIQUE(true).MakeUniqueBlockReferences();

        //Makes the block instance unique. If several of the selected blocks have the same name, they will NOT share a new common instance
        [CommandMethod("SIOFORGECAD", "BLKMAKEUNIQUEEACH", CommandFlags.Redraw)]
        public static void BLKMAKEUNIQUEEACH() => new Functions.BLKMAKEUNIQUE(false).MakeUniqueBlockReferences();

        //Convert all entity values in the block to BYBLOCK
        [CommandMethod("SIOFORGECAD", "BLKSETTOBYBBLOCK", CommandFlags.Redraw)]
        public static void BLKSETTOBYBBLOCK() => Functions.BLKSETTOBYBBLOCK.ByBlock(Functions.BLKSETTOBYBBLOCK.HatchSupport.Include);

        //Convert all entity values in the block to BYBLOCK, ignoring HATCH
        [CommandMethod("SIOFORGECAD", "BLKSETTOBYBBLOCKIGNOREHATCH", CommandFlags.Redraw)]
        public static void BLKSETTOBYBBLOCKIGNOREHATCH() => Functions.BLKSETTOBYBBLOCK.ByBlock(Functions.BLKSETTOBYBBLOCK.HatchSupport.Ignore);

        //Convert all entity values in the block to BYBLOCK, HATCH to white (rgb 255,255,255)
        [CommandMethod("SIOFORGECAD", "BLKSETTOBYBBLOCKHATCHSETTOWHITE", CommandFlags.Redraw)]
        public static void BLKSETTOBYBBLOCKHATCHSETTOWHITE() => Functions.BLKSETTOBYBBLOCK.ByBlock(Functions.BLKSETTOBYBBLOCK.HatchSupport.SetToWhite);

        //Allow user to redefine the basepoint of a block instance without moving it
        [CommandMethod("SIOFORGECAD", "BLKINSEDIT", CommandFlags.UsePickSet)]
        [CommandMethod("SIOFORGECAD", "INSEDIT", CommandFlags.UsePickSet)]
        public static void BLKINSEDIT() => Functions.BLKINSEDIT.MoveBasePoint();

        //Convert dynamic block to static block
        [CommandMethod("SIOFORGECAD", "BLKTOSTATICBLOCK", CommandFlags.UsePickSet)]
        public static void BLKTOSTATICBLOCK() => Functions.BLKTOSTATICBLOCK.Convert();

        // Clips block references using a polyline.
        [CommandMethod("SIOFORGECAD", "BLKCLIP", CommandFlags.Redraw)]
        public static void BLKCLIP() => Functions.BLKCLIP.ClipBlocksWithPolyline();

        // Toggles the display of the block clipping frame.
        [CommandMethod("SIOFORGECAD", "BLKCLIPFRAME", CommandFlags.Redraw)]
        public static void BLKCLIPFRAME() => Functions.BLKCLIPFRAME.Toggle();

        //Create  block reference from selection
        [CommandMethod("SIOFORGECAD", "BLKCREATE", CommandFlags.Redraw)]
        public static void BLKCREATE() => Functions.BLKCREATE.Create();

        //Create anonymous block reference from selection
        [CommandMethod("SIOFORGECAD", "BLKCREATEANONYMOUS", CommandFlags.Redraw)]
        public static void BLKCREATEANONYMOUS() => Functions.BLKCREATEANONYMOUS.Create();

        //Convert a block to a XREF
        [CommandMethod("SIOFORGECAD", "BLKTOXREF", CommandFlags.UsePickSet)]
        public static void BLKTOXREF() => Functions.BLKTOXREF.Convert();

        // Adds entities to a block definition.
        [CommandMethod("SIOFORGECAD", "BLKADDENTITIES", CommandFlags.UsePickSet)]
        public static void BLKADDENTITIES() => Functions.BLKADDENTITIES.Add();

        // Replaces all occurrences of one block with another block.
        [CommandMethod("SIOFORGECAD", "BLKREPLACEALL", CommandFlags.UsePickSet)]
        public static void BLKREPLACEALL() => Functions.BLKREPLACE.All();

        // Replaces the selected blocks with another block.
        [CommandMethod("SIOFORGECAD", "BLKREPLACE", CommandFlags.UsePickSet)]
        public static void BLKREPLACE() => Functions.BLKREPLACE.Selected();

        // Makes the block definition scale uniform.
        [CommandMethod("SIOFORGECAD", "BLKSETDEFINITIONTOSCALEUNIFORM", CommandFlags.UsePickSet)]
        public static void BLKSETDEFINITIONTOSCALEUNIFORM() => Functions.BLKSETDEFINITIONTOSCALEUNIFORM.SetBlockScaleToUniform();

        // Makes the block definition explodable.
        [CommandMethod("SIOFORGECAD", "BLKSETDEFINITIONTOEXPLODABLE", CommandFlags.UsePickSet)]
        public static void BLKSETDEFINITIONTOEXPLODABLE() => Functions.BLKSETDEFINITIONTOEXPLODABLE.SetExplodable();

        // Applies the selected references' scale to their block definition.
        [CommandMethod("SIOFORGECAD", "BLKAPPLYSCALE", CommandFlags.UsePickSet)]
        public static void BLKAPPLYSCALE() => Functions.BLKAPPLYSCALE.ApplyBlockScale();

        // Opens the block position management menu.
        [CommandMethod("SIOFORGECAD", "BLKMANAGEPOSITION", CommandFlags.UsePickSet)]
        public static void BLKMANAGEPOSITION() => Functions.BLKMANAGEPOSITION.Menu();

        // Regenerates the modified graphics of block references.
        [CommandMethod("SIOFORGECAD", "BLKREGEN", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "BLKRECORDMODIFIEDGRAPHICS", CommandFlags.Redraw)]
        public static void BLKRECORDMODIFIEDGRAPHICS() => Functions.BLKRECORDMODIFIEDGRAPHICS.Execute();

        // Draws a perpendicular line from a point.
        [CommandMethod("SIOFORGECAD", "DRAWPERPENDICULARLINEFROMPOINT", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public static void DRAWPERPENDICULARLINEFROMPOINT() => Functions.DRAWPERPENDICULARLINEFROMPOINT.DrawPerpendicularLineFromPoint();

        // Converts circles to polylines.
        [CommandMethod("SIOFORGECAD", "CIRCLETOPOLYLIGNE", CommandFlags.Redraw)]
        public static void CIRCLETOPOLYLIGNE() => Functions.CIRCLETOPOLYLIGNE.ConvertCirclesToPolylines();
        // Converts ellipses to polylines.
        [CommandMethod("SIOFORGECAD", "ELLIPSETOPOLYLIGNE", CommandFlags.Redraw)]
        public static void ELLIPSETOPOLYLIGNE() => Functions.ELLIPSETOPOLYLIGNE.ConvertEllipseToPolylines();
        // Converts lines to polylines.
        [CommandMethod("SIOFORGECAD", "LINETOPOLYLIGNE", CommandFlags.Redraw)]
        public static void LINETOPOLYLIGNE() => Functions.LINETOPOLYLIGNE.ConvertLineToPolylines();

        // Converts 3D polylines to 2D polylines.
        [CommandMethod("SIOFORGECAD", "POLYLINE3DTOPOLYLIGNE", CommandFlags.Redraw)]
        public static void POLYLINE3DTOPOLYLIGNE() => Functions.POLYLINE3DTOPOLYLIGNE.ConvertPolyline3dToPolylines();

        // Converts 2D polylines to polylines.
        [CommandMethod("SIOFORGECAD", "POLYLINE2DTOPOLYLIGNE", CommandFlags.Redraw)]
        public static void POLYLINE2DTOPOLYLIGNE() => Functions.POLYLINE2DTOPOLYLIGNE.ConvertPolyline2dToPolylines();

        // Converts the selected curves to polygons.
        [CommandMethod("SIOFORGECAD", "CURVETOPOLYGON", CommandFlags.UsePickSet)]
        public static void CURVETOPOLYGON() => Functions.CURVETOPOLYGON.Convert();

        // Draws terrain from the selected points.
        [CommandMethod("SIOFORGECAD", "DRAWCPTERRAIN", CommandFlags.Redraw)]
        public static void DRAWCPTERRAIN() => new Functions.DRAWCPTERRAIN().DrawTerrainFromSelectedPoints();

        // Projects objects onto the terrain.
        [CommandMethod("SIOFORGECAD", "DROPCPOBJECTTOTERRAIN", CommandFlags.UsePickSet)]
        public static void DROPCPOBJECTTOTERRAIN() => Functions.DROPCPOBJECTTOTERRAIN.Project();

        // Computes and draws a gradient between points.
        [CommandMethod("SIOFORGECAD", "DRAWCPORDERGRADIENT", CommandFlags.UsePickSet)]
        public static void DRAWCPORDERGRADIENT() => Functions.DRAWCPORDERGRADIENT.Compute();

        //Force layer color to selected entities (changes "BYLAYER" to layer color)
        [CommandMethod("SIOFORGECAD", "FORCELAYERCOLORTOENTITY", CommandFlags.Redraw)]
        public static void FORCELAYERCOLORTOENTITY() => Functions.FORCELAYERCOLORTOENTITY.Convert();

        // Converts the color of the selected entities to grayscale.
        [CommandMethod("SIOFORGECAD", "SETSELECTEDENTITIESCOLORTOGRAYSCALE", CommandFlags.Redraw)]
        public static void SETSELECTEDENTITIESCOLORTOGRAYSCALE() => Functions.SETSELECTEDENTITIESCOLORTOGRAYSCALE.Set();

        // Changes the brightness of the selected entities.
        [CommandMethod("SIOFORGECAD", "SETSELECTEDENTITIESBRIGHTNESS", CommandFlags.Redraw)]
        public static void SETSELECTEDENTITIESBRIGHTNESS() => Functions.SETSELECTEDENTITIESBRIGHTNESS.Set();

        // Changes the saturation of the selected entities.
        [CommandMethod("SIOFORGECAD", "SETSELECTEDENTITIESSATURATION", CommandFlags.Redraw)]
        public static void SETSELECTEDENTITIESSATURATION() => Functions.SETSELECTEDENTITIESBRIGHTNESS.Set();

        // Changes the contrast of the selected entities.
        [CommandMethod("SIOFORGECAD", "SETSELECTEDENTITIESCONTRAST", CommandFlags.Redraw)]
        public static void SETSELECTEDENTITIESCONTRAST() => Functions.SETSELECTEDENTITIESCONTRAST.Set();

        // Displays external reference layers in grayscale.
        [CommandMethod("SIOFORGECAD", "OVERRIDEXREFLAYERSCOLORSTOGRAYSCALE", CommandFlags.UsePickSet)]
        public static void OVERRIDEXREFLAYERSCOLORSTOGRAYSCALE() => Functions.OVERRIDEXREFLAYERSCOLORSTOGRAYSCALE.Convert();

        // Selects all entities on the selected layers.
        [CommandMethod("SIOFORGECAD", "SSL", CommandFlags.Redraw)]
        public static void SSL() => Functions.SPECIALSSELECTIONS.AllOnSelectedEntitiesLayers();

        // Selects all entities with the same colors as the selection.
        [CommandMethod("SIOFORGECAD", "SSC", CommandFlags.Redraw)]
        public static void SSC() => Functions.SPECIALSSELECTIONS.AllWithSelectedEntitiesColors();

        // Selects all entities with the same transparency as the selection.
        [CommandMethod("SIOFORGECAD", "SST", CommandFlags.Redraw)]
        public static void SST() => Functions.SPECIALSSELECTIONS.AllWithSelectedEntitiesTransparency();

        // Selects all entities with the same types as the selection.
        [CommandMethod("SIOFORGECAD", "SSE", CommandFlags.Redraw)]
        public static void SSE() => Functions.SPECIALSSELECTIONS.AllWithSelectedEntitiesTypes();

        //Select all block instance of selected blocks
        [CommandMethod("SIOFORGECAD", "SSBLK", CommandFlags.Redraw)]
        public static void SSBLK() => Functions.SPECIALSSELECTIONS.AllBlockWithSelectedBlocksNames();

        //Select all entities on current layer
        [CommandMethod("SIOFORGECAD", "SSCL", CommandFlags.Transparent)]
        public static void SSCL() => Functions.SPECIALSSELECTIONS.AllOnCurrentLayer();

        // Selects entities inside or crossing a polyline.
        [CommandMethod("SIOFORGECAD", "SSALLINSIDE", CommandFlags.Redraw)]
        public static void SSALLINSIDE() => Functions.SPECIALSSELECTIONS.InsideCrossingPolyline();

        // Selects entities strictly inside a polyline.
        [CommandMethod("SIOFORGECAD", "SSALLSTRICTLYINSIDE", CommandFlags.Redraw)]
        public static void SSALLSTRICTLYINSIDE() => Functions.SPECIALSSELECTIONS.InsideStrictPolyline();

        // Selects entities by elevation.
        [CommandMethod("SIOFORGECAD", "SSELEV", CommandFlags.Redraw)]
        public static void SSELEV() => Functions.SSELEV.SelectByElevation();

        // Rotates the selected entities around a reference point.
        [CommandMethod("SIOFORGECAD", "RRR", CommandFlags.UsePickSet)]
        public static void RRR() => Functions.RRR.Rotate();

        // Orients the user coordinate system according to the current view.
        [CommandMethod("SIOFORGECAD", "RP2", CommandFlags.NoPaperSpace | CommandFlags.Interruptible)]
        public static void RP2() => Functions.RP2.RotateUCS();

        // Frames the selected entities in the view.
        [CommandMethod("SIOFORGECAD", "FRAMESELECTED", CommandFlags.Redraw)]
        public static void FRAMESELECTED() => Functions.FRAMESELECTED.FrameEntitiesToView();

        // Computes the storage volume between surfaces or points.
        [CommandMethod("SIOFORGECAD", "VOLUMESTOCKAGEEP", CommandFlags.Redraw)]
        public static void VOLUMESTOCKAGEEP() => Functions.VOLUMESTOCKAGEEP.Compute();

        // Converts an area into a field or usable value.
        [CommandMethod("SIOFORGECAD", "AREATOFIELD", CommandFlags.Redraw)]
        public static void AREATOFIELD() => Functions.AREATOFIELD.Compute();

        // Computes the total area of the selected objects.
        [CommandMethod("SIOFORGECAD", "TAREA", CommandFlags.Redraw)]
        public static void TAREA() => Functions.TAREA.Compute();

        // Computes the total length of the selected objects.
        [CommandMethod("SIOFORGECAD", "TLENS", CommandFlags.Redraw)]
        public static void TLENS() => Functions.TLENS.Compute();

        // Computes cumulative information for the selected blocks.
        [CommandMethod("SIOFORGECAD", "TBLK", CommandFlags.Redraw)]
        public static void TBLK() => Functions.TBLK.Compute();

        // Computes cumulative values for block attributes.
        [CommandMethod("SIOFORGECAD", "TBLKATTR", CommandFlags.Redraw)]
        public static void TBLKATTR() => Functions.TBLK.ComputeCumulativeAttributes();
        // Displays detailed block attribute information.
        [CommandMethod("SIOFORGECAD", "TBLKATTRDETAILED", CommandFlags.Redraw)]
        public static void TBLKATTRDETAILED() => Functions.TBLK.ComputeDetailed();

        // Creates a vegetation block.
        [CommandMethod("SIOFORGECAD", "VEGBLOC", CommandFlags.Modal)]
        public static void VEGBLOC() => Functions.VEGBLOC.Create();

        // Edits a selected vegetation block.
        [CommandMethod("SIOFORGECAD", "VEGBLOCEDIT", CommandFlags.UsePickSet)]
        public static void VEGBLOCEDIT() => Functions.VEGBLOCEDIT.Edit();

        // Counts the fills in vegetation blocks.
        [CommandMethod("SIOFORGECAD", "VEGBLOCCOUNTFILL", CommandFlags.Redraw)]
        public static void VEGBLOCCOUNTFILL() => Functions.VEGBLOCCOUNTFILL.CountFill();

        // Toggles grip copying for vegetation blocks.
        [CommandMethod("SIOFORGECAD", "VEGBLOCCOPYGRIP", CommandFlags.UsePickSet)]
        public static void VEGBLOCCOPYGRIP() => Functions.VEGBLOCCOPYGRIP.ToggleGrip();

        // Adds a legend for vegetation blocks.
        [CommandMethod("SIOFORGECAD", "VEGBLOCLEGEND", CommandFlags.UsePickSet)]
        public static void VEGBLOCLEGEND() => Functions.VEGBLOCLEGEND.Add();

        // Creates a layout from vegetation blocks.
        [CommandMethod("SIOFORGECAD", "VEGBLOCLAYOUT", CommandFlags.UsePickSet)]
        public static void VEGBLOCLAYOUT() => Functions.VEGBLOCLAYOUT.Create();

        // Extracts data from vegetation blocks.
        [CommandMethod("SIOFORGECAD", "VEGBLOCEXTRACT", CommandFlags.Redraw)]
        public static void VEGBLOCEXTRACT() => Functions.VEGBLOCEXTRACT.Extract();

        // Paste VEGBLOCEXTRACT data into a table.
        [CommandMethod("SIOFORGECAD", "VEGBLOCEXTRACTTOARRAY", CommandFlags.Modal)]
        public static void VEGBLOCEXTRACTTOARRAY() => Functions.VEGBLOCEXTRACTTOARRAY.Paste();

        // Exports vegetation blocks to SVG format for Illustrator.
        [CommandMethod("SIOFORGECAD", "VEGBLOCEXPORTTOILLUSTRATOR", CommandFlags.Redraw)]
        public static void VEGBLOCEXPORTTOILLUSTRATOR() => Functions.VEGBLOCEXPORTTOILLUSTRATOR.ExportToSvg();

        // Draws battlements or battlement-like elements.
        [CommandMethod("SIOFORGECAD", "BATTLEMENTS", CommandFlags.Modal)]
        public static void BATTLEMENTS() => Functions.BATTLEMENTS.Draw();

        // Applies a perspective transformation to the geometry.
        [CommandMethod("SIOFORGECAD", "PERSPECTIVETRANSFORM", CommandFlags.Modal)]
        public static void PERSPECTIVETRANSFORM() => Functions.PERSPECTIVETRANSFORM.Create();

        // Draws pavement with a random layout.
        [CommandMethod("SIOFORGECAD", "RANDOMPAVEMENT", CommandFlags.Modal)]
        public static void RANDOMPAVEMENT() => Functions.RANDOMPAVEMENT.Draw();

        // Cleans the drawing by removing unused elements.
        [CommandMethod("SIOFORGECAD", "PURGEALL", CommandFlags.Modal | CommandFlags.NoBlockEditor)]
        public static void PURGEALL() => Functions.PURGEALL.Purge();

        // Reads extended data from the selected entities.
        [CommandMethod("SIOFORGECAD", "READXDATA", CommandFlags.UsePickSet)]
        public static void READXDATA() => Functions.ENTITIESXDATA.Read();

        // Removes extended data from the selected entities.
        [CommandMethod("SIOFORGECAD", "REMOVEENTITIESXDATA", CommandFlags.UsePickSet)]
        public static void REMOVEENTITIESXDATA() => Functions.ENTITIESXDATA.Remove();

        // Removes all extended data from the drawing.
        [CommandMethod("SIOFORGECAD", "REMOVEALLENTITIESXDATA", CommandFlags.Modal)]
        public static void REMOVEALLENTITIESXDATA() => Functions.ENTITIESXDATA.RemoveAll();

        //Cut a hatch in half or more (cut with a existing polyline)
        [CommandMethod("SIOFORGECAD", "CUTHATCH", CommandFlags.UsePickSet)]
        public static void CUTHATCH() => Functions.CUTHATCH.CutHoleHatch();

        //Merge two hatches together
        [CommandMethod("SIOFORGECAD", "MERGEHATCH", CommandFlags.UsePickSet)]
        public static void MERGEHATCH() => Functions.MERGEHATCH.Merge();

        //Scale each of the selected objects relative to themselves
        [CommandMethod("SIOFORGECAD", "SCALEBY", CommandFlags.UsePickSet)]
        public static void SCALEBY() => Functions.SCALEBY.ScaleBy();

        //Scale each of the selected objects relative to themselves to fit a specified size
        [CommandMethod("SIOFORGECAD", "SCALEFIT", CommandFlags.UsePickSet)]
        public static void SCALEFIT() => Functions.SCALEFIT.ScaleFit();

        //Scale each of the selected objects relative to themselves to fit a random size between a range
        [CommandMethod("SIOFORGECAD", "SCALERANDOM", CommandFlags.UsePickSet)]
        public static void SCALERANDOM() => Functions.SCALERANDOM.Scale();

        [CommandMethod("SIOFORGECAD", "GETINNERCENTROID", CommandFlags.UsePickSet)]
        //Add a point to the within centroid of a polyline
        public static void GETINNERCENTROID() => Functions.GETINNERCENTROID.Get();

        // Fusionne plusieurs polylignes en une seule.
        [CommandMethod("SIOFORGECAD", "MERGEPOLYLIGNES", CommandFlags.UsePickSet)]
        public static void MERGEPOLYLIGNES() => Functions.MERGEPOLYLIGNES.Merge();

        // Soustrait une polyligne d'une autre.
        [CommandMethod("SIOFORGECAD", "SUBSTRACTPOLYLIGNES", CommandFlags.UsePickSet)]
        public static void SUBSTRACTPOLYLIGNES() => Functions.SUBSTRACTPOLYLIGNES.Substract();

        // Checks whether a polyline is oriented clockwise.
        [CommandMethod("SIOFORGECAD", "POLYISCLOCKWISE", CommandFlags.UsePickSet)]
        public static void POLYISCLOCKWISE() => Functions.POLYISCLOCKWISE.Check();

        // Ajoute des points aux sommets des polylignes.
        [CommandMethod("SIOFORGECAD", "ADDDBPOINTSATPOLYLIGNEVERTICES", CommandFlags.Redraw)]
        public static void ADDDBPOINTSATPOLYLIGNEVERTICES() => Functions.ADDDBPOINTSATPOLYLIGNEVERTICES.Execute();

        [CommandMethod("SIOFORGECAD", "VIEWGEOMETRYVERTEX", CommandFlags.Redraw)]
        //Overule to draw a circle at each vertex of the selected entities
        public static void VIEWGEOMETRYVERTEX() => Functions.VIEWGEOMETRYVERTEX.ToggleOverrule();

        // Computes the average length of the selected lines.
        [CommandMethod("SIOFORGECAD", "LINESAVERAGE", CommandFlags.UsePickSet)]
        public static void LINESAVERAGE() => Functions.LINESAVERAGE.Compute();

        //ViewPorts lock / unlock all
        [CommandMethod("SIOFORGECAD", "VPL", CommandFlags.NoBlockEditor)]
        [CommandMethod("SIOFORGECAD", "VPLOCK", CommandFlags.NoBlockEditor)]
        [CommandMethod("SIOFORGECAD", "VPUNLOCK", CommandFlags.NoBlockEditor)]
        [CommandMethod("SIOFORGECAD", "VIEWPORTLOCK", CommandFlags.NoBlockEditor)]
        public static void VIEWPORTLOCK() => Functions.VIEWPORTLOCK.Menu();

        // Cleans the selected polylines.
        [CommandMethod("SIOFORGECAD", "POLYCLEAN", CommandFlags.UsePickSet)]
        public static void POLYCLEAN() => Functions.POLYCLEAN.PolyClean();

        // Optimizes the selected polylines.
        [CommandMethod("SIOFORGECAD", "POLYOPTIMIZE", CommandFlags.UsePickSet)]
        public static void POLYOPTIMIZE() => Functions.POLYOPTIMIZE.PolyOptimize();

        // Adds or updates the selection style settings panel.
        [CommandMethod("SIOFORGECAD", "PICKSTYLETRAY", CommandFlags.Transparent)]
        public static void PICKSTYLETRAY() => Functions.PICKSTYLETRAY.AddTray();

        // Converts a raster image into an embedded OLE object.
        [CommandMethod("SIOFORGECAD", "CONVERTIMAGETOOLE", CommandFlags.UsePickSet)]
        [CommandMethod("SIOFORGECAD", "EMBEDIMAGE", CommandFlags.UsePickSet)]
        public static void CONVERTIMAGETOOLE() => Functions.CONVERTIMAGETOOLE.RasterToOle();

        // Copies geometry from model space to paper space.
        [CommandMethod("SIOFORGECAD", "COPYMODELTOPAPER", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor | CommandFlags.NoPerspective)]
        public static void COPYMODELTOPAPER() => Functions.COPYMODELTOPAPER.ChangeSpace();

        // Copies geometry from paper space to model space.
        [CommandMethod("SIOFORGECAD", "COPYPAPERTOMODEL", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor | CommandFlags.NoPerspective)]
        public static void COPYPAPERTOMODEL() => Functions.COPYPAPERTOMODEL.ChangeSpace();

        //Outline (in model space) the selected viewport
        [CommandMethod("SIOFORGECAD", "VPO", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        [CommandMethod("SIOFORGECAD", "VIEWPORTOUTLINE", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        public static void VIEWPORTOUTLINE() => Functions.VIEWPORTOUTLINE.OutlineSelected();

        //Outline (in model space) all viewport in the drawing
        [CommandMethod("SIOFORGECAD", "VPOALL", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        [CommandMethod("SIOFORGECAD", "VIEWPORTOUTLINEALL", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        public static void VIEWPORTOUTLINEALL() => Functions.VIEWPORTOUTLINE.OutlineAll(false);


        //Outline (in model space) all viewport  in current layout tab
        [CommandMethod("SIOFORGECAD", "VPOSELECTEDLAYOUTTAB", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        public static void VPOSELECTEDLAYOUTTAB() => Functions.VIEWPORTOUTLINE.OutlineAll(true);

        //Configures the plot transparency of the selected viewports.
        [CommandMethod("SIOFORGECAD", "VPSETPLOTTRANSPARENCY", CommandFlags.UsePickSet | CommandFlags.NoBlockEditor)]
        public static void VPSETPLOTTRANSPARENCY() => Functions.VPSETPLOTTRANSPARENCY.Set();

        //Delete groups inside of a larger groups
        [CommandMethod("SIOFORGECAD", "DELETESUBGROUP", CommandFlags.Redraw)]
        public static void DELETESUBGROUP() => Functions.DELETESUBGROUP.Delete();

        //Limit the number of selected entities.
        [CommandMethod("SIOFORGECAD", "LIMITNUMBERINSELECTION", CommandFlags.Redraw)]
        public static void LIMITNUMBERINSELECTION() => Functions.LIMITNUMBERINSELECTION.Limit();

        //Rotate selected entities along a single axis (X, Y, Z)
        [CommandMethod("SIOFORGECAD", "ROTATEONSINGLEAXIS", CommandFlags.UsePickSet)]
        public static void ROTATEONSINGLEAXIS() => Functions.ROTATEONSINGLEAXIS.Rotate();

        //Draw the bounding box of selected entities
        [CommandMethod("SIOFORGECAD", "DRAWBOUNDINGBOX", CommandFlags.UsePickSet)]
        [CommandMethod("SIOFORGECAD", "DRAWEXTENDS", CommandFlags.UsePickSet)]
        public static void DRAWBOUNDINGBOX() => Functions.DRAWBOUNDINGBOX.Draw();

        //Allow user to import multiples DXF or DWG at once
        [CommandMethod("SIOFORGECAD", "DXFIMPORT", CommandFlags.UsePickSet)]
        public static void DXFIMPORT() => Functions.DXFIMPORT.Import();

        //Recreate the polyline arround each selected hatch
        [CommandMethod("SIOFORGECAD", "RECREATEASSOCIATIVEHATCHBOUNDARY", CommandFlags.UsePickSet)]
        [CommandMethod("SIOFORGECAD", "HATCHRECREATEMISSINGBOUNDARIES", CommandFlags.UsePickSet)]
        public static void HATCHRECREATEMISSINGBOUNDARIES() => Functions.HATCHRECREATEMISSINGBOUNDARIES.Recreate();

        // Recherche les hachures dont l'aire n'est pas valide.
        [CommandMethod("SIOFORGECAD", "HATCHSELECTWITHINVALIDAREA", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "FINDHATCHWITHOUTVALIDAREA", CommandFlags.Redraw)]
        public static void FINDHATCHWITHOUTVALIDAREA() => Functions.FINDHATCHWITHOUTVALIDAREA.Search();

        // Find non-associative hatches
        [CommandMethod("SIOFORGECAD", "HATCHSELECTWITHOUTASSOCIATIVEBOUNDARY", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "FINDHATCHWITHOUTASSOCIATIVEBOUNDARY", CommandFlags.Redraw)]
        public static void FINDHATCHWITHOUTASSOCIATIVEBOUNDARY() => Functions.FINDHATCHWITHOUTASSOCIATIVEBOUNDARY.Search();

        // Finds hatches whose associated boundary is on another layer.
        [CommandMethod("SIOFORGECAD", "HATCHSELECTASSOCIATIVEBOUNDARYNOTSAMELAYER", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "FINDHATCHASSOCIATIVEBOUNDARYNOTSAMELAYER", CommandFlags.Redraw)]
        public static void FINDHATCHASSOCIATIVEBOUNDARYNOTSAMELAYER() => Functions.FINDHATCHASSOCIATIVEBOUNDARYNOTSAMELAYER.Search();

        //Flatten Each Entity
        [CommandMethod("SIOFORGECAD", "SMARTFLATTEN", CommandFlags.UsePickSet)]
        public static void SMARTFLATTEN() => Functions.SMARTFLATTEN.Flatten();

        //Flatten Each Entity
        [CommandMethod("SIOFORGECAD", "SMARTFLATTENEVERYTHINGS", CommandFlags.UsePickSet)]
        public static void SMARTFLATTENEVERYTHINGS() => Functions.SMARTFLATTEN.FlattenAll();

        // Removes formatting from the selected text objects.
        [CommandMethod("SIOFORGECAD", "STRIPTEXTFORMATING", CommandFlags.UsePickSet)]
        public static void STRIPTEXTFORMATING() => Functions.STRIPTEXTFORMATING.Strip();

        //Fix possible issues in drawing
        [CommandMethod("SIOFORGECAD", "FIXDRAWING", CommandFlags.Modal)]
        public static void FIXDRAWING() => Functions.FIXDRAWING.Fix();

        // Toggles the grip of wipeout objects.
        [CommandMethod("SIOFORGECAD", "WIPEOUTGRIP", CommandFlags.UsePickSet)]
        public static void WIPEOUTGRIP() => Functions.WIPEOUTGRIP.ToggleGrip();

        // Toggles automatic saving when closing the drawing.
        [CommandMethod("SIOFORGECAD", "SAVEFILEATCLOSE", CommandFlags.Redraw)]
        public static void SAVEFILEATCLOSE() => Functions.SAVEFILEATCLOSE.Toggle();

        // Recherche et supprime les objets proxy du dessin.
        [CommandMethod("SIOFORGECAD", "REMOVEALLPROXIES", CommandFlags.Redraw)]
        public static void REMOVEALLPROXIES() => Functions.REMOVEALLPROXIES.SearchAndEraseProxy();

        // Creates regions from polyline boundaries.
        [CommandMethod("SIOFORGECAD", "SKETCHUPCREATEREGIONFROMPOLY", CommandFlags.Redraw)]
        public static void SKETCHUPCREATEREGIONFROMPOLY() => Functions.SKETCHUPCREATEREGIONFROMPOLY.GenerateRegionFromBoundaries();

        // Creates terrain from elevation points.
        [CommandMethod("SIOFORGECAD", "CREATETERRAINFROMPOINTS", CommandFlags.Redraw)]
        public static void CREATETERRAINFROMPOINTS() => Functions.CREATETERRAINFROMPOINTS.GeneratePointsFromAlt();

        // Analyzes a selection of 3D triangular regions representing a topographic terrain surface, then visualizes slope steepness and aspect (downhill flow direction) using color-coded 3D solid hatches and flow arrows.
        [CommandMethod("SIOFORGECAD", "COLORERTERRAIN", CommandFlags.Redraw)]
        public static void COLORERTERRAIN() => Functions.COLORERTERRAIN.Execute();

        // Creates multiple offsets of the selected objects.
        [CommandMethod("SIOFORGECAD", "OFFSETMULTIPLE", CommandFlags.Redraw)]
        public static void OFFSETMULTIPLE() => Functions.OFFSETMULTIPLE.Execute();

        // Prolonge une polyligne jusqu'à une limite.
        [CommandMethod("SIOFORGECAD", "EXTENDPOLY", CommandFlags.Redraw)]
        public static void EXTENDPOLY() => Functions.EXTENDPOLY.Execute();

        // Copies geometry to the clipboard for InDesign.
        [CommandMethod("SIOFORGECAD", "COPYGEOMETRYTOCLIPBOARDFORINDESIGN", CommandFlags.Redraw)]
        public static void COPYGEOMETRYTOCLIPBOARDFORINDESIGN() => Functions.COPYGEOMETRYTOCLIPBOARDFORINDESIGN.Copy();

        // Renames a layout.
        [CommandMethod("SIOFORGECAD", "RENAMELAYOUT", CommandFlags.UsePickSet)]
        public static void RENAMELAYOUT() => Functions.RENAMELAYOUT.Rename();

        // Renomme des calques.
        [CommandMethod("SIOFORGECAD", "RENAMELAYERS", CommandFlags.UsePickSet)]
        public static void RENAMELAYERS() => Functions.RENAMELAYERS.Rename();

        // Opens the drawing custom properties management menu.
        [CommandMethod("SIOFORGECAD", "MANAGEDRAWINGCUSTOMPROPERTIES", CommandFlags.UsePickSet)]
        public static void MANAGEDRAWINGCUSTOMPROPERTIES() => Functions.MANAGEDRAWINGCUSTOMPROPERTIES.Menu();

        // Opens the user coordinate system management menu.
        [CommandMethod("SIOFORGECAD", "MANAGESCU", CommandFlags.UsePickSet)]
        public static void MANAGESCU() => Functions.MANAGESCU.Menu();

        // Imports 3D geometry from an OBJ file.
        [CommandMethod("SIOFORGECAD", "IMPORT3DGEOMETRYFROMOBJFILE", CommandFlags.UsePickSet)]
        public static void IMPORT3DGEOMETRYFROMOBJFILE() => Functions.IMPORT3DGEOMETRYFROMOBJFILE.Menu();

        // Updates the drawing's external references.
        [CommandMethod("SIOFORGECAD", "UPDATEXREFS", CommandFlags.UsePickSet)]
        public static void UPDATEXREFS() => Functions.UPDATEXREFS.Update();

        // Copies objects in an array pattern.
        [CommandMethod("SIOFORGECAD", "ARRAYCOPY", CommandFlags.Redraw)]
        public static void ARRAYCOPY() => Functions.ARRAYCOPY.Execute();

        // Creates the outer outline of a polyline.
        [CommandMethod("SIOFORGECAD", "POLYOUTLINE", CommandFlags.Redraw)]
        public static void POLYOUTLINE() => Functions.POLYOUTLINE.CreatePolyOutline();

        // Creates a layout from a rectangle.
        [CommandMethod("SIOFORGECAD", "LAYOUTFROMRECTANGLE", CommandFlags.Redraw)]
        public static void LAYOUTFROMRECTANGLE() => Functions.LAYOUTFROMRECTANGLE.Execute();

        // Shows or hides the custom layout bar.
        [CommandMethod("SIOFORGECAD", "CUSTOMLAYOUTBAR", CommandFlags.Redraw)]
        public static void CUSTOMLAYOUTBAR() => Functions.CUSTOMLAYOUTBAR.Toggle();

        // Dessine le cadre de la zone papier.
        [CommandMethod("SIOFORGECAD", "DRAWPAPERFRAME", CommandFlags.Redraw)]
        public static void DRAWPAPERFRAME() => Functions.DRAWPAPERFRAME.Draw();

        // Opens the publish dialog for the selected layouts.
        [CommandMethod("SIOFORGECAD", "PUBLISHSELECTEDLAYOUTS", CommandFlags.Redraw)]
        public static void PUBLISHSELECTEDLAYOUTS() => Functions.PUBLISHSELECTEDLAYOUTS.ShowPublishDialog();

        // Creates contour lines from elevation points.
        [CommandMethod("SIOFORGECAD", "CREATECONTOURSLINESFROMPOINTS", CommandFlags.Redraw)]
        public static void CREATECONTOURSLINESFROMPOINTS() => Functions.CREATECONTOURSLINESFROMPOINTS.GeneratePointsFromAlt();

        // Adds labels to contour lines.
        [CommandMethod("SIOFORGECAD", "CREATELABELSONCONTOURELEVATIONS", CommandFlags.Redraw)]
        public static void CREATELABELSONCONTOURELEVATIONS() => Functions.CREATELABELSONCONTOURELEVATIONS.Create();

        // Toggles layer comparison.
        [CommandMethod("SIOFORGECAD", "TOGGLELAYERCOMPARE", CommandFlags.Redraw)]
        public static void TOGGLELAYERCOMPARE() => Functions.TOGGLELAYERCOMPARE.Execute();

        // Selects spread points according to the requested criteria.
        [CommandMethod("SIOFORGECAD", "SELECTSPREADPOINTS", CommandFlags.Redraw)]
        public static void SELECTSPREADPOINTS() => Functions.SELECTSPREADPOINTS.Select();
        // Converts the selected solids to hatches.
        [CommandMethod("SIOFORGECAD", "SOLIDTOHATCH", CommandFlags.Redraw)]
        public static void SOLIDTOHATCH() => Functions.SOLIDTOHATCH.Convert();

        // Import a point cloud from a LAS or LAZ file.
        [CommandMethod("SIOFORGECAD", "LAZIMPORT", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "LASIMPORT", CommandFlags.Redraw)]
        public static void LASIMPORT() => Functions.LASIMPORT.ImportLAS();

        //Divide a polyline into equal areas
        [CommandMethod("SIOFORGECAD", "DIVIDEPOLYLIGNINEQUALAREA", CommandFlags.Redraw)]
        public static void DIVIDEPOLYLIGNINEQUALAREAS() => Functions.DIVIDEPOLYLIGNINEQUALAREAS.DivideInEqualAreas();

        //Divide a polyline into equal areas
        [CommandMethod("SIOFORGECAD", "EXECUTEONEACHOBJECTSINSELECTION", CommandFlags.Redraw)]
        public static async void EXECUTEONEACHOBJECTSINSELECTION() => await Functions.EXECUTEONEACHOBJECTSINSELECTION.RunCommandOnSelectionAsync();

        //Searches for specific block references across drawing hierarchies and generates their full parent-child structure directly to the system clipboard.
        [CommandMethod("SIOFORGECAD", "BLKFINDTREESTRUCTURE", CommandFlags.Redraw)]
        public static void BLKFINDTREESTRUCTURE() => Functions.BLKFINDTREESTRUCTURE.Find();

        //Prompts the user to select polylines and automatically creates an associative SOLID hatch for every closed polyline in the selection.
        [CommandMethod("SIOFORGECAD", "BATCHHATCHPOLYS", CommandFlags.Redraw)]
        public static void BATCHHATCHPOLYS() => Functions.BATCHHATCHPOLYS.HatchClosedPolylines();

        //Clone a source hatch and replace the target while preserving its properties, patterns, valid loops, and draw order. Handle unavailable or custom patterns
        [CommandMethod("SIOFORGECAD", "HATCHCOPYPROPERTIES", CommandFlags.Redraw)]
        [CommandMethod("SIOFORGECAD", "COPYHATCHPROPERTIES", CommandFlags.Redraw)]
        public static void HATCHCOPYPROPERTIES() => Functions.HATCHCOPYPROPERTIES.CopyProperties();

        //Quickly inspect the exact scale of any Paper Space viewport => formatted scale ratio (such as 1/500 or 1/200)
        [CommandMethod("SIOFORGECAD", "VPGETSCALEINFO", CommandFlags.Redraw)]
        public static void VPGETSCALEINFO() => Functions.VPGETSCALEINFO.GetViewportScaleInfo();

        // Displays the memory size of the selected object.
        [CommandMethod("SIOFORGECAD", "GETOBJECTBYTESIZE", CommandFlags.Redraw)]
        public static void GETOBJECTBYTESIZE() => Functions.GETOBJECTBYTESIZE.GetObjectByteSize();

        // Prompts the user to select a coordinate system using an autocomplete-enabled and assigns the resolved projection to the active drawing.
        [CommandMethod("SIOFORGECAD", "SETGEOLOCATIONSYSTEM", CommandFlags.Redraw)]
        public static void SETGEOLOCATIONSYSTEM() => Functions.SETGEOLOCATIONSYSTEM.Define();



#if DEBUG
        //https://www.keanw.com/2007/04/rendering_autoc.html
        // Tests the field editor.
        [CommandMethod("DEBUG", "FIELDEDITOR", CommandFlags.Redraw)]
        public static void FIELDEDITOR() => Functions.FIELDEDITOR.Test();


        // Tests smart legend generation.
        [CommandMethod("DEBUG", "SMARTLEGEND", CommandFlags.Redraw)]
        public static void SMARTLEGEND() => Functions.SMARTLEGEND.Test();

        // Attempts to convert an AutoCAD elevation proxy into a block.
        [CommandMethod("DEBUG", "TRYCONVERTACADPROXYENTALTIMETRYTOBLK", CommandFlags.Redraw)]
        public static void TRYCONVERTACADPROXYENTALTIMETRYTOBLK() => Functions.TRYCONVERTACADPROXYENTALTIMETRYTOBLK.Convert();


        [CommandMethod("DEBUG", "TEST", CommandFlags.Redraw)]
        public static void TEST()
        {
        
        }

        [CommandMethod("DEBUG", "TEST1", CommandFlags.Redraw)]
        public static void TEST1()
        {
        }




        [CommandMethod("DEBUG", "TEST2", CommandFlags.Redraw)]
        public static void TEST2()
        {
            Functions.TEST2.P3D2DTrim();
        }

        [CommandMethod("DEBUG", "TEST3", CommandFlags.Redraw)]
        public static void TEST3()
        {

            //CMLContentSearchPreviews.GetBlockTRThumbnail(); https://keanw.com/2013/11/generating-larger-preview-images-for-all-blocks-in-an-autocad-drawing-using-net.html
            //Autodesk.AutoCAD.Internal.Utils.GetBlockImage() https://drive-cad-with-code.blogspot.com/2020/12/obtaining-blocks-image.html


            //%USERPROFILE%\AppData\Roaming\Autodesk\AutoCAD 2021\R24.0\fra\Plotters\PMP Files


            //var Paths = Directory.GetFiles(@"C:\Users\AMPLITUDE PAYSAGE\AppData\Roaming\Autodesk\AutoCAD 2021\R24.0\fra\Plotters");
            //foreach (var item in Paths)
            //{
            //    SioForgeCAD.Commun.Mist.Helpers.TextParsers.PC3.Files.Decode(item);
            //}
            //const string patha = "PATH.pc3";
            //SioForgeCAD.Commun.Mist.Helpers.TextParsers.PC3.Files.Decode(patha);
            //const string pathb = "PATH.txt";
            //SioForgeCAD.Commun.Mist.Helpers.TextParsers.PC3.Files.Encode(pathb, pathb + "_edited.pc3");
        }


        [CommandMethod("DEBUG", "TESTEXPORTLAYOUT", CommandFlags.Redraw)]
        public static void TESTEXPORTLAYOUT() => Functions.TESTEXPORTLAYOUT.ExportLayoutComplet();

        [CommandMethod("DEBUG", "EXPORTPOLYLINEDATA", CommandFlags.Redraw)]
        public static void EXPORTPOLYLINEDATA() => Functions.DEBUG.EXPORTPOLYLINEDATA();

        // Generates random points for testing.
        [CommandMethod("DEBUG", "RANDOM_POINTS", CommandFlags.Transparent)]
        public static void DEBUG_RANDOM_POINTS() => Functions.DEBUG.DEBUG_RANDOM_POINTS();

        // Dessine des lignes aux couleurs de l'arc-en-ciel pour les tests.
        [CommandMethod("DEBUG", "DRAWRAINBOWLIGNES", CommandFlags.Transparent)]
        public static void DRAWRAINBOWLIGNES() => Functions.DEBUG.DRAWRAINBOWLIGNES();

#endif

    }
}
