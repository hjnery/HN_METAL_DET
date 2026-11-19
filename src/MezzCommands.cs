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

[assembly: CommandClass(typeof(HnMetal.MezzCommands))]

namespace HnMetal
{
    /// <summary>Assistente de mezanino: pilares, vigas principais e secundárias, piso e ligações.</summary>
    public class MezzCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_MEZANINO")]
        public void MezzCmd()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            if (Catalog.Families.Count == 0) { Msg(ed, "Catálogo vazio."); return; }
            ConnParams p;
            using (var f = new SchemaForm("Assistente de mezanino", "Pilares, vigas principais e secundárias, piso, travamento e ligações",
                    "As vigas principais ficam nas linhas de pilares e as secundárias apoiam nelas, com o topo no mesmo nível. Depois de gerar, tudo pode ser editado à mão; Ctrl+Z desfaz o mezanino inteiro.",
                    MezzDef.Fields(), MezzDef.Defaults(), MezzDef.Check, MezzPreview.Draw, "Gerar mezanino", 1040, 720))
            {
                if (ZwApp.ShowModalDialog(f) != System.Windows.Forms.DialogResult.OK) return;
                p = f.Result;
            }
            // canto (pilar do eixo 1/A) e nível da base: clique ou Enter para a origem
            var po = new PromptPointOptions("\nPosição do pilar de canto (menor X e Y) na base <0,0,0>: ") { AllowNone = true };
            var pr = ed.GetPoint(po);
            if (pr.Status == PromptStatus.Cancel) return;
            Point3d origin = pr.Status == PromptStatus.OK ? pr.Value.TransformBy(ed.CurrentUserCoordinateSystem) : Point3d.Origin;

            MezzBuilder b;
            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    b = new MezzBuilder(db, tr, p, origin);
                    var proj = DwgStore.LoadProject(db, tr);
                    proj = b.UpdateProject(proj);
                    DwgStore.SaveProject(db, tr, proj);
                    if (p.Bool("eixos")) GridDrawer.Redraw(db, tr, proj);
                    b.Build();
                    try { MarkWriter.Apply(db, tr); } catch (System.Exception exM) { b.Problems.Add("Marcas não gravadas: " + exM.Message); }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Msg(ed, "Não consegui gerar o mezanino: " + ex.Message); return; }
            Msg(ed, "Mezanino gerado:");
            foreach (var kv in b.Count) ed.WriteMessage($"\n    {kv.Value,4} {kv.Key}");
            foreach (var x in b.Problems.Take(12)) ed.WriteMessage("\n    ! " + x);
            ed.WriteMessage("\n    Próximo passo: Verificar estrutura (aba Pranchas) e gerar os desenhos (HN_DESENHO).");
            WorkPlanes.View3D(doc);
        }
    }
}
