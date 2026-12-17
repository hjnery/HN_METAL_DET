using System.Collections.Generic;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Lig211Commands))]

namespace HnMetal
{
    /// <summary>Ligações da 2.11: viga apoiada em concreto, flange avulso e travejamento. (O consolo em toco entra pelo HN_CONSOLO e a ponta amassada pelo HN_TUBOCHAPA.)</summary>
    public class Lig211Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_VIGACONCRETO")]
        public void BeamOnConcreteCmd() => Guard.Run("HN_VIGACONCRETO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var beam = ConnCommands.PickGeo(doc, "\nClique a VIGA perto da ponta que apoia no concreto: ", out var pick);
            if (beam == null) return;
            if (beam.Profile?.Shape != ShapeKind.I) { Msg(ed, "Viga apoiada em concreto é para viga I/H."); return; }
            int end = Connections.NearEnd(beam, pick);
            Msg(ed, "O topo do concreto fica abaixo da viga: espessura da chapa + graute.");
            var p = ConnCommands.AskConn(ConnectionDefs.BeamOnConcrete, ConnectionDefs.DefaultsBeamOnConcrete(beam.Profile));
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.BeamOnConcrete(db, tr, beam, end, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Viga apoiada em concreto", checks);
        });

        [CommandMethod("HN_FLANGE")]
        public void FlangeCmd() => Guard.Run("HN_FLANGE", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            ConnParams p = null; int n = 0; List<CheckItem> ultimo = null;
            while (true)
            {
                var g = ConnCommands.PickGeo(doc, "\nClique a PEÇA perto da ponta que recebe o flange (Enter termina): ", out var pick, allowNone: true);
                if (g == null) break;
                int end = Connections.NearEnd(g, pick);
                if (p == null)
                {
                    p = ConnCommands.AskConn(ConnectionDefs.Flange, ConnectionDefs.DefaultsFlange(g.Profile));
                    if (p == null) return;
                    if (!string.IsNullOrEmpty(p["paraf"])) { Settings.LastBolt = p["paraf"]; Settings.Save(); }
                }
                var q = p.Clone(); q.Set("_rec", 0);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    ultimo = Connections.Flange(db, tr, g, end, q, Connections.NewId());
                    tr.Commit();
                }
                n++;
            }
            if (n > 0) ConnCommands.Report(ed, $"{n} flange(s)", ultimo ?? new List<CheckItem>());
        });

        [CommandMethod("HN_TRAVEJAMENTO")]
        public void BattenCmd() => Guard.Run("HN_TRAVEJAMENTO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var a = ConnCommands.PickGeo(doc, "\nClique o PRIMEIRO perfil: ", out _);
            if (a == null) return;
            var b = ConnCommands.PickGeo(doc, "\nClique o SEGUNDO perfil, paralelo ao primeiro: ", out _);
            if (b == null) return;
            if (a.Handle == b.Handle) { Msg(ed, "Clique dois perfis diferentes."); return; }
            if (System.Math.Abs(a.Z.DotProduct(b.Z)) < 0.999) { Msg(ed, "Os dois perfis não são paralelos."); return; }
            var ini = ConnectionDefs.DefaultsBatten(a.Profile);
            Connections.BattenHost(a, b, ini);      // a janela confere com a distância e o comprimento reais
            var p = ConnCommands.AskConn(ConnectionDefs.Batten, ini);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.Batten(db, tr, a, b, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Travejamento", checks);
        });
    }
}
