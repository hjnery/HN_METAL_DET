using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Telhas220Commands))]

namespace HnMetal
{
    /// <summary>2.20: HN_TELHAS, telhas planas sobre as terças selecionadas.</summary>
    public class Telhas220Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_TELHAS", CommandFlags.UsePickSet)]
        public void FlatSheetsCmd() => Guard.Run("HN_TELHAS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var tercas = ConnCommands.SelectGeos(doc, "\nSelecione as terças que recebem telha (uma água, as duas águas ou os vãos de um leque): ", g => !g.IsVertical);
            if (tercas.Count == 0) { Msg(ed, "Nenhuma terça selecionada."); return; }
            var ini = ConnectionDefs.DefaultsFlatSheets();
            var pre = Connections.PlanSheets(tercas, ini);
            if (pre.Erro != null) { Msg(ed, pre.Erro); return; }
            ini.Set("_panos", pre.Panos.Count); ini.Set("_fileiras", pre.Fileiras); ini["_leque"] = pre.Leque ? "1" : "";
            var p = ConnCommands.AskConn(ConnectionDefs.FlatSheets, ini);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var geos = tercas.Select(v => MemberGeo.Read(tr, v.Id)).Where(g => g != null).ToList();
                checks = Connections.FlatSheets(db, tr, geos, p);
                tr.Commit();
            }
            ConnCommands.Report(ed, "Telhas sobre terças", checks);
            // panos, peças, área e peso vêm como linhas "Ok", que o Report não mostra (visto no ZWCAD: a mensagem não saía)
            foreach (var c in checks.Where(c => c.Level == CheckLevel.Ok)) ed.WriteMessage("\n    " + c.Text);
        });
    }
}
