using System;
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

[assembly: CommandClass(typeof(HnMetal.CoverCommands))]

namespace HnMetal
{
    /// <summary>Assistente de cobertura: só a cobertura, sobre apoios metálicos ou de concreto.</summary>
    public class CoverCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_COBERTURA")]
        public void CoverCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            if (Catalog.Families.Count == 0) { Msg(ed, "Catálogo vazio."); return; }
            ConnParams p;
            using (var f = new SchemaForm("Assistente de cobertura", "Treliças, terças, travamentos e telhas sobre pilar metálico, pilar de concreto, console ou viga",
                    "Biapoiada, com balanço, marquise (engastada e livre) ou contínua. Tudo vira peça comum do HN METAL DET; Ctrl+Z desfaz a cobertura inteira.",
                    CoverDef.Fields(), CoverDef.Defaults(), CoverDef.Check, Previews.Cover, "Gerar cobertura", 1040, 720))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p = f.Result;
            }
            // ponto de inserção (apoio A da 1ª treliça) e direção do vão; Enter = origem e eixo Y
            Point3d org = Point3d.Origin; Vector3d dir = Vector3d.YAxis;
            var po = new PromptPointOptions(P + "Ponto de inserção: eixo do apoio A da 1ª treliça, no nível 0 <0,0,0>: ") { AllowNone = true };
            var pr0 = ed.GetPoint(po);
            if (pr0.Status == PromptStatus.Cancel) return;
            if (pr0.Status == PromptStatus.OK)
            {
                org = pr0.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                var pd = new PromptPointOptions(P + "Direção do vão: clique um ponto no sentido do outro apoio <eixo Y>: ") { AllowNone = true, UseBasePoint = true, BasePoint = pr0.Value };
                var pr1 = ed.GetPoint(pd);
                if (pr1.Status == PromptStatus.Cancel) return;
                if (pr1.Status == PromptStatus.OK)
                {
                    var v = pr1.Value.TransformBy(ed.CurrentUserCoordinateSystem) - org;
                    v = new Vector3d(v.X, v.Y, 0);
                    if (v.Length > 1) dir = v.GetNormal();
                }
            }
            CoverBuilder b;
            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    b = new CoverBuilder(db, tr, p);
                    b.Place(org, dir);
                    var proj = DwgStore.LoadProject(db, tr);
                    proj = b.UpdateProject(proj);
                    DwgStore.SaveProject(db, tr, proj);
                    if (p.Bool("eixos") && b.AtWorld && p.Int("ntrel") > 1) GridDrawer.Redraw(db, tr, proj);
                    b.Build();
                    try { MarkWriter.Apply(db, tr); } catch (System.Exception exM) { b.Problems.Add("Marcas não gravadas: " + exM.Message); }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Msg(ed, "Não consegui gerar a cobertura: " + ex.Message); return; }
            Msg(ed, CoverDef.OnlyTrusses(p) || p.Int("ntrel") < 2 ? "Treliça(s) gerada(s):" : "Cobertura gerada:");
            foreach (var kv in b.Count) ed.WriteMessage($"\n    {kv.Value,4} {kv.Key}");
            foreach (var pr in b.Problems.Take(12)) ed.WriteMessage("\n    ! " + pr);
            ed.WriteMessage("\n    Próximo passo: Verificar estrutura (aba Pranchas) — confere ligações, travamentos, espaçamentos e interferências.");
            WorkPlanes.View3D(doc);
        }
    }
}
