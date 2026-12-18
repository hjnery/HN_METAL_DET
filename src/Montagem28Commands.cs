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

[assembly: CommandClass(typeof(HnMetal.Montagem28Commands))]

namespace HnMetal
{
    /// <summary>2.8: montagem em fábrica ou obra (parafusos e soldas) e as listas de parafusos, soldas e furos.</summary>
    public class Montagem28Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        /// <summary>Pergunta fábrica/obra/padrão e aplica às ligações das peças selecionadas (ou a todas).</summary>
        static void Marcar(string cmd, bool parafusos)
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            string oque = parafusos ? "parafusos" : "soldas";
            var geos = ConnCommands.SelectGeos(doc, $"\nSelecione as peças cujas ligações terão os {oque} marcados (Enter = todas as ligações do modelo): ");
            if (geos.Count == 0)
            {
                // Enter sem seleção vale para o modelo inteiro: confirmar antes (uma marcação geral sem querer muda a lista toda)
                int total = ModelReader.Snapshot(db).Parts.Select(p => p.Data.ConnId).Where(c => !string.IsNullOrEmpty(c)).Distinct().Count();
                if (total == 0) { Msg(ed, "Nenhuma ligação no modelo ainda."); return; }
                var kc = ed.GetKeywords(new PromptKeywordOptions($"\nNenhuma peça selecionada. Marcar {oque} de TODAS as {total} ligações do modelo? [Sim/Nao] <Nao>", "Sim Nao") { AllowNone = true });
                if (kc.Status != PromptStatus.OK || kc.StringResult != "Sim") { Msg(ed, "Nada foi marcado. Rode de novo e selecione as peças."); return; }
            }
            var ko = new PromptKeywordOptions($"\nOnde ficam {(parafusos ? "os parafusos" : "as soldas")} dessas ligações [Fabrica/Obra/Padrao]", "Fabrica Obra Padrao") { AllowNone = false };
            var kr = ed.GetKeywords(ko);
            if (kr.Status != PromptStatus.OK) return;
            string site = kr.StringResult == "Fabrica" ? Erection.Shop : kr.StringResult == "Obra" ? Erection.Field : "";
            int nConn = 0, nPart = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                List<string> conns;
                if (geos.Count > 0) conns = Connections.ConnsOfHosts(db, tr, new HashSet<string>(geos.Select(g => g.Handle)));
                else conns = ModelReader.Snapshot(db).Parts.Select(p => p.Data.ConnId).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
                var partes = Connections.PartsByConn(db, tr);
                foreach (var c in conns)
                {
                    if (!partes.TryGetValue(c, out var ids)) continue;
                    int n = Connections.SetSite(db, tr, c, parafusos ? site : null, parafusos ? null : site, ids);
                    if (n > 0) { nConn++; nPart += n; }
                }
                tr.Commit();
            }
            string onde = site == Erection.Shop ? "de fábrica" : site == Erection.Field ? "de obra" : "no padrão (parafuso em obra, solda na fábrica)";
            Msg(ed, nConn == 0 ? $"Nada mudou: nenhuma ligação da seleção tinha {oque} em outro lugar."
                               : $"{nConn} ligação(ões) {(geos.Count == 0 ? "(TODAS as do modelo) " : "das peças selecionadas ")}com {oque} {onde} ({nPart} peça(s) marcada(s)). Confira em {(parafusos ? "HN_LISTAPARAFUSOS" : "HN_LISTASOLDAS")}.");
            Msg(ed, "Ao editar a ligação depois (HN_EDITARLIGACAO), ela é refeita e a marcação volta ao padrão: marque de novo.");
        }

        [CommandMethod("HN_PARAFUSOSMONTAGEM", CommandFlags.UsePickSet)]
        public void BoltSiteCmd() => Guard.Run("HN_PARAFUSOSMONTAGEM", () => Marcar("HN_PARAFUSOSMONTAGEM", true));

        [CommandMethod("HN_SOLDAMONTAGEM", CommandFlags.UsePickSet)]
        public void WeldSiteCmd() => Guard.Run("HN_SOLDAMONTAGEM", () => Marcar("HN_SOLDAMONTAGEM", false));

        [CommandMethod("HN_LISTAPARAFUSOS")]
        public void BoltListCmd() => Guard.Run("HN_LISTAPARAFUSOS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = Erection.Bolts(snap.Parts.Select(p => p.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhum parafuso, chumbador ou esticador no modelo ainda. Lance as ligações primeiro."); return; }
            Msg(ed, $"{rows.Sum(r => r.Total)} peça(s) de fixação em {rows.Count} especificação(ões): {rows.Sum(r => r.Shop)} de fábrica e {rows.Sum(r => r.Field)} de obra. Sem sobra.");
            FabCommands.SaveCsv(doc, "Lista de parafusos", "Lista de parafusos", Erection.BoltsCsv(snap.Parts.Select(p => p.Data), snap.Project.Info.Obra));
        });

        [CommandMethod("HN_LISTASOLDAS")]
        public void WeldListCmd() => Guard.Run("HN_LISTASOLDAS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = Erection.Welds(snap.Parts.Select(p => p.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhuma ligação com chapa no modelo ainda."); return; }
            Msg(ed, $"{rows.Sum(r => r.Count)} ligação(ões) com solda: {rows.Where(r => r.Site == "Fábrica").Sum(r => r.Count)} na fábrica, {rows.Where(r => r.Site == "Obra").Sum(r => r.Count)} em obra.");
            Msg(ed, "O relatório diz onde se solda e o que a ligação define; não calcula comprimento nem resistência de solda.");
            FabCommands.SaveCsv(doc, "Relatório de soldas", "Relatorio de soldas", Erection.WeldsCsv(snap.Parts.Select(p => p.Data), snap.Project.Info.Obra));
        });

        [CommandMethod("HN_LISTAFUROS")]
        public void HoleListCmd() => Guard.Run("HN_LISTAFUROS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = Erection.Holes(snap.Members.Select(m => m.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhuma peça com furo avulso. Use HN_FURO para furar uma peça."); return; }
            Msg(ed, $"{rows.Count} furo(s) avulso(s) em {rows.Select(r => r.Mark + r.Profile).Distinct().Count()} tipo(s) de peça; {rows.Sum(r => r.Pieces)} furo(s) contando as peças iguais.");
            if (rows.Any(r => r.Mark == "(sem marca)")) Msg(ed, "Há peças furadas sem marca: rode HN_MARCAS para a lista sair com as marcas.");
            FabCommands.SaveCsv(doc, "Lista de furos", "Lista de furos", Erection.HolesCsv(snap.Members.Select(m => m.Data), snap.Project.Info.Obra));
        });
    }
}
