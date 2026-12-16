using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using HnMetal.UI;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using WF = System.Windows.Forms;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.FinishCommands))]

namespace HnMetal
{
    /// <summary>
    /// Importação do Cype3D e fluxo de finalização:
    /// verificar estrutura → gerar pranchas (pré-visualização) → auditar pranchas → plotar PDF e DWG.
    /// </summary>
    public class FinishCommands
    {
        const string P = "\n[HN METAL DET] ";
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);

        static ProjectData LoadProj(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction()) { var p = DwgStore.LoadProject(db, tr); tr.Commit(); return p; }
        }
        static void SaveProj(Database db, Action<ProjectData> change)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var p = DwgStore.LoadProject(db, tr);
                change(p);
                DwgStore.SaveProject(db, tr, p);
                tr.Commit();
            }
            PaletteHost.RefreshSoon();
        }

        /// <summary>Seleciona as peças e enquadra a vista nelas.</summary>
        /// <param name="minimo">Menor largura/altura da janela enquadrada (mm): 1500 dá contexto em volta do problema; a vista de uma peça usa menos.</param>
        internal static void ShowHandles(Document doc, IEnumerable<string> handles, double minimo = 1500)
        {
            var db = doc.Database; var ed = doc.Editor;
            var ids = handles.Select(h => AuditRunner.IdOf(db, h)).Where(id => !id.IsNull).ToList();
            if (ids.Count == 0) { Msg(ed, "As peças desse item não existem mais."); return; }
            // cantos das peças: caixa orientada pelo eixo da peça (a caixa alinhada ao desenho de uma peça inclinada é muito
            // maior que ela e a peça aparecia pequena na vista de ponta); o que não é peça entra pela caixa comum
            var pts = new List<Point3d>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    try
                    {
                        var g = MemberGeo.Read(tr, id);
                        if (g != null && g.Profile != null)
                        {
                            double hx = Math.Max(g.Bf, 1) / 2;
                            foreach (double z in new[] { 0.0, g.Length })
                                foreach (double x in new[] { -hx, hx })
                                    foreach (double y in new[] { g.YBottom, g.YTop })
                                        pts.Add(g.At(x, y, z));
                            continue;
                        }
                        var x3 = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                        foreach (double x in new[] { x3.MinPoint.X, x3.MaxPoint.X })
                            foreach (double y in new[] { x3.MinPoint.Y, x3.MaxPoint.Y })
                                foreach (double z in new[] { x3.MinPoint.Z, x3.MaxPoint.Z })
                                    pts.Add(new Point3d(x, y, z));
                    }
                    catch { }
                }
                tr.Commit();
            }
            if (pts.Count > 0)
            {
                // enquadra na vista atual (3D ou planta), com folga
                using (var view = ed.GetCurrentView())
                {
                    var wcs2dcs = Matrix3d.WorldToPlane(new Plane(view.Target, view.ViewDirection));
                    var q = pts.Select(p => p.TransformBy(wcs2dcs)).ToList();
                    double x0 = q.Min(p => p.X), x1 = q.Max(p => p.X), y0 = q.Min(p => p.Y), y1 = q.Max(p => p.Y);
                    double w = Math.Max(minimo, (x1 - x0) * 1.6), h = Math.Max(minimo, (y1 - y0) * 1.6);
                    view.CenterPoint = new Point2d((x0 + x1) / 2, (y0 + y1) / 2);
                    double ratio = view.Width / Math.Max(1e-9, view.Height);
                    if (w / h > ratio) { view.Width = w; view.Height = w / ratio; } else { view.Height = h; view.Width = h * ratio; }
                    ed.SetCurrentView(view);
                }
            }
            ed.SetImpliedSelection(ids.ToArray());
        }

        // ================================================================== VERIFICAR ESTRUTURA

        /// <summary>
        /// HN_MARCAS — grava nas peças as marcas (BS1, DG2…). Peças iguais ficam com a mesma marca; as já marcadas não
        /// mudam. Opção Renumerar apaga tudo e numera de novo (use antes da primeira emissão, não depois).
        /// </summary>
        [CommandMethod("HN_MARCAS")]
        public void MarksCmd() => Guard.Run("HN_MARCAS", () =>
        {
            var doc = ZwApp.DocumentManager.MdiActiveDocument; var ed = doc.Editor; var db = doc.Database;
            var ko = Ask.Options("Marcas das peças", "Completar Renumerar", "Completar");
            var kr = ed.GetKeywords(ko);
            if (kr.Status == PromptStatus.Cancel) return;
            bool ren = kr.Status == PromptStatus.OK && kr.StringResult == "Renumerar";
            int n;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = HnMetal.Cad.MarkWriter.Apply(db, tr, ren);
                tr.Commit();
            }
            ed.WriteMessage($"\n[HN METAL DET] {n} peça(s) receberam marca. Veja em HN_PROPRIEDADES, no quadro de peças e na lista de material.");
        });

        [CommandMethod("HN_VERIFICAR_ESTRUTURA", CommandFlags.Modal | CommandFlags.Redraw)]
        public void VerifyStructureCmd() => VerifyStructure(Doc);

        /// <summary>Abre a auditoria; devolve true se a estrutura foi aprovada.</summary>
        public static bool VerifyStructure(Document doc)
        {
            var db = doc.Database; var ed = doc.Editor;
            var issues = AuditRunner.Run(db, out var members, out _);
            if (members.Count == 0) { Msg(ed, "Nenhuma peça no modelo. Modele, use o Assistente de galpão ou importe do Cype3D."); return false; }
            string history = "";
            while (true)
            {
                using (var f = new AuditForm(issues, i => AuditRunner.Apply(db, i), () => AuditRunner.Run(db, out _, out _), history))
                {
                    ZwApp.ShowModalDialog(f);
                    history = f.History; issues = f.Issues;
                    ed.Regen();
                    if (f.Result == AuditForm.Outcome.Show && f.ShowIssue != null)
                    {
                        ShowHandles(doc, f.ShowIssue.Handles);
                        Msg(ed, f.ShowIssue.Title + " — " + f.ShowIssue.FixLabel);
                        ed.GetString(new PromptStringOptions("\nPeças selecionadas na tela. Enter para voltar à verificação: ") { AllowSpaces = true });
                        continue;
                    }
                    if (f.Result == AuditForm.Outcome.Approve)
                    {
                        AuditRunner.Run(db, out _, out string sig);
                        int err = issues.Count(x => x.Severity == Severity.Erro && !x.Ignored);
                        SaveProj(db, p => { p.ApprovedSignature = sig; p.ApprovedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm") + (err > 0 ? $" ({err} erro(s) aceitos)" : ""); });
                        Msg(ed, "Estrutura aprovada. Próximo passo: Gerar pranchas (HN_PRANCHAS).");
                        return true;
                    }
                    PaletteHost.RefreshSoon();
                    return false;
                }
            }
        }

        // ================================================================== IMPORTAR DO CYPE3D

        [CommandMethod("HN_IMPORTAR_CYPE")]
        public void ImportCypeCmd() => ImportCisCmd();

        [CommandMethod("HN_IMPORTAR_CIS")]
        public void ImportCisCmd()
        {
            var doc = Doc; var ed = doc.Editor;
            var files = new System.Collections.Generic.List<string>();
            using (var dlg = new WF.OpenFileDialog
            {
                Title = "CYPE 3D — selecione o STP e o DXF 3D do mesmo modelo (Ctrl+clique), ou o relatório HTML",
                Multiselect = true,
                Filter = "CYPE 3D (*.stp;*.step;*.cis;*.p21;*.dxf;*.html;*.htm)|*.stp;*.step;*.cis;*.p21;*.dxf;*.html;*.htm|CIS/2 / STEP (*.stp;*.step;*.cis;*.p21)|*.stp;*.step;*.cis;*.p21|DXF 3D (*.dxf)|*.dxf|Relatório HTML (*.html;*.htm)|*.html;*.htm|Todos os arquivos (*.*)|*.*"
            })
            {
                if (dlg.ShowDialog() != WF.DialogResult.OK) return;
                files.AddRange(dlg.FileNames);
            }
            // um só arquivo STP ou DXF: procura o par na mesma pasta e pergunta
            if (files.Count == 1 && (CypeInput.IsStp(files[0]) || CypeInput.IsDxf(files[0])))
            {
                string pair = CypeInput.FindPair(files[0]);
                string falta = CypeInput.IsStp(files[0]) ? "DXF 3D" : "STP (CIS/2)";
                if (pair != null)
                {
                    if (WF.MessageBox.Show($"Achei o {falta} do mesmo modelo na pasta:\n\n{Path.GetFileName(pair)}\n\nImportar os dois juntos? (recomendado: o STP dá perfil e aço exatos; o DXF 3D traz cantoneiras duplas, chapas e chumbadores)", "HN METAL DET — Importar do Cype3D", WF.MessageBoxButtons.YesNo, WF.MessageBoxIcon.Question) == WF.DialogResult.Yes)
                        files.Add(pair);
                }
                else if (WF.MessageBox.Show($"Para a importação completa falta o {falta} do mesmo modelo.\n\nSelecionar agora?", "HN METAL DET — Importar do Cype3D", WF.MessageBoxButtons.YesNo, WF.MessageBoxIcon.Question) == WF.DialogResult.Yes)
                {
                    using (var d2 = new WF.OpenFileDialog
                    {
                        Title = falta + " do mesmo modelo",
                        InitialDirectory = Path.GetDirectoryName(files[0]),
                        Filter = CypeInput.IsStp(files[0]) ? "DXF 3D (*.dxf)|*.dxf" : "CIS/2 / STEP (*.stp;*.step;*.cis;*.p21)|*.stp;*.step;*.cis;*.p21"
                    })
                        if (d2.ShowDialog() == WF.DialogResult.OK) files.Add(d2.FileName);
                }
            }
            string file = string.Join(" + ", files.Select(Path.GetFileName));
            CisModel model; string hint;
            try { model = CypeInput.Read(files, out hint); }
            catch (System.Exception ex) { Msg(ed, "Não consegui ler o arquivo: " + ex.Message); return; }
            ed.WriteMessage("\n  Origem: " + model.Source);
            if (hint != "") ed.WriteMessage("\n  ATENÇÃO: " + hint);
            foreach (var l in model.Log.Take(15)) ed.WriteMessage("\n  " + l);
            if (model.Bars.Count == 0)
            {
                Msg(ed, "Nenhuma barra encontrada. " + (hint != "" ? hint : "Exporte do CYPE 3D o STP (CIS/2) e o DXF 3D do mesmo modelo e selecione os dois; ou o relatório HTML com \"Geometria › Nós\" e \"Barras › Descrição\"."));
                return;
            }
            CisImporter.Options opt;
            using (var f = new ImportMapForm(model, file))
            {
                if (ZwApp.ShowModalDialog(f) != WF.DialogResult.OK) return;
                opt = f.Options;
            }
            string log = CisImporter.Import(doc.Database, model, opt, out int created);
            foreach (var l in log.Split('\n')) ed.WriteMessage("\n  " + l);
            SaveProj(doc.Database, p => { p.ApprovedSignature = ""; p.SheetsGenerated = false; p.SheetsApproved = false; });
            ed.Regen();
            doc.SendStringToExecute("_.ZOOM _E ", true, false, false);
            if (created > 0 && WF.MessageBox.Show($"{created} peças importadas.\n\nRodar agora a verificação da estrutura (eixos, ligações, travamentos, interferências)?", "HN METAL DET — Importar do Cype3D", WF.MessageBoxButtons.YesNo, WF.MessageBoxIcon.Question) == WF.DialogResult.Yes)
                doc.SendStringToExecute("HN_VERIFICAR_ESTRUTURA ", true, false, false);
        }

        // ================================================================== GERAR PRANCHAS

        static readonly string[] TitleKeys = { "obra", "cliente", "local", "projeto", "resp", "titulo", "crea", "desenho", "disciplina", "assunto", "prefixo", "rev", "data", "revdesc", "direitos" };

        static string Get(TitleBlock c, string k)
        {
            switch (k)
            {
                case "obra": return c.Obra; case "cliente": return c.Cliente; case "local": return c.Local; case "projeto": return c.Projeto;
                case "resp": return c.Responsavel; case "titulo": return c.Titulo; case "crea": return c.Crea; case "desenho": return c.Desenho;
                case "disciplina": return c.Disciplina; case "assunto": return c.Assunto; case "prefixo": return c.Prefixo; case "rev": return c.Revisao;
                case "data": return c.Data; case "revdesc": return c.RevDescricao; case "direitos": return c.Direitos;
            }
            return "";
        }

        static void Put(TitleBlock c, string k, string v)
        {
            if (string.IsNullOrEmpty(v)) return;
            switch (k)
            {
                case "obra": c.Obra = v; break; case "cliente": c.Cliente = v; break; case "local": c.Local = v; break; case "projeto": c.Projeto = v; break;
                case "resp": c.Responsavel = v; break; case "titulo": c.Titulo = v; break; case "crea": c.Crea = v; break; case "desenho": c.Desenho = v; break;
                case "disciplina": c.Disciplina = v; break; case "assunto": c.Assunto = v; break; case "prefixo": c.Prefixo = v; break; case "rev": c.Revisao = v; break;
                case "data": c.Data = v; break; case "revdesc": c.RevDescricao = v; break; case "direitos": c.Direitos = v; break;
            }
        }

        static string SaveTitle(TitleBlock c) => string.Join("\n", TitleKeys.Select(k => k + "=" + (Get(c, k) ?? "").Replace("\n", " ")));

        /// <summary>Carimbo salvo no desenho tem prioridade (exceto obra/cliente/local, que vêm dos dados da obra).</summary>
        static void LoadTitle(TitleBlock c, string txt)
        {
            if (string.IsNullOrWhiteSpace(txt)) return;
            foreach (var line in txt.Split('\n'))
            {
                int i = line.IndexOf('='); if (i < 0) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 1);
                if ((k == "obra" || k == "cliente" || k == "local") && !string.IsNullOrEmpty(Get(c, k))) continue;
                Put(c, k, v);
            }
        }

        [CommandMethod("HN_PRANCHAS")]
        public void SheetsCmd() => Guard.Run("HN_PRANCHAS", SheetsCmdCore);

        void SheetsCmdCore()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var proj = LoadProj(db);
            AuditRunner.Run(db, out var members, out string sig);
            if (members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            if (proj.ApprovedSignature != sig)
            {
                string why = string.IsNullOrEmpty(proj.ApprovedSignature) ? "A estrutura ainda não foi verificada." : "O modelo mudou depois da aprovação da estrutura.";
                var r = WF.MessageBox.Show(why + "\n\nVerificar a estrutura agora? (recomendado)\n\nSim = verificar · Não = gerar assim mesmo · Cancelar = sair",
                    "HN METAL DET — Gerar pranchas", WF.MessageBoxButtons.YesNoCancel, WF.MessageBoxIcon.Warning);
                if (r == WF.DialogResult.Cancel) return;
                if (r == WF.DialogResult.Yes && !VerifyStructure(doc)) return;
                proj = LoadProj(db);
            }

            if (Unifilar.IsOn(db)) Unifilar.Off(db);
            PlotConfig.Load();                       // aplica vistas2d / ocultas / nivel_lado antes de planejar
            var snap = ModelReader.Snapshot(db);
            string fmt = string.IsNullOrEmpty(proj.SheetFormat) ? "A1" : proj.SheetFormat;
            Func<string, SheetSet> plan = f =>
            {
                var s = SheetPlanner.Plan(snap, f);
                LoadTitle(s.Carimbo, proj.CarimboJson);
                return s;
            };
            var set = plan(fmt);
            if (set.Pages.Count == 0) { Msg(ed, "Nada para desenhar."); return; }
            using (var f = new SheetPreviewForm(set, plan))
            {
                if (ZwApp.ShowModalDialog(f) != WF.DialogResult.OK) return;
                set = f.Set;
            }

            var cfg = PlotConfig.Load();
            string device = cfg.ResolveDevice(out bool found);
            if (!found) Msg(ed, $"Impressora PDF da lista não encontrada; usando \"{device}\". Ajuste catalogo\\plotagem.cfg.");
            List<string> log;
            using (doc.LockDocument())
                log = Sheets.Generate(db, set, device, cfg.Ctb, cfg.Views);
            foreach (var l in log) ed.WriteMessage("\n  " + l);
            var cb = set.Carimbo;
            SaveProj(db, p =>
            {
                p.SheetsGenerated = true; p.SheetsApproved = false; p.SheetFormat = set.Format; p.CarimboJson = SaveTitle(cb);
                p.Info.Obra = cb.Obra; p.Info.Cliente = cb.Cliente; p.Info.Local = cb.Local;
            });
            Msg(ed, $"{set.Pages.Count} prancha(s) gerada(s) em {set.Format}. Abrindo a auditoria das pranchas…");
            AuditSheets(doc);
        }

        // ================================================================== AUDITAR PRANCHAS

        [CommandMethod("HN_AUDITAR_PRANCHAS")]
        public void AuditSheetsCmd() => AuditSheets(Doc);

        static TitleBlock CurrentTitle(ProjectData p)
        {
            var c = new TitleBlock { Obra = p.Info.Obra, Cliente = p.Info.Cliente, Local = p.Info.Local };
            LoadTitle(c, p.CarimboJson);
            return c;
        }

        static void AuditSheets(Document doc)
        {
            var db = doc.Database; var ed = doc.Editor;
            var proj = LoadProj(db);
            if (!proj.SheetsGenerated) { Msg(ed, "Gere as pranchas primeiro (HN_PRANCHAS)."); return; }
            var cb = CurrentTitle(proj);
            var cfg = PlotConfig.Load();
            bool[] checks = null;
            while (true)
            {
                var issues = SheetAudit.Run(db, cb, cfg, out int n);
                using (var f = new SheetAuditForm(issues, n, () => SheetAudit.Run(db, cb, cfg, out _)))
                {
                    f.ManualChecks = checks;
                    var r = ZwApp.ShowModalDialog(f);
                    checks = f.ManualChecks;
                    if (r == WF.DialogResult.Retry && f.GoTo != null)
                    {
                        var name = Plotter.SheetLayouts(db, cb.Prefixo).FirstOrDefault(x => x.StartsWith(f.GoTo + " "));
                        if (name != null) { try { LayoutManager.Current.CurrentLayout = name; } catch { } }
                        ed.GetString(new PromptStringOptions($"\nPrancha {f.GoTo} aberta. Ajuste o que precisar e tecle Enter para voltar à auditoria: ") { AllowSpaces = true });
                        continue;
                    }
                    if (f.Approved)
                    {
                        SaveProj(db, p => p.SheetsApproved = true);
                        Msg(ed, "Pranchas aprovadas. Próximo passo: Plotar PDF e DWG (HN_PLOTAR).");
                    }
                    return;
                }
            }
        }

        // ================================================================== PLOTAR

        [CommandMethod("HN_PLOTAR", CommandFlags.Session)]
        public void PlotCmd()
        {
            var doc = Doc; var db = doc.Database; var ed = doc.Editor;
            var proj = LoadProj(db);
            if (!proj.SheetsGenerated) { Msg(ed, "Gere as pranchas primeiro (HN_PRANCHAS)."); return; }
            if (!proj.SheetsApproved &&
                WF.MessageBox.Show("As pranchas ainda não foram aprovadas na auditoria.\nPlotar assim mesmo?", "HN METAL DET — Plotar", WF.MessageBoxButtons.YesNo, WF.MessageBoxIcon.Warning) != WF.DialogResult.Yes)
                return;
            if (Plotter.IsModified() || string.IsNullOrEmpty(db.Filename) || !File.Exists(db.Filename))
            {
                if (WF.MessageBox.Show("O desenho precisa estar salvo para gerar a cópia DWG das pranchas.\nSalvar agora e continuar?", "HN METAL DET — Plotar", WF.MessageBoxButtons.OKCancel, WF.MessageBoxIcon.Information) != WF.DialogResult.OK) return;
                doc.SendStringToExecute("_.QSAVE HN_PLOTAR ", true, false, false);
                return;
            }
            var cb = CurrentTitle(proj);
            var cfg = PlotConfig.Load();
            if (Unifilar.IsOn(db)) using (doc.LockDocument()) Unifilar.Off(db);
            var layouts = Plotter.SheetLayouts(db, cb.Prefixo);
            if (layouts.Count == 0) { Msg(ed, "Nenhuma prancha HN encontrada. Gere as pranchas (HN_PRANCHAS)."); return; }
            string dir = Plotter.OutputFolder(doc, cfg);
            var log = new List<string> { "HN METAL DET " + Plugin.Version + " — plotagem " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"), "Desenho: " + db.Filename };
            string device = cfg.ResolveDevice(out bool found);
            log.Add("Impressoras disponíveis: " + string.Join(" | ", Plotter.AvailableDevices()));
            log.Add("Impressora usada: " + device + (found ? "" : " (NÃO ENCONTRADA)"));
            if (!found)
            {
                Msg(ed, "Não achei impressora PDF (.pc5) no ZWCAD. Veja Pranchas\\plotagem_log.txt e ajuste a linha pdf= em catalogo\\plotagem.cfg.");
                File.WriteAllLines(Path.Combine(dir, "plotagem_log.txt"), log);
                return;
            }
            using (doc.LockDocument())
            {
                int rc = Sheets.Reconfigure(db, device, cfg.Ctb, log);
                if (rc > 0) log.Add($"{rc} prancha(s) reconfiguradas para {device} / {cfg.Ctb}.");
            }

            // DWG das pranchas (cópia do arquivo salvo, com todos os layouts)
            try { Plotter.CopyDwg(doc, dir, Plotter.Safe($"00 - {cb.Prefixo} - {(string.IsNullOrWhiteSpace(cb.Obra) ? "PRANCHAS" : cb.Obra)} - {cb.Rev}") + ".dwg", log); }
            catch (System.Exception ex) { log.Add("DWG: " + ex.Message); }
            if (cfg.DwgPerSheet)
            {
                try { Plotter.ExportSheetDwgs(doc, layouts, dir, log); }
                catch (System.Exception ex) { log.Add("DWG por prancha: " + ex.Message); }
            }

            var made = new List<string>();
            try
            {
                using (doc.LockDocument())
                {
                    if (cfg.OnePerSheet) made.AddRange(Plotter.PlotEach(doc, layouts, dir, log));
                    if (cfg.Combined || !cfg.OnePerSheet)
                    {
                        string all = Path.Combine(dir, Plotter.Safe($"{cb.Prefixo} - {cb.Obra} - PRANCHAS - {cb.Rev}") + ".pdf");
                        Plotter.PlotPdf(doc, layouts, all, log);
                        if (File.Exists(all)) made.Add(all);
                    }
                }
            }
            catch (System.Exception ex) { log.Add("Erro na plotagem: " + ex); }

            if (made.Count == 0)
            {
                log.Add("Nenhum PDF gerado pelo motor de plotagem. Tentando pelo comando -PLOT, prancha por prancha.");
                Plotter.PlotEachWithCommand(doc, layouts, dir);
            }
            try { File.WriteAllLines(Path.Combine(dir, "plotagem_log.txt"), log); } catch { }
            foreach (var l in log.Skip(2)) ed.WriteMessage("\n  " + l);
            Msg(ed, made.Count > 0 ? $"{made.Count} PDF(s) em {dir}" : "Verifique a pasta Pranchas em alguns segundos (plotagem pelo comando -PLOT). Se não aparecer, mande o arquivo plotagem_log.txt para o Claude.");
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
        }
    }
}
