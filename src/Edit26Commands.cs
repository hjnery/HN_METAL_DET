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

[assembly: CommandClass(typeof(HnMetal.Edit26Commands))]

namespace HnMetal
{
    /// <summary>2.6: inverter, unir, quebrar e copiar peças por vãos; chapa avulsa; comparar conjuntos.</summary>
    public class Edit26Commands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        [CommandMethod("HN_INVERTER", CommandFlags.UsePickSet)]
        public void FlipCmd() => Guard.Run("HN_INVERTER", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças a inverter (terças, longarinas, cantoneiras): ");
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça na seleção."); return; }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var g in geos) Connections.FlipMember(db, tr, g);
                tr.Commit();
            }
            Msg(ed, $"{geos.Count} peça(s) invertida(s): a abertura do perfil passou para o outro lado. Ligações já lançadas nessas peças não acompanham: refaça com HN_EDITARLIGACAO.");
        });

        [CommandMethod("HN_UNIR", CommandFlags.UsePickSet)]
        public void JoinCmd() => Guard.Run("HN_UNIR", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças alinhadas a unir (ex.: terças de vários vãos): ");
            if (geos.Count < 2) { Msg(ed, "Selecione pelo menos duas peças."); return; }
            double gap = 20;
            var dr = ed.GetDouble(new PromptDoubleOptions("\nUnir peças com folga entre as pontas de até (mm) <20>: ") { AllowNone = true, AllowNegative = false, DefaultValue = 20 });
            if (dr.Status == PromptStatus.Cancel) return;
            if (dr.Status == PromptStatus.OK) gap = dr.Value;
            var msgs = new List<string>(); int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = Connections.JoinMembers(db, tr, geos, gap, msgs);
                tr.Commit();
            }
            foreach (var m in msgs) Msg(ed, m);
            if (n > 0) Msg(ed, $"{n} peça(s) absorvida(s): ficaram {geos.Count - n}. Ligações que estavam nas peças apagadas precisam ser refeitas.");
        });

        [CommandMethod("HN_QUEBRAR")]
        public void SplitCmd() => Guard.Run("HN_QUEBRAR", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var g = ConnCommands.PickGeo(doc, "\nClique a peça a quebrar: ", out _);
            if (g == null) return;
            var pr = ed.GetPoint(new PromptPointOptions("\nPonto do corte (sobre a peça): "));
            if (pr.Status != PromptStatus.OK) return;
            double gap = 0;
            var dr = ed.GetDouble(new PromptDoubleOptions("\nFolga entre as duas partes (mm) <0>: ") { AllowNone = true, AllowNegative = false, DefaultValue = 0 });
            if (dr.Status == PromptStatus.Cancel) return;
            if (dr.Status == PromptStatus.OK) gap = dr.Value;
            ObjectId nova;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                nova = Connections.SplitMember(db, tr, g, pr.Value.TransformBy(ed.CurrentUserCoordinateSystem), gap);
                tr.Commit();
            }
            Msg(ed, nova.IsNull ? "Não quebrei: o ponto precisa ficar a mais de 100 mm de cada ponta." : "Peça quebrada em duas. Para unir com talas ou flanges, use HN_EMENDA.");
        });

        [CommandMethod("HN_COPIARVAOS", CommandFlags.UsePickSet)]
        public void CopySpansCmd() => Guard.Run("HN_COPIARVAOS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione as peças a copiar (um pórtico, uma treliça, uma linha de terças): ");
            if (geos.Count == 0) { Msg(ed, "Nenhuma peça na seleção."); return; }
            var p1 = ed.GetPoint(new PromptPointOptions("\nPonto de base: "));
            if (p1.Status != PromptStatus.OK) return;
            var p2 = ed.GetPoint(new PromptPointOptions("\nSegundo ponto, só para dar a DIREÇÃO das cópias: ") { UseBasePoint = true, BasePoint = p1.Value });
            if (p2.Status != PromptStatus.OK) return;
            var dir = (p2.Value - p1.Value).TransformBy(ed.CurrentUserCoordinateSystem);
            if (dir.Length < 1) { Msg(ed, "Os dois pontos são iguais."); return; }
            var sr = ed.GetString(new PromptStringOptions("\nVãos em mm, um por cópia (ex.: 3x6000 4500): ") { AllowSpaces = true });
            if (sr.Status != PromptStatus.OK) return;
            string err = GridParser.Parse(sr.StringResult, out var pos);
            if (err != null || pos == null || pos.Count < 2) { Msg(ed, err ?? "Digite pelo menos um vão."); return; }
            int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                DwgStore.EnsureStandardLayers(db, tr);
                n = Connections.CopyMembers(db, tr, geos, dir, pos.Skip(1)).Count;
                tr.Commit();
            }
            Msg(ed, $"{pos.Count - 1} cópia(s) de {geos.Count} peça(s): {n} peça(s) nova(s). As ligações não são copiadas: lance uma e use HN_PROPAGARLIGACAO.");
        });

        [CommandMethod("HN_CHAPA")]
        public void LoosePlateCmd() => Guard.Run("HN_CHAPA", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var p = ConnCommands.AskConn(ConnectionDefs.LoosePlate, ConnectionDefs.DefaultsLoosePlate());
            if (p == null) return;
            int n = 0;
            while (true)
            {
                var pr = ed.GetPoint(new PromptPointOptions("\nCanto da chapa (Enter termina): ") { AllowNone = true });
                if (pr.Status != PromptStatus.OK) break;
                var ucs = ed.CurrentUserCoordinateSystem;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DwgStore.EnsureStandardLayers(db, tr);
                    Connections.LoosePlate(db, tr, pr.Value.TransformBy(ucs), Vector3d.XAxis.TransformBy(ucs), Vector3d.YAxis.TransformBy(ucs), p.Clone(), Connections.NewId());
                    tr.Commit();
                }
                n++;
            }
            if (n > 0) Msg(ed, $"{n} chapa(s) avulsa(s) criada(s). Para mudar medidas ou furos: HN_EDITARLIGACAO; para mover ou girar: comandos normais do CAD.");
        });

        [CommandMethod("HN_COMPARAR")]
        public void CompareCmd() => Guard.Run("HN_COMPARAR", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var a = ConnCommands.SelectGeos(doc, "\nSelecione o conjunto A: ");
            if (a.Count == 0) return;
            ed.SetImpliedSelection(new ObjectId[0]);
            var b = ConnCommands.SelectGeos(doc, "\nSelecione o conjunto B: ");
            if (b.Count == 0) return;
            var snap = ModelReader.Snapshot(doc.Database);
            // peças de ligação: entram as da ligação cujos hospedeiros estão todos no conjunto
            List<PartData> ConnParts(List<MemberGeo> set)
            {
                var hs = new HashSet<string>(set.Select(g => g.Handle));
                var ok = new HashSet<string>(snap.Parts.Where(p => !string.IsNullOrEmpty(p.Data.Hosts) && p.Data.Hosts.Split(',').All(h => hs.Contains(h.Trim()))).Select(p => p.Data.ConnId));
                return snap.Parts.Where(p => ok.Contains(p.Data.ConnId)).Select(p => p.Data).ToList();
            }
            var rows = SetCompare.Diff(a.Select(g => g.Data), ConnParts(a), b.Select(g => g.Data), ConnParts(b));
            var dif = rows.Where(r => !r.Equal).ToList();
            if (dif.Count == 0) { Msg(ed, $"Os dois conjuntos são IGUAIS: {rows.Count} item(ns) com as mesmas quantidades (perfil, aço, comprimento e peças de ligação)."); return; }
            Msg(ed, $"Os conjuntos são DIFERENTES em {dif.Count} de {rows.Count} item(ns):");
            foreach (var r in dif.Take(40)) Msg(ed, $"  A = {r.A}   B = {r.B}   {r.Item}");
            if (dif.Count > 40) Msg(ed, $"  ... e mais {dif.Count - 40}.");
            Msg(ed, "A comparação é por quantidades; a posição das peças dentro do conjunto não é conferida.");
        });

        [CommandMethod("HN_TABELAFUROS")]
        public void HoleTableCmd() => Guard.Run("HN_TABELAFUROS", () =>
        {
            var doc = Doc;
            Msg(doc.Editor, $"Tabela de furação de {Catalog.Bolts.Count} parafuso(s) do catálogo, com furo padrão, borda mínima e passo mínimo da NBR 8800.");
            FabCommands.SaveCsv(doc, "Tabela de furação", "Tabela de furacao", ShopTables.HoleTableCsv());
        });

        [CommandMethod("HN_AUDITARCHAPAS")]
        public void PlateAuditCmd() => Guard.Run("HN_AUDITARCHAPAS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = ShopTables.PlateAudit(snap.Parts.Select(p => p.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhuma chapa no modelo ainda."); return; }
            var br = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
            foreach (var r in rows)
                Msg(ed, $"CH {r.Thickness.ToString("0.##", br)} mm: {r.Count} peça(s), {r.Kg.ToString("0.0", br)} kg" + (r.Commercial ? "" : "   ← ESPESSURA FORA DA TABELA COMERCIAL"));
            var fora = rows.Where(r => !r.Commercial).ToList();
            Msg(ed, fora.Count == 0 ? $"{rows.Count} espessura(s), todas comerciais." : $"{fora.Count} espessura(s) fora da tabela comercial: as chapas ficaram selecionadas.");
            if (fora.Count > 0)
                FinishCommands.ShowHandles(doc, snap.Parts.Where(p => p.Data.Kind == PartKind.Chapa && fora.Any(f => Math.Abs(f.Thickness - Math.Round(p.Data.Thickness, 2)) < 0.001)).Select(p => p.Handle));
        });
    }
}
