using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI.Proposta
{
    /// <summary>
    /// PROPOSTA — janela dos assistentes e ligações (mesma assinatura do SchemaForm). Mesmos campos, padrões, verificações
    /// e desenhos; muda só a estrutura:
    ///  · navegação lateral por seção (lista numerada, fixa) no lugar do TabControl multilinha;
    ///  · campos em grade rótulo | valor | unidade (TableLayoutPanel), ajuda logo abaixo;
    ///  · desenho em "papel" com moldura HN; verificações em tabela com coluna de norma e altura pelo conteúdo;
    ///  · rodapé único: dica, selo de estado (cor + forma) e botões; janela redimensionável e escalada por DPI.
    /// </summary>
    public class SchemaForm2 : Form
    {
        readonly ConnParams _p;
        readonly List<FieldDef> _fields;
        readonly Func<ConnParams, List<CheckItem>> _check;
        readonly Action<Graphics, Rectangle, ConnParams> _paint;
        readonly Dictionary<string, Control> _inputs = new Dictionary<string, Control>();
        readonly Dictionary<string, Control[]> _rows = new Dictionary<string, Control[]>();
        readonly List<string> _groups;
        readonly List<Panel> _pages = new List<Panel>();
        readonly Nav _nav;
        readonly Control _sectionTitle;
        readonly T2.DbPanel _preview = new T2.DbPanel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0) };
        readonly ListBox _checks = new ListBox { IntegralHeight = false, DrawMode = DrawMode.OwnerDrawVariable, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill };
        readonly T2.StateChip _chip = new T2.StateChip();
        readonly Label _counts = new Label { AutoSize = false, Dock = DockStyle.Right, Width = 150, TextAlign = ContentAlignment.MiddleRight, Font = T2.MonoS };
        readonly TableLayoutPanel _right;
        List<CheckItem> _last = new List<CheckItem>();
        int _page;
        bool _loading;
        public static Image Symbol;

        public SchemaForm2(string title, string subtitle, string tip, List<FieldDef> fields, ConnParams start,
                           Func<ConnParams, List<CheckItem>> check, Action<Graphics, Rectangle, ConnParams> paint,
                           string okText = "Aplicar", int width = 1180, int height = 720)
        {
            _p = start.Clone(); _fields = fields; _check = check; _paint = paint;
            _groups = fields.Select(f => f.Group).Distinct().ToList();
            T2.Dialog(this, title, width, height);
            SuspendLayout();

            // ---- corpo: [seções | campos | desenho + verificações]
            bool nav = _groups.Count > 1;
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = T2.Bg, Padding = new Padding(0), Margin = new Padding(0) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, nav ? 184 : 0));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 452));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _nav = new Nav(_groups) { Dock = DockStyle.Fill, Margin = new Padding(0) };
            _nav.Selected += i => ShowPage(i);
            body.Controls.Add(_nav, 0, 0);

            var mid = new Panel { Dock = DockStyle.Fill, BackColor = T2.Paper, Margin = new Padding(0), Padding = new Padding(T2.E5, T2.E4, T2.E3, 0) };
            mid.Paint += (s, e) => { using (var p = new Pen(T2.Line)) e.Graphics.DrawLine(p, mid.Width - 1, 0, mid.Width - 1, mid.Height); };
            _sectionTitle = new T2.DbPanel { Dock = DockStyle.Top, Height = 46 };
            _sectionTitle.Paint += (s, e) =>
            {
                var g = e.Graphics;
                T2.DrawLabel(g, $"Seção {_page + 1:00} de {_groups.Count:00}", T2.Label, T2.Accent, 0, 0);
                TextRenderer.DrawText(g, _groups[_page], T2.H2, new Point(-2, T2.S(16)), T2.Ink);
            };
            foreach (var grp in _groups)
            {
                var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false, BackColor = T2.Paper };
                var tl = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, T2.E4) };
                tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
                tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
                foreach (var f in fields.Where(x => x.Group == grp)) AddField(tl, f);
                page.Controls.Add(tl);
                _pages.Add(page); mid.Controls.Add(page);
            }
            mid.Controls.Add(_sectionTitle);
            body.Controls.Add(mid, 1, 0);

            _right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(T2.E4, T2.E4, T2.E4, T2.E3), Margin = new Padding(0) };
            _right.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            _right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            _right.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            _right.Controls.Add(T2.SectionLabel("Desenho · acompanha a seção"), 0, 0);
            var pvHost = new T2.DbPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1, 3, 1, 1), Margin = new Padding(0) };
            pvHost.Paint += (s, e) => T2.Frame(pvHost, e.Graphics);
            pvHost.Controls.Add(_preview);
            _preview.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.Clear(Color.White);
                try { _paint?.Invoke(e.Graphics, new Rectangle(T2.S(10), T2.S(10), _preview.Width - T2.S(20), _preview.Height - T2.S(20)), _p); }
                catch (Exception ex) { TextRenderer.DrawText(e.Graphics, "Desenho indisponível: " + ex.Message, T2.Small, new Point(10, 10), T2.Crit); }
            };
            _right.Controls.Add(pvHost, 0, 1);
            var chkHead = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, T2.E3, 0, 0) };
            chkHead.Controls.Add(T2.SectionLabel("Verificações · NBR 8800 e boas práticas"));
            chkHead.Controls.Add(_counts); _counts.ForeColor = T2.Muted;
            _right.Controls.Add(chkHead, 0, 2);
            var chkHost = new T2.DbPanel { Dock = DockStyle.Fill, BackColor = T2.Paper, Padding = new Padding(1), Margin = new Padding(0) };
            chkHost.Paint += (s, e) => { using (var p = new Pen(T2.Line)) e.Graphics.DrawRectangle(p, 0, 0, chkHost.Width - 1, chkHost.Height - 1); };
            _checks.BackColor = T2.Paper;
            chkHost.Controls.Add(_checks);
            _right.Controls.Add(chkHost, 0, 3);
            body.Controls.Add(_right, 2, 0);

            _checks.MeasureItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= _checks.Items.Count) { e.ItemHeight = T2.S(26); return; }
                var c = (CheckItem)_checks.Items[e.Index];
                int w = Math.Max(80, _checks.ClientSize.Width - T2.S(30) - RefW);
                var sz = TextRenderer.MeasureText(c.Text, T2.Small, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                e.ItemHeight = Math.Max(T2.S(26), sz.Height + T2.S(10));
            };
            _checks.DrawItem += DrawCheck;

            // ---- rodapé: dica | selo | botões
            var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 60, ColumnCount = 3, BackColor = T2.Bg, Padding = new Padding(T2.E4, T2.E3, T2.E4, T2.E3) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Paint += (s, e) => { using (var p = new Pen(T2.Line)) e.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            var tipL = new Label { Text = tip ?? "", Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = T2.Muted, Font = T2.Small, Padding = new Padding(22, 0, T2.E4, 0), TextAlign = ContentAlignment.MiddleLeft };
            tipL.Paint += (s, e) =>
            {
                if (string.IsNullOrEmpty(tipL.Text)) return;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int cy = tipL.Height / 2;
                using (var p = new Pen(T2.Muted, 1.3f)) e.Graphics.DrawEllipse(p, 1, cy - T2.S(7), T2.S(14), T2.S(14));
                TextRenderer.DrawText(e.Graphics, "i", T2.Bold, new Rectangle(1, cy - T2.S(8), T2.S(15), T2.S(16)), T2.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            new ToolTip { AutoPopDelay = 30000 }.SetToolTip(tipL, tip ?? "");
            foot.Controls.Add(tipL, 0, 0);
            foot.Controls.Add(_chip, 1, 0);
            var btns = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0) };
            var cancel = T2.Btn("Cancelar"); var ok = T2.Btn(okText, true);
            btns.Controls.Add(cancel); btns.Controls.Add(ok);
            foot.Controls.Add(btns, 2, 0);
            CancelButton = cancel; cancel.DialogResult = DialogResult.Cancel;

            Controls.Add(body);
            Controls.Add(foot);
            Controls.Add(T2.Header(title, subtitle, Symbol));
            ResumeLayout(true);
            Load += (s, e) => { ShowPage(0); Refresh2(); };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.PageDown) ShowPage(_page + 1); else if (e.KeyCode == Keys.PageUp) ShowPage(_page - 1); };
            _right.SizeChanged += (s, e) => Refresh2();
        }

        static int RefW => T2.S(118);

        void ShowPage(int i)
        {
            _page = Math.Max(0, Math.Min(i, _pages.Count - 1));
            for (int k = 0; k < _pages.Count; k++) _pages[k].Visible = k == _page;
            _nav.Index = _page;
            _p["_tab"] = _groups[_page];   // o desenho acompanha a seção (mesmo mecanismo da aba)
            _sectionTitle.Invalidate(); _preview.Invalidate();
        }

        static Label RowLabel(string text) =>
            new Label { Text = text, AutoSize = true, MaximumSize = new Size(160, 0), ForeColor = T2.Ink2, Margin = new Padding(0, 7, T2.E2, 0) };

        void AddField(TableLayoutPanel tl, FieldDef f)
        {
            var ctrls = new List<Control>();
            int r = tl.RowCount++;
            tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Control input;
            string unit = f.Unit ?? "";
            switch (f.Kind)
            {
                case FieldKind.Bool:
                    var cb = new CheckBox { Text = f.Label, AutoSize = true, MaximumSize = new Size(384, 0), Checked = _p.Bool(f.Key), ForeColor = T2.Ink, Margin = new Padding(0, 8, 0, 2) };
                    cb.CheckedChanged += (s, e) => Changed(f.Key, cb.Checked ? "1" : "0");
                    tl.Controls.Add(cb, 0, r); tl.SetColumnSpan(cb, 3); ctrls.Add(cb); input = cb;
                    break;
                case FieldKind.Choice:
                    var cbo = T2.Combo(214);
                    var opts = f.Options?.Invoke() ?? new string[0];
                    int wOpt = opts.Length == 0 ? 0 : opts.Max(o => TextRenderer.MeasureText(o, T2.Base).Width) + 28;
                    cbo.DropDownWidth = Math.Max(cbo.Width, Math.Min(wOpt, 700));
                    cbo.Items.AddRange(opts.Cast<object>().ToArray());
                    string cur = _p[f.Key];
                    int idx = Array.FindIndex(opts, o => o == cur || (Catalog.TryNum(o, out double a) && Catalog.TryNum(cur, out double b) && Math.Abs(a - b) < 1e-6));
                    if (idx < 0 && opts.Length > 0) { idx = 0; _p[f.Key] = opts[0]; }
                    cbo.SelectedIndex = idx;
                    cbo.SelectedIndexChanged += (s, e) => Changed(f.Key, cbo.SelectedItem as string);
                    var l1 = RowLabel(f.Label); tl.Controls.Add(l1, 0, r); ctrls.Add(l1);
                    if (wOpt <= 214) { cbo.Width = 214; tl.Controls.Add(cbo, 1, r); tl.SetColumnSpan(cbo, 2); }
                    else
                    {   // opção longa: rótulo em cima, lista na largura toda (nada cortado)
                        tl.SetColumnSpan(l1, 3); l1.MaximumSize = new Size(384, 0);
                        int r1 = tl.RowCount++; tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        cbo.Width = 384; tl.Controls.Add(cbo, 0, r1); tl.SetColumnSpan(cbo, 3);
                    }
                    ctrls.Add(cbo); input = cbo;
                    break;
                case FieldKind.Profile:
                    var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                    var pf = new T2.Field(false, 174) { Margin = new Padding(0, 3, 4, 3) };
                    pf.Box.Text = _p[f.Key]; pf.Box.Font = T2.Mono;
                    pf.Box.TextChanged += (s, e) => Changed(f.Key, pf.Box.Text.Trim());
                    var bt = T2.Btn("…", false, 36); bt.MinimumSize = new Size(36, 26); bt.Height = 26; bt.Margin = new Padding(0, 3, 0, 3); bt.Padding = new Padding(0);
                    bt.Click += (s, e) => { var ch = ProfilePicker.Pick(pf.Box.Text, MemberKind.Barra); if (ch != null) pf.Box.Text = ch; };
                    row.Controls.Add(pf); row.Controls.Add(bt);
                    var l2 = RowLabel(f.Label); tl.Controls.Add(l2, 0, r); ctrls.Add(l2);
                    tl.Controls.Add(row, 1, r); tl.SetColumnSpan(row, 2); ctrls.Add(row);
                    _inputs[f.Key] = pf; input = pf;
                    break;
                default:
                    bool num = f.Kind == FieldKind.Number;
                    var fld = new T2.Field(num, num ? 120 : 214);
                    fld.Box.Text = _p[f.Key];
                    fld.Box.TextChanged += (s, e) => Changed(f.Key, fld.Box.Text.Trim());
                    var l3 = RowLabel(f.Label); tl.Controls.Add(l3, 0, r); ctrls.Add(l3);
                    tl.Controls.Add(fld, 1, r); ctrls.Add(fld);
                    if (!num) tl.SetColumnSpan(fld, 2);
                    if (unit != "")
                    {
                        var u = new Label { Text = unit, AutoSize = true, Font = T2.MonoS, ForeColor = T2.Muted, Margin = new Padding(0, 9, 0, 0) };
                        // a unidade fica junto do número, não na coluna da direita (número curto)
                        tl.Controls.Remove(fld);
                        var pair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                        fld.Margin = new Padding(0, 3, 6, 3); pair.Controls.Add(fld); pair.Controls.Add(u);
                        tl.Controls.Add(pair, 1, r); tl.SetColumnSpan(pair, 2); ctrls.Remove(fld); ctrls.Add(pair);
                    }
                    input = fld;
                    break;
            }
            if (!_inputs.ContainsKey(f.Key)) _inputs[f.Key] = input;
            if (!string.IsNullOrEmpty(f.Help))
            {
                int r2 = tl.RowCount++; tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var h = new Label { Text = f.Help, AutoSize = true, MaximumSize = new Size(384, 0), Font = T2.Small, ForeColor = T2.Muted, Margin = new Padding(0, 0, 0, T2.E3) };
                tl.Controls.Add(h, 0, r2); tl.SetColumnSpan(h, 3); ctrls.Add(h);
            }
            else ctrls.Last().Margin = new Padding(ctrls.Last().Margin.Left, ctrls.Last().Margin.Top, ctrls.Last().Margin.Right, T2.E3);
            _rows[f.Key] = ctrls.ToArray();
        }

        void Changed(string key, string value)
        {
            if (_loading) return;
            _p[key] = value ?? "";
            Refresh2();
        }

        void Refresh2()
        {
            _loading = true;
            try
            {
                foreach (var f in _fields)
                {
                    bool vis = f.Visible == null || f.Visible(_p);
                    if (_rows.TryGetValue(f.Key, out var cs)) foreach (var c in cs) c.Visible = vis;
                }
                foreach (var f in _fields.Where(x => x.Kind == FieldKind.Number))
                    if (_inputs[f.Key] is T2.Field t) t.Bad = !Catalog.TryNum(t.Box.Text, out _);
                foreach (var f in _fields.Where(x => x.Kind == FieldKind.Profile))
                    if (_inputs[f.Key] is T2.Field t) t.Bad = Catalog.Find(t.Box.Text) == null;

                _last = _check?.Invoke(_p) ?? new List<CheckItem>();
                _checks.BeginUpdate(); _checks.Items.Clear();
                foreach (var c in _last.OrderByDescending(x => x.Level)) _checks.Items.Add(c);
                _checks.EndUpdate();
                int e = _last.Count(x => x.Level == CheckLevel.Erro), a = _last.Count(x => x.Level == CheckLevel.Atencao), o = _last.Count - e - a;
                _counts.Text = $"● {o}   ▲ {a}   ■ {e}";
                _chip.Set(e > 0 ? 2 : a > 0 ? 1 : 0, e > 0 ? $"{e} não atende" + (a > 0 ? $" · {a} atenção" : "") : a > 0 ? $"{a} ponto(s) de atenção" : "Tudo conferido");
                // altura da lista pelo conteúdo: entre 2 linhas e 42 % da coluna; o desenho fica com o resto
                int hItems = 2; for (int i = 0; i < _checks.Items.Count; i++) hItems += _checks.GetItemHeight(i);
                int max = Math.Max(80, (int)(_right.Height * 0.42));
                _right.RowStyles[3].Height = Math.Max(T2.S(56), Math.Min(max, hItems));
                _preview.Invalidate(); _nav.Invalidate();
            }
            finally { _loading = false; }
        }

        void DrawCheck(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var c = (CheckItem)_checks.Items[e.Index];
            var g = e.Graphics; var r = e.Bounds;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            int lvl = c.Level == CheckLevel.Erro ? 2 : c.Level == CheckLevel.Atencao ? 1 : 0;
            using (var bg = new SolidBrush(sel ? T2.AccentSoft : lvl == 2 ? T2.CritSoft : lvl == 1 ? T2.CautSoft : (e.Index % 2 == 1 ? Mix(T2.Bg, T2.Paper) : T2.Paper))) g.FillRectangle(bg, r);
            T2.Shape(g, lvl, r.X + T2.S(10f), r.Y + T2.S(9f), T2.S(8f));
            TextRenderer.DrawText(g, c.Text, T2.Small, new Rectangle(r.X + T2.S(26), r.Y + T2.S(5), r.Width - T2.S(30) - RefW, r.Height - T2.S(6)), T2.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(c.Ref))
                TextRenderer.DrawText(g, c.Ref, T2.MonoS, new Rectangle(r.Right - RefW, r.Y + T2.S(6), RefW - T2.S(10), T2.S(18)), T2.Muted, TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            using (var p = new Pen(T2.Line)) g.DrawLine(p, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
        }

        static Color Mix(Color a, Color b) => Color.FromArgb((a.R * 6 + b.R * 4) / 10, (a.G * 6 + b.G * 4) / 10, (a.B * 6 + b.B * 4) / 10);

        /// <summary>Navegação lateral: seções numeradas, seleção com fundo suave e barra de 3 px no sinal. Ordem fixa.</summary>
        class Nav : Control
        {
            readonly List<string> _items; int _idx, _hover = -1;
            public event Action<int> Selected;
            public int Index { get => _idx; set { _idx = value; Invalidate(); } }
            static int Top0 => T2.S(40); static int H => T2.S(34);
            public Nav(List<string> items) { _items = items; DoubleBuffered = true; BackColor = T2.Bg; Cursor = Cursors.Hand; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                T2.DrawLabel(g, "Seções", T2.Label, T2.Muted, T2.S(T2.E4), T2.S(16));
                for (int i = 0; i < _items.Count; i++)
                {
                    var r = new Rectangle(0, Top0 + i * H, Width - 1, H);
                    if (i == _idx) { using (var b = new SolidBrush(T2.AccentSoft)) g.FillRectangle(b, r); using (var b = new SolidBrush(T2.Accent)) g.FillRectangle(b, 0, r.Y, T2.S(3), H); }
                    else if (i == _hover) using (var b = new SolidBrush(T2.Paper)) g.FillRectangle(b, r);
                    TextRenderer.DrawText(g, (i + 1).ToString("00"), T2.MonoS, new Rectangle(T2.S(T2.E4), r.Y, T2.S(26), H), i == _idx ? T2.Accent : T2.Muted, TextFormatFlags.VerticalCenter);
                    TextRenderer.DrawText(g, _items[i], i == _idx ? T2.Bold : T2.Base, new Rectangle(T2.S(T2.E4 + 28), r.Y, Width - T2.S(T2.E4 + 34), H), i == _idx ? T2.Ink : T2.Ink2,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                using (var p = new Pen(T2.Line)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
                TextRenderer.DrawText(g, "PgUp/PgDn troca de seção", T2.MonoS, new Rectangle(T2.S(T2.E4), Height - T2.S(30), Width - T2.S(20), T2.S(20)), T2.Muted, TextFormatFlags.EndEllipsis);
            }
            int Hit(Point p) { int i = (p.Y - Top0) / H; return p.Y >= Top0 && i < _items.Count ? i : -1; }
            protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != _hover) { _hover = h; Invalidate(); } }
            protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }
            protected override void OnMouseClick(MouseEventArgs e) { int i = Hit(e.Location); if (i >= 0) Selected?.Invoke(i); }
        }

        public void Go(int i) => ShowPage(i);
        public void SetValue(string key, string v) { if (_inputs.TryGetValue(key, out var c)) { if (c is T2.Field f) f.Box.Text = v; } }
    }
}
