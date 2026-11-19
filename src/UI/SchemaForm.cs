using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Janela montada a partir de uma lista de campos (FieldDef): abas por grupo, ajuda em cada campo,
    /// desenho ao vivo à direita e verificações (NBR 8800) atualizadas a cada mudança.
    /// Usada pelas ligações e pelo assistente de galpão.
    /// </summary>
    public class SchemaForm : Form
    {
        public ConnParams Result { get; private set; }

        readonly ConnParams _p;
        readonly List<FieldDef> _fields;
        readonly Func<ConnParams, List<CheckItem>> _check;
        readonly Action<Graphics, Rectangle, ConnParams> _paint;
        readonly Dictionary<string, Control> _inputs = new Dictionary<string, Control>();
        readonly Dictionary<string, Control[]> _rows = new Dictionary<string, Control[]>();
        readonly TabControl tabs = new TabControl();
        readonly Panel preview = new DoubleBufferedPanel { BackColor = Color.White };
        readonly ListBox checks = new ListBox { IntegralHeight = false, DrawMode = DrawMode.OwnerDrawVariable, BorderStyle = BorderStyle.FixedSingle };
        readonly Label lSummary = new Label { AutoSize = true, Font = Theme.Bold };
        readonly Button ok;
        bool _loading;
        List<CheckItem> _last = new List<CheckItem>();
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public SchemaForm(string title, string subtitle, string tip, List<FieldDef> fields, ConnParams start,
                          Func<ConnParams, List<CheckItem>> check, Action<Graphics, Rectangle, ConnParams> paint,
                          string okText = "Aplicar", int width = 980, int height = 680)
        {
            _p = start.Clone(); _fields = fields; _check = check; _paint = paint;
            Text = "HN METAL DET — " + title;
            Theme.StyleDialog(this, width, height);
            Controls.Add(Theme.HeaderBand(title, subtitle));

            int leftW = 430;
            tabs.Location = new Point(14, 74);
            tabs.Size = new Size(leftW, height - 74 - 128);
            tabs.Font = Theme.Base;
            tabs.Multiline = true;   // muitas abas quebram em duas linhas em vez de esconder
            Controls.Add(tabs);

            foreach (var grp in fields.GroupBy(f => f.Group))
            {
                var page = new TabPage(grp.Key) { BackColor = Theme.Concrete, AutoScroll = true };
                var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(8, 6, 8, 8), Location = new Point(0, 0) };
                page.Controls.Add(flow);
                foreach (var f in grp) AddField(flow, f, leftW - 60);
                tabs.TabPages.Add(page);
            }

            int px = 14 + leftW + 12, pw = width - px - 14;
            preview.Location = new Point(px, 78);
            preview.Size = new Size(pw, (height - 74 - 110) * 55 / 100);
            preview.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.Clear(Color.White);
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, preview.Width - 1, preview.Height - 1);
                try { _paint?.Invoke(e.Graphics, new Rectangle(8, 8, preview.Width - 16, preview.Height - 16), _p); }
                catch (System.Exception ex) { TextRenderer.DrawText(e.Graphics, "Desenho indisponível: " + ex.Message, Theme.Small, new Point(10, 10), Theme.Error); }
            };
            Controls.Add(preview);

            var lc = new Label { Text = "VERIFICAÇÕES (NBR 8800 e boas práticas)", Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(px, preview.Bottom + 8) };
            Controls.Add(lc);
            checks.Location = new Point(px, lc.Bottom + 4);
            checks.Size = new Size(pw, height - 110 - checks.Top + 6);
            // texto inteiro, quebrando em mais de uma linha quando não cabe (nada cortado)
            checks.MeasureItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= checks.Items.Count) { e.ItemHeight = 20; return; }
                int wtxt = Math.Max(80, checks.ClientSize.Width - 26 - SystemInformation.VerticalScrollBarWidth);
                var sz = TextRenderer.MeasureText(CheckText((CheckItem)checks.Items[e.Index]), Theme.Small, new Size(wtxt, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                e.ItemHeight = Math.Min(250, Math.Max(20, sz.Height + 6));
            };
            checks.DrawItem += DrawCheck;
            Controls.Add(checks);

            var tipL = Theme.TipLabel(tip ?? "");
            tipL.Dock = DockStyle.None; tipL.Location = new Point(14, height - 118); tipL.Size = new Size(leftW, 66);   // 3 linhas
            new ToolTip { AutoPopDelay = 30000 }.SetToolTip(tipL, tip ?? "");
            Controls.Add(tipL);
            lSummary.Location = new Point(px, height - 92);
            Controls.Add(lSummary);

            ok = Theme.FlatButton(okText, true, 150);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(width - 270, height - 46);
            cancel.Location = new Point(width - 114, height - 46);
            Controls.Add(ok); Controls.Add(cancel);
            CancelButton = cancel; cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Confirm();

            // a pré-visualização acompanha a aba ativa (ex.: aba Apoios → placa de base)
            tabs.SelectedIndexChanged += (s, e) => { _p["_tab"] = tabs.SelectedTab?.Text ?? ""; preview.Invalidate(); };
            Load += (s, e) => { _p["_tab"] = tabs.SelectedTab?.Text ?? ""; Refresh2(); };
        }

        void AddField(FlowLayoutPanel flow, FieldDef f, int w)
        {
            var lab = new Label { Text = f.Label + (string.IsNullOrEmpty(f.Unit) ? "" : $" ({f.Unit})"), AutoSize = true, MaximumSize = new Size(w, 0), Margin = new Padding(0, 8, 0, 2) };
            Control input;
            switch (f.Kind)
            {
                case FieldKind.Bool:
                    var cb = new CheckBox { Text = f.Label, AutoSize = true, MaximumSize = new Size(w, 0), Checked = _p.Bool(f.Key), Margin = new Padding(0, 8, 0, 2) };
                    cb.CheckedChanged += (s, e) => Changed(f.Key, cb.Checked ? "1" : "0");
                    input = cb; lab = null;
                    break;
                case FieldKind.Choice:
                    var cbo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Math.Min(w, 300) };
                    var opts = f.Options?.Invoke() ?? new string[0];
                    // opção longa: a caixa alarga até a largura do painel e a lista abre na largura do maior texto
                    int wOpt = opts.Length == 0 ? 0 : opts.Max(o => TextRenderer.MeasureText(o, Theme.Base).Width) + 28;
                    cbo.Width = Math.Max(140, Math.Min(w, Math.Max(wOpt, 160)));
                    cbo.DropDownWidth = Math.Max(cbo.Width, Math.Min(wOpt, 700));
                    if (wOpt > w) new ToolTip().SetToolTip(cbo, "Passe o mouse na lista aberta para ler a opção inteira.");
                    cbo.Items.AddRange(opts.Cast<object>().ToArray());
                    string cur = _p[f.Key];
                    int idx = Array.FindIndex(opts, o => o == cur || (Catalog.TryNum(o, out double a) && Catalog.TryNum(cur, out double b) && Math.Abs(a - b) < 1e-6));
                    if (idx < 0 && opts.Length > 0) { idx = 0; _p[f.Key] = opts[0]; }
                    cbo.SelectedIndex = idx;
                    cbo.SelectedIndexChanged += (s, e) => Changed(f.Key, cbo.SelectedItem as string);
                    input = cbo;
                    break;
                case FieldKind.Profile:
                    var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0) };
                    var tb = new TextBox { Width = Math.Min(w - 90, 230), Text = _p[f.Key] };
                    tb.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                    tb.AutoCompleteSource = AutoCompleteSource.CustomSource;
                    var src = new AutoCompleteStringCollection();
                    src.AddRange(Catalog.AllProfiles.Select(x => x.Name).ToArray());
                    tb.AutoCompleteCustomSource = src;
                    tb.TextChanged += (s, e) => Changed(f.Key, tb.Text.Trim());
                    var bt = Theme.FlatButton("…", false, 34);
                    bt.Height = 24; bt.Margin = new Padding(4, 0, 0, 0);
                    bt.Click += (s, e) =>
                    {
                        string chosen = ProfilePicker.Pick(tb.Text, MemberKind.Barra);
                        if (chosen != null) tb.Text = chosen;
                    };
                    row.Controls.Add(tb); row.Controls.Add(bt);
                    _inputs[f.Key] = tb;
                    input = row;
                    break;
                default:
                    var t = new TextBox { Width = 120, Text = _p[f.Key], TextAlign = HorizontalAlignment.Right };
                    t.TextChanged += (s, e) => Changed(f.Key, t.Text.Trim());
                    input = t;
                    break;
            }
            if (!_inputs.ContainsKey(f.Key)) _inputs[f.Key] = input;
            var help = string.IsNullOrEmpty(f.Help) ? null : Theme.HelpText(f.Help);
            if (help != null) help.MaximumSize = new Size(w, 0);
            var ctrls = new List<Control>();
            if (lab != null) { flow.Controls.Add(lab); ctrls.Add(lab); }
            flow.Controls.Add(input); ctrls.Add(input);
            if (help != null) { flow.Controls.Add(help); ctrls.Add(help); }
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
                // números inválidos ficam em vermelho
                foreach (var f in _fields.Where(x => x.Kind == FieldKind.Number))
                    if (_inputs[f.Key] is TextBox t) t.BackColor = Catalog.TryNum(t.Text, out _) ? Theme.Paper : (Theme.Dark ? Color.FromArgb(70, 25, 30) : Color.FromArgb(255, 228, 225));
                foreach (var f in _fields.Where(x => x.Kind == FieldKind.Profile))
                    if (_inputs[f.Key] is TextBox t) t.BackColor = Catalog.Find(t.Text) != null ? Theme.Paper : (Theme.Dark ? Color.FromArgb(70, 25, 30) : Color.FromArgb(255, 228, 225));

                _last = _check?.Invoke(_p) ?? new List<CheckItem>();
                checks.BeginUpdate();
                checks.Items.Clear();
                foreach (var c in _last.OrderByDescending(x => x.Level)) checks.Items.Add(c);
                checks.EndUpdate();
                int e = _last.Count(x => x.Level == CheckLevel.Erro), a = _last.Count(x => x.Level == CheckLevel.Atencao);
                lSummary.Text = e > 0 ? $"✗ {e} erro(s) a corrigir" + (a > 0 ? $" · {a} atenção" : "") : a > 0 ? $"! {a} ponto(s) de atenção" : "✓ Tudo conferido";
                lSummary.ForeColor = e > 0 ? Theme.Error : a > 0 ? Theme.Warn : Theme.Ok;
                preview.Invalidate();
            }
            finally { _loading = false; }
        }

        void DrawCheck(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var c = (CheckItem)checks.Items[e.Index];
            // fundo claro mesmo selecionado: texto escuro sobre azul do Windows fica ilegível
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(sel ? Theme.CyanSoft : Theme.Paper)) e.Graphics.FillRectangle(bg, e.Bounds);
            // estado com cor E forma (HN Sistema v3): círculo atende, triângulo atenção, quadrado não atende
            Theme.DrawState(e.Graphics, c.Level == CheckLevel.Erro ? 2 : c.Level == CheckLevel.Atencao ? 1 : 0, e.Bounds.X + 6, e.Bounds.Y + 5, 9);
            TextRenderer.DrawText(e.Graphics, CheckText(c), Theme.Small, new Rectangle(e.Bounds.X + 22, e.Bounds.Y + 3, e.Bounds.Width - 26, e.Bounds.Height - 4), Theme.Text,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        static string CheckText(CheckItem c) => c.Text + (string.IsNullOrEmpty(c.Ref) ? "" : "   [" + c.Ref + "]");

        void Confirm()
        {
            var bad = _fields.Where(f => (f.Visible == null || f.Visible(_p)) && f.Kind == FieldKind.Number && !Catalog.TryNum(_p[f.Key], out _)).ToList();
            if (bad.Count > 0) { MessageBox.Show(this, "Corrija os campos em vermelho: " + string.Join(", ", bad.Select(b => b.Label)), "HN METAL DET"); return; }
            int errs = _last.Count(x => x.Level == CheckLevel.Erro);
            if (errs > 0 && MessageBox.Show(this, $"Há {errs} erro(s) nas verificações. Aplicar mesmo assim?\n\nAs peças serão criadas e o aviso fica registrado na ligação.",
                    "HN METAL DET", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _p.Values.Remove("_tab");
            Result = _p;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
