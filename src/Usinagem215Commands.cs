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

[assembly: CommandClass(typeof(HnMetal.Usinagem215Commands))]

namespace HnMetal
{
    /// <summary>Usinagem avulsa da 2.15: corte de ponta por plano, meia-esquadria, boca de lobo e apagar o corte de ponta.</summary>
    public class Usinagem215Commands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);
        const string Depois = " O comprimento da peça passou a ser o maior comprimento do corte; a marca muda (rode HN_MARCAS de novo). No NC1 sai só o aviso.";

        static double? Num(Editor ed, string texto, double padrao, bool negativo = false)
        {
            var o = new PromptDoubleOptions(texto) { AllowNone = true, DefaultValue = padrao, UseDefaultValue = true, AllowNegative = negativo, AllowZero = true };
            var r = ed.GetDouble(o);
            if (r.Status == PromptStatus.None) return padrao;
            return r.Status == PromptStatus.OK ? r.Value : (double?)null;
        }

        static Point3d? Ponto(Editor ed, string texto)
        {
            var r = ed.GetPoint(new PromptPointOptions(texto));
            return r.Status == PromptStatus.OK ? r.Value.TransformBy(ed.CurrentUserCoordinateSystem) : (Point3d?)null;
        }

        static string Resumo(Database db, ObjectId id, int end)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = MemberGeo.Read(tr, id);
                var c = EndCuts.Parse(g.Data.EndCuts).FirstOrDefault(x => x.End == end);
                return (c == null ? "ponta no esquadro" : EndCuts.Describe(c, Br)) + $", comprimento {g.Length.ToString("0", Br)} mm";
            }
        }

        [CommandMethod("HN_CORTEPLANO")]
        public void PlaneCutCmd() => Guard.Run("HN_CORTEPLANO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique a peça, perto da ponta que vai ser cortada: ", out Point3d pick);
            if (g == null || g.Profile == null) return;
            int end = Connections.NearEnd(g, pick);
            var km = ed.GetKeywords(Ask.Options("Como definir o plano de corte", "Angulo 3pontos Face", "Angulo"));
            if (km.Status == PromptStatus.Cancel) return;
            string modo = km.Status == PromptStatus.OK ? km.StringResult : "Angulo";
            string erro, aviso = Depois;
            if (modo == "Angulo")
            {
                var kp = ed.GetKeywords(Ask.Options("O ângulo é visto", "Planta Elevacao", "Planta"));
                if (kp.Status == PromptStatus.Cancel) return;
                bool planta = kp.Status != PromptStatus.OK || kp.StringResult == "Planta";
                var a = Num(ed, "\nÂngulo a partir do esquadro, em graus (negativo inclina para o outro lado; 0 = volta ao esquadro): ", 45, true);
                if (a == null) return;
                if (Math.Abs(a.Value) > 80) { Msg(ed, "Ângulo fora do limite: use até 80° a partir do esquadro."); return; }
                using (var tr = db.TransactionManager.StartTransaction()) { erro = Connections.CutEndByAngle(db, tr, MemberGeo.Read(tr, g.Id), end, a.Value, planta); if (erro == null) tr.Commit(); }
                if (Math.Abs(a.Value) < 0.05) aviso = " O corte foi tirado; a marca muda (rode HN_MARCAS de novo).";     // mesma folga do CutEndByAngle
            }
            else if (modo == "3pontos")
            {
                var p1 = Ponto(ed, "\nPrimeiro ponto do plano: "); if (p1 == null) return;
                var p2 = Ponto(ed, "\nSegundo ponto do plano: "); if (p2 == null) return;
                var p3 = Ponto(ed, "\nTerceiro ponto do plano: "); if (p3 == null) return;
                Vector3d n = (p2.Value - p1.Value).CrossProduct(p3.Value - p1.Value);
                if (n.Length < 1e-6) { Msg(ed, "Os três pontos estão alinhados: não definem um plano."); return; }
                using (var tr = db.TransactionManager.StartTransaction()) { erro = Connections.CutEndByPlane(db, tr, MemberGeo.Read(tr, g.Id), end, p1.Value, n, 0); if (erro == null) tr.Commit(); }
            }
            else
            {
                var outra = ConnCommands.PickGeo(doc, "\nClique a peça cuja face define o corte: ", out Point3d _);
                if (outra == null) return;
                if (outra.Id == g.Id) { Msg(ed, "Clique outra peça."); return; }
                var f = Num(ed, "\nFolga entre a ponta e a face (mm): ", 0);
                if (f == null) return;
                using (var tr = db.TransactionManager.StartTransaction()) { erro = Connections.CutEndByFace(db, tr, MemberGeo.Read(tr, g.Id), end, MemberGeo.Read(tr, outra.Id), Math.Max(0, f.Value)); if (erro == null) tr.Commit(); }
            }
            if (erro != null) { Msg(ed, "Corte não feito: " + erro); return; }
            Msg(ed, "Corte por plano: " + Resumo(db, g.Id, end) + "." + aviso);
        });

        [CommandMethod("HN_MEIAESQUADRIA")]
        public void MiterCmd() => Guard.Run("HN_MEIAESQUADRIA", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var a = ConnCommands.PickGeo(doc, "\nClique a primeira peça do canto: ", out Point3d pa);
            if (a == null || a.Profile == null) return;
            var b = ConnCommands.PickGeo(doc, "\nClique a segunda peça do canto: ", out Point3d pb);
            if (b == null || b.Profile == null) return;
            var f = Num(ed, "\nFolga entre as duas pontas (mm; 0 = encostadas): ", 0);
            if (f == null) return;
            var avisos = new List<string>(); string erro;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erro = Connections.Miter(db, tr, MemberGeo.Read(tr, a.Id), MemberGeo.Read(tr, b.Id), pa, pb, Math.Max(0, f.Value), avisos);
                if (erro == null) tr.Commit();
            }
            if (erro != null) { Msg(ed, "Meia-esquadria não feita: " + erro); return; }
            foreach (var w in avisos) Msg(ed, "Atenção: " + w);
            Msg(ed, "Meia-esquadria feita: as duas pontas foram até o canto e cortadas na bissetriz." + Depois);
        });

        [CommandMethod("HN_BOCADELOBO")]
        public void SaddleCmd() => Guard.Run("HN_BOCADELOBO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique o tubo que chega, perto da ponta: ", out Point3d pick);
            if (g == null || g.Profile == null) return;
            var apoio = ConnCommands.PickGeo(doc, "\nClique o tubo redondo de apoio: ", out Point3d _);
            if (apoio == null) return;
            if (apoio.Id == g.Id) { Msg(ed, "Clique outro tubo."); return; }
            var f = Num(ed, "\nFolga de solda entre a boca e o tubo de apoio (mm): ", 0);
            if (f == null) return;
            int end = Connections.NearEnd(g, pick);
            var avisos = new List<string>(); string erro;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erro = Connections.Saddle(db, tr, MemberGeo.Read(tr, g.Id), end, MemberGeo.Read(tr, apoio.Id), Math.Max(0, f.Value), avisos);
                if (erro == null) tr.Commit();
            }
            if (erro != null) { Msg(ed, "Boca de lobo não feita: " + erro); return; }
            foreach (var w in avisos) Msg(ed, "Atenção: " + w);
            Msg(ed, "Boca de lobo: " + Resumo(db, g.Id, end) + "." + Depois);
        });

        [CommandMethod("HN_APAGARCORTES", CommandFlags.UsePickSet)]
        public void ClearEndCutsCmd() => Guard.Run("HN_APAGARCORTES", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças para tirar o corte de ponta (voltam ao esquadro): ").Where(g => !string.IsNullOrEmpty(g.Data.EndCuts)).ToList();
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça com corte de ponta na seleção."); return; }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g0 in geos)
                    foreach (int end in new[] { 2, 1 }) Connections.ClearEndCut(db, tr, MemberGeo.Read(tr, g0.Id), end);
                tr.Commit();
            }
            Msg(ed, $"Cortes de ponta tirados de {geos.Count} peça(s): as pontas voltaram ao esquadro, na posição que tinham antes do corte.");
        });
    }
}
