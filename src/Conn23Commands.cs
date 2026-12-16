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
            var sups = ConnCommands.SelectGeos(doc, "\nSelecione os APOIOS das terças (banzos ou vigas de UMA água): ", g => !g.IsVertical);
            if (sups.Count < 2) { Msg(ed, "Selecione pelo menos 2 apoios paralelos (banzos superiores ou vigas da mesma água)."); return; }
            var w = PurlinMacro.Read(sups);
            if (w == null || w.Sup.Count < 2) { Msg(ed, "Os apoios precisam ser paralelos e estar lado a lado."); return; }
            ConnParams p;
            using (var f = new SchemaForm("Terças", "Uma terça por vão entre os apoios selecionados",
                    "Escreva os espaços ao longo da água, a partir do beiral. Ex.: 150; 6*; 150 divide o que sobra em 6 partes iguais. Ctrl+Z desfaz todas as terças de uma vez.",
                    PurlinDef.Fields(), PurlinDef.Defaults(w.Length, w.SpansText, w.SlopePct), PurlinDef.Check, Previews.Purlins, "Lançar terças", 1180, 720))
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
            if (Catalog.Find(def) == null) def = Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.L)?.Name;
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
    }
}
