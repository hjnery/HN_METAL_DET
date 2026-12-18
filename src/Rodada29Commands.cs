using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HnMetal.Cad;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.EditorInput;
using ZwSoft.ZwCAD.Geometry;
using ZwSoft.ZwCAD.Runtime;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(HnMetal.Rodada29Commands))]

namespace HnMetal
{
    /// <summary>2.9: um comando novo em cada grupo — projeto, chapas, soldagem, ligações, parafusos, macros, vistas, marcação, listas, visualização, BIM e auditoria.</summary>
    public class Rodada29Commands
    {
        const string P = "\n[HN METAL DET] ";
        static readonly System.Globalization.CultureInfo Br = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
        static Document Doc => ZwApp.DocumentManager.MdiActiveDocument;
        static void Msg(Editor ed, string s) => ed.WriteMessage(P + s);
        static string _colunas = TokenList.Padrao;

        // ------------------------------------------------------------------ PROJETO
        [CommandMethod("HN_MOVEREIXO")]
        public void MoveAxisCmd() => Guard.Run("HN_MOVEREIXO", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var proj = Commands.LoadProject(db);
            if (proj.Grid.IsEmpty) { Msg(ed, "Crie os eixos primeiro (HN_EIXOS)."); return; }
            string todos = string.Join(", ", proj.Grid.AxesX.Select(a => a.Label).Concat(proj.Grid.AxesY.Select(a => a.Label)));
            var sr = ed.GetString(new PromptStringOptions($"\nEixo a mover ({todos}): ") { AllowSpaces = false });
            if (sr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(sr.StringResult)) return;
            var eixo = AxisMove.Find(proj.Grid, sr.StringResult, out bool isX);
            if (eixo == null) { Msg(ed, $"Não existe eixo \"{sr.StringResult}\". Eixos da malha: {todos}."); return; }
            var dr = ed.GetDouble(new PromptDoubleOptions($"\nDistância em mm (positivo = para {(isX ? "a direita, +X" : "cima, +Y")}; negativo = sentido contrário): ") { AllowZero = false });
            if (dr.Status != PromptStatus.OK) return;
            string erro = AxisMove.Check(proj.Grid, eixo.Label, dr.Value);
            if (erro != null) { Msg(ed, erro); return; }
            var snap = ModelReader.Snapshot(db);
            var pontas = AxisMove.Ends(proj.Grid, eixo.Label, snap.Members);
            int n;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = Macros29.MoveEnds(db, tr, pontas, isX ? new Vector3d(dr.Value, 0, 0) : new Vector3d(0, dr.Value, 0));
                tr.Commit();
            }
            AxisMove.Apply(proj.Grid, eixo.Label, dr.Value);
            Commands.SaveProject(db, proj, true);
            Msg(ed, $"Eixo {eixo.Label} movido {dr.Value.ToString("0.#", Br)} mm; {n} peça(s) foram junto ({pontas.Count(p => p.End1 && p.End2)} inteira(s), as outras esticaram ou encurtaram).");
            Msg(ed, "Mãos-francesas presas no eixo andam inteiras; correntes, tirantes e agulhas do vão vizinho guardam a proporção no vão.");
            Msg(ed, "As ligações já lançadas nessas peças NÃO acompanham: selecione as peças e use HN_REFAZERLIGACOES. Ctrl+Z desfaz o movimento.");
        });

