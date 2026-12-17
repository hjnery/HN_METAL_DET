using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Macros213Commands))]

namespace HnMetal
{
    /// <summary>Macros da 2.13: beiral e telhas calandradas (o tirante e a escora entram pelo HN_CONTRAVENTO).</summary>
    public class Macros213Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_BEIRAL", CommandFlags.UsePickSet)]
        public void EaveCmd() => Guard.Run("HN_BEIRAL", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var vigas = ConnCommands.SelectGeos(doc, "\nSelecione as vigas ou banzos da borda que ganham beiral: ", g => !g.IsVertical);
            if (vigas.Count == 0) { Msg(ed, "Nenhuma viga selecionada."); return; }
            var rp = ed.GetPoint(new PromptPointOptions("\nClique um ponto do lado do beiral (perto das pontas que vão crescer): "));
            if (rp.Status != PromptStatus.OK) return;
            Point3d lado = rp.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var ini = ConnectionDefs.DefaultsEave();
            ini.Set("_n", vigas.Count);
            var z = vigas[0].Z; double hz = Math.Sqrt(z.X * z.X + z.Y * z.Y);
            ini.Set("_incl", hz > 1e-6 ? Math.Round(Math.Abs(z.Z) / hz * 100, 1) : 0);
            var p = ConnCommands.AskConn(ConnectionDefs.Eave, ini);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var geos = vigas.Select(v => MemberGeo.Read(tr, v.Id)).Where(g => g != null).ToList();
                checks = Connections.Eave(db, tr, geos, lado, p);
                tr.Commit();
            }
            ConnCommands.Report(ed, "Beiral", checks);
        });

        [CommandMethod("HN_TELHASCURVAS", CommandFlags.UsePickSet)]
        public void CurvedSheetsCmd() => Guard.Run("HN_TELHASCURVAS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var tercas = ConnCommands.SelectGeos(doc, "\nSelecione as terças do arco (todas as linhas de terça de uma cobertura em arco): ", g => !g.IsVertical);
            if (tercas.Count == 0) { Msg(ed, "Nenhuma terça selecionada."); return; }
            var f = Connections.FitPurlins(tercas);
            if (f.Erro != null) { Msg(ed, f.Erro); return; }
            var ini = ConnectionDefs.DefaultsCurvedSheets();
            ini.Set("_R", f.R); ini.Set("_arco", f.Arco); ini.Set("_desvio", f.Desvio); ini.Set("_n", f.N);
            var p = ConnCommands.AskConn(ConnectionDefs.CurvedSheets, ini);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                var geos = tercas.Select(v => MemberGeo.Read(tr, v.Id)).Where(g => g != null).ToList();
                checks = Connections.CurvedSheets(db, tr, geos, p);
                tr.Commit();
            }
            ConnCommands.Report(ed, "Telhas calandradas", checks);
        });
    }
}
