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

[assembly: CommandClass(typeof(HnMetal.ConnCopyCommands))]

namespace HnMetal
{
    /// <summary>Propagar (nós iguais, automático) e copiar (nós indicados) uma ligação pronta.</summary>
    public class ConnCopyCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        static ConnCopy.Source PickSource(Document doc, string prompt)
        {
            var pd = ConnCommands.PickPart(doc, prompt, out string connId);
            if (pd == null) return null;
            return SourceOf(doc, connId);
        }

        static ConnCopy.Source SourceOf(Document doc, string connId)
        {
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var s = ConnCopy.Read(doc.Database, tr, connId);
                tr.Commit();
                if (s == null) { Msg(doc.Editor, "Não achei os parâmetros dessa ligação."); return null; }
                if (s.Mode == ConnCopy.Mode.Unsupported) { Msg(doc.Editor, "Não dá para repetir esta ligação automaticamente: " + s.Why + "."); return null; }
                return s;
            }
        }

        /// <summary>
        /// Propagar ligação: clique uma ligação pronta; o programa acha os nós iguais (mesma função e perfil das peças,
        /// mesma ponta no mesmo tipo de apoio, mesmo ângulo e face) que ainda não têm essa ligação e repete nela todos.
        /// Com peças selecionadas antes do comando, procura só entre elas.
        /// </summary>
        [CommandMethod("HN_PROPAGARLIGACAO", CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void PropagateCmd() => Guard.Run("HN_PROPAGARLIGACAO", PropagateCore);

        void PropagateCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            HashSet<string> scope = null;
            var imp = ed.SelectImplied();
            // botão direito numa chapa de ligação › Propagar: a chapa clicada (ou a ligação inteira selecionada) já é o modelo;
            // antes o comando pedia para clicar de novo (visto no ZWCAD em 18/12/2026, passo 57)
            string modelo = null;
            if (imp.Status == PromptStatus.OK && imp.Value != null && imp.Value.Count > 0)
            {
                var ids = imp.Value.GetObjectIds();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    modelo = ConnectionDefs.SingleConn(ids.Select(i => (tr.GetObject(i, OpenMode.ForRead) is BlockReference br ? DwgStore.ReadPart(br, tr) : null)?.ConnId));
                    tr.Commit();
                }
                if (modelo == null && ids.Length > 1)
                    scope = new HashSet<string>(ids.Select(i => i.Handle.ToString()), StringComparer.OrdinalIgnoreCase);
            }
            ed.SetImpliedSelection(new ObjectId[0]);
            var src = modelo != null ? SourceOf(doc, modelo) : PickSource(doc, "\nClique uma peça da ligação MODELO (chapa, parafuso…): ");
            if (src == null) return;
            string titulo = ConnectionDefs.TitleOf(src.Type);

            List<ConnCopy.Target> alvos;
            using (var tr = db.TransactionManager.StartTransaction()) { alvos = ConnCopy.FindEqual(db, tr, src, scope); tr.Commit(); }
            if (alvos.Count == 0)
            {
                Msg(ed, $"Nenhum outro nó igual sem \"{titulo}\"" + (scope != null ? " entre as peças selecionadas" : "") +
                        ". Nó igual = mesma função e mesmo perfil das peças, na mesma posição relativa. Para um nó parecido, use HN_COPIARLIGACAO.");
                return;
            }
            // mostra onde vai entrar antes de perguntar
            ed.SetImpliedSelection(alvos.Select(t => t.A.Id).Distinct().ToArray());
            string onde = src.Mode == ConnCopy.Mode.Single ? $"{alvos.Count} peça(s) {src.A.Profile.Name}"
                        : $"{alvos.Count} nó(s) {src.A.Profile.Name} × {src.B.Profile.Name}";
            var ko = Ask.Options($"\"{titulo}\": achei {onde} iguais ao modelo (peças destacadas). Criar em todos?", "Sim Nao", "Sim");
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel || (kr.Status == PromptStatus.OK && kr.StringResult == "Nao")) { ed.SetImpliedSelection(new ObjectId[0]); return; }

            int n, comErro; List<CheckItem> pior;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                n = ConnCopy.ApplyAll(db, tr, src, alvos, out pior, out comErro);
                tr.Commit();
            }
            ConnCommands.Report(ed, $"{n} × \"{titulo}\" criada(s) com os parâmetros do modelo" + (comErro > 0 ? $" — {comErro} com erro de verificação (pior caso abaixo)" : ""), pior);
            Msg(ed, "Ctrl+Z desfaz todas de uma vez.");
        }

        /// <summary>Copiar ligação: clique a ligação modelo e depois indique os nós que recebem (não precisam ser iguais).</summary>
        [CommandMethod("HN_COPIARLIGACAO")]
        public void CopyCmd() => Guard.Run("HN_COPIARLIGACAO", CopyCore);

        void CopyCore()
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            ed.SetImpliedSelection(new ObjectId[0]);
            var src = PickSource(doc, "\nClique uma peça da ligação MODELO (chapa, parafuso…): ");
            if (src == null) return;
            string titulo = ConnectionDefs.TitleOf(src.Type);
            int total = 0; var ultimo = new List<CheckItem>();

            void Criar(IEnumerable<ConnCopy.Target> ts)
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    total += ConnCopy.ApplyAll(db, tr, src, ts, out var pior, out _);
                    if (pior.Count > 0) ultimo = pior;
                    tr.Commit();
                }
            }

            if (src.Mode == ConnCopy.Mode.Single)
            {
                var geos = ConnCommands.SelectGeos(doc, $"\nSelecione as peças que recebem \"{titulo}\": ", g => g.IsVertical == src.A.IsVertical && g.Handle != src.A.Handle);
                if (geos.Count == 0) { Msg(ed, "Nenhuma peça do mesmo tipo na seleção."); return; }
                Criar(geos.Select(g => new ConnCopy.Target { A = g }));
            }
            else if (src.Mode == ConnCopy.Mode.Cross)
            {
                var a = ConnCommands.SelectGeos(doc, "\nSelecione as peças que APOIAM (como a terça ou a longarina do modelo): ");
                if (a.Count == 0) return;
                ed.SetImpliedSelection(new ObjectId[0]);
                var b = ConnCommands.SelectGeos(doc, "\nSelecione as peças de APOIO (viga, banzo ou pilar): ");
                if (b.Count == 0) return;
                var ts = new List<ConnCopy.Target>();
                foreach (var x in a) foreach (var y in b)
                    if (x.Handle != y.Handle && Math.Abs(x.Z.DotProduct(y.Z)) <= 0.95) ts.Add(new ConnCopy.Target { A = x, B = y });
                // só os pares que se cruzam de fato: a distância entre os eixos tem de caber nas duas seções
                ts = ts.Where(t =>
                {
                    double z = Connections.ClosestParam(t.A.P1, t.A.Z, t.B.P1, t.B.Z), zs = Connections.ClosestParam(t.B.P1, t.B.Z, t.A.P1, t.A.Z);
                    if (z < -60 || z > t.A.Length + 60 || zs < -60 || zs > t.B.Length + 60) return false;
                    return (t.A.P1 + t.A.Z * z).DistanceTo(t.B.P1 + t.B.Z * zs) <= (t.A.D + t.B.D) * 1.5 + 100;
                }).ToList();
                if (ts.Count == 0) { Msg(ed, "Nenhum cruzamento entre as peças selecionadas."); return; }
                Criar(ts);
            }
            else
            {
                bool um = src.Type == ConnectionDefs.EndPlate || src.Type == ConnectionDefs.BeamBeam;
                while (true)
                {
                    var a = ConnCommands.PickGeo(doc, "\nClique a peça perto da PONTA que recebe a ligação (Enter termina): ", out var pick, allowNone: true);
                    if (a == null) break;
                    bool p1 = pick.DistanceTo(a.P1) <= pick.DistanceTo(a.P2);
                    var b = ConnCommands.PickGeo(doc, "\nClique o APOIO (pilar, viga ou banzo): ", out _);
                    if (b == null) break;
                    if (b.Handle == a.Handle) { Msg(ed, "O apoio tem de ser outra peça."); continue; }
                    Criar(new[] { new ConnCopy.Target { A = a, B = b, End = um ? (p1 ? 1 : 2) : (p1 ? 0 : 1) } });
                }
            }
            if (total == 0) return;
            ConnCommands.Report(ed, $"{total} × \"{titulo}\" copiada(s)", ultimo);
        }
    }
}
