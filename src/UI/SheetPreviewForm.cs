using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Pré-visualização das pranchas antes de gerar: lista de pranchas, folha desenhada em escala com moldura,
    /// carimbo e notas ao vivo; as vistas podem ser arrastadas, ter a escala e o título trocados.
    /// Aba Carimbo e aba Notas editam os textos que vão para todas as pranchas.
    /// </summary>
    public class SheetPreviewForm : Form
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        SheetSet _set;
        readonly Func<string, SheetSet> _replan;
        readonly ListBox pages = new ListBox { IntegralHeight = false, Font = Theme.Base, BorderStyle = BorderStyle.FixedSingle };
        readonly SheetCanvas canvas = new SheetCanvas();
        readonly ComboBox cFormat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
        readonly ComboBox cScale = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        readonly TextBox tTitle = new TextBox { Width = 330 };
        readonly TextBox tPageTitle = new TextBox { Width = 330 };
        readonly Label lView = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted };
        readonly TextBox tNotes = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Font = Theme.Small, AcceptsReturn = true };
        readonly Dictionary<string, TextBox> cb = new Dictionary<string, TextBox>();

        public SheetSet Set => _set;

        public SheetPreviewForm(SheetSet set, Func<string, SheetSet> replan)
        {
            _set = set; _replan = replan;
            Text = "HN METAL DET — Pré-visualização das pranchas";
            Font = Theme.Base; BackColor = Theme.Concrete;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; MinimizeBox = false;
            ClientSize = new Size(1260, 800); MinimumSize = new Size(1000, 680);
            KeyPreview = true;
            Controls.Add(BuildBottom());
            Controls.Add(BuildRight());
            Controls.Add(BuildLeft());
            canvas.Dock = DockStyle.Fill;
            Controls.Add(canvas);
            canvas.BringToFront();
            Controls.Add(Theme.HeaderBand("Pré-visualização das pranchas", "Arraste as vistas, ajuste escala e títulos, preencha o carimbo — depois gere os layouts em escala"));

            canvas.SelectionChanged += () => ShowView();
            canvas.Moved += () => ShowView();
            pages.SelectedIndexChanged += (s, e) => { canvas.Page = pages.SelectedItem as SheetPage; canvas.Set = _set; ShowPage(); };
            foreach (var f in SheetFormats.Names) cFormat.Items.Add(f);
            cFormat.SelectedItem = set.Format;
            cFormat.SelectedIndexChanged += (s, e) =>
            {
                if (cFormat.SelectedItem is string f && f != _set.Format)
                {
                    ReadBack();
                    var keep = _set;
                    _set = _replan(f);
                    _set.Carimbo = keep.Carimbo; _set.Notes = keep.Notes;
                    FillPages();
                }
            };
            foreach (var s in SheetPlanner.Scales) cScale.Items.Add("1:" + s.ToString("0", Br));
            cScale.SelectedIndexChanged += (s, e) =>
            {
                var v = canvas.Selected;
                if (v == null || cScale.SelectedIndex < 0) return;
                double ns = SheetPlanner.Scales[cScale.SelectedIndex];
                if (Math.Abs(ns - v.Scale) > 0.01) { v.Scale = ns; canvas.Invalidate(); ShowView(); }
            };
            tTitle.TextChanged += (s, e) => { if (canvas.Selected != null) { canvas.Selected.Title = tTitle.Text; canvas.Invalidate(); } };
            tPageTitle.TextChanged += (s, e) => { if (canvas.Page != null) { canvas.Page.Title = tPageTitle.Text; canvas.Invalidate(); pages.Invalidate(); } };
            KeyDown += (s, e) =>
            {
                var v = canvas.Selected; if (v == null || ActiveControl is TextBox) return;
                double st = e.Shift ? 10 : 1;
                if (e.KeyCode == Keys.Left) v.PaperX -= st; else if (e.KeyCode == Keys.Right) v.PaperX += st;
                else if (e.KeyCode == Keys.Up) v.PaperY += st; else if (e.KeyCode == Keys.Down) v.PaperY -= st; else return;
                e.Handled = true; canvas.Invalidate(); ShowView();
            };
            FillPages();
        }

        Control BuildLeft()
        {
            var p = new Panel { Dock = DockStyle.Left, Width = 250, Padding = new Padding(10, 8, 6, 8) };
            var l = new Label { Text = "PRANCHAS", Font = Theme.Section, ForeColor = Theme.TextMuted, Dock = DockStyle.Top, Height = 20 };
            pages.Dock = DockStyle.Fill;
            pages.DrawMode = DrawMode.OwnerDrawFixed; pages.ItemHeight = 38;
            pages.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                var pg = (SheetPage)pages.Items[e.Index];
                bool sel = (e.State & DrawItemState.Selected) != 0;
                using (var br = new SolidBrush(sel ? Theme.AccentSoft : Theme.Paper)) e.Graphics.FillRectangle(br, e.Bounds);
                if (sel) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, pg.Number + " - " + (_set?.Carimbo.Prefixo ?? ""), Theme.Bold, new Point(e.Bounds.X + 6, e.Bounds.Y + 3), Theme.Text);
                TextRenderer.DrawText(e.Graphics, pg.Title, Theme.Small, new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 20, e.Bounds.Width - 10, 16), Theme.TextMuted, TextFormatFlags.EndEllipsis);
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            };
            var fmt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, FlowDirection = FlowDirection.LeftToRight };
            fmt.Controls.Add(new Label { Text = "Formato", AutoSize = true, Margin = new Padding(0, 7, 6, 0) });
            fmt.Controls.Add(cFormat);
            p.Controls.Add(pages); p.Controls.Add(fmt); p.Controls.Add(l);
            return p;
        }

        Control BuildRight()
        {
            var tabs = new TabControl { Dock = DockStyle.Right, Width = 380 };
            // ---- vista
            var tv = new TabPage("Vista") { BackColor = Theme.Concrete, Padding = new Padding(10) };
            var fv = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            fv.Controls.Add(Theme.FieldLabel("Título da prancha (carimbo)"));
            fv.Controls.Add(tPageTitle);
            fv.Controls.Add(Theme.FieldLabel("Vista selecionada — título"));
            fv.Controls.Add(tTitle);
            fv.Controls.Add(Theme.FieldLabel("Escala"));
            fv.Controls.Add(cScale);
            fv.Controls.Add(lView);
            fv.Controls.Add(Theme.HelpText("Clique numa vista na folha para selecionar. Arraste para mover (setas movem 1 mm; Shift+setas, 10 mm). Vista em vermelho invade a moldura, o carimbo ou outra vista."));
            var bAuto = Theme.FlatButton("Reorganizar esta prancha", false, 200);
            bAuto.Click += (s, e) => { if (canvas.Page != null) { SheetPlanner.Pack(canvas.Page, _set.Format); canvas.Invalidate(); ShowView(); } };
            fv.Controls.Add(bAuto);
            var bMerge = Theme.FlatButton("Unir com a próxima prancha", false, 200);
            bMerge.Click += (s, e) =>
            {
                int i = pages.SelectedIndex;
                if (i < 0 || i + 1 >= _set.Pages.Count) return;
                SheetPlanner.MergeWithNext(_set, i);
                FillPagesKeep(i);
            };
            fv.Controls.Add(bMerge);
            var bOpt = Theme.FlatButton("Otimizar folhas (juntar tudo que couber)", true, 300);
            bOpt.Click += (s, e) =>
            {
                int before = _set.Pages.Count;
                int after = SheetPlanner.Optimize(_set);
                FillPagesKeep(0);
                MessageBox.Show(this, $"{before} → {after} prancha(s). Confira as vistas em vermelho (fora da área ou sobrepostas) e ajuste a escala se precisar.", "HN METAL DET");
            };
            fv.Controls.Add(bOpt);
            fv.Controls.Add(Theme.HelpText("Unir: as vistas da prancha seguinte vêm para esta e são reorganizadas. Se não couberem, aparecem em vermelho: diminua a escala de alguma vista."));
            tv.Controls.Add(fv);
            // ---- carimbo
            var tc = new TabPage("Carimbo") { BackColor = Theme.Concrete, Padding = new Padding(10) };
            var fc = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            void F(string key, string label)
            {
                fc.Controls.Add(Theme.FieldLabel(label));
                var t = new TextBox { Width = 330 };
                t.TextChanged += (s, e) => { ReadBack(); canvas.Invalidate(); };
                cb[key] = t; fc.Controls.Add(t);
            }
            F("obra", "Obra"); F("local", "Endereço"); F("cliente", "Proprietário"); F("projeto", "Projeto (fase: EXECUTIVO, BÁSICO...)");
            F("resp", "Responsável técnico"); F("crea", "CREA"); F("desenho", "Desenho (desenhista)"); F("disciplina", "Faixa lateral (ex.: PROJETO ESTRUTURAL)");
            F("prefixo", "Sigla das pranchas (ex.: ESTMET)"); F("rev", "Revisão (ex.: 00)"); F("data", "Data"); F("revdesc", "Descrição da revisão");
            tc.Controls.Add(fc);
            // ---- notas
            var tn = new TabPage("Notas") { BackColor = Theme.Concrete, Padding = new Padding(10) };
            tNotes.Dock = DockStyle.Fill;
            tNotes.TextChanged += (s, e) => { ReadBack(); canvas.Invalidate(); };
            var hn = Theme.HelpText("Uma nota por linha. Montadas a partir do modelo (aços, parafusos, chumbadores, solda, ligações, proteção, tolerâncias, normas). Saem em todas as pranchas.");
            hn.Dock = DockStyle.Top;
            tn.Controls.Add(tNotes); tn.Controls.Add(hn);
            tabs.TabPages.Add(tv); tabs.TabPages.Add(tc); tabs.TabPages.Add(tn);
            return tabs;
        }

        Control BuildBottom()
        {
            var p = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Theme.ConcreteDark };
            var bGo = Theme.FlatButton("Gerar pranchas no desenho", true, 230);
            var bCancel = Theme.FlatButton("Cancelar", false, 100);
            var lh = Theme.FitLabel("As pranchas viram layouts com janelas olhando o modelo 3D em escala. Mudou o modelo depois? Gere de novo.");
            lh.Location = new Point(14, 18);
            bGo.Anchor = AnchorStyles.Right | AnchorStyles.Top; bCancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            p.Controls.Add(lh); p.Controls.Add(bGo); p.Controls.Add(bCancel);
            p.Resize += (s, e) =>
            {
                bCancel.Location = new Point(p.Width - 114, 12); bGo.Location = new Point(p.Width - 354, 12);
                lh.Width = Math.Max(60, bGo.Left - 24 - lh.Left);     // nunca passa por baixo dos botões
            };
            bGo.Click += (s, e) =>
            {
                ReadBack();
                var bad = _set.Pages.SelectMany(pg => pg.Views.Where(v => canvas.IsBad(pg, v)).Select(v => pg.Number)).Distinct().ToList();
                if (bad.Count > 0 && MessageBox.Show(this, "Há vistas fora da área útil ou sobrepostas nas pranchas " + string.Join(", ", bad) + ". Gerar mesmo assim?", "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (string.IsNullOrWhiteSpace(_set.Carimbo.Obra) && MessageBox.Show(this, "O campo Obra do carimbo está vazio. Gerar mesmo assim?", "HN METAL DET", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                DialogResult = DialogResult.OK; Close();
            };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            return p;
        }

        void FillPagesKeep(int sel)
        {
            pages.Items.Clear();
            foreach (var pg in _set.Pages) pages.Items.Add(pg);
            canvas.Set = _set;
            if (pages.Items.Count > 0) pages.SelectedIndex = Math.Min(Math.Max(0, sel), pages.Items.Count - 1);
        }

        bool _filling;
        void FillPages()
        {
            _filling = true;
            var c = _set.Carimbo;
            cb["obra"].Text = c.Obra; cb["cliente"].Text = c.Cliente; cb["local"].Text = c.Local; cb["resp"].Text = c.Responsavel; cb["crea"].Text = c.Crea;
            cb["projeto"].Text = c.Projeto; cb["prefixo"].Text = c.Prefixo; cb["rev"].Text = c.Revisao; cb["data"].Text = c.Data; cb["revdesc"].Text = c.RevDescricao;
            cb["desenho"].Text = c.Desenho; cb["disciplina"].Text = c.Disciplina;
            tNotes.Text = string.Join(Environment.NewLine, _set.Notes);
            _filling = false;
            pages.Items.Clear();
            foreach (var pg in _set.Pages) pages.Items.Add(pg);
            canvas.Set = _set;
            if (pages.Items.Count > 0) pages.SelectedIndex = 0;
        }

        void ReadBack()
        {
            if (_filling) return;
            var c = _set.Carimbo;
            c.Obra = cb["obra"].Text; c.Cliente = cb["cliente"].Text; c.Local = cb["local"].Text; c.Responsavel = cb["resp"].Text; c.Crea = cb["crea"].Text;
            c.Projeto = cb["projeto"].Text; c.Revisao = cb["rev"].Text; c.Data = cb["data"].Text; c.RevDescricao = cb["revdesc"].Text;
            c.Desenho = cb["desenho"].Text; c.Disciplina = cb["disciplina"].Text;
            string pre = cb["prefixo"].Text.Trim();
            if (pre.Length > 0 && pre != c.Prefixo) { c.Prefixo = pre; pages.Invalidate(); }
            _set.Notes = tNotes.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        void ShowPage()
        {
            _filling = true;
            tPageTitle.Text = canvas.Page?.Title ?? "";
            _filling = false;
            canvas.Selected = canvas.Page?.Views.FirstOrDefault();
            ShowView();
        }

        void ShowView()
        {
            var v = canvas.Selected;
            tTitle.Enabled = cScale.Enabled = v != null;
            if (v == null) { lView.Text = ""; return; }
            if (tTitle.Text != v.Title) tTitle.Text = v.Title;
            int i = Array.IndexOf(SheetPlanner.Scales, v.Scale);
            if (cScale.SelectedIndex != i) cScale.SelectedIndex = i;
            lView.Text = $"Na folha: {v.PaperW:0} × {v.PaperH:0} mm, centro em ({v.PaperX:0}; {v.PaperY:0})" + (canvas.IsBad(canvas.Page, v) ? "\n⚠ Fora da área útil ou sobreposta." : "");
            lView.ForeColor = canvas.IsBad(canvas.Page, v) ? Theme.Error : Theme.TextMuted;
        }
    }

    /// <summary>Folha desenhada em escala, com vistas arrastáveis.</summary>
    public class SheetCanvas : Control
    {
        public SheetSet Set;
        SheetPage _page;
        public SheetPage Page { get => _page; set { _page = value; Invalidate(); } }
        public SheetView Selected;
        public event Action SelectionChanged, Moved;
        double _k, _ox, _oy;     // px por mm e origem
        bool _drag; PointF _start; double _vx, _vy;

        public SheetCanvas()
        {
            DoubleBuffered = true; BackColor = Theme.Dark ? Color.FromArgb(10, 15, 18) : Color.FromArgb(90, 101, 107);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        PointF Px(double x, double y) => new PointF((float)(_ox + x * _k), (float)(_oy - y * _k));
        void Mm(Point p, out double x, out double y) { x = (p.X - _ox) / _k; y = (_oy - p.Y) / _k; }

        /// <summary>Janela + espaço de cotas, balões e título.</summary>
        static RectangleF Outer(SheetView v) => new RectangleF((float)(v.PaperX - v.PaperW / 2 - v.ReserveLeft), (float)(v.PaperY - v.PaperH / 2 - v.ReserveBottom + 4), (float)(v.PaperW + v.ReserveLeft + v.ExtraRight), (float)(v.PaperH + v.ReserveBottom + v.ReserveTop - 4));

        static RectangleF Box(SheetView v) => new RectangleF((float)(v.PaperX - v.PaperW / 2), (float)(v.PaperY - v.PaperH / 2), (float)v.PaperW, (float)v.PaperH);

        public bool IsBad(SheetPage pg, SheetView v)
        {
            if (pg == null || v == null) return false;
            var u = SheetFormats.Usable(pg.Format);
            var b = Box(v);
            if (b.Left - (float)v.ReserveLeft < u[0] - 0.5 || b.Bottom > u[3] + 0.5 || b.Top - (float)v.ReserveBottom + 4 < u[1] - 0.5 || b.Right > u[2] + 0.5) return true;
            var bx = Outer(v);
            foreach (var o in pg.Views)
                if (o != v && bx.IntersectsWith(Outer(o))) { var i = RectangleF.Intersect(bx, Outer(o)); if (i.Width > 1 && i.Height > 1) return true; }
            return false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_page == null) { TextRenderer.DrawText(g, "Nenhuma prancha (o modelo está vazio?)", Theme.Big, ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
            double W = _page.W, H = _page.H;
            _k = Math.Min((Width - 40) / W, (Height - 40) / H);
            _ox = (Width - W * _k) / 2; _oy = (Height + H * _k) / 2;
            var paper = RectangleF.FromLTRB(Px(0, H).X, Px(0, H).Y, Px(W, 0).X, Px(W, 0).Y);
            using (var sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(sh, paper.X + 4, paper.Y + 4, paper.Width, paper.Height);
            g.FillRectangle(Brushes.White, paper);
            double m = SheetFormats.Margin(_page.Format), ml = SheetFormats.MarginLeft, col = SheetFormats.RightColumn(_page.Format), ch = SheetFormats.CarimboH(_page.Format);
            using (var thick = new Pen(Color.Black, Math.Max(1f, (float)(0.5 * _k))))
            using (var thin = new Pen(Color.Gray, 1f))
            {
                Rect(g, thick, ml, m, W - m, H - m);
                double x0 = W - m - col, x1 = W - m, band = 13.6, xb = x0 + band;
                var cbk = Set?.Carimbo ?? new TitleBlock();
                // carimbo HN: faixa cinza vertical, revisão, logo, título, obra/endereço/proprietário, projeto, prancha
                using (var gb = new SolidBrush(Color.FromArgb(200, 200, 202))) g.FillRectangle(gb, RectangleF.FromLTRB(Px(x0, m + ch).X, Px(x0, m + ch).Y, Px(xb, m).X, Px(xb, m).Y));
                Rect(g, thick, x0, m, x1, m + ch);
                double y = m + ch, k = ch / 161.5;
                void HL(double yy) => g.DrawLine(thin, Px(xb, yy), Px(x1, yy));
                HL(y - 12.9 * k); Txt(g, "REVISÃO:   " + cbk.Revisao, xb + 80, y - 5, 3.0, Color.Black, false, false, x1 - xb - 82); y -= 12.9 * k;
                HL(y - 48.4 * k); g.DrawLine(thin, Px(xb + 57.2, y), Px(xb + 57.2, y - 48.4 * k));
                Txt(g, "HN", xb + 14, y - 14, 14, Color.Black, true);
                Txt(g, "HENRIQUE NERY", xb + 4, y - 40 * k, 4.2, Color.Black, true, false, 52); y -= 48.4 * k;
                HL(y - 26 * k); Txt(g, "TÍTULO:", xb + 8, y - 1.5, 1.8, Color.Gray, false);
                Txt(g, "• " + cbk.Assunto + ": " + _page.Title, xb + 6, y - 12 * k, 3.0, Color.Black, false, false, x1 - xb - 8); y -= 26 * k;
                foreach (var row in new[] { ("OBRA:", cbk.Obra), ("ENDEREÇO:", cbk.Local), ("PROPRIETÁRIO:", cbk.Cliente) })
                { HL(y - 10 * k); Txt(g, row.Item1, xb + 8, y - 3, 1.8, Color.Gray, false); Txt(g, row.Item2, xb + 31, y - 4, 3.0, Color.Black, false, false, x1 - xb - 33); y -= 10 * k; }
                double xPr = x1 - 49;
                g.DrawLine(thin, Px(xPr, y), Px(xPr, m));
                Txt(g, "PROJETO: " + cbk.Projeto, xb + 1.5, y - 2, 2.4, Color.Black, false, false, xPr - xb - 3);
                Txt(g, cbk.Responsavel, xb + 52, y - 22 * k, 2.0, Color.Black, false, false, xPr - xb - 54);
                Txt(g, cbk.Crea, xb + 70, y - 27 * k, 1.7, Color.DimGray, false, false, xPr - xb - 72);
                Txt(g, _page.Number, xPr + 12, m + 30 * k, 14, Color.Black, false);
                y -= 34.2 * k; g.DrawLine(thin, Px(xb, y), Px(xPr, y));
                Txt(g, "DESENHO: " + cbk.Desenho + "     DATA: " + cbk.Data, xb + 2, y - 2, 1.9, Color.Black, false, false, xPr - xb - 4);
                // notas acima do carimbo
                double ny = H - m - 6, nb2 = m + ch + 8;
                int max = (int)((col - 8) / 1.25);
                foreach (var raw in Set?.Notes ?? new List<string>())
                {
                    if (ny < nb2) break;
                    string s = raw.Trim();
                    if (s.StartsWith("# ")) { ny -= 1; Txt(g, s.Substring(2), x0 + 2, ny, 2.8, Color.Black, true, false, col - 4); ny -= 4.5; continue; }
                    if (s.StartsWith("## ")) { Txt(g, s.Substring(3), x0 + 3, ny, 2.0, Color.Black, false, false, col - 5); ny -= 3.2; continue; }
                    if (s == ProjectNotes.WeldTable) { g.DrawRectangle(thin, Px(x0 + 6, ny).X, Px(x0 + 6, ny).Y, (float)((col - 12) * _k), (float)(22 * _k)); Txt(g, "tabela de filete mínimo (NBR 8800 Tab. 10)", x0 + 9, ny - 4, 1.8, Color.DimGray, false); ny -= 25; continue; }
                    while (s.Length > 0 && ny > nb2)
                    {
                        string part = s.Length > max ? s.Substring(0, max) : s;
                        Txt(g, part, x0 + 3, ny, 2.0, Color.DimGray, false, false, col - 5);
                        s = s.Substring(part.Length); ny -= 3.1;
                    }
                    ny -= 0.8;
                }
            }
            // vistas
            foreach (var v in _page.Views)
            {
                var b = Box(v);
                var r = RectangleF.FromLTRB(Px(b.Left, b.Bottom).X, Px(b.Left, b.Bottom).Y, Px(b.Right, b.Top).X, Px(b.Right, b.Top).Y);
                bool bad = IsBad(_page, v), sel = v == Selected;
                var state = g.Save();
                g.SetClip(r);
                if (v.Prims != null && v.Prims.Count > 0) DrawPrims(g, v);
                else
                    using (var pen = new Pen(Color.FromArgb(40, 40, 40), 1f))
                        foreach (var l in v.Lines)
                            g.DrawLine(pen, Px(v.PaperX + l[0] / v.Scale, v.PaperY + l[1] / v.Scale), Px(v.PaperX + l[2] / v.Scale, v.PaperY + l[3] / v.Scale));
                g.Restore(state);
                using (var pen = new Pen(bad ? Theme.Error : sel ? Theme.Cyan : Color.FromArgb(170, 200, 210), sel || bad ? 2f : 1f) { DashStyle = sel ? DashStyle.Solid : DashStyle.Dash })
                    g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
                Txt(g, v.Title, v.PaperX, b.Top - 6 + 2.6, 3, bad ? Theme.Error : Color.Black, true, true, Math.Max(30, b.Width));
                Txt(g, "ESCALA 1/" + v.Scale.ToString("0"), v.PaperX, b.Top - 11 + 2.2, 2.2, Color.DimGray, false, true);
            }
        }

        static Color C(byte[] c) => Color.FromArgb(c[0], c[1], c[2]);

        /// <summary>Vista 2D própria na pré-visualização: mesmos preenchimentos e hachuras que vão para a prancha.</summary>
        void DrawPrims(Graphics g, SheetView v)
        {
            PointF Q(double x, double y) => Px(v.PaperX + x / v.Scale, v.PaperY + y / v.Scale);
            bool tiny = _k / v.Scale < 0.02;                    // muito pequeno na tela: só preenchimento
            foreach (var p in v.Prims)
            {
                var dark = Draw2D.Dark(p.Rgb);
                if (p.Kind == 2)
                {
                    var c0 = Q(p.Pts[0], p.Pts[1]); float r = (float)(p.R / v.Scale * _k);
                    if (r > 0.6f) using (var pen = new Pen(C(dark), 1f)) g.DrawEllipse(pen, c0.X - r, c0.Y - r, 2 * r, 2 * r);
                    continue;
                }
                var pts = new PointF[p.Pts.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = Q(p.Pts[2 * i], p.Pts[2 * i + 1]);
                if (p.Kind == 1)
                {
                    if (tiny || pts.Length < 2) continue;
                    using (var pen = new Pen(C(p.Hidden ? Draw2D.Tint(dark, 0.3) : dark), 1f))
                    {
                        if (p.Hidden) pen.DashStyle = DashStyle.Dash;
                        g.DrawLines(pen, pts);
                    }
                    continue;
                }
                if (pts.Length < 3) continue;
                switch (p.Fill)
                {
                    case Fill2D.Tint: using (var b = new SolidBrush(C(Draw2D.Tint(p.Rgb)))) g.FillPolygon(b, pts); break;
                    case Fill2D.Section:
                        using (var b = new HatchBrush(HatchStyle.WideUpwardDiagonal, C(dark), C(Draw2D.Tint(p.Rgb, 0.75)))) g.FillPolygon(b, pts);
                        break;
                    case Fill2D.Concrete:
                        using (var b = new HatchBrush(HatchStyle.DottedGrid, Color.FromArgb(120, 120, 118), Color.FromArgb(222, 222, 220))) g.FillPolygon(b, pts);
                        break;
                }
                if (p.Outline) using (var pen = new Pen(C(dark), 1f)) g.DrawPolygon(pen, pts);
            }
            // chamadas (coluna à direita, como na prancha) e solda (simplificado)
            using (var lp = new Pen(Color.FromArgb(60, 60, 60), 1f))
            {
                double colX = v.PaperX + v.PaperW / 2 + v.DimR + 8;
                var cs = v.Callouts.Select(co => new { ax = v.PaperX + co.Item1 / v.Scale, ay = v.PaperY + co.Item2 / v.Scale, t = co.Item3 }).OrderByDescending(q => q.ay).ToList();
                var ys = cs.Select(q => q.ay + DrawStd.CallRise).ToList();
                for (int i = 1; i < ys.Count; i++) if (ys[i] > ys[i - 1] - DrawStd.CallStep) ys[i] = ys[i - 1] - DrawStd.CallStep;
                if (ys.Count > 0) { double sh = Math.Max(0, cs.Average(q => q.ay + DrawStd.CallRise) - ys.Average()); for (int i = 0; i < ys.Count; i++) ys[i] += sh; }
                for (int i = 0; i < cs.Count; i++)
                {
                    var q = cs[i];
                    double kx = Math.Max(q.ax, Math.Min(q.ax + Math.Abs(ys[i] - q.ay), colX - 6));
                    g.DrawLine(lp, Px(q.ax, q.ay), Px(kx, ys[i]));
                    g.DrawLine(lp, Px(kx, ys[i]), Px(colX + q.t.Length * DrawStd.TxChamada * DrawStd.CharW, ys[i]));
                    Txt(g, q.t, colX, ys[i] + 1, DrawStd.TxChamada, Color.FromArgb(40, 40, 40), false, false, 200);
                }
                foreach (var w in v.Welds)
                {
                    var a = Q(w[0], w[1]);
                    var e = new PointF(a.X - (float)(8 * _k), a.Y - (float)(8 * _k));
                    g.DrawLine(lp, a, e); g.DrawLine(lp, e, new PointF(e.X - (float)(20 * _k), e.Y));
                    g.DrawPolygon(lp, new[] { new PointF(e.X - (float)(7 * _k), e.Y), new PointF(e.X - (float)(7 * _k), e.Y + (float)(3.5 * _k)), new PointF(e.X - (float)(10.5 * _k), e.Y) });
                }
            }
        }

        void Rect(Graphics g, Pen p, double x0, double y0, double x1, double y1)
        {
            var a = Px(x0, y1); var b = Px(x1, y0);
            g.DrawRectangle(p, a.X, a.Y, b.X - a.X, b.Y - a.Y);
        }

        /// <summary>
        /// Texto em mm de papel. maxW (mm) &gt; 0: diminui a fonte até caber e, se ainda não couber, corta com "…" —
        /// assim nenhum texto do carimbo/notas passa por cima do vizinho.
        /// </summary>
        void Txt(Graphics g, string s, double x, double y, double hmm, Color c, bool bold, bool center = false, double maxW = 0)
        {
            if (string.IsNullOrEmpty(s)) return;
            float px = (float)Math.Max(4, hmm * _k * 1.3);
            float limit = maxW > 0 ? (float)(maxW * _k) : float.MaxValue;
            var style = bold ? FontStyle.Bold : FontStyle.Regular;
            var f = new Font("Segoe UI", px, style, GraphicsUnit.Pixel);
            try
            {
                var sz = g.MeasureString(s, f);
                if (sz.Width > limit)
                {
                    float npx = Math.Max(4, px * limit / sz.Width);
                    f.Dispose(); f = new Font("Segoe UI", npx, style, GraphicsUnit.Pixel); px = npx;
                    while (s.Length > 2 && g.MeasureString(s, f).Width > limit) s = s.Substring(0, s.Length - 2).TrimEnd() + "…";
                    sz = g.MeasureString(s, f);
                }
                using (var br = new SolidBrush(c))
                {
                    var p = Px(x, y);
                    if (center) p.X -= sz.Width / 2;
                    g.DrawString(s, f, br, p.X, p.Y - px * 0.9f);
                }
            }
            finally { f.Dispose(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (_page == null) return;
            Mm(e.Location, out double x, out double y);
            Selected = _page.Views.LastOrDefault(v => Box(v).Contains((float)x, (float)y)) ?? Selected;
            if (Selected != null && Box(Selected).Contains((float)x, (float)y))
            { _drag = true; _start = new PointF((float)x, (float)y); _vx = Selected.PaperX; _vy = Selected.PaperY; Cursor = Cursors.SizeAll; }
            SelectionChanged?.Invoke();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag || Selected == null) return;
            Mm(e.Location, out double x, out double y);
            Selected.PaperX = Math.Round(_vx + x - _start.X);
            Selected.PaperY = Math.Round(_vy + y - _start.Y);
            Invalidate();
            Moved?.Invoke();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _drag = false; Cursor = Cursors.Default; }
    }
}
