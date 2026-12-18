using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Gera as pranchas: um layout por prancha (NBR 16752), com moldura, carimbo HN preenchido,
    /// notas gerais, quadro de revisões e viewports em escala olhando o modelo 3D (model space).
    /// Eixos, níveis e cotas são desenhados na folha, já na escala de cada vista.
    /// </summary>
    public static class Sheets
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        public const string LyMoldura = "HN_FOLHA_MOLDURA", LyFina = "HN_FOLHA_FINA", LyTexto = "HN_FOLHA_TEXTO", LyTitulo = "HN_FOLHA_TITULO",
                            LyCotas = "HN_COTAS", LyVp = "HN_FOLHA_VIEWPORT", LyEixos = "HN_FOLHA_EIXOS", LyFaixa = "HN_FOLHA_FAIXA";
        public const string Tag = "FOLHA";

        public static void EnsureLayers(Database db, Transaction tr)
        {
            DwgStore.EnsureLayer(db, tr, LyMoldura, 7, null, LineWeight.LineWeight050);
            DwgStore.EnsureLayer(db, tr, LyFina, 7, null, LineWeight.LineWeight018);
            DwgStore.EnsureLayer(db, tr, LyTexto, 7, null, LineWeight.LineWeight025);
            DwgStore.EnsureLayer(db, tr, LyTitulo, 7, null, LineWeight.LineWeight035);
            DwgStore.EnsureLayer(db, tr, LyCotas, 1, null, LineWeight.LineWeight018);       // cotas em vermelho (padrão HN)
            var fx = DwgStore.EnsureLayer(db, tr, LyFaixa, 9, null, LineWeight.LineWeight000);
            try { ((LayerTableRecord)tr.GetObject(fx, OpenMode.ForWrite)).Color = ZwSoft.ZwCAD.Colors.Color.FromRgb(200, 200, 202); } catch (System.Exception exD) { Diag.Note(exD); }
            DwgStore.EnsureLayer(db, tr, LyEixos, 8, "CENTER", LineWeight.LineWeight013);
            var vpId = DwgStore.EnsureLayer(db, tr, LyVp, 8, null, LineWeight.LineWeight013);
            var vpl = (LayerTableRecord)tr.GetObject(vpId, OpenMode.ForWrite);
            vpl.IsPlottable = false;   // contorno das janelas não sai na plotagem
        }

        // Padrão de desenho técnico (NBR 8402 / NBR 10126): textos de cota e chamadas com 3,5 mm, títulos 5 mm,
        // notas 2,5 mm; letra Arial (fator 0,9) como no carimbo das pranchas HN.
        static double TxCota => DrawStd.TxCota; static double TxChamada => DrawStd.TxChamada; static double TxTitulo => DrawStd.TxTitulo;
        static double TxEscala => DrawStd.TxEscala; static double TxNota => DrawStd.TxNota; static double DimStep => DrawStd.DimStep;
        const double DimExtGap = DrawStd.DimExtGap, DimExtOver = DrawStd.DimExtOver, DimTick = DrawStd.DimTick, DimTxtGap = DrawStd.DimTxtGap;

        static ObjectId TextStyle(Database db, Transaction tr)
        {
            var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            TextStyleTableRecord r;
            if (tst.Has("HN_TEXTO")) r = (TextStyleTableRecord)tr.GetObject(tst["HN_TEXTO"], OpenMode.ForWrite);
            else
            {
                tst.UpgradeOpen();
                r = new TextStyleTableRecord { Name = "HN_TEXTO" };
                tst.Add(r);
                tr.AddNewlyCreatedDBObject(r, true);
            }
            // Arial, como nas pranchas HN (carimbo do DWG base); a altura é sempre a do texto (estilo com altura 0)
            try { r.FileName = "arial.ttf"; r.XScale = DrawStd.TxFator; r.TextSize = 0; } catch (System.Exception exD) { Diag.Note(exD); }
            return r.ObjectId;
        }

        static ObjectId DimStyle(Database db, Transaction tr, ObjectId textStyle)
        {
            var dst = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            DimStyleTableRecord d;
            bool isNew = !dst.Has("HN_COTA");
            if (!isNew) d = (DimStyleTableRecord)tr.GetObject(dst["HN_COTA"], OpenMode.ForWrite);
            else { dst.UpgradeOpen(); d = new DimStyleTableRecord { Name = "HN_COTA" }; }
            // NBR 10126: afastamento da linha de chamada 1,5 mm, prolongamento 2 mm, traço oblíquo 2,5 mm,
            // texto 3,5 mm a 1 mm acima da linha, linhas sucessivas a cada 7 mm; cotas pequenas com texto por fora.
            d.Dimtxt = TxCota; d.Dimasz = DimTick; d.Dimtsz = DimTick; d.Dimexo = DimExtGap; d.Dimexe = DimExtOver; d.Dimgap = DimTxtGap;
            d.Dimdec = 0; d.Dimtad = 1; d.Dimtih = false; d.Dimtoh = false; d.Dimdli = DimStep; d.Dimtix = false; d.Dimtofl = true;
            try { d.Dimatfit = 2; d.Dimtmove = 1; } catch (System.Exception exD) { Diag.Note(exD); }
            d.Dimtxsty = textStyle; d.Dimclrd = Color(256); d.Dimclre = Color(256); d.Dimclrt = Color(7);
            if (isNew) { dst.Add(d); tr.AddNewlyCreatedDBObject(d, true); }
            return d.ObjectId;
        }

        static ZwSoft.ZwCAD.Colors.Color Color(short aci) => ZwSoft.ZwCAD.Colors.Color.FromColorIndex(ZwSoft.ZwCAD.Colors.ColorMethod.ByAci, aci);

        // =====================================================================

        public static List<string> Generate(Database db, SheetSet set, string pdfDevice, string ctb, string viewStyle = "conceitual")
        {
            ViewStyle = string.IsNullOrEmpty(viewStyle) ? "conceitual" : viewStyle;
            var log = new List<string>();
            var lm = LayoutManager.Current;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                EnsureLayers(db, tr);
                DwgStore.EnsureRegApp(db, tr);
                tr.Commit();
            }
            ResetCache();
            Clear2D(db);
            // apaga as pranchas geradas antes (mesmo prefixo)
            var old = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                    if (IsSheetLayout(e.Key)) old.Add(e.Key);
                tr.Commit();
            }
            foreach (var n in old) { try { lm.DeleteLayout(n); } catch (System.Exception exD) { Diag.Note(exD); } }

            foreach (var page in set.Pages)
            {
                string name = LayoutName(set.Carimbo, page);
                try
                {
                    ObjectId layId = lm.CreateLayout(name);
                    lm.CurrentLayout = name;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var lay = (Layout)tr.GetObject(layId, OpenMode.ForWrite);
                        Vector2d off = ConfigurePlot(lay, page, pdfDevice, ctb, log);
                        var ps = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);
                        // remove a janela automática que o CAD cria
                        foreach (ObjectId id in ps)
                        {
                            var vp = tr.GetObject(id, OpenMode.ForRead) as Viewport;
                            if (vp != null && vp.Number != 1) { vp.UpgradeOpen(); vp.Erase(); }
                        }
                        var ctx = new Ctx { Db = db, Tr = tr, Ps = ps, Off = off, Txt = TextStyle(db, tr), Big = page.Format == "A0" || page.Format == "A1" };
                        ctx.Dim = DimStyle(db, tr, ctx.Txt);
                        DrawFrame(ctx, page, set);
                        foreach (var v in page.Views) DrawView(ctx, v, set);
                        if (page.Bom) DrawBom(ctx, page, set);
                        tr.Commit();
                    }
                    log.Add("✓ " + name);
                }
                catch (Exception ex) { log.Add("✗ " + name + ": " + ex.Message); }
            }
            try { lm.CurrentLayout = set.Pages.Count > 0 ? LayoutName(set.Carimbo, set.Pages[0]) : "Model"; } catch (System.Exception exD) { Diag.Note(exD); }
            return log;
        }

        /// <summary>Nome do layout no padrão HN: "01 - ESTMET - TÍTULO - R00" (sem caracteres proibidos).</summary>
        public static string LayoutName(TitleBlock cb, SheetPage page)
        {
            string name = cb.SheetName(page.Number, page.Title);
            name = new string(name.Where(ch => "<>/\\\":;?*|=,`".IndexOf(ch) < 0).ToArray()).Replace("  ", " ").Trim();
            return name.Length > 200 ? name.Substring(0, 200) : name;
        }

        /// <summary>Layout gerado pelo HN METAL DET: começa com dois dígitos, " - " e termina com " - Rnn".</summary>
        public static bool IsSheetLayout(string name) =>
            System.Text.RegularExpressions.Regex.IsMatch(name ?? "", @"^\d{2,3} - .+ - R\d+$");

        class Ctx
        {
            public Database Db; public Transaction Tr; public BlockTableRecord Ps; public Vector2d Off;
            public ObjectId Txt, Dim;
            public bool Big;
            public List<Entity> Capture;      // anotações criadas no Model (para levar à escala depois)
            public bool Standalone;           // desenho avulso (HN_DESENHO): tudo no Model, com título, sem viewport, em camadas HND_*
            public DimTexts DimOcc;           // textos de cota já colocados (para as cotas pequenas não se cobrirem)
        }

        /// <summary>
        /// Garante impressora PDF e tabela de penas em todas as pranchas (ex.: pranchas geradas com outro nome de PC5).
        /// O tamanho do papel é lido do retângulo de corte desenhado na prancha.
        /// </summary>
        public static int Reconfigure(Database db, string device, string ctb, List<string> log)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                {
                    if (!IsSheetLayout(e.Key)) continue;
                    var lay = (Layout)tr.GetObject(e.Value, OpenMode.ForWrite);
                    if (string.Equals(lay.PlotConfigurationName, device, StringComparison.OrdinalIgnoreCase) && string.Equals(lay.CurrentStyleSheet, ctb, StringComparison.OrdinalIgnoreCase)) continue;
                    double W = 841, H = 594;
                    var ps = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                    double best = 0;
                    foreach (ObjectId id in ps)
                    {
                        var pl = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                        if (pl == null || !pl.Closed || pl.Layer != LyFina) continue;
                        try { var ex = pl.GeometricExtents; double a = (ex.MaxPoint.X - ex.MinPoint.X) * (ex.MaxPoint.Y - ex.MinPoint.Y); if (a > best) { best = a; W = ex.MaxPoint.X - ex.MinPoint.X; H = ex.MaxPoint.Y - ex.MinPoint.Y; } } catch (System.Exception exD) { Diag.Note(exD); }
                    }
                    string fmt = SheetFormats.Names.FirstOrDefault(f => { SheetFormats.Size(f, out double w, out double h); return Math.Abs(w - W) < 5 && Math.Abs(h - H) < 5; }) ?? "A1";
                    ConfigurePlot(lay, new SheetPage { W = Math.Round(W), H = Math.Round(H), Format = fmt }, device, ctb, log);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        /// <summary>Configura a plotagem do layout e devolve o deslocamento do canto do papel na folha.</summary>
        static Vector2d ConfigurePlot(Layout lay, SheetPage page, string device, string ctb, List<string> log)
        {
            var psv = PlotSettingsValidator.Current;
            var off = new Vector2d(0, 0);
            try
            {
                psv.SetPlotConfigurationName(lay, device, null);
                psv.RefreshLists(lay);
                string best = null; bool rotate = false;
                foreach (string media in psv.GetCanonicalMediaNameList(lay))
                {
                    psv.SetCanonicalMediaName(lay, media);
                    var sz = lay.PlotPaperSize;
                    if (Math.Abs(sz.X - page.W) < 3 && Math.Abs(sz.Y - page.H) < 3) { best = media; rotate = false; break; }
                    if (best == null && Math.Abs(sz.X - page.H) < 3 && Math.Abs(sz.Y - page.W) < 3) { best = media; rotate = true; }
                }
                if (best == null) { log.Add($"  ! {device}: não achei papel {page.Format}; ajuste em catalogo\\plotagem.cfg."); best = psv.GetCanonicalMediaNameList(lay)[0]; }
                psv.SetCanonicalMediaName(lay, best);
                psv.SetPlotPaperUnits(lay, PlotPaperUnit.Millimeters);
                psv.SetPlotRotation(lay, rotate ? PlotRotation.Degrees090 : PlotRotation.Degrees000);
                psv.SetPlotType(lay, ZwSoft.ZwCAD.DatabaseServices.PlotType.Layout);
                psv.SetUseStandardScale(lay, true);
                psv.SetStdScaleType(lay, StdScaleType.StdScale1To1);
                psv.SetPlotCentered(lay, false);
                psv.SetPlotOrigin(lay, new Point2d(0, 0));
                try { psv.SetCurrentStyleSheet(lay, ctb); } catch { log.Add($"  ! tabela de penas {ctb} não encontrada."); }
                lay.PlotPlotStyles = true;
                lay.PrintLineweights = true;
                var m = lay.PlotPaperMargins;
                off = rotate ? new Vector2d(-m.MinPoint.Y, -m.MinPoint.X) : new Vector2d(-m.MinPoint.X, -m.MinPoint.Y);
            }
            catch (Exception ex) { log.Add("  ! plotagem não configurada: " + ex.Message); }
            return off;
        }

        // ------------------------------------------------ primitivas

        static Point3d P(Ctx c, double x, double y) => new Point3d(x + c.Off.X, y + c.Off.Y, 0);

        static void Add(Ctx c, Entity e, string layer)
        {
            e.SetDatabaseDefaults(c.Db);
            if (c.Standalone && layer.StartsWith("HN2D_")) layer = StdLayer(c, layer);
            e.Layer = layer;
            c.Ps.AppendEntity(e);
            c.Tr.AddNewlyCreatedDBObject(e, true);
            c.Capture?.Add(e);
        }

        static void Line(Ctx c, double x1, double y1, double x2, double y2, string layer = LyFina) =>
            Add(c, new Line(P(c, x1, y1), P(c, x2, y2)), layer);

        static void Rect(Ctx c, double x0, double y0, double x1, double y1, string layer = LyFina)
        {
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(x0 + c.Off.X, y0 + c.Off.Y), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(x1 + c.Off.X, y0 + c.Off.Y), 0, 0, 0);
            pl.AddVertexAt(2, new Point2d(x1 + c.Off.X, y1 + c.Off.Y), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(x0 + c.Off.X, y1 + c.Off.Y), 0, 0, 0);
            pl.Closed = true;
            Add(c, pl, layer);
        }

        /// <summary>Texto; align: 0 esquerda, 1 centro, 2 direita.</summary>
        static void Text(Ctx c, string s, double x, double y, double h, int align = 0, string layer = LyTexto, string tag = null)
        {
            if (string.IsNullOrEmpty(s)) return;
            var t = new DBText { TextString = s, Height = h, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Position = P(c, x, y) };
            if (align > 0)
            {
                t.HorizontalMode = align == 1 ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextRight;
                t.AlignmentPoint = P(c, x, y);
            }
            Add(c, t, layer);
            if (align > 0) { try { t.AdjustAlignment(c.Db); } catch (System.Exception exD) { Diag.Note(exD); } }
            if (tag != null) DwgStore.Tag(t, Tag + ":" + tag);
        }

        static List<string> Wrap(string s, int max)
        {
            var lines = new List<string>(); var cur = "";
            foreach (var w in s.Split(' '))
            {
                if ((cur + " " + w).Trim().Length > max) { lines.Add(cur.Trim()); cur = w; }
                else cur += " " + w;
            }
            if (cur.Trim().Length > 0) lines.Add(cur.Trim());
            return lines;
        }

        // ------------------------------------------------ moldura, carimbo, notas, revisões

        static void DrawFrame(Ctx c, SheetPage page, SheetSet set)
        {
            double W = page.W, H = page.H, m = SheetFormats.Margin(page.Format), ml = SheetFormats.MarginLeft;
            var cb = set.Carimbo;
            Rect(c, 0, 0, W, H, LyFina);                    // limite do papel (corte)
            Rect(c, ml, m, W - m, H - m, LyMoldura);        // moldura
            Text(c, $"{page.Format}—{W:0}x{H:0}", ml + 1, m + 1.2, 1.8, 0, LyFina);
            // marcas de furação para encadernação (padrão HN)
            foreach (double fy in new[] { H * 0.5 - 40, H * 0.5 + 40 })
                Add(c, new Circle(P(c, ml / 2, fy), Vector3d.ZAxis, 2.5), LyFina);
            // direitos autorais: texto vertical fora da moldura, à direita
            var cr = new DBText { TextString = cb.Direitos, Height = 1.8, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Rotation = Math.PI / 2, Position = P(c, W - m + 3.6, m + 2) };
            Add(c, cr, LyFina);

            // ---- carimbo HN (175 × 161,5): faixa cinza "PROJETO ESTRUTURAL" + blocos
            double x1 = W - m, x0 = x1 - 175, y0 = m, ch = SheetFormats.CarimboH(page.Format), yT = y0 + ch;
            double k = ch / 161.5;                           // A3 usa o mesmo desenho, um pouco mais baixo
            double band = 13.6, xb = x0 + band;
            var hatchBand = new Solid(P(c, x0, y0), P(c, xb, y0), P(c, x0, yT), P(c, xb, yT));
            Add(c, hatchBand, LyFaixa);
            Rect(c, x0, y0, x1, yT, LyMoldura);
            Line(c, xb, y0, xb, yT, LyMoldura);
            var disc = new DBText { TextString = cb.Disciplina, Height = 6.2 * Math.Min(1, k * 1.05), TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Rotation = Math.PI / 2 };
            disc.HorizontalMode = TextHorizontalMode.TextCenter; disc.VerticalMode = TextVerticalMode.TextVerticalMid;
            disc.Position = disc.AlignmentPoint = P(c, x0 + band / 2, y0 + ch * 0.62);
            Add(c, disc, LyTitulo);
            try { disc.AdjustAlignment(c.Db); } catch (System.Exception exD) { Diag.Note(exD); }

            double y = yT;
            double hRev = 12.9 * k, hLogo = 48.4 * k, hTit = 26 * k, hRow = 10 * k, hProj = 34.2 * k, hBot = 9.8 * k;
            // revisão
            Line(c, xb, y - hRev, x1, y - hRev);
            Text(c, "REVISÃO:", xb + 80, y - hRev / 2 - 1.6, 3.2 * Math.Min(1, k * 1.05), 0, LyTexto);
            Text(c, cb.Revisao, xb + 126, y - hRev / 2 - 1.6, 3.2 * Math.Min(1, k * 1.05), 0, LyTexto, "rev");
            y -= hRev;
            // logo
            Line(c, xb, y - hLogo, x1, y - hLogo);
            Line(c, xb + 57.2, y, xb + 57.2, y - hLogo);
            if (!PlaceLogoVector(c, xb + 4, y - hLogo + 3.5 * k, 50 * Math.Min(1, k * 1.08), hLogo - 7 * k) && !PlaceLogo(c, xb + 3, y - hLogo + 3, hLogo - 6))
                Text(c, "HENRIQUE NERY", xb + 4, y - hLogo / 2, 4.5, 0, LyTitulo);
            y -= hLogo;
            // título
            Line(c, xb, y - hTit, x1, y - hTit);
            Text(c, "TÍTULO:", xb + 8, y - 4, 1.9, 0, LyFina);
            Text(c, "• " + cb.Assunto + ": " + page.Title, xb + (175 - band) / 2, y - hTit / 2 - 1.2, page.Title.Length > 34 ? 2.6 : 3.2, 1, LyTexto, "conteudo");
            y -= hTit;
            void RowCell(string label, string value, string tag)
            {
                Line(c, xb, y - hRow, x1, y - hRow);
                Text(c, label, xb + 8, y - hRow / 2 + 0.6, 1.9, 0, LyFina);
                Text(c, value, xb + 31, y - hRow / 2 - 1.3, value.Length > 34 ? 2.6 : 3.2, 0, LyTexto, tag);
                y -= hRow;
            }
            RowCell("OBRA:", cb.Obra, "obra");
            RowCell("ENDEREÇO:", cb.Local, "local");
            RowCell("PROPRIETÁRIO:", cb.Cliente, "cliente");
            // projeto + assinatura + prancha
            double xPr = x1 - 49;
            Line(c, xPr, y, xPr, y0);
            Text(c, "PROJETO:", xb + 1.5, y - 3, 1.9, 0, LyFina);
            Text(c, cb.Projeto, xb + 1.5, y - 8.5, 3.2, 0, LyTexto, "projeto");
            double ySig = y - hProj + 12 * k;
            Line(c, xb + 52, ySig, xPr - 3, ySig);
            double xc = (xb + 52 + xPr - 3) / 2;
            Text(c, cb.Responsavel, xc, ySig - 3.2, 2.2, 1, LyTexto, "resp");
            Text(c, cb.Titulo, xc, ySig - 6.2, 1.7, 1, LyFina);
            Text(c, cb.Crea, xc, ySig - 9.0, 1.7, 1, LyFina, "crea");
            Text(c, "PRANCHA:", xPr + 1.5, y - 3, 1.9, 0, LyFina);
            Text(c, page.Number, xPr + 24.5, y0 + hBot / 2 + 4, 14 * Math.Min(1, k * 1.05), 1, LyTitulo, "numero");
            y -= hProj;
            Line(c, xb, y, xPr, y);
            double c1 = xb + 40.4, c2 = c1 + 35.6;
            Line(c, c1, y, c1, y0); Line(c, c2, y, c2, y0);
            Text(c, "DESENHO:", xb + 4, y - 2.6, 1.7, 0, LyFina);
            Text(c, cb.Desenho, xb + 8, y - hBot + 1.6, 2.4, 0, LyTexto);
            Text(c, "DATA:", c1 + 1.5, y - 2.6, 1.7, 0, LyFina);
            Text(c, cb.Data, c1 + 14, y - hBot + 1.6, 2.4, 0, LyTexto, "data");
            Text(c, "ESCALA:", c2 + 1.5, y - 2.6, 1.7, 0, LyFina);
            string esc = page.Views.Select(v => v.Scale).Distinct().Count() == 1 && page.Views.Count > 0 ? "1/" + page.Views[0].Scale.ToString("0", Br) : "INDICADA";
            Text(c, esc, c2 + 17, y - hBot + 1.6, 2.4, 0, LyTexto, "escala");

            // ---- legenda (cores, hachuras, linhas e símbolos) logo acima do carimbo, e notas acima dela
            double legTop = DrawLegend(c, x0 + 2, x1 - 2, yT + 4, page.Format == "A3");
            // quadro de peças das vistas da prancha (pranchas de peças)
            var pieceRows = page.Views.Where(v => v.PieceTable != null).SelectMany(v => v.PieceTable).ToList();
            double ptTop = pieceRows.Count > 0 ? DrawPieceTable(c, pieceRows, x0 + 2, x1 - 2, legTop + 5, H - m - 40) : legTop;
            // notas: letra 2,5 mm (reduz até 2,0 mm só se não couberem); nada passa da moldura
            double yTopN = H - m - 4, yBotN = ptTop + 5;
            double thN = page.Format == "A3" ? 2.0 : TxNota;
            while (thN > 1.8 && DrawNotes(c, set.Notes, x0 + 2, x1 - 2, yBotN, yTopN, thN, true) < yBotN) thN -= 0.25;
            DrawNotes(c, set.Notes, x0 + 2, x1 - 2, yBotN, yTopN, thN, false);
        }

        /// <summary>Quadro de peças (marca, qtd., descrição, comprimento, peso unit. e total) logo acima da legenda. Devolve o topo.</summary>
        static double DrawPieceTable(Ctx c, List<string[]> rows, double x0, double x1, double yBottom, double yMax)
        {
            double th = TxNota, rh = th * 2.2, w = x1 - x0;
            double[] cols = { 0, 0.13, 0.21, 0.66, 0.78, 0.89, 1.0 };
            string[] hdr = { "MARCA", "QTD.", "DESCRIÇÃO", "COMPR.", "P. UNIT.", "P. TOTAL" };
            int maxRows = Math.Max(1, (int)((yMax - yBottom - rh * 2 - 8) / rh));
            var shown = rows.Take(maxRows).ToList();
            double total = rows.Sum(r => double.TryParse(r[5], NumberStyles.Any, Br, out double kg) ? kg : 0);
            double top = yBottom + rh * (shown.Count + 2) + 6;
            double y = top;
            Text(c, "QUADRO DE PEÇAS", x0, y - th * 1.3, th * 1.4, 0, LyTitulo);
            y -= th * 1.3 + 3;
            double maxDescW = w * (cols[3] - cols[2]) - 2;
            void Row(string[] vals, bool header)
            {
                Rect(c, x0, y - rh, x1, y);
                for (int i = 0; i < vals.Length && i < 6; i++)
                {
                    if (i > 0) Line(c, x0 + w * cols[i], y - rh, x0 + w * cols[i], y);
                    string tx = vals[i] ?? "";
                    if (i == 2) tx = DrawStd.FitW(tx, th * 0.9, maxDescW);
                    bool num = i == 1 || i >= 3;
                    if (num && !header) Text(c, tx, x0 + w * cols[i + 1] - 1, y - rh + (rh - th * 0.9) / 2, th * 0.9, 2, LyTexto);
                    else Text(c, tx, x0 + w * cols[i] + 1, y - rh + (rh - th * 0.9) / 2, th * 0.9, 0, header ? LyTitulo : LyTexto);
                }
                y -= rh;
            }
            Row(hdr, true);
            foreach (var r in shown) Row(r, false);
            Rect(c, x0, y - rh, x1, y);
            Text(c, rows.Count > shown.Count ? $"(+{rows.Count - shown.Count} itens na lista de material)" : "PESO TOTAL (kg)", x0 + 1, y - rh + (rh - th * 0.9) / 2, th * 0.9, 0, LyTitulo);
            Text(c, total.ToString("N1", Br), x1 - 1, y - rh + (rh - th * 0.9) / 2, th * 0.9, 2, LyTitulo);
            return top;
        }

        /// <summary>
        /// Legenda da prancha: amostras das cores das famílias, hachuras (aço cortado, concreto), aresta oculta,
        /// símbolo de solda de filete e chamada de peça. Devolve o topo da legenda.
        /// </summary>
        static double DrawLegend(Ctx c, double x0, double x1, double yBottom, bool small)
        {
            if (!HnMetal.Core.Settings.Views2D) return yBottom;
            double rh = small ? 4.0 : 5.0, th = small ? 2.0 : TxNota, sw = 8, sh = rh * 0.6;
            var items = new List<Tuple<string, byte[], string>>   // texto, cor, tipo (T = tom, S = aço cortado, C = concreto, H = oculta, W = solda, L = chamada)
            {
                Tuple.Create("Pilares", Roles.LayerColors[Roles.LyPilares], "T"),
                Tuple.Create("Vigas", Roles.LayerColors[Roles.LyVigas], "T"),
                Tuple.Create("Treliças", Roles.LayerColors[Roles.LyTrelicas], "T"),
                Tuple.Create("Terças e frechais", Roles.LayerColors[Roles.LyTercas], "T"),
                Tuple.Create("Longarinas", Roles.LayerColors[Roles.LyLongarinas], "T"),
                Tuple.Create("Contraventos e travamentos", Roles.LayerColors[Roles.LyContraventos], "T"),
                Tuple.Create("Chapas", Draw2D.SteelPlate, "T"),
                Tuple.Create("Parafusos / chumbadores", Draw2D.AnchorRgb, "T"),
                Tuple.Create("Aço cortado (seção)", Roles.LayerColors[Roles.LyVigas], "S"),
                Tuple.Create("Concreto", Draw2D.ConcreteRgb, "C"),
                Tuple.Create("Aresta oculta", new byte[] { 90, 90, 90 }, "H"),
                Tuple.Create("Solda de filete (perna, mm)", new byte[] { 40, 40, 40 }, "W"),
            };
            int rows = (items.Count + 1) / 2;
            double colW = (x1 - x0) / 2, top = yBottom + rows * rh + rh * 1.6;
            Text(c, "LEGENDA", x0, top - rh, th * 1.4, 0, LyTitulo);
            for (int i = 0; i < items.Count; i++)
            {
                int col = i / rows, row = i % rows;
                double xs = x0 + col * colW, ys = top - rh * 1.8 - row * rh;
                var it = items[i];
                var pts = new List<Point2d> { new Point2d(xs + c.Off.X, ys - sh + c.Off.Y), new Point2d(xs + sw + c.Off.X, ys - sh + c.Off.Y), new Point2d(xs + sw + c.Off.X, ys + c.Off.Y), new Point2d(xs + c.Off.X, ys + c.Off.Y) };
                switch (it.Item3)
                {
                    case "T": HatchPoly(c, pts, "SOLID", 1, Draw2D.Tint(it.Item2), LyFina, 0.01); break;
                    case "S": HatchPoly(c, pts, "SOLID", 1, Draw2D.Tint(it.Item2, 0.75), LyFina, 0.01); HatchPoly(c, pts, "ANSI31", SteelHatchScale, Draw2D.Dark(it.Item2), LyFina, 0.01); break;
                    case "C": HatchPoly(c, pts, "SOLID", 1, new byte[] { 222, 222, 220 }, LyFina, 0.01); HatchPoly(c, pts, "AR-CONC", ConcreteHatchScale, new byte[] { 120, 120, 118 }, LyFina, 0.01); break;
                }
                if (it.Item3 == "H")
                {
                    for (double xx = xs; xx < xs + sw - 0.5; xx += 1.6) Line(c, xx, ys - sh / 2, Math.Min(xx + 0.9, xs + sw), ys - sh / 2, LyFina);
                }
                else if (it.Item3 == "W")
                {
                    Line(c, xs, ys - sh, xs + 2, ys, LyFina); Line(c, xs + 2, ys, xs + sw, ys, LyFina);
                    var tri = new Polyline();
                    tri.AddVertexAt(0, new Point2d(xs + 3.5 + c.Off.X, ys + c.Off.Y), 0, 0, 0);
                    tri.AddVertexAt(1, new Point2d(xs + 3.5 + c.Off.X, ys - 1.6 + c.Off.Y), 0, 0, 0);
                    tri.AddVertexAt(2, new Point2d(xs + 5.1 + c.Off.X, ys + c.Off.Y), 0, 0, 0);
                    tri.Closed = true; Add(c, tri, LyFina);
                }
                else
                {
                    var pl = new Polyline();
                    for (int k = 0; k < 4; k++) pl.AddVertexAt(k, pts[k], 0, 0, 0);
                    pl.Closed = true; Add(c, pl, LyFina); pl.Color = Rgb(Draw2D.Dark(it.Item2));
                }
                Text(c, it.Item1, xs + sw + 1.5, ys - sh + 0.2, th, 0, LyTexto);
            }
            return top;
        }

        /// <summary>
        /// Notas no padrão HN: títulos, subtítulos sublinhados, tabela de solda e itens numerados em NOTAS.
        /// Quebra as linhas pela largura da coluna (nada sai da moldura). dry = só mede; devolve o y final.
        /// </summary>
        static double DrawNotes(Ctx c, List<string> notes, double x0, double x1, double yBottom, double yTop, double th, bool dry = false)
        {
            double y = yTop, lh = th * 1.6;
            double maxW = x1 - x0 - 4;
            bool numbered = false; int k = 1;
            void T(string s, double x, double yy, double h, string ly = LyTexto, string tag = null) { if (!dry) Text(c, s, x, yy, h, 0, ly, tag); }
            foreach (var raw in notes)
            {
                if (y < yBottom + lh) { if (!dry) Text(c, "(continua na lista de notas do projeto)", x0, yBottom + 0.5, th, 0, LyTexto, "notas"); return y - 2 * lh; }
                string n = raw.Trim();
                if (n.StartsWith("# "))
                {
                    y -= lh * 0.6;
                    string t = n.Substring(2);
                    numbered = t.StartsWith("NOTAS");
                    double hT = th * 1.4; hT *= Math.Min(1, (x1 - x0) / DrawStd.TextW(t, hT));   // título comprido não passa da moldura
                    T(t, x0, y, hT, LyTitulo, numbered ? "notas" : null);
                    y -= lh * 1.3;
                    continue;
                }
                if (n.StartsWith("## "))
                {
                    string t = n.Substring(3);
                    T(t, x0 + 1, y, th);
                    if (!dry) Line(c, x0 + 1, y - 0.8, x0 + 1 + Math.Min(x1 - x0 - 2, DrawStd.TextW(t, th)), y - 0.8, LyFina);
                    y -= lh * 1.1;
                    continue;
                }
                if (n == ProjectNotes.WeldTable)
                {
                    if (dry) y -= th * 2.1 * 5 + th * 3.4;
                    else y = WeldTable(c, x0 + 6, x1 - 6, y, th);
                    continue;
                }
                string prefix = numbered ? k++ + "- " : "";
                // o recuo das linhas seguintes é em mm (largura real do número da nota), não em espaços
                double rec = prefix.Length == 0 ? 0 : DrawStd.TextW(prefix, th) + 0.5;
                var lines = DrawStd.WrapW(n, th, Math.Max(20, maxW - rec));
                for (int i = 0; i < lines.Count; i++)
                {
                    if (y < yBottom + lh) break;
                    if (i == 0 && prefix.Length > 0) T(prefix.Trim(), x0 + 2, y, th);
                    T(lines[i], x0 + 2 + rec, y, th);
                    y -= lh;
                }
            }
            return y;
        }

        /// <summary>Tabela "dimensão mínima do filete" (AISC / NBR 8800 Tab. 10). Retorna o y abaixo da tabela.</summary>
        static double WeldTable(Ctx c, double x0, double x1, double y, double th)
        {
            string[][] rows =
            {
                new[] { "MAIOR ESPESSURA DAS PEÇAS EM CONTATO (mm)", "FILETE MÍNIMO (mm)" },
                new[] { "ATÉ 6,35", "3" }, new[] { "ACIMA DE 6,35 ATÉ 12,5", "5" }, new[] { "ACIMA DE 12,5 ATÉ 19", "6" }, new[] { "ACIMA DE 19", "8" },
            };
            double rh = th * 2.1, w = x1 - x0, cx = x0 + w * 0.68;
            double top = y + rh * 0.4;
            for (int i = 0; i < rows.Length; i++)
            {
                double yy = top - rh * i;
                Line(c, x0, yy, x1, yy);
                Text(c, rows[i][0], x0 + 1.5, yy - rh + 0.7 * th, th * 0.9, 0, i == 0 ? LyTitulo : LyTexto);
                Text(c, rows[i][1], (cx + x1) / 2, yy - rh + 0.7 * th, th * 0.9, 1, i == 0 ? LyTitulo : LyTexto);
            }
            double bottom = top - rh * rows.Length;
            Line(c, x0, bottom, x1, bottom);
            Line(c, x0, top, x0, bottom); Line(c, x1, top, x1, bottom); Line(c, cx, top, cx, bottom);
            Text(c, "NBR 8800, TABELA 10", x0, bottom - th * 1.4, th * 0.8, 0, LyFina);
            return bottom - th * 3;
        }

        static List<List<Point2d>> _logo;
        /// <summary>Logo HN vetorizado (catalogo\logo_hn.txt) como hachura sólida: sai igual em PDF e no DWG enviado ao cliente.</summary>
        static bool PlaceLogoVector(Ctx c, double x, double y, double maxW, double maxH)
        {
            try
            {
                if (_logo == null)
                {
                    string f = Path.Combine(Plugin.CatalogFolder, "logo_hn.txt");
                    if (!File.Exists(f)) return false;
                    _logo = new List<List<Point2d>>();
                    foreach (var line in File.ReadAllLines(f))
                    {
                        if (line.Length < 3 || line[0] == '#') continue;
                        var pts = new List<Point2d>();
                        foreach (var tok in line.Substring(2).Split(' '))
                        {
                            var xy = tok.Split(',');
                            if (xy.Length == 2) pts.Add(new Point2d(double.Parse(xy[0], CultureInfo.InvariantCulture), double.Parse(xy[1], CultureInfo.InvariantCulture)));
                        }
                        if (pts.Count >= 3) _logo.Add(pts);
                    }
                }
                if (_logo.Count == 0) return false;
                double lw = _logo.Max(l => l.Max(p => p.X)), lh = _logo.Max(l => l.Max(p => p.Y));
                double s = Math.Min(maxW / lw, maxH / lh);
                var h = new Hatch();
                h.SetDatabaseDefaults(c.Db);
                h.Layer = LyTitulo;
                c.Ps.AppendEntity(h);
                c.Tr.AddNewlyCreatedDBObject(h, true);
                h.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                h.Associative = false;
                h.HatchStyle = HatchStyle.Normal;
                foreach (var loop in _logo)
                {
                    var pc = new Point2dCollection();
                    foreach (var p in loop) pc.Add(new Point2d(x + p.X * s + c.Off.X, y + p.Y * s + c.Off.Y));
                    pc.Add(pc[0]);
                    var bulges = new DoubleCollection();
                    for (int i = 0; i < pc.Count; i++) bulges.Add(0);
                    h.AppendLoop(HatchLoopTypes.Polyline, pc, bulges);
                }
                h.EvaluateHatch(true);
                return true;
            }
            catch { return false; }
        }

        static bool PlaceLogo(Ctx c, double x, double y, double h)
        {
            try
            {
                string path = Path.Combine(Plugin.CatalogFolder, "logo_hn.jpg");
                if (!File.Exists(path)) path = Path.Combine(Plugin.InstallFolder, "ajuda", "logo_carimbo.png");
                if (!File.Exists(path)) return false;
                var db = c.Db; var tr = c.Tr;
                ObjectId dictId = RasterImageDef.GetImageDictionary(db);
                if (dictId.IsNull) dictId = RasterImageDef.CreateImageDictionary(db);
                var dict = (DBDictionary)tr.GetObject(dictId, OpenMode.ForWrite);
                ObjectId defId;
                if (dict.Contains("HN_LOGO")) defId = dict.GetAt("HN_LOGO");
                else
                {
                    var def = new RasterImageDef { SourceFileName = path };
                    def.Load();
                    defId = dict.SetAt("HN_LOGO", def);
                    tr.AddNewlyCreatedDBObject(def, true);
                }
                var d = (RasterImageDef)tr.GetObject(defId, OpenMode.ForRead);
                double ratio = d.Size.X / Math.Max(1, d.Size.Y);
                var img = new RasterImage { ImageDefId = defId };
                img.Orientation = new CoordinateSystem3d(P(c, x, y), new Vector3d(h * ratio, 0, 0), new Vector3d(0, h, 0));
                Add(c, img, LyTexto);
                img.AssociateRasterDef(d);
                return true;
            }
            catch { return false; }
        }

        // ------------------------------------------------ vistas

        static void DrawView(Ctx c, SheetView v, SheetSet set)
        {
            double pw = v.PaperW, ph = v.PaperH;
            if (v.Prims != null && (v.Prims.Count > 0 || v.AxesOnly)) { DrawViewModel2D(c, v, set, pw, ph); return; }
            DrawViewport(c, v);
            DrawTitle(c, v, pw, ph);
            DrawOverlay(c, v, set, pw, ph);
            DrawAnnotations(c, v);
        }

        // ------------------------------------------------ desenhos 2D no Model, vistos por viewport (v0.8)

        static double _ax0, _ax, _ay, _rowH, _gap, _rowLimit, _lastH;
        static bool _wrapped;
        const double RowLimit = 400000, SlotGap = 3000;

        /// <summary>Apaga os desenhos 2D gerados antes (camadas HN2D_*) e reinicia a área de desenhos à direita do modelo.</summary>
        static void Clear2D(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                double maxX = double.MinValue, maxY = double.MinValue;
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    if (e.Layer.StartsWith("HN2D_")) { e.UpgradeOpen(); e.Erase(); continue; }
                    try { var ex = e.GeometricExtents; maxX = Math.Max(maxX, ex.MaxPoint.X); maxY = Math.Max(maxY, ex.MaxPoint.Y); } catch (System.Exception exD) { Diag.Note(exD); }
                }
                tr.Commit();
                if (maxX == double.MinValue) { maxX = 0; maxY = 0; }
                _ax0 = _ax = maxX + 30000; _ay = maxY; _rowH = 0;
            }
        }

        /// <summary>Reserva um retângulo w × h (mm do modelo) na área de desenhos 2D; devolve o centro.</summary>
        static Point3d Alloc(double w, double h)
        {
            double gap = _gap > 0 ? _gap : SlotGap, limit = _rowLimit > 0 ? _rowLimit : RowLimit;
            if (_ax > _ax0 && _ax + w > _ax0 + limit) { _wrapped = true; _ax = _ax0; _ay -= _rowH + gap; _rowH = 0; }
            var c = new Point3d(_ax + w / 2, _ay - h / 2, 0);
            _ax += w + gap; _rowH = Math.Max(_rowH, h);
            _lastH = h;
            return c;
        }

        /// <summary>Camada dos desenhos avulsos (HND_*), cópia da HN2D_* correspondente: "Gerar pranchas" não apaga esses desenhos.</summary>
        static string StdLayer(Ctx c, string ly)
        {
            if (!ly.StartsWith("HN2D_")) return ly;
            string n = "HND_" + ly.Substring(5);
            var lt = (LayerTable)c.Tr.GetObject(c.Db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(n)) return n;
            var rec = new LayerTableRecord { Name = n };
            if (lt.Has(ly))
            {
                var o = (LayerTableRecord)c.Tr.GetObject(lt[ly], OpenMode.ForRead);
                rec.Color = o.Color; rec.LineWeight = o.LineWeight; rec.LinetypeObjectId = o.LinetypeObjectId; rec.IsPlottable = o.IsPlottable;
            }
            lt.UpgradeOpen(); lt.Add(rec); c.Tr.AddNewlyCreatedDBObject(rec, true);
            return n;
        }

        /// <summary>Área livre à direita de tudo o que existe no Model (modelo 3D e desenhos já gerados), para os desenhos avulsos.</summary>
        static void InitFreeArea(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                double maxX = double.MinValue, maxY = double.MinValue;
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    try { var ex = e.GeometricExtents; maxX = Math.Max(maxX, ex.MaxPoint.X); maxY = Math.Max(maxY, ex.MaxPoint.Y); } catch (System.Exception exD) { Diag.Note(exD); }
                }
                tr.Commit();
                if (maxX == double.MinValue) { maxX = 0; maxY = 0; }
                _ax0 = _ax = maxX + 20000; _ay = maxY; _rowH = 0;
            }
        }

        /// <summary>
        /// Desenhos avulsos (HN_DESENHO): cada vista escolhida é desenhada no Model em verdadeira grandeza, com cotas, chamadas,
        /// solda, eixos, níveis, título e escala já no tamanho da escala do desenho. Não cria prancha nem viewport: a arrumação
        /// na folha fica por conta do usuário (ou do gerador de pranchas). Devolve o registro e, em <paramref name="first"/>, o
        /// centro do primeiro desenho (para dar zoom).
        /// </summary>
        public static List<string> DrawStandalone(Database db, SheetSet set, List<SheetView> views, out Point3d first)
        {
            var log = new List<string>(); first = Point3d.Origin; bool got = false;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                EnsureLayers(db, tr);
                DwgStore.EnsureRegApp(db, tr);
                tr.Commit();
            }
            ResetCache();
            InitFreeArea(db);
            // ARRUMAÇÃO: uma faixa por tipo de desenho (plantas e elevações, peças, detalhes, chapas), com o nome da
            // faixa em cima, desenhos da mesma faixa alinhados PELA BASE (títulos na mesma linha) e espaçados conforme
            // a escala. A faixa quebra de linha quando passa da largura-limite.
            string GroupOf(SheetView v)
            {
                switch (v.DKind)
                {
                    case DrawingKind.Peca: case DrawingKind.CortePeca: return "2|PEÇAS E CONJUNTOS";
                    case DrawingKind.Ligacao: case DrawingKind.Ampliado: return "3|DETALHES DE LIGAÇÃO";
                    case DrawingKind.Chapa: return "4|CHAPAS";
                    default: return "1|PLANTAS, ELEVAÇÕES E CORTES";
                }
            }
            var ordered = views.Select((v, i) => new { v, i }).OrderBy(x => GroupOf(x.v)).ThenBy(x => x.i).Select(x => x.v).ToList();
            double widest = ordered.Count == 0 ? 0 : ordered.Max(v => v.SlotW * v.Scale);
            double total = ordered.Sum(v => v.SlotW * v.Scale);
            _rowLimit = Math.Max(widest * 1.05, Math.Max(40000, total / Math.Max(1, Math.Ceiling(Math.Sqrt(ordered.Count / 4.0)))));
            bool many = ordered.Select(GroupOf).Distinct().Count() > 1;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var ctx = new Ctx { Db = db, Tr = tr, Ps = ms, Off = new Vector2d(0, 0), Txt = TextStyle(db, tr), Big = true, Standalone = true };
                    ctx.Dim = DimStyle(db, tr, ctx.Txt);
                    var row = new List<Tuple<long, long, double>>();        // faixa de handles de cada desenho da linha e a altura dele
                    void CloseRow(double rowH)
                    {
                        // alinha pela base: desce cada desenho mais baixo que a linha
                        var moves = row.Where(r => rowH - r.Item3 > 1).ToList();
                        if (moves.Count > 0)
                            foreach (ObjectId id in ms)
                            {
                                long hv = id.Handle.Value;
                                var mv = moves.FirstOrDefault(r => hv >= r.Item1 && hv < r.Item2);
                                if (mv == null) continue;
                                try { var e = (Entity)tr.GetObject(id, OpenMode.ForWrite); e.TransformBy(Matrix3d.Displacement(new Vector3d(0, -(rowH - mv.Item3), 0))); } catch (System.Exception exD) { Diag.Note(exD); }
                            }
                        row.Clear();
                    }
                    string curGroup = null;
                    foreach (var v in ordered)
                    {
                        try
                        {
                            if (v.Prims == null || (v.Prims.Count == 0 && !v.AxesOnly)) { log.Add("! " + v.Title + ": nada para desenhar nesta vista."); continue; }
                            string g = GroupOf(v);
                            _gap = Math.Max(1500, 30 * v.Scale);
                            if (g != curGroup)
                            {
                                if (curGroup != null) { CloseRow(_rowH); _ax = _ax0; _ay -= _rowH + 60 * v.Scale; _rowH = 0; }
                                curGroup = g;
                                if (many)
                                {
                                    double hT = 7 * v.Scale;
                                    var hd = new DBText { TextString = g.Substring(2), Height = hT, TextStyleId = ctx.Txt, WidthFactor = DrawStd.TxFator, Position = new Point3d(_ax0, _ay - hT, 0) };
                                    Add(ctx, hd, StdLayer(ctx, Ly2D(ctx, "HN_REF_NP")));
                                    _ay -= hT * 2.2;
                                }
                            }
                            double ax = _ax, rowHBefore = _rowH;
                            long h0 = db.Handseed.Value;
                            _wrapped = false;
                            DrawViewModel2D(ctx, v, set, v.PaperW, v.PaperH);
                            long h1 = db.Handseed.Value;
                            if (_wrapped) CloseRow(rowHBefore);      // o desenho abriu uma linha nova: fecha a anterior
                            row.Add(Tuple.Create(h0, h1, _lastH));
                            if (!got) { first = new Point3d((ax + _ax) / 2, _ay - _rowH / 2, 0); got = true; }
                            log.Add("✓ " + v.Title + " — 1:" + v.Scale.ToString("0", Br));
                        }
                        catch (Exception ex) { log.Add("✗ " + v.Title + ": " + ex.Message); }
                    }
                    CloseRow(_rowH);
                    tr.Commit();
                }
            }
            finally { _gap = 0; _rowLimit = 0; }
            return log;
        }

        /// <summary>
        /// Cotagem automática (HN_COTAR) de objetos quaisquer do Model: cadeias parciais e totais embaixo e à esquerda,
        /// chamada dos furos por diâmetro, título opcional com a escala. Textos e setas no tamanho da escala.
        /// </summary>
        public static int AutoDimension(Database db, AutoDim.Result r, string title)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                EnsureLayers(db, tr);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var c = new Ctx { Db = db, Tr = tr, Ps = ms, Off = new Vector2d(0, 0), Txt = TextStyle(db, tr), Big = true };
                c.Dim = DimStyle(db, tr, c.Txt);
                double S = r.Scale;
                foreach (var d in r.Dims)
                {
                    bool vert = d[5] > 0.5;
                    var a = new Point3d(d[0], d[1], 0); var b = new Point3d(d[2], d[3], 0);
                    var dl = vert ? new Point3d(d[4], (d[1] + d[3]) / 2, 0) : new Point3d((d[0] + d[2]) / 2, d[4], 0);
                    var dim = new RotatedDimension(vert ? Math.PI / 2 : 0, a, b, dl, "", c.Dim);
                    Add(c, dim, LyCotas);
                    dim.Dimscale = S; dim.Dimlfac = 1;
                    n++;
                }
                // furos: chamada "n FUROS Ø d" saindo a 45° e seguindo na horizontal
                int k = 0;
                foreach (var h in r.Holes)
                {
                    double x = h[0], y = h[1], rr = h[2] / 2;
                    double x1 = x + rr * 0.707, y1 = y + rr * 0.707, x2 = r.Box[2] + (8 + 0 * k) * S, y2 = y1 + (x2 - x1) * 0.35 + k * DrawStd.CallStep * S;
                    var pl = new Polyline();
                    pl.AddVertexAt(0, new Point2d(x1, y1), 0, 0, 0); pl.AddVertexAt(1, new Point2d(x2, y2), 0, 0, 0); pl.AddVertexAt(2, new Point2d(x2 + 4 * S, y2), 0, 0, 0);
                    Add(c, pl, LyFina);
                    string tx = $"{h[3]:0} FURO{(h[3] > 1 ? "S" : "")} Ø{h[2].ToString("0.#", Br)}";
                    var t = new DBText { TextString = tx, Height = TxChamada * S, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Position = new Point3d(x2 + 5 * S, y2 - TxChamada * S / 2, 0) };
                    Add(c, t, LyTexto);
                    k++; n++;
                }
                if (!string.IsNullOrWhiteSpace(title))
                {
                    int rows = r.Dims.Count(d => d[5] < 0.5) > 1 ? 2 : 1;
                    double ty = r.Box[1] - (DrawStd.DimOff1 + rows * DrawStd.DimStep + 6 + TxTitulo) * S, tx0 = r.Box[0];
                    var t1 = new DBText { TextString = title.ToUpperInvariant(), Height = TxTitulo * S, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Position = new Point3d(tx0, ty, 0) };
                    Add(c, t1, LyTitulo);
                    var ln = new Line(new Point3d(tx0 - S, ty - 1.5 * S, 0), new Point3d(tx0 + DrawStd.TextW(title.ToUpperInvariant(), TxTitulo) * S, ty - 1.5 * S, 0));
                    Add(c, ln, LyTitulo);
                    var t2 = new DBText { TextString = "ESCALA 1:" + S.ToString("0", Br), Height = TxEscala * S, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Position = new Point3d(tx0 + S, ty - (3 + TxEscala) * S, 0) };
                    Add(c, t2, LyTexto);
                }
                tr.Commit();
            }
            return n;
        }

        /// <summary>
        /// Legenda (convenções e símbolo de solda) e notas gerais como bloco de desenho solto, para o usuário pôr na prancha:
        /// no layout sai em mm de papel; no Model, multiplicado pela escala informada. Canto inferior esquerdo em <paramref name="at"/>.
        /// </summary>
        public static void InsertLegendNotes(Database db, SheetSet set, Point3d at, bool legend, bool notes, bool modelSpace, double scale, double width = 175)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                EnsureLayers(db, tr);
                DwgStore.EnsureRegApp(db, tr);
                var btr = (BlockTableRecord)tr.GetObject(modelSpace ? SymbolUtilityServices.GetBlockModelSpaceId(db) : db.CurrentSpaceId, OpenMode.ForWrite);
                var c = new Ctx { Db = db, Tr = tr, Ps = btr, Off = new Vector2d(0, 0), Txt = TextStyle(db, tr), Big = true, Capture = new List<Entity>() };
                c.Dim = DimStyle(db, tr, c.Txt);
                double x0 = 0, x1 = width, y = 0;
                if (legend) y = DrawLegend(c, x0, x1, y, false) + 4;
                if (notes && set.Notes.Count > 0)
                {
                    double yEnd = DrawNotes(c, set.Notes, x0, x1, -1e6, 0, TxNota, true);   // ensaio: altura que as notas ocupam
                    DrawNotes(c, set.Notes, x0, x1, y, y - yEnd + 4, TxNota);
                }
                var M = Matrix3d.Displacement(at - Point3d.Origin) * Matrix3d.Scaling(modelSpace ? Math.Max(1, scale) : 1, Point3d.Origin);
                foreach (var e in c.Capture) { try { e.TransformBy(M); } catch (System.Exception exD) { Diag.Note(exD); } }
                tr.Commit();
            }
        }

        static string Ly2D(Ctx c, string src)
        {
            if (src.StartsWith("HN2D_")) return src;
            string n = "HN2D_" + (src.StartsWith("HN_") ? src.Substring(3) : src);
            var lt = (LayerTable)c.Tr.GetObject(c.Db.LayerTableId, OpenMode.ForRead);
            if (!lt.Has(n))
            {
                var rec = new LayerTableRecord { Name = n };
                if (lt.Has(src))
                {
                    var o = (LayerTableRecord)c.Tr.GetObject(lt[src], OpenMode.ForRead);
                    rec.Color = o.Color; rec.LineWeight = o.LineWeight; rec.LinetypeObjectId = o.LinetypeObjectId; rec.IsPlottable = o.IsPlottable;
                }
                lt.UpgradeOpen();
                lt.Add(rec);
                c.Tr.AddNewlyCreatedDBObject(rec, true);
            }
            return n;
        }

        /// <summary>
        /// Vista 2D: o desenho (preenchimentos, hachuras, contornos, ocultas) é gerado no Model em verdadeira grandeza,
        /// numa área à direita do modelo 3D; cotas, chamadas, solda, eixos e níveis também vão para o Model, já no
        /// tamanho certo para a escala. Na prancha fica uma viewport travada na escala olhando para esse desenho,
        /// e o título embaixo. Tudo editável no Model.
        /// </summary>
        static void DrawViewModel2D(Ctx c, SheetView v, SheetSet set, double pw, double ph)
        {
            double S = v.Scale;
            var ms = (BlockTableRecord)c.Tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(c.Db), OpenMode.ForWrite);
            var mc = new Ctx { Db = c.Db, Tr = c.Tr, Ps = ms, Off = new Vector2d(0, 0), Txt = c.Txt, Dim = c.Dim, Big = c.Big, Standalone = c.Standalone };
            Ensure2DLayers(mc);

            // 1) anotações desenhadas em mm de papel (ainda perto da origem do Model) para medir o espaço que ocupam
            mc.Capture = new List<Entity>();
            DrawOverlay(mc, v, set, pw, ph);
            DrawAnnotations(mc, v);
            if (c.Standalone) DrawTitle(mc, v, pw, ph);     // desenho avulso: título e escala ficam no Model, embaixo do desenho
            double ex0 = v.PaperX - pw / 2, ey0 = v.PaperY - ph / 2, ex1 = v.PaperX + pw / 2, ey1 = v.PaperY + ph / 2;
            foreach (var e in mc.Capture)
            {
                try
                {
                    var ext = e.GeometricExtents;
                    ex0 = Math.Min(ex0, ext.MinPoint.X); ey0 = Math.Min(ey0, ext.MinPoint.Y);
                    ex1 = Math.Max(ex1, ext.MaxPoint.X); ey1 = Math.Max(ey1, ext.MaxPoint.Y);
                }
                catch (System.Exception exD) { Diag.Note(exD); }
            }
            // a viewport não invade o título (fica abaixo das cotas)
            double tb = v.TitleBase;
            if (!c.Standalone) ey0 = Math.Max(ey0, tb + TxTitulo + 1.5);
            ex0 -= 2; ey0 -= 1; ex1 += 2; ey1 += 2;
            double vw = ex1 - ex0, vh = ey1 - ey0, vcx = (ex0 + ex1) / 2, vcy = (ey0 + ey1) / 2;
            // rede de segurança: com o tamanho real das anotações, a janela não sai da área útil nem entra na coluna de notas
            double desloca = 0;
            if (!c.Standalone)
            {
                var uu = SheetFormats.Usable(set?.Format ?? "A1");
                if (ex1 > uu[2] + 6) desloca = uu[2] + 6 - ex1;
                if (ex0 + desloca < uu[0] - 5) desloca = uu[0] - 5 - ex0;
            }

            // 2) lugar no Model e desenho em verdadeira grandeza
            Point3d slot = Alloc(vw * S, vh * S);
            var O2 = new Point3d(slot.X - (vcx - v.PaperX) * S, slot.Y - (vcy - v.PaperY) * S, 0);
            { var cap = mc.Capture; mc.Capture = null; WritePrims(mc, v, O2, S); mc.Capture = cap; }   // o desenho já sai em verdadeira grandeza

            // 3) leva as anotações para a escala, em volta do desenho
            var pc = new Point3d(v.PaperX, v.PaperY, 0);
            var M = Matrix3d.Displacement(O2 - pc) * Matrix3d.Scaling(S, pc);
            foreach (var e in mc.Capture)
            {
                try
                {
                    e.TransformBy(M);
                    if (e is Dimension d) { d.Dimlfac = d is RotatedDimension ? 1 : d.Dimlfac; d.Dimscale = S; }
                    e.Layer = Ly2D(mc, e.Layer);
                    if (c.Standalone) e.Layer = StdLayer(mc, e.Layer);
                }
                catch (System.Exception exD) { Diag.Note(exD); }
            }
            mc.Capture = null;
            // moldura da área (não plota) com o nome da prancha/vista, para achar o desenho no Model
            string frameLy = Ly2D(mc, "HN_REF_NP");
            var ltt = (LayerTable)c.Tr.GetObject(c.Db.LayerTableId, OpenMode.ForRead);
            var fr = (LayerTableRecord)c.Tr.GetObject(ltt[frameLy], OpenMode.ForWrite); fr.IsPlottable = false; fr.Color = Color(9);
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(slot.X - vw * S / 2, slot.Y - vh * S / 2), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(slot.X + vw * S / 2, slot.Y - vh * S / 2), 0, 0, 0);
            pl.AddVertexAt(2, new Point2d(slot.X + vw * S / 2, slot.Y + vh * S / 2), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(slot.X - vw * S / 2, slot.Y + vh * S / 2), 0, 0, 0);
            pl.Closed = true;
            Add(mc, pl, frameLy);
            var nt = new DBText { TextString = v.Title + " — 1/" + S.ToString("0", Br), Height = 3 * S, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Position = new Point3d(slot.X - vw * S / 2, slot.Y + vh * S / 2 + 1.5 * S, 0) };
            Add(mc, nt, frameLy);

            if (c.Standalone) return;
            // viewport na prancha (camada que não plota: sem moldura no PDF), travada na escala
            vcx += desloca; v.PaperX += desloca;      // o desenho no Model não muda: só a janela e o título andam na folha
            var vp = new Viewport { CenterPoint = P(c, vcx, vcy), Width = vw, Height = vh };
            Add(c, vp, LyVp);
            vp.On = true;
            vp.ViewDirection = Vector3d.ZAxis;
            vp.ViewTarget = O2;
            vp.ViewCenter = new Point2d((vcx - v.PaperX) * S, (vcy - v.PaperY) * S);
            vp.TwistAngle = 0;
            vp.CustomScale = 1.0 / S;
            vp.Locked = true;
            DrawTitle(c, v, pw, ph);
        }

        /// <summary>
        /// Cotas (NBR 10126), cotas angulares, chamadas (coluna à direita do desenho, empilhadas sem sobrepor),
        /// símbolos de solda (posicionados onde não cobrem outro texto) e textos soltos — tudo em mm de papel.
        /// </summary>
        static void DrawAnnotations(Ctx c, SheetView v)
        {
            double k = 1.0 / v.Scale, th = TxChamada;
            double sx(double x) => v.PaperX + x * k;
            double sy(double y) => v.PaperY + y * k;
            double left = v.PaperX - v.PaperW / 2, right = v.PaperX + v.PaperW / 2, bottom = v.PaperY - v.PaperH / 2, top = v.PaperY + v.PaperH / 2;
            var occ = new List<double[]>();        // retângulos ocupados por textos (x0, y0, x1, y1)
            bool Hit(double[] r) => occ.Any(o => r[0] < o[2] && r[2] > o[0] && r[1] < o[3] && r[3] > o[1]);
            double TW(string t, double h) => DrawStd.TextW(t, h);

            // cotas lineares
            foreach (var d in v.Dims)
            {
                bool vert = d.Length > 5 && d[5] > 0.5;
                double x1 = sx(d[0]), y1 = sy(d[1]), x2 = sx(d[2]), y2 = sy(d[3]);
                double line = vert ? sx(d[4]) : sy(d[4]);
                if (Math.Abs(vert ? y2 - y1 : x2 - x1) < 0.8) continue;
                // vista interrompida: a cota que atravessa o corte mostra o comprimento real
                string real = null;
                if (v.BreakAxis == (vert ? 1 : 0))
                {
                    double lo = Math.Min(vert ? d[1] : d[0], vert ? d[3] : d[2]), hi = Math.Max(vert ? d[1] : d[0], vert ? d[3] : d[2]);
                    if (lo < v.BreakAt && hi > v.BreakAt) real = (hi - lo + v.BreakCut).ToString("0", Br);
                }
                Dim(c, x1, y1, x2, y2, line, v.Scale, vert ? Math.PI / 2 : 0, real);
                double mx = vert ? line : (x1 + x2) / 2, my = vert ? (y1 + y2) / 2 : line;
                occ.Add(vert ? new[] { mx - TxCota - 2, my - 6, mx + 1, my + 6 } : new[] { mx - 6, my, mx + 6, my + TxCota + 2 });
            }
            // cotas angulares (mão-francesa × apoio)
            foreach (var a in v.Angles)
            {
                try
                {
                    Point3d ctr = P(c, sx(a[0]), sy(a[1])), p1 = P(c, sx(a[2]), sy(a[3])), p2 = P(c, sx(a[4]), sy(a[5]));
                    var mid = new Point3d((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2, 0);
                    var dir = mid - ctr; if (dir.Length > 1e-6) dir = dir.GetNormal();
                    double rr = Math.Max(10, (p1 - ctr).Length * 0.8);
                    var arc = ctr + dir * rr;
                    var ad = new Point3AngularDimension(ctr, p1, p2, arc, "", c.Dim);
                    Add(c, ad, LyCotas);
                    occ.Add(new[] { arc.X - c.Off.X - 5, arc.Y - c.Off.Y - 3, arc.X - c.Off.X + 5, arc.Y - c.Off.Y + 4 });
                }
                catch (System.Exception exD) { Diag.Note(exD); }
            }
            // nomes de perfis/textos já ocupam espaço
            foreach (var lb in v.Labels)
            {
                double px = sx(lb.Item1), py = sy(lb.Item2), w = TW(lb.Item4, DrawStd.TxPerfil);
                double cw = Math.Abs(Math.Cos(lb.Item3)) * w / 2 + 2, chh = Math.Abs(Math.Sin(lb.Item3)) * w / 2 + 2;
                occ.Add(new[] { px - cw, py - 0.5, px + cw, py + chh + DrawStd.TxPerfil });
            }

            // chamadas: coluna à direita (depois das cotas da direita), em ordem de altura, sem cruzar nem sobrepor
            if (v.Callouts.Count > 0)
            {
                double colX = right + v.DimR + 8;
                var cs = v.Callouts.Select(co => new { ax = sx(co.Item1), ay = sy(co.Item2), t = co.Item3 }).OrderByDescending(q => q.ay).ToList();
                var ys = cs.Select(q => q.ay + DrawStd.CallRise).ToList();
                double step = DrawStd.CallStep;
                for (int i = 1; i < ys.Count; i++) if (ys[i] > ys[i - 1] - step) ys[i] = ys[i - 1] - step;
                // centraliza o grupo em relação às pontas (mantendo o espaçamento) e mantém dentro da altura útil
                double shift = cs.Average(q => q.ay + DrawStd.CallRise) - ys.Average();
                if (shift > 0) shift = Math.Min(shift, top + v.DimT - ys[0]);
                for (int i = 0; i < ys.Count; i++) ys[i] += Math.Max(0, shift);
                // a pilha não desce sobre o título da vista: sobe até onde há espaço reservado e, se ainda faltar, aperta o passo
                double piso = v.TitleBase + TxTitulo + 2.5;
                if (ys[ys.Count - 1] < piso)
                {
                    double sobe = Math.Min(piso - ys[ys.Count - 1], Math.Max(0, top + v.ReserveTop - ys[0]));
                    for (int i = 0; i < ys.Count; i++) ys[i] += sobe;
                    if (ys[ys.Count - 1] < piso - 0.01 && ys.Count > 1)
                    {
                        double passo = Math.Max(th + 2.2, (ys[0] - piso) / (ys.Count - 1));
                        for (int i = 1; i < ys.Count; i++) ys[i] = ys[0] - i * passo;
                    }
                }
                var diag = new List<double[]>();           // trechos inclinados já desenhados: constante da reta, x inicial, x final, sentido
                for (int i = 0; i < cs.Count; i++)
                {
                    var q = cs[i]; double y = ys[i], tw = TW(q.t, th);
                    var dot = new Circle(P(c, q.ax, q.ay), Vector3d.ZAxis, 0.5);
                    Add(c, dot, LyTexto);
                    // trecho inclinado a 45° curto saindo da peça + trecho horizontal até a coluna (sem diagonais longas)
                    double kx = Math.Min(q.ax + Math.Abs(y - q.ay), colX - 6);
                    if (kx < q.ax) kx = q.ax;
                    // trecho inclinado colinear com o de outra chamada (parecem uma linha só): usa 60° nesta
                    double cst = q.ay - Math.Sign(y - q.ay) * q.ax;
                    if (diag.Any(dg => Math.Abs(dg[0] - cst) < 1.5 && Math.Abs(dg[3] - Math.Sign(y - q.ay)) < 0.1 && Math.Min(dg[2], kx) > Math.Max(dg[1], q.ax)))
                        kx = Math.Max(q.ax, Math.Min(q.ax + Math.Abs(y - q.ay) * 0.55, colX - 6));
                    diag.Add(new[] { cst, q.ax, kx, (double)Math.Sign(y - q.ay) });
                    Line(c, q.ax, q.ay, kx, y, LyTexto);
                    Line(c, kx, y, colX + tw + 1, y, LyTexto);
                    Text(c, q.t, colX, y + DrawStd.DimTxtGap, th, 0, LyTexto);
                    occ.Add(new[] { colX - 3, y - 0.5, colX + tw + 1, y + th + 1.5 });
                }
            }

            // solda: seta até a junta, linha de referência, triângulo de filete, perna e processo — procura posição livre
            var cand = new[] { new[] { -1.0, 1.0 }, new[] { 1.0, 1.0 }, new[] { -1.0, -1.0 }, new[] { 1.0, -1.0 } };
            // 2.20.6: a área reservada inclui a cauda com "E70XX" (antes só a linha de referência: o texto da cauda
            // caía sobre a solda vizinha). Decisão do dono em 18/12/2026: afastar os textos sobrepostos.
            double cauda = 3.5 + DrawStd.TextW("E70XX", TxCota * 0.7) + 1;
            foreach (var w in v.Welds)
            {
                double ax = sx(w[0]), ay = sy(w[1]);
                double refL = 20, ex = ax - 8, ey = ay + 8; int dirX = -1;
                bool placed = false;
                for (int ring = 1; ring <= 8 && !placed; ring++)                   // 2.20.8: 8 anéis (com 4, soldas vizinhas ficavam sem lugar e o "E70XX" caía sobre a outra)
                    foreach (var cd in cand)
                    {
                        double tx = ax + cd[0] * 7 * ring, ty = ay + cd[1] * 7 * ring;
                        int dx = cd[0] < 0 ? -1 : 1;
                        var rect = dx < 0 ? new[] { tx - refL - cauda, ty - 4, tx + 1, ty + 4 } : new[] { tx - 1, ty - 4, tx + refL + cauda, ty + 4 };
                        if (Hit(rect)) continue;
                        ex = tx; ey = ty; dirX = dx; occ.Add(rect); placed = true; break;
                    }
                if (!placed) occ.Add(new[] { ex - refL - cauda, ey - 4, ex, ey + 4 });
                Line(c, ax, ay, ex, ey, LyCotas);
                double ang = Math.Atan2(ey - ay, ex - ax), al = 2.5, aw = 0.7;
                var tip = new Solid(P(c, ax, ay), P(c, ax + al * Math.Cos(ang) - aw * Math.Sin(ang), ay + al * Math.Sin(ang) + aw * Math.Cos(ang)),
                                    P(c, ax + al * Math.Cos(ang) + aw * Math.Sin(ang), ay + al * Math.Sin(ang) - aw * Math.Cos(ang)));
                Add(c, tip, LyCotas);
                double rx = ex + dirX * refL;
                Line(c, ex, ey, rx, ey, LyCotas);
                double t0 = ex + dirX * 7, t1 = t0 + dirX * 3.5;
                var tri = new Polyline();
                tri.AddVertexAt(0, new Point2d(t0 + c.Off.X, ey + c.Off.Y), 0, 0, 0);
                tri.AddVertexAt(1, new Point2d(t0 + c.Off.X, ey - 3.5 + c.Off.Y), 0, 0, 0);
                tri.AddVertexAt(2, new Point2d(t1 + c.Off.X, ey + c.Off.Y), 0, 0, 0);
                tri.Closed = true;
                Add(c, tri, LyCotas);
                // perna do filete à esquerda do triângulo (lado da seta: abaixo da linha de referência)
                Text(c, w[2].ToString("0", Br), Math.Min(t0, t1) - 1, ey - 3.5, TxCota * 0.85, 2, LyTexto);
                if (w.Length > 3 && w[3] > 0.5) Add(c, new Circle(P(c, ex, ey), Vector3d.ZAxis, 1.5), LyCotas);   // todo o contorno
                // cauda com o processo/eletrodo
                Line(c, rx, ey, rx + dirX * 2.5, ey + 2.5, LyCotas); Line(c, rx, ey, rx + dirX * 2.5, ey - 2.5, LyCotas);
                Text(c, "E70XX", rx + dirX * 3.5, ey - 1.2, TxCota * 0.7, dirX > 0 ? 0 : 2, LyTexto);
            }

            // níveis nos detalhes (ex.: base da placa, topo do bloco): pílula à esquerda com a cota em metros,
            // triângulo e linha traço-ponto até o desenho; níveis próximos ficam escalonados na horizontal
            if (v.Kind == ViewKind.Detalhe && v.Levels.Count > 0)
            {
                double dimL = v.DimL - (12 + v.Levels.Count * 22 + 4 * TxCota);
                int li = 0; double yAnt = double.NaN;
                foreach (var l in v.Levels.OrderByDescending(q => q.Item2))
                {
                    double yy = sy(l.Item2);
                    // 2.20.6: nível logo abaixo do anterior (ex.: topo do bloco sob a base da placa) leva o nome embaixo da
                    // pílula; em cima, o nome encostava na pílula e no nome do nível de cima.
                    bool embaixo = !double.IsNaN(yAnt) && yAnt - yy < TxCota + 2.5 + 2 * TxNota + 4;
                    yAnt = yy;
                    double elev = (l.Item2 + v.Target.Z) / 1000.0;
                    string txt = Math.Abs(elev) < 0.0005 ? "±0,000" : (elev > 0 ? "+" : "−") + Math.Abs(elev).ToString("0.000", Br);
                    double wP = DrawStd.TextW(txt, TxCota) + 6, hP = TxCota + 2.5;
                    double xr = left - dimL - 6 - li * 22, xp = xr - 4 - wP / 2;
                    Line(c, xp + wP / 2, yy, left, yy, LyEixos);
                    var tri = new Solid(P(c, xr, yy), P(c, xr - 1.6, yy + 2.6), P(c, xr + 1.6, yy + 2.6));
                    Add(c, tri, LyTexto);
                    Pill(c, xp, yy, wP, hP, txt, TxCota);
                    Text(c, l.Item1, xp - wP / 2, embaixo ? yy - hP / 2 - 1.2 - TxNota : yy + hP / 2 + 1.2, TxNota, 0, LyTexto);
                    li++;
                }
            }

            // textos soltos (indicação de corte, observações)
            foreach (var mk in v.Marks)
                Text(c, mk.Item3, sx(mk.Item1), sy(mk.Item2), th, 1, LyTexto);
        }

        static void WritePrims(Ctx c, SheetView v, Point3d o, double S)
        {
            Point2d Pm(double x, double y) => new Point2d(o.X + x, o.Y + y);
            foreach (var p in v.Prims)
            {
                var dark = Draw2D.Dark(p.Rgb);
                if (p.Kind == 2)
                {
                    var ci = new Circle(new Point3d(o.X + p.Pts[0], o.Y + p.Pts[1], 0), Vector3d.ZAxis, Math.Max(0.5, p.R));
                    Add(c, ci, Ly2DVis); ci.Color = Rgb(dark);
                    continue;
                }
                var pts = new List<Point2d>();
                for (int i = 0; i + 1 < p.Pts.Length; i += 2) pts.Add(Pm(p.Pts[i], p.Pts[i + 1]));
                if (p.Kind == 1)
                {
                    var pl = new Polyline();
                    for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, pts[i], 0, 0, 0);
                    Add(c, pl, p.Hidden ? Ly2DHid : Ly2DVis);
                    pl.Color = Rgb(p.Hidden ? Draw2D.Tint(dark, 0.3) : dark);
                    if (p.Hidden) pl.LinetypeScale = 0.25 * S;
                    continue;
                }
                double minA = 0.02 * S * S;
                switch (p.Fill)
                {
                    case Fill2D.Tint: HatchPoly(c, pts, "SOLID", 1, Draw2D.Tint(p.Rgb), Ly2DFill, minA); break;
                    case Fill2D.Section:
                        HatchPoly(c, pts, "SOLID", 1, Draw2D.Tint(p.Rgb, 0.75), Ly2DFill, minA);
                        HatchPoly(c, pts, "ANSI31", SteelHatchScale * S, dark, Ly2DHatch, minA);
                        break;
                    case Fill2D.Concrete:
                        HatchPoly(c, pts, "SOLID", 1, new byte[] { 222, 222, 220 }, Ly2DFill, minA);
                        HatchPoly(c, pts, "AR-CONC", ConcreteHatchScale * S, new byte[] { 120, 120, 118 }, Ly2DHatch, minA);
                        break;
                }
                if (p.Outline)
                {
                    var pl = new Polyline();
                    for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, pts[i], 0, 0, 0);
                    pl.Closed = true;
                    Add(c, pl, Ly2DVis);
                    pl.Color = Rgb(dark);
                }
            }
        }

        // ------------------------------------------------ vistas 2D próprias (v0.7)

        public const string Ly2DFill = "HN2D_PREENCHIMENTO", Ly2DHatch = "HN2D_HACHURA", Ly2DVis = "HN2D_VISIVEL", Ly2DHid = "HN2D_OCULTAS";
        public static double SteelHatchScale = 0.35, ConcreteHatchScale = 0.06;

        static void Ensure2DLayers(Ctx c)
        {
            DwgStore.EnsureLayer(c.Db, c.Tr, Ly2DFill, 254, null, LineWeight.LineWeight000);
            DwgStore.EnsureLayer(c.Db, c.Tr, Ly2DHatch, 8, null, LineWeight.LineWeight000);
            DwgStore.EnsureLayer(c.Db, c.Tr, Ly2DVis, 7, null, LineWeight.LineWeight025);
            ObjectId hid;
            try { hid = DwgStore.EnsureLayer(c.Db, c.Tr, Ly2DHid, 8, "HIDDEN", LineWeight.LineWeight013); }
            catch { hid = DwgStore.EnsureLayer(c.Db, c.Tr, Ly2DHid, 8, null, LineWeight.LineWeight013); }
        }

        static ZwSoft.ZwCAD.Colors.Color Rgb(byte[] c) => ZwSoft.ZwCAD.Colors.Color.FromRgb(c[0], c[1], c[2]);

        /// <summary>Hachura numa região fechada da folha (SOLID, ANSI31 ou AR-CONC). Devolve false se o contorno for degenerado.</summary>
        static bool HatchPoly(Ctx c, List<Point2d> pts, string pattern, double scale, byte[] rgb, string layer, double minArea = 0.02)
        {
            if (pts.Count < 3) return false;
            double area = 0;
            for (int i = 0; i < pts.Count; i++) { var a = pts[i]; var b = pts[(i + 1) % pts.Count]; area += a.X * b.Y - b.X * a.Y; }
            if (Math.Abs(area) / 2 < minArea) return false;                     // faixa fina demais na folha: só contorno
            var h = new Hatch();
            try
            {
                Add(c, h, layer);
                h.Color = Rgb(rgb);
                if (pattern != "SOLID") h.PatternScale = scale;
                try { h.SetHatchPattern(HatchPatternType.PreDefined, pattern); }
                catch { h.PatternScale = SteelHatchScale; h.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31"); }
                h.Associative = false;
                var pc = new Point2dCollection(); var bl = new DoubleCollection();
                foreach (var q in pts) { pc.Add(q); bl.Add(0); }
                pc.Add(pts[0]); bl.Add(0);
                h.AppendLoop(HatchLoopTypes.Polyline, pc, bl);
                h.EvaluateHatch(true);
                return true;
            }
            catch { try { h.Erase(); } catch (System.Exception exD) { Diag.Note(exD); } return false; }
        }

        static void DrawViewport(Ctx c, SheetView v)
        {
            double pw = v.PaperW, ph = v.PaperH;
            var vp = new Viewport { CenterPoint = P(c, v.PaperX, v.PaperY), Width = pw, Height = ph };
            Add(c, vp, LyVp);
            vp.On = true;
            vp.ViewDirection = new Vector3d(v.Dir.X, v.Dir.Y, v.Dir.Z);
            vp.ViewTarget = new Point3d(v.Target.X, v.Target.Y, v.Target.Z);
            vp.ViewCenter = Point2d.Origin;
            vp.TwistAngle = 0;
            vp.CustomScale = 1.0 / v.Scale;
            if (v.Clip)
            {
                vp.FrontClipOn = true; vp.FrontClipDistance = v.FrontClip;
                vp.BackClipOn = true; vp.BackClipDistance = v.BackClip;
            }
            ApplyShade(c, vp, v);
            var lt = (LayerTable)c.Tr.GetObject(c.Db.LayerTableId, OpenMode.ForRead);
            var freeze = v.Freeze.Where(n => lt.Has(n)).Select(n => lt[n]).ToList();
            if (freeze.Count > 0) { try { vp.FreezeLayersInViewport(freeze.GetEnumerator()); } catch (System.Exception exD) { Diag.Note(exD); } }
            vp.Locked = true;
        }

        /// <summary>Título, escala, nomes dos perfis, eixos, níveis, cotas e tabela de dados da vista.</summary>
        /// <summary>Título no padrão HN (fica na prancha, abaixo da viewport): texto grande sublinhado e "ESCALA 1/50".</summary>
        static void DrawTitle(Ctx c, SheetView v, double pw, double ph)
        {
            double left = v.PaperX - pw / 2, bottom = v.PaperY - ph / 2;
            // NBR 8402: título 5 mm, escala 3,5 mm; o título começa na borda esquerda das cotas da vista
            double tH = TxTitulo, sH = TxEscala;
            left -= v.ReserveLeft;
            double tW = DrawStd.TextW(v.Title, tH);
            double tb = v.TitleBase;    // linha de base do título (abaixo de cotas e balões)
            Text(c, v.Title, left, tb, tH, 0, LyTitulo, "titulo");
            Line(c, left - 1, tb - 1.5, left + tW, tb - 1.5, LyTitulo);
            Text(c, "ESCALA", left + 1, tb - 1.5 - sH - 1.5, sH, 0, LyTexto);
            Text(c, "1:" + v.Scale.ToString("0", Br), left + 1 + DrawStd.TextW("ESCALA", sH) + 2.5, tb - 1.5 - sH - 1.5, sH, 0, LyTexto, "escala");
        }

        /// <summary>Nomes dos perfis, eixos, níveis, cotas de malha e tabela de dados da vista.</summary>
        static void DrawOverlay(Ctx c, SheetView v, SheetSet set, double pw, double ph)
        {
            double left = v.PaperX - pw / 2, right = v.PaperX + pw / 2, bottom = v.PaperY - ph / 2, top = v.PaperY + ph / 2;

            var proj = Proj(c);
            v.BasisOf(out V3 r, out V3 u);
            double sx(double h) => v.PaperX + h / v.Scale;
            double sy(double z) => v.PaperY + z / v.Scale;

            // nomes dos perfis ao longo das peças (como nas pranchas HN)
            var nomes = new List<double[]>();     // nomes de perfil já escritos: o mesmo lugar não recebe dois (barras que se projetam uma sobre a outra)
            foreach (var lb in v.Labels)
            {
                double px = sx(lb.Item1), py = sy(lb.Item2);
                if (px < left || px > right || py < bottom || py > top) continue;
                double lw = DrawStd.TextW(lb.Item4, DrawStd.TxPerfil), lc = Math.Abs(Math.Cos(lb.Item3)), ls = Math.Abs(Math.Sin(lb.Item3));
                double hx = lc * lw / 2 + ls * DrawStd.TxPerfil, hy = ls * lw / 2 + lc * DrawStd.TxPerfil;
                var cx4 = new[] { px - hx, py - hy, px + hx, py + hy };
                if (nomes.Any(o => cx4[0] < o[2] && cx4[2] > o[0] && cx4[1] < o[3] && cx4[3] > o[1])) continue;
                nomes.Add(cx4);
                var t = new DBText { TextString = lb.Item4, Height = DrawStd.TxPerfil, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator, Rotation = lb.Item3 };
                t.HorizontalMode = TextHorizontalMode.TextCenter; t.VerticalMode = TextVerticalMode.TextBottom;
                t.Position = t.AlignmentPoint = P(c, px, py);
                Add(c, t, LyTexto);
                try { t.AdjustAlignment(c.Db); } catch (System.Exception exD) { Diag.Note(exD); }
            }

            if (v.Kind == ViewKind.Portico || v.Kind == ViewKind.Fila)
            {
                // eixos: linha traço-ponto e balão "pílula" embaixo da vista
                var axes = v.AxesH.OrderBy(a => a.Item2).ToList();
                foreach (var a in axes)
                {
                    double x = sx(a.Item2);
                    Line(c, x, bottom - 26, x, top - 2, LyEixos);
                    Pill(c, x, bottom - 31, Math.Max(9, a.Item1.Length * 3 + 5), 6.5, a.Item1, TxCota);
                }
                // cotas entre eixos e total
                for (int i = 0; i + 1 < axes.Count; i++)
                    Dim(c, sx(axes[i].Item2), bottom - 2, sx(axes[i + 1].Item2), bottom - 2, bottom - 10, v.Scale, 0);
                if (axes.Count > 2) Dim(c, sx(axes.First().Item2), bottom - 2, sx(axes.Last().Item2), bottom - 2, bottom - 10 - DimStep, v.Scale, 0);
                // níveis: "pílula" à esquerda com a cota em metros (+5.358)
                var lv = v.Levels.OrderBy(l => l.Item2).ToList();
                foreach (var l in lv)
                {
                    double yy = sy(l.Item2);
                    if (yy < bottom - 1 || yy > top + 1) continue;
                    double elev = (l.Item2 + v.Target.Z) / 1000.0;
                    string txt = (elev > 0.0005 ? "+" : elev < -0.0005 ? "" : "+") + elev.ToString("0.000", CultureInfo.InvariantCulture);
                    if (Math.Abs(elev) < 0.0005) txt = "+0";
                    double wPill = DrawStd.TextW(txt, TxCota) + 6;
                    bool lsL = LevelSide != "direita", lsR = LevelSide == "direita" || LevelSide == "ambos";
                    if (lsL) Pill(c, left - 18 - wPill / 2, yy, wPill, 6, txt, TxCota);
                    if (lsR) Pill(c, right + 18 + wPill / 2, yy, wPill, 6, txt, TxCota);
                    Line(c, lsL ? left - 16 : left, yy, lsR ? right + 16 : right, yy, LyEixos);
                }
                // cotas verticais entre níveis
                for (int i = 0; i + 1 < lv.Count; i++)
                    Dim(c, left, sy(lv[i].Item2), left, sy(lv[i + 1].Item2), left - 10, v.Scale, Math.PI / 2);
            }
            else if (v.Kind == ViewKind.Locacao || v.Kind == ViewKind.Cobertura)
            {
                // cotas da malha em planta (eixos numerados embaixo, letras à esquerda)
                if (proj != null && !proj.Grid.IsEmpty)
                {
                    var g = proj.Grid;
                    double ang = g.AngleDeg * Math.PI / 180;
                    var gx = new V3(Math.Cos(ang), Math.Sin(ang), 0); var gy = new V3(-Math.Sin(ang), Math.Cos(ang), 0);
                    var o = new V3(g.OriginX, g.OriginY, v.Target.Z);
                    var xs = g.AxesX.Select(a => sx((o + gx * a.Position - v.Target).Dot(r))).ToList();
                    var ys = g.AxesY.Select(a => sy((o + gy * a.Position - v.Target).Dot(u))).ToList();
                    // eixos: linha traço-ponto atravessando a planta e balão com o rótulo (embaixo os numerados, à esquerda as letras)
                    for (int i = 0; i < xs.Count; i++)
                    {
                        if (xs[i] < left - 1 || xs[i] > right + 1) continue;
                        Line(c, xs[i], bottom - 14, xs[i], top + 3, LyEixos);
                        string lb = g.AxesX[i].Label ?? "";
                        Pill(c, xs[i], bottom - 19, Math.Max(10, DrawStd.TextW(lb, TxCota) + 6), 9, lb, TxCota);
                    }
                    for (int i = 0; i < ys.Count; i++)
                    {
                        if (ys[i] < bottom - 1 || ys[i] > top + 1) continue;
                        Line(c, left - 14, ys[i], right + 3, ys[i], LyEixos);
                        string lb = g.AxesY[i].Label ?? "";
                        double wl = Math.Max(10, DrawStd.TextW(lb, TxCota) + 6);
                        Pill(c, left - 14 - wl / 2, ys[i], wl, 9, lb, TxCota);
                    }
                    for (int i = 0; i + 1 < xs.Count; i++) Dim(c, xs[i], bottom + 6, xs[i + 1], bottom + 6, bottom + 6, v.Scale, 0);
                    if (xs.Count > 2) Dim(c, xs.First(), bottom + 2, xs.Last(), bottom + 2, bottom + 2, v.Scale, 0);
                    for (int i = 0; i + 1 < ys.Count; i++) Dim(c, left + 6, ys[i], left + 6, ys[i + 1], left + 6, v.Scale, Math.PI / 2);
                    if (ys.Count > 2) Dim(c, left + 2, ys.First(), left + 2, ys.Last(), left + 2, v.Scale, Math.PI / 2);
                }
            }

            // tabela de dados (detalhes)
            if (v.Info.Count > 0)
            {
                double tx = right + (v.CallW > 0 ? v.DimR + v.CallW + 6 : v.DimR) + 5, ty = top - 3;
                Text(c, "DADOS", tx, ty, TxCota, 0, LyTitulo);
                ty -= 6;
                foreach (var line in v.Info)
                    foreach (var ln in DrawStd.WrapW(line, TxNota, 88)) { Text(c, ln, tx, ty, TxNota); ty -= TxNota * 1.7; }
            }
        }

        /// <summary>Balão "pílula" (retângulo de pontas arredondadas) com texto centralizado.</summary>
        static void Pill(Ctx c, double cx, double cy, double w, double h, string text, double th)
        {
            double r = h / 2, x0 = cx - w / 2 + r, x1 = cx + w / 2 - r;
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(x0 + c.Off.X, cy - r + c.Off.Y), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(x1 + c.Off.X, cy - r + c.Off.Y), 1, 0, 0);
            pl.AddVertexAt(2, new Point2d(x1 + c.Off.X, cy + r + c.Off.Y), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(x0 + c.Off.X, cy + r + c.Off.Y), 1, 0, 0);
            pl.Closed = true;
            Add(c, pl, LyTexto);
            var t = new DBText { TextString = text, Height = th, TextStyleId = c.Txt, WidthFactor = DrawStd.TxFator };
            t.HorizontalMode = TextHorizontalMode.TextCenter; t.VerticalMode = TextVerticalMode.TextVerticalMid;
            t.Position = t.AlignmentPoint = P(c, cx, cy);
            Add(c, t, LyTexto);
            try { t.AdjustAlignment(c.Db); } catch (System.Exception exD) { Diag.Note(exD); }
        }

        public static string ViewStyle = "conceitual";
        public static string LevelSide = "esquerda";     // símbolo de nível: esquerda | direita | ambos   // de catalogo\plotagem.cfg (vistas=oculto|conceitual|realista)

        /// <summary>Estilo das vistas na plotagem: conceitual (faces na cor da camada, como as pranchas HN) ou linhas ocultas.</summary>
        static void ApplyShade(Ctx c, Viewport vp, SheetView v)
        {
            // v0.6: detalhes também sombreados (faces na cor da camada + arestas) — o DWG e o PDF saem "cheios", não em arame
            bool shaded = v.Kind != ViewKind.Locacao && ViewStyle != "oculto";
            if (shaded)
            {
                try
                {
                    var dict = (DBDictionary)c.Tr.GetObject(c.Db.VisualStyleDictionaryId, OpenMode.ForRead);
                    string name = ViewStyle == "realista" ? "Realistic" : "Conceptual";
                    if (dict.Contains(name))
                    {
                        ObjectId vs = dict.GetAt(name);
                        var t = vp.GetType();
                        t.GetProperty("VisualStyleId")?.SetValue(vp, vs, null);
                        var spEnum = typeof(ShadePlotType);
                        if (Enum.IsDefined(spEnum, "VisualStyle")) vp.ShadePlot = (ShadePlotType)Enum.Parse(spEnum, "VisualStyle");
                        else vp.ShadePlot = (ShadePlotType)Enum.Parse(spEnum, "AsDisplayed");
                        t.GetProperty("ShadePlotId")?.SetValue(vp, vs, null);
                        return;
                    }
                }
                catch (System.Exception exD) { Diag.Note(exD); }
            }
            try { vp.ShadePlot = ShadePlotType.Hidden; } catch (System.Exception exD) { Diag.Note(exD); }
        }

        static ProjectData _proj;
        static ProjectData Proj(Ctx c)
        {
            try { return _proj ?? (_proj = DwgStore.LoadProject(c.Db, c.Tr)); } catch { return null; }
        }
        public static void ResetCache() => _proj = null;

        /// <summary>Cota na folha mostrando a medida no modelo (fator = escala).</summary>
        static void Dim(Ctx c, double x1, double y1, double x2, double y2, double line, double scale, double rot, string text = null)
        {
            Point3d a = P(c, x1, y1), b = P(c, x2, y2);
            Point3d dl = rot == 0 ? P(c, (x1 + x2) / 2, line) : P(c, line, (y1 + y2) / 2);
            var d = new RotatedDimension(rot, a, b, dl, text ?? "", c.Dim);
            Add(c, d, LyCotas);
            d.Dimlfac = scale;
            // cota pequena: o número não cabe entre as chamadas; fica centrado no trecho, alternando acima e abaixo da linha
            var t = (c.DimOcc ?? (c.DimOcc = new DimTexts())).Place(x1, y1, x2, y2, line, rot != 0, text, scale, TxCota);
            if (t != null)
            {
                try { d.Dimtmove = 2; d.TextPosition = P(c, t[0], t[1]); d.UsingDefaultTextPosition = false; }
                catch (System.Exception exD) { Diag.Note(exD); }
            }
        }

        // ------------------------------------------------ lista de material na folha

        /// <summary>Texto em uma linha, ou em duas quando passa da largura (quebra no espaço que deixa as duas linhas mais curtas).</summary>
        internal static string[] Quebra2(string s, double largura, double h)
        {
            if (DrawStd.TextW(s, h) <= largura) return new[] { s };
            string[] melhor = null; double pior = double.MaxValue;
            for (int i = 1; i < s.Length - 1; i++)
            {
                if (s[i] != ' ') continue;
                string a = s.Substring(0, i).TrimEnd(), b = s.Substring(i + 1).TrimStart();
                double m = Math.Max(DrawStd.TextW(a, h), DrawStd.TextW(b, h));
                if (m < pior) { pior = m; melhor = new[] { a, b }; }
            }
            if (melhor != null) return melhor;
            int k = Math.Max(1, s.Length / 2);
            return new[] { s.Substring(0, k), s.Substring(k) };
        }

        static void DrawBom(Ctx c, SheetPage page, SheetSet set)
        {
            var u = SheetFormats.Usable(page.Format);
            double x0 = u[0] + (u[2] - u[0]) * 0.58, x1 = u[2], y = u[3] - 4;
            ModelSnapshot snap;
            try { snap = ModelReader.Snapshot(c.Db); } catch { return; }
            var rows = MarkList.Build(snap.Members.Select(m => m.Data));
            var parts = Bom.BuildParts(snap.Parts.Select(p => p.Data));
            double w = x1 - x0;
            double[] cols = { 0, 0.09, 0.15, 0.40, 0.58, 0.69, 0.79, 0.90, 1.0 };
            string[] hdr = { "MARCA", "QTD", "PERFIL", "MATERIAL", "COMPR. (mm)", "kg/UN", "kg TOTAL", "PINT. (m²)" };
            Text(c, "LISTA DE MATERIAL — PERFIS, POR MARCA", x0, y, TxCota, 0, LyTitulo); y -= 5;
            double rh = 5.5;
            // 2.20.8: texto mais largo que a coluna quebra em duas linhas, e a linha da tabela fica mais alta
            // (no ZWCAD, "COMPR. (mm)" encostava em "kg/UN" e a descrição longa do chumbador no material; decisão do dono em 18/12/2026)
            void Row(string[] vals, bool header)
            {
                var cel = new List<string[]>();
                for (int i = 0; i < vals.Length; i++)
                {
                    double livre = w * ((i + 1 < cols.Length ? cols[i + 1] : 1.0) - cols[i]) - 2;
                    cel.Add(Quebra2(vals[i] ?? "", livre, TxNota));
                }
                double h = cel.Any(q => q.Length > 1) ? 2 * TxNota + 3.5 : rh;
                Rect(c, x0, y - h, x1, y);
                for (int i = 0; i < vals.Length; i++)
                {
                    if (i > 0) Line(c, x0 + w * cols[i], y - h, x0 + w * cols[i], y);
                    if (cel[i].Length == 1) Text(c, cel[i][0], x0 + w * cols[i] + 1, h > rh ? y - h / 2 - TxNota / 2 : y - rh + 1.5, TxNota, 0, header ? LyTitulo : LyTexto);
                    else
                    {
                        Text(c, cel[i][0], x0 + w * cols[i] + 1, y - 1.2 - TxNota, TxNota, 0, header ? LyTitulo : LyTexto);
                        Text(c, cel[i][1], x0 + w * cols[i] + 1, y - h + 1.2, TxNota, 0, header ? LyTitulo : LyTexto);
                    }
                }
                y -= h;
            }
            Row(hdr, true);
            foreach (var r in rows)
            {
                if (y < u[1] + 40) { Text(c, "(lista completa no arquivo Excel: comando HN_LISTA)", x0, y - 4, TxNota); y -= 8; break; }
                Row(new[] { r.Mark, r.Count.ToString(), r.Profile, r.Material, r.LengthMm.ToString("N0", Br), r.KgUnit.ToString("N1", Br), r.KgTotal.ToString("N1", Br), r.PaintM2.ToString("N2", Br) }, false);
            }
            double kgP = MarkList.TotalKg(rows), m2 = MarkList.TotalPaint(rows);
            Text(c, $"Subtotal perfis: {kgP.ToString("N0", Br)} kg  ·  Pintura: {m2.ToString("N1", Br)} m²", x1, y - 5, TxCota, 2, LyTitulo);
            y -= 10;
            cols = new[] { 0, 0.14, 0.42, 0.62, 0.70, 0.84, 1.0 };
            if (parts.Count > 0 && y > u[1] + 30)
            {
                Text(c, "CHAPAS, FIXAÇÃO E ACESSÓRIOS", x0, y, TxCota, 0, LyTitulo); y -= 5;
                Row(new[] { "TIPO", "ITEM", "MATERIAL", "QTD", "QUANT.", "PESO (kg)" }, true);
                foreach (var r in parts)
                {
                    if (y < u[1] + 15) break;
                    Row(new[] { r.Kind, r.Group, r.Material, r.Count.ToString(), r.Quantity.ToString(r.Unit == "un" ? "N0" : "N2", Br) + " " + r.Unit, r.TotalKg > 0 ? r.TotalKg.ToString("N1", Br) : "—" }, false);
                }
                double kgL = parts.Where(r => r.Kind != "Telhas").Sum(r => r.TotalKg);
                Text(c, $"Subtotal ligações: {kgL.ToString("N0", Br)} kg  ·  TOTAL GERAL DE AÇO: {(kgP + kgL).ToString("N0", Br)} kg", x1, y - 5, TxCota, 2, LyTitulo);
            }
        }
    }
}
