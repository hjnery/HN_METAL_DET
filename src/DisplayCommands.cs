using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.DisplayCommands))]

namespace HnMetal
{
    /// <summary>
    /// Vistas rápidas e estilos visuais (atalhos no padrão de quem vem do ZwMetal/Tekla):
    /// VT topo · VF frente · VL lateral · VI isométrica · D1 arame · D2 conceitual · D3 realista · D4 unifilar ·
    /// V1 uma janela · V2 duas janelas (planta + 3D) · V3 três janelas (planta, frente e 3D).
    /// </summary>
    public class DisplayCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;

        // ------------------------------------------------------------------ vistas

        /// <param name="zoomAll">false quando quem chama enquadra depois: o ZOOM vai para a fila e desfaria o enquadramento.</param>
        internal static void SetView(Vector3d dir, string label, bool zoomAll = true)
        {
            var doc = Doc; var ed = doc.Editor;
            try
            {
                ed.CurrentUserCoordinateSystem = Matrix3d.Identity;
                using (var v = ed.GetCurrentView())
                {
                    v.ViewDirection = dir;
                    v.ViewTwist = 0;
                    ed.SetCurrentView(v);
                }
                WorkPlanes.CurrentLabel = label;
                if (zoomAll) doc.SendStringToExecute("_.ZOOM _E ", true, false, false);
            }
            catch
            {
                string kw = dir.Z > 0.99 ? "_TOP" : dir.Y < -0.99 ? "_FRONT" : dir.X > 0.99 ? "_RIGHT" : "_SWISO";
                doc.SendStringToExecute($"_.-VIEW {kw} _.ZOOM _E ", true, false, false);
            }
            PaletteHost.RefreshSoon();
        }

        [CommandMethod("VT")] public void Top() => SetView(new Vector3d(0, 0, 1), "Vista de topo");
        [CommandMethod("VF")] public void Front() => SetView(new Vector3d(0, -1, 0), "Vista frontal");
        [CommandMethod("VL")] public void Side() => SetView(new Vector3d(1, 0, 0), "Vista lateral");
        [CommandMethod("VI")] public void Iso() => SetView(new Vector3d(-1, -1, 1), "3D (isométrica)");
        [CommandMethod("HN_VISTA")]
        public void ViewCmd()
        {
            var ed = Doc.Editor;
            var ko = new PromptKeywordOptions("\nVista [Topo/Frente/Lateral/Iso]", "Topo Frente Lateral Iso") { AllowNone = true };
            ko.Keywords.Default = "Iso";
            var r = ed.GetKeywords(ko);
            string k = r.Status == PromptStatus.OK ? r.StringResult : "Iso";
            if (k == "Topo") Top(); else if (k == "Frente") Front(); else if (k == "Lateral") Side(); else Iso();
        }

        // ------------------------------------------------------------------ estilos visuais

        static readonly Dictionary<string, string[]> StyleNames = new Dictionary<string, string[]>
        {
            { "2", new[] { "2dWireframe", "2D Wireframe", "Arame 2D" } },
            { "C", new[] { "Conceptual", "Conceitual" } },
            { "R", new[] { "Realistic", "Realista" } },
            { "H", new[] { "Hidden", "Oculto" } },
        };

