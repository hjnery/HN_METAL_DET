using System;
using System.Collections.Generic;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Acessos212Commands))]

namespace HnMetal
{
    /// <summary>Macros da 2.12: escada (reta, em L e em U) e guarda-corpo.</summary>
    public class Acessos212Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);
        static Point3d Wcs(Editor ed, Point3d p) => p.TransformBy(ed.CurrentUserCoordinateSystem);

        [CommandMethod("HN_ESCADA")]
        public void StairCmd() => Guard.Run("HN_ESCADA", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var r1 = ed.GetPoint(new PromptPointOptions("\nClique o PÉ da escada (no piso de baixo, no eixo dela): "));
            if (r1.Status != PromptStatus.OK) return;
            var o2 = new PromptPointOptions("\nClique a CHEGADA (no piso de cima) ou um ponto no sentido de subida: ") { UseBasePoint = true, BasePoint = r1.Value };
            var r2 = ed.GetPoint(o2);
            if (r2.Status != PromptStatus.OK) return;
            Point3d pe = Wcs(ed, r1.Value), ch = Wcs(ed, r2.Value);
            var dir = new Vector3d(ch.X - pe.X, ch.Y - pe.Y, 0);
            if (dir.Length < 1) { Msg(ed, "Os dois pontos estão na mesma vertical: clique um ponto que dê o sentido de subida."); return; }
            double dz = ch.Z - pe.Z;
            var ini = ConnectionDefs.DefaultsStair(dz >= 300 ? Math.Round(dz) : 3000);
            if (dz >= 300)
            {
                double ang = Math.Round(Math.Atan2(dz, dir.Length) * 180 / Math.PI, 1);
                if (ang >= 15 && ang <= 60) ini.Set("ang", ang);
                Msg(ed, $"Desnível de {dz:0} mm pelos cliques. Na escada reta o ângulo inicial leva até a chegada clicada; em L e em U a chegada muda.");
            }
            else Msg(ed, "Os cliques deram só o sentido: informe o desnível na janela.");
            var p = ConnCommands.AskConn(ConnectionDefs.Stair, ini);
            if (p == null) return;
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.Stair(db, tr, pe, dir, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Escada", checks);
        });

        [CommandMethod("HN_GUARDACORPO")]
        public void RailCmd() => Guard.Run("HN_GUARDACORPO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var kr = ed.GetKeywords(Ask.Options("Caminho do guarda-corpo", "Pontos Viga", "Pontos"));
            if (kr.Status != PromptStatus.OK && kr.Status != PromptStatus.None) return;
            var pts = new List<Point3d>(); bool naViga = false;
            if (kr.Status == PromptStatus.OK && kr.StringResult == "Viga")
            {
                var g = ConnCommands.PickGeo(doc, "\nClique a VIGA de borda (o guarda-corpo nasce no topo dela): ", out _);
                if (g == null) return;
                Vector3d cima = g.Y.DotProduct(Vector3d.ZAxis) >= 0 ? g.Y : -g.Y;
                double topo = g.Y.DotProduct(Vector3d.ZAxis) >= 0 ? g.YTop : -g.YBottom;
                pts.Add(g.P1 + cima * topo); pts.Add(g.P2 + cima * topo); naViga = true;
                Msg(ed, "O rodapé fica à esquerda de quem vai do início para o fim da viga.");
            }
            else
            {
                Msg(ed, "Clique os pontos no nível do piso. O rodapé fica à esquerda do sentido em que você clica.");
                while (true)
                {
                    var o = new PromptPointOptions(pts.Count == 0 ? "\nPrimeiro ponto do caminho: " : "\nPróximo ponto (Enter termina): ") { AllowNone = pts.Count >= 2 };
                    if (pts.Count > 0) { o.UseBasePoint = true; o.BasePoint = pts[pts.Count - 1].TransformBy(ed.CurrentUserCoordinateSystem.Inverse()); }
                    var r = ed.GetPoint(o);
                    if (r.Status == PromptStatus.None) break;
                    if (r.Status != PromptStatus.OK) return;
                    var q = Wcs(ed, r.Value);
                    if (pts.Count > 0 && q.DistanceTo(pts[pts.Count - 1]) < 50) { Msg(ed, "Ponto muito perto do anterior: ignorado."); continue; }
                    pts.Add(q);
                }
            }
            if (pts.Count < 2) return;
            var p = ConnCommands.AskConn(ConnectionDefs.Rail, ConnectionDefs.DefaultsRail());
            if (p == null) return;
            if (naViga && (p["gcPe"] ?? "").StartsWith("Chapa") && pts[0].DistanceTo(pts[1]) > 500)
            {
                var v = (pts[1] - pts[0]).GetNormal() * 50;      // a chapa de pé (100 x 100) da ponta fica inteira sobre a viga
                pts[0] += v; pts[1] -= v;
            }
            List<CheckItem> checks;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                checks = Connections.Rail(db, tr, new List<IList<Point3d>> { pts }, p, Connections.NewId());
                tr.Commit();
            }
            ConnCommands.Report(ed, "Guarda-corpo", checks);
        });
    }
}