        // ------------------------------------------------------------------ CHAPAS
        [CommandMethod("HN_LISTACHAPAS")]
        public void PlateListCmd() => Guard.Run("HN_LISTACHAPAS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            var rows = PlateList.Build(snap.Parts.Select(p => p.Data));
            if (rows.Count == 0) { Msg(ed, "Nenhuma chapa no modelo ainda."); return; }
            Msg(ed, $"{rows.Sum(r => r.Count)} chapa(s) em {rows.Count} tipo(s): {rows.Sum(r => r.AreaM2).ToString("0.00", Br)} m², {rows.Sum(r => r.Kg).ToString("0.0", Br)} kg (área líquida, sem perda).");
            FabCommands.SaveCsv(doc, "Lista de chapas", "Lista de chapas", PlateList.Csv(snap.Parts.Select(p => p.Data), snap.Project.Info.Obra));
        });

        // ------------------------------------------------------------------ SOLDAGEM
        [CommandMethod("HN_VEROBRA")]
        public void ShowFieldCmd() => Guard.Run("HN_VEROBRA", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var kr = ed.GetKeywords(Ask.Options("Mostrar o que é feito em obra", "Soldas Parafusos", "Soldas"));
            if (kr.Status == PromptStatus.Cancel) return;
            bool paraf = kr.Status == PromptStatus.OK && kr.StringResult == "Parafusos";
            var snap = ModelReader.Snapshot(doc.Database);
            var pars = snap.Parts.Where(p => !string.IsNullOrEmpty(p.Data.ConnId) && !string.IsNullOrEmpty(p.Data.Params)).GroupBy(p => p.Data.ConnId).ToDictionary(g => g.Key, g => g.First().Data.Params);
            var hs = snap.Parts.Where(p => (paraf ? Erection.IsFastener(p.Data.Kind) : p.Data.Kind == PartKind.Chapa)
                && Erection.SiteOf(p.Data, pars.TryGetValue(p.Data.ConnId ?? "", out var s) ? s : "") == Erection.Field).Select(p => p.Handle).ToList();
            if (hs.Count == 0) { Msg(ed, paraf ? "Nenhum parafuso de obra no modelo." : "Nenhuma chapa soldada em obra. Marque com HN_SOLDAMONTAGEM."); return; }
            FinishCommands.ShowHandles(doc, hs);
            Msg(ed, $"{hs.Count} {(paraf ? "parafuso(s), chumbador(es) ou esticador(es) de obra" : "chapa(s) soldada(s) em obra")} selecionado(s) e enquadrado(s).");
        });

        // ------------------------------------------------------------------ LIGAÇÕES e PARAFUSOS
        /// <summary>Refaz as ligações das peças selecionadas; <paramref name="muda"/> pode alterar os parâmetros (devolve false para pular a ligação).</summary>
        static void Refazer(Document doc, string prompt, Func<ConnParams, bool> muda, out int feitas, out int comErro, out int puladas, bool voltarSeErro = false)
        {
            var db = doc.Database; feitas = comErro = puladas = 0;
            var geos = ConnCommands.SelectGeos(doc, prompt);
            var mains = new List<PartData>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                List<string> conns = geos.Count > 0 ? Connections.ConnsOfHosts(db, tr, new HashSet<string>(geos.Select(g => g.Handle)))
                    : ModelReader.Snapshot(db).Parts.Select(p => p.Data.ConnId).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
                var partes = Connections.PartsByConn(db, tr);
                foreach (var c in conns)
                {
                    if (!partes.TryGetValue(c, out var ids)) continue;
                    var main = ids.Select(id => DwgStore.ReadPart((BlockReference)tr.GetObject(id, OpenMode.ForRead), tr)).FirstOrDefault(pd => pd != null && !string.IsNullOrEmpty(pd.Params));
                    if (main != null) mains.Add(main);
                }
                tr.Commit();
            }
            using (doc.LockDocument())
                foreach (var main in mains)
                {
                    var p = ConnParams.Parse(main.Params);
                    if (muda != null && !muda(p)) { puladas++; continue; }
                    bool erro = false, recusada = false;
                    // troca que deixaria a ligação com erro (e ela não tinha): não grava, e a ligação original fica intacta
                    var checks = ConnCommands.RebuildConn(db, null, main, main.ConnId, p, c =>
                    {
                        erro = c.Any(x => x.Level == CheckLevel.Erro);
                        recusada = erro && voltarSeErro && (main.Checks ?? "").StartsWith("0 erro");
                        return !recusada;
                    });
                    if (checks == null) { puladas++; continue; }
                    if (recusada) { comErro++; continue; }
                    feitas++;
                    if (erro) comErro++;
                }
        }

        [CommandMethod("HN_REFAZERLIGACOES", CommandFlags.UsePickSet)]
        public void RebuildConnsCmd() => Guard.Run("HN_REFAZERLIGACOES", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            Refazer(doc, "\nSelecione as peças cujas ligações serão refeitas (Enter = todas as ligações do modelo): ", null, out int n, out int err, out int pul);
            Msg(ed, $"{n} ligação(ões) refeita(s) com as mesmas medidas, na posição e no perfil atuais das peças." + (pul > 0 ? $" {pul} não puderam ser refeitas (peça apagada ou sem posição gravada)." : ""));
            if (err > 0) Msg(ed, $"{err} ficaram com ERRO nas verificações: rode HN_VERIFICAR para ver quais.");
            if (n > 0) Msg(ed, "A marcação de fábrica/obra dessas ligações voltou ao padrão.");
        });

        [CommandMethod("HN_TROCARPARAFUSO", CommandFlags.UsePickSet)]
        public void SwapBoltCmd() => Guard.Run("HN_TROCARPARAFUSO", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var nomes = Catalog.Bolts.Select(b => b.Name).ToList();
            var sr = ed.GetString(new PromptStringOptions("\nParafuso novo (ex.: A325 3/4\"; Enter lista os do catálogo): ") { AllowSpaces = true });
            if (sr.Status != PromptStatus.OK) return;
            string t = (sr.StringResult ?? "").Trim();
            var achados = nomes.Where(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)).ToList();
            if (achados.Count == 0 && t.Length > 0) achados = nomes.Where(x => x.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (achados.Count != 1)
            {
                Msg(ed, (t.Length == 0 ? "Parafusos do catálogo: " : achados.Count == 0 ? $"Não achei \"{t}\". Parafusos do catálogo: " : $"\"{t}\" serve para mais de um. Escreva o nome inteiro: ") + string.Join("; ", achados.Count > 1 ? achados : nomes));
                return;
            }
            string novo = achados[0];
            Refazer(doc, $"\nSelecione as peças cujas ligações passam a usar {novo} (Enter = todas): ",
                p => { if (string.IsNullOrEmpty(p["paraf"]) || p["paraf"] == novo) return false; p["paraf"] = novo; return true; }, out int n, out int err, out int pul, true);
            Msg(ed, $"{n} ligação(ões) passaram para {novo}; {pul} ficaram como estavam (já usavam esse parafuso, não têm parafuso ou não puderam ser refeitas).");
            if (err > 0) Msg(ed, $"{err} ligação(ões) NÃO foram trocadas: borda ou espaçamento não cabem com {novo}. Elas continuam com o parafuso de antes; para trocar, aumente a chapa em HN_EDITARLIGACAO.");
            if (n > 0) Msg(ed, "Bordas e espaçamentos foram conferidos de novo, sem erro. A resistência continua sendo conferida por você.");
        });

        // ------------------------------------------------------------------ MACROS
        [CommandMethod("HN_SECUNDARIAS")]
        public void SecondaryCmd() => Guard.Run("HN_SECUNDARIAS", () =>
        {
            var doc = Doc; var ed = doc.Editor; var db = doc.Database;
            var a = ConnCommands.PickGeo(doc, "\nClique a primeira viga de apoio: ", out _);
            if (a == null) return;
            var b = ConnCommands.PickGeo(doc, "\nClique a segunda viga de apoio (paralela à primeira): ", out _);
            if (b == null || b.Handle == a.Handle) return;
            var ir = ed.GetInteger(new PromptIntegerOptions("\nQuantas vigas secundárias entre os apoios: ") { AllowNone = true, LowerLimit = 1, UpperLimit = 200, DefaultValue = 3 });
            if (ir.Status == PromptStatus.Cancel) return;
            int n = ir.Status == PromptStatus.OK ? ir.Value : 3;
            List<ObjectId> ids;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ids = Macros29.SecondaryBeams(db, tr, a, b, Secondary.Fractions(n), Settings.BeamProfile, Settings.Material, "");
                tr.Commit();
            }
            if (ids.Count == 0) { Msg(ed, "As duas vigas precisam ser paralelas e ter um trecho em comum."); return; }
            Msg(ed, $"{ids.Count} viga(s) secundária(s) {Settings.BeamProfile} lançada(s), igualmente espaçadas, de eixo a eixo dos apoios e na cota do topo deles.");
            Msg(ed, "As pontas vão até o eixo do apoio: a ligação viga × viga (HN_LIGVIGAVIGA) encurta cada uma. Lance uma e use HN_PROPAGARLIGACAO.");
        });

        // ------------------------------------------------------------------ VISTAS
        [CommandMethod("HN_VISTAPECA", CommandFlags.UsePickSet)]
        public void PieceViewCmd() => Guard.Run("HN_VISTAPECA", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var geos = ConnCommands.SelectGeos(doc, "\nSelecione a peça (ou as peças) para ver de frente: ");
            if (geos.Count == 0) return;
            var g = geos[0];
            var kr = ed.GetKeywords(Ask.Options("Olhar a peça", "Lado Cima Ponta", "Lado"));
            if (kr.Status == PromptStatus.Cancel) return;
            string k = kr.Status == PromptStatus.OK ? kr.StringResult : "Lado";
            Vector3d dir = k == "Cima" ? g.Y : k == "Ponta" ? g.Z : g.X;
            DisplayCommands.SetView(dir, "Peça " + (string.IsNullOrWhiteSpace(g.Data.Mark) ? g.Profile.Name : g.Data.Mark) + " — " + k.ToLowerInvariant(), zoomAll: false);
            FinishCommands.ShowHandles(doc, geos.Select(x => x.Handle), 400);   // vista de ponta: a seção tem poucos centímetros
            if (k == "Ponta")
            {
                // de ponta, as peças vizinhas ficam na frente da seção (teste no ZWCAD, T-31): isola a seleção
                UI.PaletteHost.RunKeep("_.ISOLATEOBJECTS");
                Msg(ed, "Vista de ponta, com a peça isolada. Para voltar: botão direito › Mostrar tudo de novo (ou UNISOLATEOBJECTS); HN_PLANTA ou HN_ELEVACAO voltam às vistas da obra.");
                return;
            }
            Msg(ed, "Vista alinhada com a peça. HN_PLANTA ou HN_ELEVACAO voltam às vistas da obra.");
        });

        // ------------------------------------------------------------------ MARCAÇÃO e LISTAS
        [CommandMethod("HN_TABELAMARCAS")]
        public void MarkTableCmd() => Guard.Run("HN_TABELAMARCAS", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            int semMarca = snap.Members.Count(m => string.IsNullOrWhiteSpace(m.Data.Mark));
            var rows = MarkList.Build(snap.Members.Select(m => m.Data));
            Msg(ed, $"{rows.Count} marca(s) para {snap.Members.Count} peça(s), {MarkList.TotalKg(rows).ToString("0.0", Br)} kg.");
            if (semMarca > 0) Msg(ed, $"ATENÇÃO: {semMarca} peça(s) ainda sem marca gravada. A tabela mostra a marca que elas receberiam; rode HN_MARCAS para gravar.");
            FabCommands.SaveCsv(doc, "Tabela de marcação", "Tabela de marcacao", TokenList.Csv(rows, "MARCA;FUNCAO;PERFIL;MATERIAL;QTD;COMP;KG_UN;KG_TOTAL;PINTURA", "TABELA DE MARCAÇÃO", snap.Project.Info.Obra));
        });

        [CommandMethod("HN_LISTAPERSONALIZADA")]
        public void CustomListCmd() => Guard.Run("HN_LISTAPERSONALIZADA", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            Msg(ed, "Colunas disponíveis: " + string.Join(", ", TokenList.Tokens.Keys) + ".");
            var sr = ed.GetString(new PromptStringOptions($"\nColunas, na ordem, separadas por ponto e vírgula <{_colunas}>: ") { AllowSpaces = true });
            if (sr.Status != PromptStatus.OK) return;
            string spec = string.IsNullOrWhiteSpace(sr.StringResult) ? _colunas : sr.StringResult;
            var cols = TokenList.Parse(spec, out var ruins);
            if (ruins.Count > 0) Msg(ed, "Coluna(s) que não existem, deixadas de fora: " + string.Join(", ", ruins) + ".");
            if (cols.Count == 0) { Msg(ed, "Nenhuma coluna válida."); return; }
            _colunas = string.Join(";", cols);
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            FabCommands.SaveCsv(doc, "Lista personalizada", "Lista personalizada", TokenList.Csv(MarkList.Build(snap.Members.Select(m => m.Data)), _colunas, "LISTA DE PEÇAS", snap.Project.Info.Obra));
        });

        // ------------------------------------------------------------------ VISUALIZAÇÃO
        [CommandMethod("HN_FILTRAR")]
        public void FilterCmd() => Guard.Run("HN_FILTRAR", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var kr = ed.GetKeywords(Ask.Options("Filtrar peças por", "Perfil Material Marca Funcao", "Perfil"));
            if (kr.Status == PromptStatus.Cancel) return;
            string campo = kr.Status == PromptStatus.OK ? kr.StringResult : "Perfil";
            var sr = ed.GetString(new PromptStringOptions("\nTexto a procurar (parte do nome; W2* = começa com W2; *3/16\" = termina com): ") { AllowSpaces = true });
            if (sr.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(sr.StringResult)) return;
            var snap = ModelReader.Snapshot(doc.Database);
            var hs = ModelFilter.Handles(snap.Members, campo, sr.StringResult);
            if (hs.Count == 0) { Msg(ed, $"Nenhuma peça com {campo.ToLowerInvariant()} \"{sr.StringResult}\"."); return; }
            FinishCommands.ShowHandles(doc, hs);
            Msg(ed, $"{hs.Count} de {snap.Members.Count} peça(s) selecionada(s). Botão direito › HN METAL DET › Isolar a seleção mostra só elas.");
        });

        // ------------------------------------------------------------------ BIM
        [CommandMethod("HN_EXPORTARIFC")]
        public void IfcCmd() => Guard.Run("HN_EXPORTARIFC", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var snap = ModelReader.Snapshot(doc.Database);
            if (snap.Members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            using (var dlg = new System.Windows.Forms.SaveFileDialog { Title = "Exportar IFC", Filter = "IFC 2x3|*.ifc", FileName = Path.GetFileNameWithoutExtension(doc.Name) + ".ifc" })
            {
                try { dlg.InitialDirectory = Path.GetDirectoryName(doc.Name); } catch { }
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                string ifc = IfcWriter.Write(snap, Path.GetFileName(dlg.FileName), DateTime.Now, out int n, out int fora);
                try { File.WriteAllText(dlg.FileName, ifc, new ASCIIEncoding()); }
                catch (System.Exception ex) { Msg(ed, "Não consegui gravar o arquivo: " + ex.Message); return; }
                Msg(ed, $"IFC 2x3 gravado com {n} peça(s) (pilares, vigas e barras, com seção, marca e material): {dlg.FileName}");
                if (fora > 0) Msg(ed, $"{fora} peça(s) ficaram de fora porque o perfil não está no catálogo.");
                Msg(ed, "Chapas, parafusos e furos das ligações não vão para o IFC nesta versão.");
            }
        });

        // ------------------------------------------------------------------ AUDITORIA
        [CommandMethod("HN_RELATORIOAUDITORIA")]
        public void AuditReportCmd() => Guard.Run("HN_RELATORIOAUDITORIA", () =>
        {
            var doc = Doc; var ed = doc.Editor;
            var issues = AuditRunner.Run(doc.Database, out var members, out _);
            if (members.Count == 0) { Msg(ed, "Nenhuma peça no modelo."); return; }
            Msg(ed, $"Auditoria: {issues.Count(i => i.Severity == Severity.Erro && !i.Ignored)} erro(s), {issues.Count(i => i.Severity == Severity.Atencao && !i.Ignored)} atenção(ões), {issues.Count(i => i.Ignored)} ignorado(s).");
            FabCommands.SaveCsv(doc, "Relatório da auditoria", "Relatorio da auditoria", AuditReport.Csv(issues, ModelReader.Snapshot(doc.Database).Project.Info.Obra));
        });
    }
}
