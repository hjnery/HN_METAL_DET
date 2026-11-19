using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.ApplicationServices;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.PlottingServices;
using CadApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace HnMetal.Cad
{
    /// <summary>Configuração de plotagem lida de catalogo\plotagem.cfg.</summary>
    public class PlotConfig
    {
        public List<string> PdfDevices = new List<string>();
        public List<string> CtbList = new List<string> { "zwcad.ctb", "acad.ctb", "monochrome.ctb" };
        string _ctb;
        /// <summary>Primeira tabela de penas da lista que existe nesta instalação.</summary>
        public string Ctb
        {
            get
            {
                if (_ctb != null) return _ctb;
                try
                {
                    var have = PlotSettingsValidator.Current.GetPlotStyleSheetList().Cast<string>().ToList();
                    _ctb = CtbList.FirstOrDefault(c => have.Any(h => h.Equals(c, StringComparison.OrdinalIgnoreCase))) ?? have.FirstOrDefault(h => h.EndsWith(".ctb", StringComparison.OrdinalIgnoreCase)) ?? CtbList[0];
                }
                catch { _ctb = CtbList[0]; }
                return _ctb;
            }
        }
        public string Folder = "Pranchas";
        public string Views = "conceitual";      // oculto | conceitual | realista
        public bool OnePerSheet = true;          // padrão HN: um PDF por prancha
        public bool Combined = false;            // além disso, um PDF único com todas
        public bool DwgPerSheet = false;         // além do DWG geral, um DWG por prancha (só aquele layout)

        public static PlotConfig Load()
        {
            var c = new PlotConfig();
            try
            {
                string f = Path.Combine(Plugin.CatalogFolder, "plotagem.cfg");
                foreach (var raw in File.ReadAllLines(f))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim().ToLowerInvariant(), v = line.Substring(i + 1).Trim();
                    if (k == "pdf") c.PdfDevices = v.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                    else if (k == "ctb") c.CtbList = v.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                    else if (k == "pasta") c.Folder = v;
                    else if (k == "vistas") c.Views = v.ToLowerInvariant();
                    else if (k == "um_por_prancha") c.OnePerSheet = v != "0";
                    else if (k == "pdf_unico") c.Combined = v == "1";
                    else if (k == "dwg_por_prancha") c.DwgPerSheet = v == "1";
                    else if (k == "vistas2d") HnMetal.Core.Settings.Views2D = v != "0";
                    else if (k == "titulo") { if (double.TryParse(v.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double tt)) HnMetal.Core.DrawStd.SetTitle(tt); }
                    else if (k == "texto") { if (double.TryParse(v.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double th)) HnMetal.Core.DrawStd.SetText(th); }
                    else if (k == "ocultas") HnMetal.Core.Settings.HiddenLines2D = v != "0";
                    else if (k == "escalas_extra") HnMetal.Core.ScaleStd.Extra = v != "0";
                    else if (k == "vista_interrompida") HnMetal.Core.Settings.BreakLongViews = v != "0";
                    else if (k == "nivel_lado") Sheets.LevelSide = v.ToLowerInvariant();
                    else if (k == "hachura_aco") { if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double hs) && hs > 0) Sheets.SteelHatchScale = hs; }
                    else if (k == "hachura_concreto") { if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double hc) && hc > 0) Sheets.ConcreteHatchScale = hc; }
                }
            }
            catch (System.Exception exD) { Diag.Note(exD); }
            // ZWCAD usa .pc5 ("DWG to PDF.pc5"); mantemos os nomes do AutoCAD só como reserva
            foreach (var d in new[] { "DWG to PDF.pc5", "ZWCAD PDF(High Quality Print).pc5", "ZWCAD PDF(General Document).pc5", "DWG To PDF.pc3" })
                if (!c.PdfDevices.Any(x => x.Equals(d, StringComparison.OrdinalIgnoreCase))) c.PdfDevices.Add(d);
            return c;
        }

        /// <summary>Primeiro dispositivo PDF da lista que existe nesta instalação do ZWCAD.</summary>
        public string ResolveDevice(out bool found)
        {
            found = false;
            try
            {
                var have = PlotSettingsValidator.Current.GetPlotDeviceList().Cast<string>().ToList();
                foreach (var d in PdfDevices)
                {
                    var m = have.FirstOrDefault(h => string.Equals(h, d, StringComparison.OrdinalIgnoreCase));
                    if (m != null) { found = true; return m; }
                }
                // qualquer configuração .pc5/.pc3 de PDF (evita impressoras do Windows, que pedem o nome do arquivo)
                var any = have.FirstOrDefault(h => h.IndexOf("PDF", StringComparison.OrdinalIgnoreCase) >= 0 && (h.EndsWith(".pc5", StringComparison.OrdinalIgnoreCase) || h.EndsWith(".pc3", StringComparison.OrdinalIgnoreCase)))
                          ?? have.FirstOrDefault(h => h.IndexOf("PDF", StringComparison.OrdinalIgnoreCase) >= 0);
                if (any != null) { found = true; return any; }
            }
            catch (System.Exception exD) { Diag.Note(exD); }
            return PdfDevices[0];
        }
    }

    /// <summary>
    /// Plota todas as pranchas do HN METAL DET num PDF único (uma página por prancha) e grava a cópia DWG
    /// com os layouts prontos na pasta "Pranchas" ao lado do desenho.
    /// </summary>
    public static class Plotter
    {
        public static List<string> AvailableDevices()
        {
            try { return PlotSettingsValidator.Current.GetPlotDeviceList().Cast<string>().ToList(); } catch { return new List<string>(); }
        }

        public static List<string> SheetLayouts(Database db, string prefix)
        {
            var list = new List<Tuple<int, string>>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                {
                    if (!Sheets.IsSheetLayout(e.Key)) continue;
                    var lay = (Layout)tr.GetObject(e.Value, OpenMode.ForRead);
                    list.Add(Tuple.Create(lay.TabOrder, e.Key));
                }
                tr.Commit();
            }
            return list.OrderBy(t => t.Item1).Select(t => t.Item2).ToList();
        }

        public static string OutputFolder(Document doc, PlotConfig cfg)
        {
            string dwg = doc.Database.Filename;
            string baseDir = string.IsNullOrEmpty(dwg) || !Path.IsPathRooted(dwg) ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : Path.GetDirectoryName(dwg);
            string dir = Path.Combine(baseDir, cfg.Folder);
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string Safe(string s) => new string((s ?? "").Where(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0).ToArray()).Trim();

        public static string PdfName(TitleBlock cb, string obra)
        {
            string o = Safe(obra);
            return Safe(cb.Prefixo) + (o.Length > 0 ? " - " + o : "") + " - Pranchas " + Safe(cb.Revisao) + ".pdf";
        }

        /// <summary>Plota as pranchas num PDF de várias páginas. Retorna o caminho ou lança exceção.</summary>
        public static string PlotPdf(Document doc, List<string> layouts, string pdfPath, List<string> log)
        {
            var db = doc.Database;
            if (layouts.Count == 0) throw new InvalidOperationException("Nenhuma prancha HN encontrada. Gere as pranchas antes.");
            if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                throw new InvalidOperationException("Já existe uma plotagem em andamento. Aguarde terminar.");
            object bg = CadApp.GetSystemVariable("BACKGROUNDPLOT");
            CadApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
            string current = LayoutManager.Current.CurrentLayout;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                using (var pe = PlotFactory.CreatePublishEngine())
                using (var dlg = new PlotProgressDialog(false, layouts.Count, true))
                {
                    dlg.set_PlotMsgString(PlotMessageIndex.DialogTitle, "HN METAL DET — plotando pranchas");
                    dlg.set_PlotMsgString(PlotMessageIndex.CancelJobButtonMessage, "Cancelar");
                    dlg.set_PlotMsgString(PlotMessageIndex.CancelSheetButtonMessage, "Cancelar folha");
                    dlg.set_PlotMsgString(PlotMessageIndex.SheetSetProgressCaption, "Pranchas");
                    dlg.set_PlotMsgString(PlotMessageIndex.SheetProgressCaption, "Folha");
                    dlg.LowerPlotProgressRange = 0; dlg.UpperPlotProgressRange = 100; dlg.PlotProgressPos = 0;
                    dlg.OnBeginPlot(); dlg.IsVisible = true;
                    pe.BeginPlot(dlg, null);
                    var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                    int n = 0;
                    foreach (var name in layouts)
                    {
                        n++;
                        var lay = (Layout)tr.GetObject(dict.GetAt(name), OpenMode.ForRead);
                        LayoutManager.Current.CurrentLayout = name;
                        var pi = new PlotInfo { Layout = lay.ObjectId };
                        var ps = new PlotSettings(lay.ModelType);
                        ps.CopyFrom(lay);
                        pi.OverrideSettings = ps;
                        var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                        piv.Validate(pi);
                        if (n == 1) pe.BeginDocument(pi, doc.Name, null, 1, true, pdfPath);
                        dlg.StatusMsgString = $"Prancha {n} de {layouts.Count}: {name}";
                        dlg.OnBeginSheet();
                        dlg.LowerSheetProgressRange = 0; dlg.UpperSheetProgressRange = 100; dlg.SheetProgressPos = 0;
                        var ppi = new PlotPageInfo();
                        pe.BeginPage(ppi, pi, n == layouts.Count, null);
                        pe.BeginGenerateGraphics(null);
                        dlg.SheetProgressPos = 50;
                        pe.EndGenerateGraphics(null);
                        pe.EndPage(null);
                        dlg.SheetProgressPos = 100;
                        dlg.OnEndSheet();
                        log.Add("✓ " + name);
                        if (dlg.IsPlotCancelled) { log.Add("Plotagem cancelada pelo usuário."); break; }
                    }
                    pe.EndDocument(null);
                    dlg.PlotProgressPos = 100;
                    dlg.OnEndPlot();
                    pe.EndPlot(null);
                    tr.Commit();
                }
            }
            finally
            {
                try { CadApp.SetSystemVariable("BACKGROUNDPLOT", bg); } catch (System.Exception exD) { Diag.Note(exD); }
                try { LayoutManager.Current.CurrentLayout = current; } catch (System.Exception exD) { Diag.Note(exD); }
            }
            return pdfPath;
        }

        /// <summary>Um PDF por prancha, com o nome do layout (padrão HN: "01 - ESTMET - TÍTULO - R00.pdf").</summary>
        public static List<string> PlotEach(Document doc, List<string> layouts, string dir, List<string> log)
        {
            var done = new List<string>();
            foreach (var name in layouts)
            {
                string f = Path.Combine(dir, Safe(name) + ".pdf");
                try
                {
                    if (File.Exists(f)) File.Delete(f);
                    PlotPdf(doc, new List<string> { name }, f, log);
                    if (File.Exists(f)) done.Add(f);
                    else log.Add("✗ " + name + ": o ZWCAD não gerou o arquivo (confira a impressora PDF em catalogo\\plotagem.cfg).");
                }
                catch (Exception ex) { log.Add("✗ " + name + ": " + ex.Message); }
            }
            return done;
        }

        /// <summary>Plano B: uma prancha por vez com o comando -PLOT (quando o motor de publicação falha).</summary>
        public static void PlotEachWithCommand(Document doc, List<string> layouts, string dir)
        {
            foreach (var name in layouts)
            {
                string f = Path.Combine(dir, Safe(name) + ".pdf").Replace("\\", "/");
                // -PLOT: detalhado? N · layout · configuração de página (atual) · dispositivo (atual) · gravar em arquivo S · nome · salvar alterações N · plotar S
                doc.SendStringToExecute($"_.-PLOT _N \"{name}\" \"\" \"\" _Y \"{f}\" _N _Y ", true, false, false);
            }
        }

        /// <summary>
        /// Um DWG por prancha ("01 - ESTMET - TÍTULO - R00.dwg"): cópia do arquivo salvo, aberta em segundo plano,
        /// onde ficam só o layout daquela prancha e o modelo 3D que as janelas mostram.
        /// </summary>
        public static int ExportSheetDwgs(Document doc, List<string> layouts, string dir, List<string> log)
        {
            string src = doc.Database.Filename;
            if (string.IsNullOrEmpty(src) || !File.Exists(src)) { log.Add("DWG por prancha: salve o desenho antes."); return 0; }
            int n = 0;
            foreach (var name in layouts)
            {
                string dst = Path.Combine(dir, Safe(name) + ".dwg");
                Database prev = HostApplicationServices.WorkingDatabase;
                try
                {
                    using (var side = new Database(false, true))
                    {
                        side.ReadDwgFile(src, FileOpenMode.OpenForReadAndAllShare, true, "");
                        side.CloseInput(true);
                        HostApplicationServices.WorkingDatabase = side;
                        var others = new List<string>();
                        using (var tr = side.TransactionManager.StartTransaction())
                        {
                            var dict = (DBDictionary)tr.GetObject(side.LayoutDictionaryId, OpenMode.ForRead);
                            foreach (DBDictionaryEntry e in dict)
                                if (!e.Key.Equals("Model", StringComparison.OrdinalIgnoreCase) && e.Key != name) others.Add(e.Key);
                            tr.Commit();
                        }
                        var lm = LayoutManager.Current;
                        try { lm.CurrentLayout = name; } catch (System.Exception exD) { Diag.Note(exD); }
                        foreach (var o in others) { try { lm.DeleteLayout(o); } catch (System.Exception exD) { Diag.Note(exD); } }
                        HostApplicationServices.WorkingDatabase = prev;
                        side.SaveAs(dst, DwgVersion.Current);
                        n++;
                    }
                }
                catch (Exception ex) { log.Add("✗ DWG " + name + ": " + ex.Message); }
                finally { HostApplicationServices.WorkingDatabase = prev; }
            }
            if (n > 0) log.Add($"{n} DWG(s) por prancha.");
            return n;
        }

        /// <summary>Desenho tem alterações não salvas?</summary>
        public static bool IsModified() => Convert.ToInt32(CadApp.GetSystemVariable("DBMOD")) != 0;

        /// <summary>Cópia do DWG salvo (modelo 3D + layouts das pranchas) na pasta de saída.</summary>
        public static string CopyDwg(Document doc, string dir, string fileName, List<string> log)
        {
            string src = doc.Database.Filename;
            if (string.IsNullOrEmpty(src) || !File.Exists(src))
                throw new InvalidOperationException("Salve o desenho antes de plotar (o DWG das pranchas é uma cópia do arquivo salvo).");
            string dst = Path.Combine(dir, fileName);
            File.Copy(src, dst, true);
            log.Add("DWG: " + dst);
            return dst;
        }
    }
}
