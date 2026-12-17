using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Usinagem214Commands))]

namespace HnMetal
{
    /// <summary>Usinagem avulsa da 2.14: recorte de ponta, entalhe e apagar recortes (o furo oblongo entra pelo HN_FURO).</summary>
    public class Usinagem214Commands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);
        const string Depois = " Peças com recorte diferente ganham marca diferente (rode HN_MARCAS de novo).";

        [CommandMethod("HN_RECORTE")]
        public void CopeCmd() => Guard.Run("HN_RECORTE", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique a viga, perto da ponta que vai ser recortada: ", out Point3d pick);
            if (g == null || g.Profile == null) return;
            if (!MemberCuts.Accepts(g.Profile.Shape)) { Msg(ed, "Este tipo de perfil não aceita recorte (para tubo redondo, use a boca de lobo)."); return; }
            int end = Connections.NearEnd(g, pick);
            var apoio = ConnCommands.PickGeo(doc, "\nClique a viga de apoio, para tirar dela as medidas (Enter = digitar as medidas): ", out Point3d _, true);
            var ini = ConnectionDefs.DefaultsCope(apoio?.Profile);
            ini.Set("_D", g.Profile.D); ini.Set("_L", g.Length);
            var p = ConnCommands.AskConn(ConnectionDefs.Cope, ini);
            if (p == null) return;
            List<string> erros;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erros = Connections.Cope(db, tr, MemberGeo.Read(tr, g.Id), end, p);
                tr.Commit();
            }
            foreach (var e in erros) Msg(ed, "Recorte recusado, " + e);
            if (erros.Count == 0) Msg(ed, $"Recorte de {p.Num("comp").ToString("0.#", Br)} × {p.Num("altura").ToString("0.#", Br)} mm na ponta {end} ({(p["lados"] ?? "").ToLowerInvariant()})." + Depois);
        });

        [CommandMethod("HN_ENTALHE")]
        public void NotchCmd() => Guard.Run("HN_ENTALHE", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique a peça, onde começa o entalhe: ", out Point3d pick);
            if (g == null || g.Profile == null) return;
            if (!MemberCuts.Accepts(g.Profile.Shape)) { Msg(ed, "Este tipo de perfil não aceita entalhe."); return; }
            int end = Connections.NearEnd(g, pick);
            double pos = Math.Max(0, Math.Min(g.Length, end == 1 ? g.Param(pick) : g.Length - g.Param(pick)));
            var ini = ConnectionDefs.DefaultsNotch(pos);
            ini.Set("_D", g.Profile.D); ini.Set("_L", g.Length);
            var p = ConnCommands.AskConn(ConnectionDefs.Notch, ini);
            if (p == null) return;
            List<string> erros;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erros = Connections.Notch(db, tr, MemberGeo.Read(tr, g.Id), end, p);
                tr.Commit();
            }
            foreach (var e in erros) Msg(ed, "Entalhe recusado, " + e);
            if (erros.Count == 0) Msg(ed, $"Entalhe de {p.Num("comp").ToString("0.#", Br)} × {p.Num("prof").ToString("0.#", Br)} mm a {p.Num("pos").ToString("0.#", Br)} mm da ponta {end}." + Depois);
        });

        [CommandMethod("HN_APAGARRECORTES", CommandFlags.UsePickSet)]
        public void ClearCutsCmd() => Guard.Run("HN_APAGARRECORTES", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças para apagar os recortes e entalhes: ").Where(g => !string.IsNullOrEmpty(g.Data.Cuts)).ToList();
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça com recorte na seleção."); return; }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g in geos) Connections.SetCuts(db, tr, MemberGeo.Read(tr, g.Id), new MemberCut[0], true);
                tr.Commit();
            }
            Msg(ed, $"Recortes apagados em {geos.Count} peça(s)." + Depois);
        });
    }
}
