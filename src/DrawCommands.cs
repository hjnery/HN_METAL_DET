using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using WF = System.Windows.Forms;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.DrawCommands))]

namespace HnMetal
{
    /// <summary>
    /// Desenhos de detalhamento, um a um (sem depender das pranchas):
    /// HN_DESENHO — gera no Model os desenhos escolhidos (eixos, locação, plantas, elevações, peças, ligações, chapas),
    ///              cada um na escala do seu tipo, já cotado e com título;
    /// HN_COTAR   — cota automaticamente os objetos selecionados, na escala proposta;
    /// HN_LEGENDAS — insere a legenda e as notas gerais como desenho solto, para pôr na prancha.
    /// </summary>
    public class DrawCommands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_DESENHO", CommandFlags.UsePickSet)]
        public void DrawingCmd() => Drawings(null);
        [CommandMethod("HN_DES_GERAIS")]
        public void DrawGeneralCmd() => Drawings(DrawingKind.Planta);
        [CommandMethod("HN_DES_PECAS")]
        public void DrawPiecesCmd() => Drawings(DrawingKind.Peca);
        [CommandMethod("HN_DES_LIGACOES", CommandFlags.UsePickSet)]
        public void DrawConnsCmd() => Drawings(DrawingKind.Ligacao);
        [CommandMethod("HN_DES_CHAPAS")]
        public void DrawPlatesCmd() => Drawings(DrawingKind.Chapa);

        static void Drawings(DrawingKind? only)
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            // o que estava selecionado antes do comando (peça ou ligação): já vem marcado na lista
            var picked = new HashSet<string>();
            try
            {
                var imp = ed.SelectImplied();
                if (imp.Status == PromptStatus.OK)
                    foreach (ObjectId id in imp.Value.GetObjectIds()) picked.Add(id.Handle.ToString());
            }
            catch (System.Exception exD) { Diag.Note(exD); }

            if (Unifilar.IsOn(db)) Unifilar.Off(db);
            PlotConfig.Load();
            var snap = ModelReader.Snapshot(db);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            ProjectData proj;
            using (var tr = db.TransactionManager.StartTransaction()) { proj = DwgStore.LoadProject(db, tr); tr.Commit(); }
            string fmt = string.IsNullOrEmpty(proj.SheetFormat) ? "A1" : proj.SheetFormat;
            SheetSet set;
            try { set = SheetPlanner.Plan(snap, fmt); }
            catch (System.Exception ex) { Msg(ed, "Não consegui montar os desenhos: " + ex.Message); return; }
            var views = set.Extras.Concat(set.Pages.SelectMany(p => p.Views)).Where(v => v.Prims != null && (v.Prims.Count > 0 || v.AxesOnly)).ToList();
            if (views.Count == 0) { Msg(ed, "Nada para desenhar."); return; }
            // desenho avulso: a escala é a do TIPO de desenho (não a que coube na prancha)
            foreach (var v in views)
            {
                if (v.DKind == DrawingKind.Perspectiva) continue;
                ScaleStd.Range(v.DKind, out _, out _, out double mx);
                if (v.Scale > mx || v.Kind == ViewKind.Portico || v.Kind == ViewKind.Fila)
                    v.Rescale(ScaleStd.Pick(v.DKind, v.ModelW, v.ModelH));
            }