        static void SetStyle(string key, string label)
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            if (Unifilar.IsOn(db)) Unifilar.Off(db);
            bool ok = false;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var dict = (DBDictionary)tr.GetObject(db.VisualStyleDictionaryId, OpenMode.ForRead);
                    ObjectId id = ObjectId.Null;
                    foreach (var n in StyleNames[key]) if (dict.Contains(n)) { id = dict.GetAt(n); break; }
                    if (!id.IsNull)
                    {
                        using (var v = ed.GetCurrentView())
                        {
                            v.VisualStyleId = id;
                            ed.SetCurrentView(v);
                        }
                        ok = true;
                    }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Diag.Note(ex); ok = false; }
            if (!ok) doc.SendStringToExecute($"_.VSCURRENT _{key} ", true, false, false);
            ed.WriteMessage(P + "Estilo: " + label);
        }

        // T-23: o ZwMetal instalado usa os mesmos nomes D1 a D4; a paleta e os menus chamam os nomes HN_, que são só nossos
        [CommandMethod("HN_D1")] public void WireHn() => Wire();
        [CommandMethod("HN_D2")] public void ConceptualHn() => Conceptual();
        [CommandMethod("HN_D3")] public void RealisticHn() => Realistic();
        [CommandMethod("HN_D4")] public void UnifilarHn() => UnifilarCmd();
        [CommandMethod("D1")] public void Wire() => SetStyle("2", "arame (mais leve para editar)");
        [CommandMethod("D2")] public void Conceptual() => SetStyle("C", "conceitual");
        [CommandMethod("D3")] public void Realistic() => SetStyle("R", "realista");
        [CommandMethod("D4")] public void UnifilarCmd() { var db = Doc.Database; if (Unifilar.IsOn(db)) Unifilar.Off(db); else Unifilar.On(db); Doc.Editor.Regen(); }
        [CommandMethod("HN_ESTILO")]
        public void StyleCmd()
        {
            var ed = Doc.Editor;
            var ko = new PromptKeywordOptions("\nEstilo [Arame/Conceitual/Realista/Unifilar]", "Arame Conceitual Realista Unifilar") { AllowNone = true };
            ko.Keywords.Default = "Conceitual";
            var r = ed.GetKeywords(ko);
            string k = r.Status == PromptStatus.OK ? r.StringResult : "Conceitual";
            if (k == "Arame") Wire(); else if (k == "Realista") Realistic(); else if (k == "Unifilar") UnifilarCmd(); else Conceptual();
        }

        // ------------------------------------------------------------------ janelas lado a lado

        [CommandMethod("V1")] public void One() => Doc.SendStringToExecute("_.-VPORTS _SI ", true, false, false);
        [CommandMethod("V2")] public void Two() => Doc.SendStringToExecute("_.-VPORTS _2 _V HN_JANELAS_AJUSTAR ", true, false, false);
        [CommandMethod("V3")] public void Three() => Doc.SendStringToExecute("_.-VPORTS _3 _R HN_JANELAS_AJUSTAR ", true, false, false);

        [CommandMethod("HN_JANELAS_AJUSTAR")]
        public void ArrangeTiles()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            try
            {
                Extents3d ext;
                try { ext = new Extents3d(db.Extmin, db.Extmax); if (ext.MinPoint.X > ext.MaxPoint.X) throw new System.Exception(); }
                catch { ext = new Extents3d(new Point3d(-5000, -5000, 0), new Point3d(5000, 5000, 5000)); }
                Point3d c = ext.MinPoint + (ext.MaxPoint - ext.MinPoint) / 2;
                double size = Math.Max(ext.MaxPoint.DistanceTo(ext.MinPoint), 1000);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var vt = (ViewportTable)tr.GetObject(db.ViewportTableId, OpenMode.ForRead);
                    var act = new List<ViewportTableRecord>();
                    foreach (ObjectId id in vt)
                    {
                        var r = (ViewportTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (r.Name == "*Active") act.Add(r);
                    }
                    if (act.Count < 2) { tr.Commit(); return; }
                    // a maior janela fica com o 3D; as outras com topo e frente
                    var ordered = act.OrderByDescending(r => (r.UpperRightCorner.X - r.LowerLeftCorner.X) * (r.UpperRightCorner.Y - r.LowerLeftCorner.Y)).ToList();
                    var dirs = new[] { new Vector3d(-1, -1, 1), new Vector3d(0, 0, 1), new Vector3d(0, -1, 0) };
                    var vsDict = (DBDictionary)tr.GetObject(db.VisualStyleDictionaryId, OpenMode.ForRead);
                    ObjectId concept = vsDict.Contains("Conceptual") ? vsDict.GetAt("Conceptual") : ObjectId.Null;
                    ObjectId wire = vsDict.Contains("2dWireframe") ? vsDict.GetAt("2dWireframe") : ObjectId.Null;
                    for (int i = 0; i < ordered.Count && i < 3; i++)
                    {
                        var r = ordered[i];
                        r.UpgradeOpen();
                        r.ViewDirection = dirs[i];
                        r.Target = c;
                        r.CenterPoint = Point2d.Origin;
                        r.Height = size * 0.8;
                        try { if (i == 0 && !concept.IsNull) r.VisualStyleId = concept; else if (!wire.IsNull) r.VisualStyleId = wire; } catch { }
                    }
                    tr.Commit();
                }
                ed.UpdateTiledViewportsFromDatabase();
            }
            catch (System.Exception ex) { ed.WriteMessage(P + "Não consegui arrumar as janelas: " + ex.Message); }
        }
    }

    /// <summary>
    /// Modo unifilar: esconde os sólidos e mostra só o eixo de cada peça (cor por tipo).
    /// Fica muito mais leve para navegar em modelos grandes. Os eixos são só visualização.
    /// </summary>
    public static class Unifilar
    {
        public const string Layer = "HN_UNIFILAR";
        const string Tag = "UNIFILAR";
        static readonly string[] Hidden = { "HN_PILARES", "HN_VIGAS", "HN_TERCAS", "HN_BARRAS", "HN_CHAPAS", "HN_PARAFUSOS", "HN_CHUMBADORES", "HN_CONCRETO", "HN_TELHAS",
            Roles.LyPilaresTrel, Roles.LyOitao, Roles.LyTrelicas, Roles.LyFrechais, Roles.LyLongarinas, Roles.LyCorrentes, Roles.LyAgulhas, Roles.LyContraventos, Roles.LyMaos, Roles.LyTelhasFech };

        public static bool IsOn(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                bool on = lt.Has(Layer) && !((LayerTableRecord)tr.GetObject(lt[Layer], OpenMode.ForRead)).IsOff;
                tr.Commit();
                return on;
            }
        }

        public static void On(Database db)
        {
            var snap = ModelReader.Snapshot(db);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureRegApp(db, tr);
                var lid = DwgStore.EnsureLayer(db, tr, Layer, 4, null, LineWeight.LineWeight030);
                ((LayerTableRecord)tr.GetObject(lid, OpenMode.ForWrite)).IsOff = false;
                EraseLines(db, tr);
                var ms = DwgStore.ModelSpace(db, tr, OpenMode.ForWrite);
                foreach (var m in snap.Members)
                {
                    var l = new Line(new Point3d(m.X1, m.Y1, m.Z1), new Point3d(m.X2, m.Y2, m.Z2));
                    l.SetDatabaseDefaults(db);
                    l.Layer = Layer;
                    l.ColorIndex = m.Data.Kind == MemberKind.Pilar ? 1 : m.Data.Kind == MemberKind.Viga ? 3 : 5;
                    ms.AppendEntity(l);
                    tr.AddNewlyCreatedDBObject(l, true);
                    DwgStore.Tag(l, Tag);
                }
                SetLayers(db, tr, true);
                tr.Commit();
            }
        }

        public static void Off(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                EraseLines(db, tr);
                SetLayers(db, tr, false);
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (lt.Has(Layer)) ((LayerTableRecord)tr.GetObject(lt[Layer], OpenMode.ForWrite)).IsOff = true;
                tr.Commit();
            }
        }

        static void SetLayers(Database db, Transaction tr, bool hideSolids)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (var n in Hidden)
                if (lt.Has(n))
                {
                    var r = (LayerTableRecord)tr.GetObject(lt[n], OpenMode.ForWrite);
                    if (r.ObjectId != db.Clayer) r.IsOff = hideSolids;
                }
        }

        static void EraseLines(Database db, Transaction tr)
        {
            var ids = new List<ObjectId>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Line;
                if (e != null && e.Layer == Layer && DwgStore.GetTag(e) == Tag) ids.Add(id);
            }
            foreach (var id in ids) tr.GetObject(id, OpenMode.ForWrite).Erase();
        }
    }
}
