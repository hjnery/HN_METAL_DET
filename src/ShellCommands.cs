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
using ZwSoft.ZwCAD.Windows;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.ShellCommands))]

namespace HnMetal
{
    /// <summary>Comandos da interface: navegador, faixa de opções, seleção por marca e por ligação, zoom na seleção.</summary>
    public class ShellCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;

        [CommandMethod("HN_NAVEGADOR")]
        public void NavigatorCmd() => PaletteHost.ShowNavigator();

        [CommandMethod("HN_FAIXA")]
        public void RibbonCmd()
        {
            string msg = RibbonHost.Ensure(true);
            Doc?.Editor.WriteMessage(P + (msg == "" ? "Faixa de opções recriada." : msg));
        }

        [CommandMethod("HN_IR_PRANCHA")]
        public void GoSheetCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var r = ed.GetString(new PromptStringOptions("\nNome da prancha (layout): ") { AllowSpaces = true });
            if (r.Status != PromptStatus.OK) return;
            string name = r.StringResult.Trim();
            try { LayoutManager.Current.CurrentLayout = name; }
            catch { ed.WriteMessage(P + "Não achei a prancha \"" + name + "\"."); }
        }

        static List<ObjectId> Implied(Editor ed, string prompt)
        {
            var imp = ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0) return imp.Value.GetObjectIds().ToList();
            var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = prompt });
            return r.Status == PromptStatus.OK ? r.Value.GetObjectIds().ToList() : new List<ObjectId>();
        }

        static ObjectId[] IdsOf(Database db, IEnumerable<string> handles)
        {
            var ids = new List<ObjectId>();
            foreach (string h in handles)
            {
                try
                {
                    var id = db.GetObjectId(false, new Handle(Convert.ToInt64(h, 16)), 0);
                    if (!id.IsNull && !id.IsErased) ids.Add(id);
                }
                catch { }
            }
            return ids.ToArray();
        }

        /// <summary>Seleciona todas as peças com a mesma marca das peças selecionadas.</summary>
        [CommandMethod("HN_MESMA_MARCA", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SameMarkCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var ids = Implied(ed, "\nSelecione uma peça de cada marca: ");
            if (ids.Count == 0) return;
            var sel = new HashSet<string>(ids.Select(i => i.Handle.ToString()), StringComparer.OrdinalIgnoreCase);
            var snap = ModelReader.Snapshot(db);
            var marks = new HashSet<string>(snap.Members.Where(m => sel.Contains(m.Handle) && !string.IsNullOrWhiteSpace(m.Data.Mark)).Select(m => m.Data.Mark));
            if (marks.Count == 0) { ed.WriteMessage(P + "As peças selecionadas ainda não têm marca. Use Marcar peças (HN_MARCAS)."); return; }
            var all = IdsOf(db, snap.Members.Where(m => marks.Contains(m.Data.Mark)).Select(m => m.Handle));
            ed.SetImpliedSelection(all);
            ed.WriteMessage(P + all.Length + " peça(s) com a marca " + string.Join(", ", marks.OrderBy(x => x)) + ".");
        }

        /// <summary>Seleciona todas as peças (chapas, parafusos, soldas) das ligações a que os objetos selecionados pertencem.</summary>
        [CommandMethod("HN_MESMA_LIGACAO", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SameConnCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var ids = Implied(ed, "\nSelecione uma peça da ligação: ");
            if (ids.Count == 0) return;
            var sel = new HashSet<string>(ids.Select(i => i.Handle.ToString()), StringComparer.OrdinalIgnoreCase);
            var snap = ModelReader.Snapshot(db);
            var conns = new HashSet<string>(snap.Parts.Where(p => sel.Contains(p.Handle) && !string.IsNullOrEmpty(p.Data.ConnId)).Select(p => p.Data.ConnId));
            // barra selecionada: ligações que a têm como apoio
            foreach (var p in snap.Parts)
                if (!string.IsNullOrEmpty(p.Data.ConnId) && (p.Data.Hosts ?? "").Split(',').Any(h => sel.Contains(h.Trim()))) conns.Add(p.Data.ConnId);
            if (conns.Count == 0) { ed.WriteMessage(P + "Nenhuma ligação nas peças selecionadas."); return; }
            var all = IdsOf(db, snap.Parts.Where(p => conns.Contains(p.Data.ConnId)).Select(p => p.Handle));
            ed.SetImpliedSelection(all);
            ed.WriteMessage(P + conns.Count + " ligação(ões), " + all.Length + " peça(s) selecionada(s).");
        }

        /// <summary>Aproxima a vista atual das peças selecionadas (funciona em planta, elevação e 3D).</summary>
        [CommandMethod("HN_ZOOM_SELECAO", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ZoomSelectionCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var ids = Implied(ed, "\nSelecione as peças para aproximar: ");
            if (ids.Count == 0) return;
            bool any = false; var ext = new Extents3d();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    try
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null) continue;
                        var x = e.GeometricExtents;
                        if (any) ext.AddExtents(x); else { ext = x; any = true; }
                    }
                    catch { }
                }
                tr.Commit();
            }
            if (!any) return;
            using (var view = ed.GetCurrentView())
            {
                // mundo → tela da vista atual
                var m = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                      * Matrix3d.Displacement(view.Target - Point3d.Origin)
                      * Matrix3d.PlaneToWorld(view.ViewDirection);
                var inv = m.Inverse();
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                Point3d a = ext.MinPoint, b = ext.MaxPoint;
                foreach (double X in new[] { a.X, b.X }) foreach (double Y in new[] { a.Y, b.Y }) foreach (double Z in new[] { a.Z, b.Z })
                {
                    var p = new Point3d(X, Y, Z).TransformBy(inv);
                    x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
                }
                double w = Math.Max(1, x1 - x0) * 1.25, h = Math.Max(1, y1 - y0) * 1.25;
                double ratio = view.Width / Math.Max(1e-9, view.Height);
                if (w / h > ratio) h = w / ratio; else w = h * ratio;
                view.Width = w; view.Height = h;
                view.CenterPoint = new Point2d((x0 + x1) / 2, (y0 + y1) / 2);
                ed.SetCurrentView(view);
            }
            ed.SetImpliedSelection(ids.ToArray());
        }
    }

    /// <summary>Menu do botão direito nas peças do HN METAL DET (blocos do modelo).</summary>
    public static class ContextMenus
    {
        static bool _done;
        static ContextMenuExtension _cme;

        public static void Register()
        {
            if (_done) return;
            _done = true;
            try
            {
                _cme = new ContextMenuExtension { Title = "HN METAL DET" };
                // sem cancelar antes: o comando usa as peças que já estão selecionadas
                void Add(string icon, Fam fam, string text, string cmd)
                {
                    var mi = new MenuItem(text);
                    try { using (var bmp = Icons.Bitmap(icon, fam, 16)) mi.Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon()); } catch { }
                    mi.Click += (s, e) => PaletteHost.RunKeep(cmd);
                    _cme.MenuItems.Add(mi);
                }
                Add("propriedades", Fam.Modelar, "Propriedades…", "HN_PROPRIEDADES");
                Add("editarligacao", Fam.Ligar, "Editar ligação…", "HN_EDITARLIGACAO");
                Add("propagar", Fam.Ligar, "Propagar ligação para os nós iguais…", "HN_PROPAGARLIGACAO");
                Add("marcas", Fam.Conferir, "Selecionar mesma marca", "HN_MESMA_MARCA");
                Add("ligacoes", Fam.Ligar, "Selecionar a ligação inteira", "HN_MESMA_LIGACAO");
                Add("3d", Fam.Vista, "Aproximar da seleção", "HN_ZOOM_SELECAO");
                Add("visib", Fam.Vista, "Isolar a seleção", "_.ISOLATEOBJECTS");
                Add("visib", Fam.Vista, "Mostrar tudo de novo", "_.UNISOLATEOBJECTS");
                Add("vista", Fam.Desenhar, "Desenhar estas peças…", "HN_DES_VISTA");
                ZwApp.AddObjectContextMenuExtension(RXObject.GetClass(typeof(BlockReference)), _cme);
            }
            catch (System.Exception ex)
            {
                try { Doc0?.Editor.WriteMessage("\n[HN METAL DET] Menu do botão direito indisponível: " + ex.Message); } catch { }
            }
        }
        static Document Doc0 => ZwApp.DocumentManager.MdiActiveDocument;
    }
}
