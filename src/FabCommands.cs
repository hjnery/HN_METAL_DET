using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.FabCommands))]

namespace HnMetal
{
    /// <summary>Fabricação e conferência (2.4): plano de corte, lista de compras, NC1/DXF e colisão.</summary>
    public class FabCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);
        static readonly System.Globalization.CultureInfo Br = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

        static bool AskStock(Editor ed, out string stock, out double kerf)
        {
            stock = "Misto"; kerf = 5;
            var ko = new PromptKeywordOptions("\nBarra de estoque [Misto/6000/12000] <Misto = 12 m para I/H, 6 m para os demais>: ", "Misto 6000 12000") { AllowNone = true };
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel) return false;
            if (kr.Status == PromptStatus.OK) stock = kr.StringResult;
            var dr = ed.GetDouble(new PromptDoubleOptions("\nPerda da serra por corte (mm) <5>: ") { AllowNone = true, AllowNegative = false, DefaultValue = 5 });
            if (dr.Status == PromptStatus.Cancel) return false;
            if (dr.Status == PromptStatus.OK) kerf = dr.Value;
            return true;
        }

        static string Obra(ModelSnapshot snap, Document doc) =>
            string.IsNullOrWhiteSpace(snap.Project.Info.Obra) ? Path.GetFileNameWithoutExtension(doc.Name) : snap.Project.Info.Obra;

        internal static void SaveCsv(Document doc, string titulo, string nome, string csv)
        {
            using (var dlg = new System.Windows.Forms.SaveFileDialog { Title = titulo, Filter = "Planilha CSV (Excel)|*.csv", FileName = nome + ".csv" })
            {
                try { dlg.InitialDirectory = Path.GetDirectoryName(doc.Name); } catch { }
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try { File.WriteAllText(dlg.FileName, csv, new UTF8Encoding(true)); Msg(doc.Editor, "Gravado: " + dlg.FileName); }
                catch (System.Exception ex) { Msg(doc.Editor, "Não consegui gravar o arquivo (está aberto no Excel?): " + ex.Message); }
            }
        }

        [CommandMethod("HN_PLANOCORTE")]
        public void CutPlanCmd() => Guard.Run("HN_PLANOCORTE", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça lançada ainda."); return; }
            if (!AskStock(ed, out string stock, out double kerf)) return;
            var plan = FabReports.Plan(snap, stock, kerf, 0);
            foreach (var g in plan)
                Msg(ed, $"{g.Profile}: {g.Bars.Count} barra(s) de {(g.Stock / 1000).ToString("0.#", Br)} m, perda {g.WastePct.ToString("0.0", Br)} %" +
                        (g.TooLong.Count > 0 ? $" · {g.TooLong.Sum(t => t.Count)} peça(s) MAIOR(ES) que a barra" : ""));
            SaveCsv(doc, "Plano de corte", "Plano de corte - " + Obra(snap, doc), CutPlan.ToCsv(plan, Obra(snap, doc), kerf, 0));
        });

        [CommandMethod("HN_LISTACOMPRAS")]
        public void PurchaseCmd() => Guard.Run("HN_LISTACOMPRAS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça lançada ainda."); return; }
            if (!AskStock(ed, out string stock, out double kerf)) return;
            var rows = Purchase.Build(FabReports.Plan(snap, stock, kerf, 0), snap.Parts.Select(p => p.Data));
            Msg(ed, $"{rows.Count} item(ns) · {rows.Sum(r => r.Kg).ToString("0", Br)} kg a comprar.");
            SaveCsv(doc, "Lista de compras", "Lista de compras - " + Obra(snap, doc), Purchase.ToCsv(rows, Obra(snap, doc)));
        });

        [CommandMethod("HN_NC1")]
        public void NcCmd() => Guard.Run("HN_NC1", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça lançada ainda."); return; }
            var files = FabReports.NcFiles(snap, out int nc, out int dxf, out int semForma);
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Pasta para gravar os arquivos NC1 (peças) e DXF (chapas)" })
            {
                try { dlg.SelectedPath = Path.GetDirectoryName(doc.Name); } catch { }
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                string dirNc = Path.Combine(dlg.SelectedPath, "NC1"), dirDxf = Path.Combine(dlg.SelectedPath, "DXF chapas");
                Directory.CreateDirectory(dirNc); Directory.CreateDirectory(dirDxf);
                foreach (var kv in files)
                    File.WriteAllText(Path.Combine(kv.Key.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase) ? dirDxf : dirNc, kv.Key), kv.Value, Encoding.ASCII);
                Msg(ed, $"{nc} arquivo(s) NC1 e {dxf} DXF de chapa gravados em {dlg.SelectedPath}");
            }
            Msg(ed, "NC1: só o cabeçalho para a serra (perfil, comprimento, quantidade, aço); furos e recortes não vão. Confira um arquivo na máquina antes de usar em série.");
            if (semForma > 0) Msg(ed, $"{semForma} chapa(s) sem contorno plano gravado (dobradas ou compostas) ficaram sem DXF.");
        });

        [CommandMethod("HN_COLISAO")]
        public void ClashCmd() => Guard.Run("HN_COLISAO", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count < 2) { Msg(ed, "Lance pelo menos duas peças."); return; }
            double tol = 10;
            var dr = ed.GetDouble(new PromptDoubleOptions("\nAvisar quando uma peça entrar na outra mais que (mm) <10>: ") { AllowNone = true, AllowNegative = false, DefaultValue = 10 });
            if (dr.Status == PromptStatus.Cancel) return;
            if (dr.Status == PromptStatus.OK) tol = dr.Value;
            var ko = new PromptKeywordOptions("\nListar [Cruzamentos/Tudo] <Cruzamentos = sem os encontros de ponta>: ", "Cruzamentos Tudo") { AllowNone = true };
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel) return;
            bool tudo = kr.Status == PromptStatus.OK && kr.StringResult == "Tudo";
            var boxes = snap.Members.Select(Clash.BoxOf).Where(b => b != null).ToList();
            // peças ligadas por uma ligação do programa não contam: o encontro já foi tratado
            var ligadas = new HashSet<string>();
            foreach (var p in snap.Parts)
            {
                var h = (p.Data.Hosts ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                for (int i = 0; i < h.Length; i++) for (int j = i + 1; j < h.Length; j++) { ligadas.Add(h[i] + "|" + h[j]); ligadas.Add(h[j] + "|" + h[i]); }
            }
            var hits = Clash.Find(boxes, tol).Where(h => !ligadas.Contains(h.A.Handle + "|" + h.B.Handle)).ToList();
            int pontas = hits.Count(h => h.AtEnd);
            var lista = tudo ? hits : hits.Where(h => !h.AtEnd).ToList();
            var bolts = Clash.OverlappingBolts(snap.Parts);
            if (lista.Count == 0 && bolts.Count == 0)
            {
                Msg(ed, "Nenhuma colisão encontrada." + (pontas > 0 && !tudo ? $" ({pontas} encontro(s) de ponta sem ligação não listados; rode de novo com Tudo para ver.)" : ""));
                return;
            }
            foreach (var h in lista.Take(40))
                Msg(ed, $"{h.A.Label}  ×  {h.B.Label}: entra {h.Depth.ToString("0", Br)} mm" + (h.AtEnd ? " (encontro de ponta)" : ""));
            if (lista.Count > 40) Msg(ed, $"... e mais {lista.Count - 40}.");
            if (bolts.Count > 0) Msg(ed, $"{bolts.Count} ponto(s) com parafusos ou chumbadores sobrepostos (ligação lançada duas vezes?).");
            Msg(ed, $"{lista.Count} colisão(ões) entre peças" + (!tudo && pontas > 0 ? $" · {pontas} encontro(s) de ponta não listados" : "") +
                    ". A conta usa a caixa envolvente da seção: confira no 3D. As peças ficaram selecionadas.");
            FinishCommands.ShowHandles(doc, lista.SelectMany(h => new[] { h.A.Handle, h.B.Handle }).Concat(bolts.SelectMany(b => b)).Distinct());
        });
    }
}