            List<SheetView> chosen;
            using (var f = new DrawingsForm(views, only))
            {
                if (picked.Count > 0) f.Precheck(Match(views, snap, picked));
                if (ZwApp.ShowModalDialog(f) != WF.DialogResult.OK) return;
                chosen = f.Chosen;
            }
            List<string> log; Point3d first;
            using (doc.LockDocument())
                log = Sheets.DrawStandalone(db, set, chosen, out first);
            foreach (var l in log) ed.WriteMessage("\n  " + l);
            { string dg = Diag.Flush(); if (dg.Length > 0) ed.WriteMessage(dg); }
            int ok = log.Count(l => l.StartsWith("✓"));
            Msg(ed, $"{ok} desenho(s) no Model, à direita do modelo (camadas HND_*). Para pôr na prancha: crie a viewport e use a escala escrita no título.");
            try { doc.SendStringToExecute("_.ZOOM _E ", true, false, false); } catch (System.Exception exD) { Diag.Note(exD); }
            PaletteHost.RefreshSoon();
        }

        /// <summary>Desenhos que mostram o que estava selecionado: a peça (ou o conjunto dela) e a ligação da chapa/parafuso.</summary>
        static List<SheetView> Match(List<SheetView> views, ModelSnapshot snap, HashSet<string> picked)
        {
            var res = new List<SheetView>();
            var parts = snap.Parts.Where(p => picked.Contains(p.Handle)).ToList();
            foreach (var v in views)
            {
                bool hit = (v.OnlyMembers != null && v.OnlyMembers.Any(picked.Contains)) || (v.OnlyParts != null && v.OnlyParts.Any(picked.Contains));
                if (!hit && !string.IsNullOrEmpty(v.ConnType))
                    hit = parts.Any(p => p.Data.ConnType == v.ConnType);
                if (hit) res.Add(v);
            }
            return res;
        }

        // ================================================================== DESENHO POR SOLICITAÇÃO

        /// <summary>
        /// HN_DES_VISTA — o usuário pede UM desenho: a elevação de um eixo, um corte por dois pontos, as peças que ele
        /// selecionar (uma treliça, um trecho, um nó) ou o detalhe de uma ligação específica. Sai no Model, na escala
        /// proposta para o tipo, cotado, com chamadas e título.
        /// </summary>
        [CommandMethod("HN_DES_VISTA", CommandFlags.UsePickSet)]
        public void DrawRequestCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var pre = new List<string>();
            try
            {
                var imp = ed.SelectImplied();
                if (imp.Status == PromptStatus.OK) foreach (ObjectId id in imp.Value.GetObjectIds()) pre.Add(id.Handle.ToString());
            }
            catch (System.Exception exD) { Diag.Note(exD); }
            string what = "Selecao";
            if (pre.Count == 0)
            {
                var ko = new PromptKeywordOptions("\nDesenhar o quê? [Eixo/Corte/Selecao/Ligacao] <Selecao>: ") { AllowNone = true };
                ko.Keywords.Add("Eixo"); ko.Keywords.Add("Corte"); ko.Keywords.Add("Selecao"); ko.Keywords.Add("Ligacao");
                var kr = ed.GetKeywords(ko);
                if (kr.Status == PromptStatus.Cancel) return;
                if (kr.Status == PromptStatus.OK) what = kr.StringResult;
            }
            if (Unifilar.IsOn(db)) Unifilar.Off(db);
            PlotConfig.Load();
            var snap = ModelReader.Snapshot(db);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            var views = new List<SheetView>();
            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            V3 W(Point3d q) { var w = q.TransformBy(ucs); return new V3(w.X, w.Y, w.Z); }

            if (what == "Eixo")
            {
                var g = snap.Project.Grid;
                if (g.IsEmpty) { Msg(ed, "O desenho não tem malha de eixos (HN_EIXOS). Use a opção Corte."); return; }
                string all = string.Join(", ", g.AxesX.Select(a => a.Label).Concat(g.AxesY.Select(a => a.Label)));
                var pr = ed.GetString(new PromptStringOptions($"\nRótulo do eixo ({all}): ") { AllowSpaces = false });
                if (pr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(pr.StringResult)) return;
                var v = SheetPlanner.AxisElevation(snap, pr.StringResult);
                if (v == null) { Msg(ed, $"Não achei o eixo \"{pr.StringResult}\" ou não há peças nele."); return; }
                views.Add(v);
            }
            else if (what == "Corte")
            {
                var p1 = ed.GetPoint("\nPrimeiro ponto da linha de corte (em planta): ");
                if (p1.Status != PromptStatus.OK) return;
                var p2 = ed.GetPoint(new PromptPointOptions("\nSegundo ponto da linha de corte: ") { UseBasePoint = true, BasePoint = p1.Value });
                if (p2.Status != PromptStatus.OK) return;
                var p3 = ed.GetPoint("\nClique o lado de onde se olha (posição do observador): ");
                if (p3.Status != PromptStatus.OK) return;
                var pd = ed.GetDouble(new PromptDoubleOptions("\nProfundidade de cada lado da linha (mm)") { DefaultValue = 600, UseDefaultValue = true, AllowNegative = false, AllowZero = false });
                if (pd.Status != PromptStatus.OK) return;
                var ts = ed.GetString(new PromptStringOptions("\nTítulo do desenho <CORTE A-A>: ") { AllowSpaces = true });
                if (ts.Status == PromptStatus.Cancel) return;
                string title = string.IsNullOrWhiteSpace(ts.StringResult) ? "CORTE A-A" : ts.StringResult.ToUpperInvariant();
                var v = SheetPlanner.CutElevation(snap, title, W(p1.Value), W(p2.Value), W(p3.Value), pd.Value);
                if (v == null) { Msg(ed, "Nenhuma peça nessa faixa de corte. Aumente a profundidade ou confira os pontos."); return; }
                views.Add(v);
            }
            else if (what == "Ligacao")
            {
                var o = new PromptEntityOptions("\nClique uma peça da ligação (chapa, parafuso, chumbador...): ");
                var r = ed.GetEntity(o);
                if (r.Status != PromptStatus.OK) return;
                string h = r.ObjectId.Handle.ToString();
                var part = snap.Parts.FirstOrDefault(q => q.Handle == h);
                if (part == null) { Msg(ed, "Essa não é uma peça de ligação do HN METAL DET."); return; }
                views = SheetPlanner.ConnectionViews(snap, part.Data.ConnId);
            }
            else
            {
                if (pre.Count == 0)
                {
                    var sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nSelecione as peças a desenhar (ex.: uma treliça inteira por janela; ou as peças de um nó): " });
                    if (sel.Status != PromptStatus.OK) return;
                    foreach (ObjectId id in sel.Value.GetObjectIds()) pre.Add(id.Handle.ToString());
                }
                var hs = new HashSet<string>(pre);
                var mh = snap.Members.Where(m => hs.Contains(m.Handle)).Select(m => m.Handle).ToList();
                var parts = snap.Parts.Where(q => hs.Contains(q.Handle)).ToList();
                if (mh.Count == 0 && parts.Count == 0) { Msg(ed, "Nenhuma peça do HN METAL DET na seleção."); return; }
                if (mh.Count == 0 && parts.Select(q => q.Data.ConnId).Distinct().Count() == 1)
                    views = SheetPlanner.ConnectionViews(snap, parts[0].Data.ConnId);          // só peças de UMA ligação: o detalhe dela
                else
                {
                    string def = mh.Count == 1 ? "PEÇA" : mh.Count > 1 ? "CONJUNTO" : "DETALHE";
                    var ts = ed.GetString(new PromptStringOptions($"\nTítulo do desenho <{def}>: ") { AllowSpaces = true });
                    if (ts.Status == PromptStatus.Cancel) return;
                    string title = string.IsNullOrWhiteSpace(ts.StringResult) ? def : ts.StringResult.ToUpperInvariant();
                    // vista: automática (plano do conjunto) ou a direção da vista atual
                    V3? dir = null;
                    var kv = new PromptKeywordOptions("\nDireção da vista [Automatica/Atual/Topo/Frente/Lateral] <Automatica>: ") { AllowNone = true };
                    kv.Keywords.Add("Automatica"); kv.Keywords.Add("Atual"); kv.Keywords.Add("Topo"); kv.Keywords.Add("Frente"); kv.Keywords.Add("Lateral");
                    var kr2 = ed.GetKeywords(kv);
                    if (kr2.Status == PromptStatus.Cancel) return;
                    string kd = kr2.Status == PromptStatus.OK ? kr2.StringResult : "Automatica";
                    if (kd == "Topo") dir = new V3(0, 0, 1);
                    else if (kd == "Frente") dir = new V3(0, -1, 0);
                    else if (kd == "Lateral") dir = new V3(1, 0, 0);
                    else if (kd == "Atual")
                    {
                        try { using (var vt = ed.GetCurrentView()) { var d = vt.ViewDirection; dir = new V3(d.X, d.Y, d.Z); } } catch (System.Exception exD) { Diag.Note(exD); }
                    }
                    views = SheetPlanner.SelectionViews(snap, mh, parts.Select(q => q.Handle), title, false, dir);
                }
            }
            views = views.Where(v => v != null && v.Prims != null && v.Prims.Count > 0).ToList();
            if (views.Count == 0) { Msg(ed, "Nada para desenhar com essa escolha."); return; }
            var set = new SheetSet { Notes = ProjectNotes.Build(snap) };
            List<string> log; Point3d first;
            using (doc.LockDocument())
                log = Sheets.DrawStandalone(db, set, views, out first);
            foreach (var l in log) ed.WriteMessage("\n  " + l);
            { string dg = Diag.Flush(); if (dg.Length > 0) ed.WriteMessage(dg); }
            Msg(ed, $"{log.Count(l => l.StartsWith("✓"))} desenho(s) no Model, à direita do modelo (camadas HND_*), na escala escrita no título. Para outra escala use HN_DESENHO.");
            try { doc.SendStringToExecute("_.ZOOM _E ", true, false, false); } catch (System.Exception exD) { Diag.Note(exD); }
            PaletteHost.RefreshSoon();
        }

        /// <summary>
        /// HN_DES_TRELICA — clique uma barra da treliça: sai a vista frontal da treliça inteira (painéis cotados, alturas,
        /// inclinação, perfis) e o detalhe da ligação de cada apoio, no Model, à direita do modelo.
        /// </summary>
        [CommandMethod("HN_DES_TRELICA", CommandFlags.UsePickSet)]
        public void DrawTrussCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            string h = null;
            try
            {
                var imp = ed.SelectImplied();
                if (imp.Status == PromptStatus.OK && imp.Value.Count > 0) h = imp.Value.GetObjectIds()[0].Handle.ToString();
            }
            catch (System.Exception exD) { Diag.Note(exD); }
            if (Unifilar.IsOn(db)) Unifilar.Off(db);
            PlotConfig.Load();
            var snap = ModelReader.Snapshot(db);
            if (h != null && !snap.Members.Any(m => m.Handle == h)) h = null;
            if (h == null)
            {
                var r = ed.GetEntity(new PromptEntityOptions("\nClique uma barra da treliça (banzo, diagonal ou montante): "));
                if (r.Status != PromptStatus.OK) return;
                h = r.ObjectId.Handle.ToString();
            }
            var views = SheetPlanner.TrussViews(snap, h, out string msg);
            views = views.Where(v => v != null && v.Prims != null && v.Prims.Count > 0).ToList();
            if (views.Count == 0) { Msg(ed, string.IsNullOrEmpty(msg) ? "Nada para desenhar." : msg); return; }
            var set = new SheetSet { Notes = ProjectNotes.Build(snap) };
            List<string> log; Point3d first;
            using (doc.LockDocument())
                log = Sheets.DrawStandalone(db, set, views, out first);
            foreach (var l in log) ed.WriteMessage("\n  " + l);
            { string dg = Diag.Flush(); if (dg.Length > 0) ed.WriteMessage(dg); }
            if (!string.IsNullOrEmpty(msg)) Msg(ed, msg);
            Msg(ed, $"{log.Count(l => l.StartsWith("✓"))} desenho(s) da treliça no Model, à direita do modelo (camadas HND_*).");
            try { doc.SendStringToExecute("_.ZOOM _E ", true, false, false); } catch (System.Exception exD) { Diag.Note(exD); }
            PaletteHost.RefreshSoon();
        }

        // ================================================================== COTAGEM AUTOMÁTICA

        [CommandMethod("HN_COTAR", CommandFlags.UsePickSet)]
        public void AutoDimCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var so = new PromptSelectionOptions { MessageForAdding = "\nSelecione o desenho a cotar (linhas, polilinhas, círculos, arcos): " };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,POLYLINE,CIRCLE,ARC") });
            var sel = ed.GetSelection(so, filter);
            if (sel.Status != PromptStatus.OK) return;
            var pts = new List<double[]>(); var circles = new List<double[]>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in sel.Value.GetObjectIds())
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.Layer == Sheets.LyCotas) continue;
                    if (e is Line ln) { pts.Add(new[] { ln.StartPoint.X, ln.StartPoint.Y }); pts.Add(new[] { ln.EndPoint.X, ln.EndPoint.Y }); }
                    else if (e is Polyline pl) { for (int i = 0; i < pl.NumberOfVertices; i++) { var q = pl.GetPoint2dAt(i); pts.Add(new[] { q.X, q.Y }); } }
                    else if (e is Circle ci) circles.Add(new[] { ci.Center.X, ci.Center.Y, ci.Radius });
                    else if (e is Arc ar) { pts.Add(new[] { ar.StartPoint.X, ar.StartPoint.Y }); pts.Add(new[] { ar.EndPoint.X, ar.EndPoint.Y }); }
                    else if (e is Curve cv) { try { pts.Add(new[] { cv.StartPoint.X, cv.StartPoint.Y }); pts.Add(new[] { cv.EndPoint.X, cv.EndPoint.Y }); } catch (System.Exception exD) { Diag.Note(exD); } }
                }
                tr.Commit();
            }
            if (pts.Count + circles.Count == 0) { Msg(ed, "Nada para cotar na seleção."); return; }
            PlotConfig.Load();
            var prop = AutoDim.Build(pts, circles);
            var po = new PromptDoubleOptions($"\nEscala das cotas 1: (proposta pelo tamanho do desenho; série {string.Join(", ", ScaleStd.Series.Select(s => s.ToString("0", Br)))})")
            { DefaultValue = prop.Scale, AllowNegative = false, AllowZero = false, UseDefaultValue = true };
            var pr = ed.GetDouble(po);
            if (pr.Status != PromptStatus.OK) return;
            var ts = new PromptStringOptions("\nTítulo do desenho (Enter = sem título): ") { AllowSpaces = true };
            var tr2 = ed.GetString(ts);
            if (tr2.Status == PromptStatus.Cancel) return;
            var r = AutoDim.Build(pts, circles, pr.Value);
            int n;
            using (doc.LockDocument())
                n = Sheets.AutoDimension(db, r, tr2.StringResult);
            Msg(ed, $"{n} cota(s) e chamada(s) na escala 1:{r.Scale.ToString("0", Br)} (texto {DrawStd.TxCota.ToString("0.#", Br)} mm no papel). Estilo HN_COTA: ajuste à vontade.");
        }

        // ================================================================== LEGENDAS E NOTAS

        [CommandMethod("HN_LEGENDAS")]
        public void LegendCmd() => Guard.Run("HN_LEGENDAS", LegendCmdCore);

        void LegendCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var ko = new PromptKeywordOptions("\nInserir [Legenda/Notas/Ambas] <Ambas>: ") { AllowNone = true };
            ko.Keywords.Add("Legenda"); ko.Keywords.Add("Notas"); ko.Keywords.Add("Ambas");
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel) return;
            string what = kr.Status == PromptStatus.OK ? kr.StringResult : "Ambas";
            bool legend = what != "Notas", notes = what != "Legenda";
            bool model = db.TileMode;
            double scale = 1;
            if (model)
            {
                var po = new PromptDoubleOptions("\nVocê está no Model. Escala da prancha onde o quadro vai ficar 1:") { DefaultValue = 50, AllowNegative = false, AllowZero = false, UseDefaultValue = true };
                var pr = ed.GetDouble(po);
                if (pr.Status != PromptStatus.OK) return;
                scale = pr.Value;
            }
            var pp = ed.GetPoint("\nCanto inferior esquerdo do quadro (largura 175 mm no papel, igual à coluna do carimbo): ");
            if (pp.Status != PromptStatus.OK) return;
            PlotConfig.Load();
            var snap = ModelReader.Snapshot(db);
            var set = new SheetSet { Notes = ProjectNotes.Build(snap) };
            ProjectData pj;
            using (var tr = db.TransactionManager.StartTransaction()) { pj = DwgStore.LoadProject(db, tr); tr.Commit(); }
            if (notes && pj.Reactions != null && pj.Reactions.Count > 0)
                set.Notes.AddRange(CypeReport.ReactionNotes(pj.Reactions, (x, y) => pj.Grid.NameAt(x, y)));
            using (doc.LockDocument())
                Sheets.InsertLegendNotes(db, set, pp.Value, legend, notes, model, scale);
            Msg(ed, (legend && notes ? "Legenda e notas inseridas" : legend ? "Legenda inserida" : "Notas inseridas") + (model ? $" no Model (escala 1:{scale.ToString("0", Br)})." : " na prancha atual.") + " São textos e linhas comuns: edite à vontade.");
        }
    }
}
