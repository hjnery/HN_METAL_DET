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

[assembly: CommandClass(typeof(HnMetal.Conn23Commands))]

namespace HnMetal
{
    /// <summary>Novidades da 2.3: macro de terças, viga × pilar com talas de mesa e contravento em X de perfil.</summary>
    public class Conn23Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        // ------------------------------------------------------------------ terças

        [CommandMethod("HN_TERCAS", CommandFlags.UsePickSet)]
        public void PurlinsCmd() => Guard.Run("HN_TERCAS", PurlinsCmdCore);

        void PurlinsCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var sups = ConnCommands.SelectGeos(doc, "\nSelecione os APOIOS das terças (banzos ou vigas de UMA água; podem estar em leque ou em sequência): ", g => !g.IsVertical);
            if (sups.Count < 2) { Msg(ed, "Selecione pelo menos 2 apoios (banzos superiores ou vigas da mesma água), paralelos, em leque ou em sequência."); return; }
            var w = PurlinMacro.Read(sups);
            if (w == null || w.Sup.Count < 2) { Msg(ed, "Não achei dois apoios lado a lado na seleção."); return; }
            ConnParams p;
            var ini = PurlinDef.Defaults(w.Length, w.SpansText, w.SlopePct);
            ini["_leque"] = w.FanText;
            using (var f = new SchemaForm("Terças", "Uma terça por vão entre os apoios selecionados",
                    "Escreva os espaços ao longo da água, a partir do beiral. Ex.: 150; 6*; 150 divide o que sobra em 6 partes iguais. Ctrl+Z desfaz todas as terças de uma vez.",
                    PurlinDef.Fields(), ini, PurlinDef.Check, Previews.Purlins, "Lançar terças", 1180, 720))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p = f.Result;
            }
            var msgs = new List<CheckItem>();
            int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                n = PurlinMacro.Build(db, tr, w, p, msgs).Count;
                tr.Commit();
            }
            Msg(ed, $"{n} terça(s) lançada(s).");
            foreach (var m in msgs) Msg(ed, (m.Level == CheckLevel.Ok ? "  " : "  ATENÇÃO: ") + m.Text);
        }

        // ------------------------------------------------------------------ viga × pilar com talas de mesa

        [CommandMethod("HN_LIGTALASMESA")]
        public void FlangePlatesCmd() => Guard.Run("HN_LIGTALASMESA", FlangePlatesCmdCore);

        void FlangePlatesCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var beam = ConnCommands.PickGeo(doc, "\nClique a VIGA perto da ponta que chega no pilar: ", out var pick);
            if (beam == null) return;
            if (beam.Profile?.Shape != ShapeKind.I) { Msg(ed, "Esta ligação é para viga de perfil I ou H."); return; }
            int end = Connections.NearEnd(beam, pick);
            var col = ConnCommands.PickGeo(doc, "\nClique o PILAR: ", out _);
            if (col == null) return;
            if (col.Handle == beam.Handle) { Msg(ed, "Clique a viga e depois o pilar."); return; }
            var p = ConnCommands.AskConn(ConnectionDefs.FlangePlates, ConnectionDefs.DefaultsFlangePlates(beam.Profile));
            if (p == null) return;
            if (!string.IsNullOrEmpty(p["paraf"])) { Settings.LastBolt = p["paraf"]; Settings.Save(); }
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.FlangePlates(db, tr, beam, end, col, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Viga × pilar com talas de mesa", checks);
        }

        // ------------------------------------------------------------------ contravento em X de perfil

        [CommandMethod("HN_CONTRAVENTOX")]
        public void XBraceCmd() => Guard.Run("HN_CONTRAVENTOX", XBraceCmdCore);

        void XBraceCmdCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            string def = Settings.LastXBrace;
            if (Catalog.Find(def) == null) def = ConnectionDefs.XBraceProfile()?.Name;
            if (def == null) { Msg(ed, "Não há cantoneira nas bibliotecas ativas (HN_BIBLIOTECAS)."); return; }
            var o = new PromptKeywordOptions($"\nPerfil das diagonais: {def} — [Manter/Trocar]", "Manter Trocar") { AllowNone = true };
            o.Keywords.Default = "Manter";
            var kr = ed.GetKeywords(o);
            if (kr.Status == PromptStatus.Cancel) return;
            string prof = kr.Status == PromptStatus.OK && kr.StringResult == "Trocar" ? (ProfilePicker.Pick(def, MemberKind.Barra) ?? def) : def;
            var pr = Catalog.Find(prof);
            if (pr == null || pr.Shape != ShapeKind.L)
            { Msg(ed, "Este contravento é de cantoneira. Para barra redonda com esticador, use HN_CONTRAVENTO."); return; }
            Settings.LastXBrace = prof; Settings.Save();
            var pc = ConnCommands.AskConn(ConnectionDefs.XPlate, ConnectionDefs.DefaultsXPlate(pr));
            if (pc == null) return;
            var pg = ConnectionDefs.DefaultsGusset(pr);
            pg["paraf"] = pc["paraf"];
            string mat = (Catalog.Materials.FirstOrDefault(m => m.Name.Contains("A36")) ?? Catalog.Materials.FirstOrDefault())?.Name ?? "";
            int panels = 0;
            while (true)
            {
                var pts = new List<Point3d>();
                string[] names = { "primeiro canto", "segundo canto", "terceiro canto (oposto ao primeiro)", "quarto canto" };
                for (int i = 0; i < 4; i++)
                {
                    var po = new PromptPointOptions($"\nPainel {panels + 1} — {names[i]}" + (i == 0 ? " (Enter termina)" : "") + ": ") { AllowNone = i == 0 };
                    if (i > 0) { po.UseBasePoint = true; po.BasePoint = pts[i - 1].TransformBy(ed.CurrentUserCoordinateSystem.Inverse()); }
                    var r = ed.GetPoint(po);
                    if (r.Status != PromptStatus.OK) { if (panels > 0 || i == 0) Msg(ed, $"{panels} painel(éis) contraventado(s)."); return; }
                    pts.Add(r.Value.TransformBy(ed.CurrentUserCoordinateSystem));
                }
                Connections.XBraceResult res;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    res = Connections.XBrace(db, tr, prof, mat, pts, pc, pg);
                    tr.Commit();
                }
                if (res.Whole.IsNull) { ConnCommands.Report(ed, "Contravento em X (painel não criado)", res.Checks); continue; }
                panels++;
                Msg(ed, $"Painel {panels}: 2 diagonais, chapa central e {res.Gussets} gusset(s) nas pontas.");
                ConnCommands.Report(ed, "Contravento em X", res.Checks);
            }
        }

        // ------------------------------------------------------------------ 2.5: placa de base dupla, conectores, caderno

        [CommandMethod("HN_PLACABASEDUPLA", CommandFlags.UsePickSet)]
        public void TwinBasePlateCmd() => Guard.Run("HN_PLACABASEDUPLA", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var cols = ConnCommands.SelectGeos(doc, "\nSelecione os DOIS pilares que dividem a placa de base: ", g => g.IsVertical);
            if (cols.Count != 2) { Msg(ed, "Selecione exatamente dois pilares (peças verticais)."); return; }
            var env = ConnCommands.ColumnHost(cols[0], cols[1]);
            if (env == null || env.Handle == cols[0].Handle)
            {
                Connections.TwinColumn(cols[0], cols[1], out string why);
                Msg(ed, why ?? "Não consegui montar a placa para esses dois pilares."); return;
            }
            var p = ConnCommands.AskConn(ConnectionDefs.BasePlate, ConnectionDefs.DefaultsBasePlate(env.Profile));
            if (p == null) return;
            Settings.LastAnchor = p["chumb"]; Settings.Save();
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.BasePlate(db, tr, env, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Placa de base dupla", checks);
        });

        [CommandMethod("HN_CONECTORES", CommandFlags.UsePickSet)]
        public void StudsCmd() => Guard.Run("HN_CONECTORES", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var beams = ConnCommands.SelectGeos(doc, "\nSelecione as VIGAS que recebem conectores: ", g => !g.IsVertical);
            if (beams.Count == 0) { Msg(ed, "Nenhuma viga na seleção."); return; }
            var p = ConnCommands.AskConn(ConnectionDefs.Studs, ConnectionDefs.DefaultsStuds(beams[0].Profile));
            if (p == null) return;
            List<CheckItem> last = null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                foreach (var b in beams) last = Connections.Studs(db, tr, b, p.Clone(), Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, $"Conectores em {beams.Count} viga(s)", last ?? new List<CheckItem>());
        });

        [CommandMethod("HN_CADERNOLIGACOES")]
        public void ConnBookCmd() => Guard.Run("HN_CADERNOLIGACOES", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = ConnBook.Build(snap.Parts.Select(x => x.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhuma ligação no modelo ainda."); return; }
            int n = 0;
            foreach (var r in rows) Msg(ed, $"L{++n}  {r.Title}: {r.Count} un. · {r.Checks}");
            string obra = string.IsNullOrWhiteSpace(snap.Project.Info.Obra) ? System.IO.Path.GetFileNameWithoutExtension(doc.Name) : snap.Project.Info.Obra;
            FabCommands.SaveCsv(doc, "Caderno de ligações", "Caderno de ligações - " + obra, ConnBook.ToCsv(rows, obra));
        });
    }
}
