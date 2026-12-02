using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI.Proposta
{
    /// <summary>PROPOSTA — malha de eixos: mesmos campos e regras do GridForm, em grade rótulo | valor | unidade.</summary>
    public class GridForm2 : Form
    {
        readonly T2.Field tX = new T2.Field(true, 180), tY = new T2.Field(true, 180), tFirstX = new T2.Field(false, 64), tFirstY = new T2.Field(false, 64),
                          tOx = new T2.Field(true, 96), tOy = new T2.Field(true, 96), tAng = new T2.Field(true, 96), tExt = new T2.Field(true, 96), tBub = new T2.Field(true, 96);
        readonly Label lSumX = Help(""), lSumY = Help("");
        readonly T2.StateChip chip = new T2.StateChip();
        readonly T2.DbPanel preview = new T2.DbPanel { Dock = DockStyle.Fill, BackColor = Color.White };
        readonly ComboBox cPreset = T2.Combo(214);
        AxisGrid _work;
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static readonly (string Name, string X, string Y)[] Presets =
        {
            ("— modelos rápidos —", null, null), ("Galpão 20 × 40 m (8 pórticos de 5 m)", "8x5000", "20000"),
            ("Galpão 25 × 60 m (10 pórticos de 6 m)", "10x6000", "25000"), ("Galpão 2 vãos 2×15 × 48 m (8×6 m)", "8x6000", "2x15000"),
            ("Mezanino 3 × 2 vãos de 5 m", "3x5000", "2x5000"), ("Edifício 4 × 3 vãos de 7,5 m", "4x7500", "3x7500")
        };

        static Label Help(string t) => new Label { Text = t, AutoSize = true, MaximumSize = new Size(384, 0), Font = T2.Small, ForeColor = T2.Muted, Margin = new Padding(0, 0, 0, T2.E3) };

        public GridForm2(AxisGrid g)
        {
            T2.Dialog(this, "Eixos", 980, 640);
            SuspendLayout();
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 452));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var left = new Panel { Dock = DockStyle.Fill, BackColor = T2.Paper, AutoScroll = true, Padding = new Padding(T2.E5, T2.E4, T2.E3, 0), Margin = new Padding(0) };
            left.Paint += (s, e) => { using (var p = new Pen(T2.Line)) e.Graphics.DrawLine(p, left.Width - 1, 0, left.Width - 1, left.Height); };
            var tl = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top };
            tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168)); tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190)); tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
            void Row(string label, Control c, string unit = null, Control help = null, bool span = false)
            {
                int r = tl.RowCount++; tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                tl.Controls.Add(new Label { Text = label, AutoSize = true, MaximumSize = new Size(160, 0), ForeColor = T2.Ink2, Margin = new Padding(0, 7, T2.E2, 0) }, 0, r);
                if (unit != null)
                {
                    var pair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                    c.Margin = new Padding(0, 3, 6, 3); pair.Controls.Add(c);
                    pair.Controls.Add(new Label { Text = unit, AutoSize = true, Font = T2.MonoS, ForeColor = T2.Muted, Margin = new Padding(0, 9, 0, 0) });
                    c = pair;
                }
                tl.Controls.Add(c, 1, r); tl.SetColumnSpan(c, 2);
                if (help != null) { int r2 = tl.RowCount++; tl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); tl.Controls.Add(help, 0, r2); tl.SetColumnSpan(help, 3); }
            }
            void Sec(string t, int top)
            {
                int r = tl.RowCount++; tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var s = T2.SectionLabel(t); s.Dock = DockStyle.None; s.Width = 384; s.Margin = new Padding(0, top, 0, T2.E2);
                tl.Controls.Add(s, 0, r); tl.SetColumnSpan(s, 3);
            }
            foreach (var p in Presets) cPreset.Items.Add(p.Name);
            cPreset.SelectedIndex = 0;
            cPreset.SelectedIndexChanged += (s, e) => { var p = Presets[cPreset.SelectedIndex]; if (p.X == null) return; tX.Box.Text = p.X; tY.Box.Text = p.Y; };
            tX.Box.TextAlign = tY.Box.TextAlign = HorizontalAlignment.Left;

            Sec("Vãos", 0);
            Row("Começar de um modelo", cPreset);
            Row("Vãos ao longo de X — eixos numerados (1, 2, 3...)", tX, "mm", lSumX);
            tl.Controls.Add(Help("Ex.: 5000 3x6000 4500  →  vão de 5 m, três de 6 m e um de 4,5 m. Normalmente é a direção dos pórticos (comprimento do galpão)."), 0, tl.RowCount);
            tl.SetColumnSpan(tl.GetControlFromPosition(0, tl.RowCount), 3); tl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); tl.RowCount++;
            Row("Vãos ao longo de Y — eixos com letra (A, B, C...)", tY, "mm", lSumY);
            tl.Controls.Add(Help("Ex.: 20000  →  um vão de 20 m (largura do galpão)."), 0, tl.RowCount);
            tl.SetColumnSpan(tl.GetControlFromPosition(0, tl.RowCount), 3); tl.RowStyles.Add(new RowStyle(SizeType.AutoSize)); tl.RowCount++;
            Sec("Nomes dos eixos", T2.E3);
            Row("1º eixo numerado", tFirstX);
            Row("1º eixo com letra", tFirstY);
            Sec("Avançado", T2.E4);
            Row("Origem X", tOx, "mm"); Row("Origem Y", tOy, "mm"); Row("Ângulo", tAng, "°");
            Row("Prolongamento", tExt, "mm"); Row("Ø do balão", tBub, "mm");
            left.Controls.Add(tl);
            body.Controls.Add(left, 0, 0);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(T2.E4, T2.E4, T2.E4, T2.E3), Margin = new Padding(0) };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.Controls.Add(T2.SectionLabel("Planta · pré-visualização"), 0, 0);
            var host = new T2.DbPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1, 3, 1, 1), Margin = new Padding(0) };
            host.Paint += (s, e) => T2.Frame(host, e.Graphics); host.Controls.Add(preview);
            preview.Paint += PaintPreview;
            right.Controls.Add(host, 0, 1);
            body.Controls.Add(right, 1, 0);

            var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 60, ColumnCount = 3, BackColor = T2.Bg, Padding = new Padding(T2.E4, T2.E3, T2.E4, T2.E3) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Paint += (s, e) => { using (var p = new Pen(T2.Line)) e.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
            foot.Controls.Add(new Label { Text = "Depois de criar a malha, defina os níveis: o HN METAL DET repete os eixos em cada nível e liga os cruzamentos com verticais, formando a malha 3D onde você clica pilares e vigas.",
                Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = T2.Muted, Font = T2.Small, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 0, T2.E4, 0) }, 0, 0);
            foot.Controls.Add(chip, 1, 0);
            var btns = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var cancel = T2.Btn("Cancelar"); var ok = T2.Btn("Criar eixos", true); btns.Controls.Add(cancel); btns.Controls.Add(ok);
            foot.Controls.Add(btns, 2, 0);
            CancelButton = cancel;

            Controls.Add(body); Controls.Add(foot); Controls.Add(T2.Header("Malha de eixos", "Digite os vãos em milímetros. A pré-visualização mostra o resultado na hora.", SchemaForm2.Symbol));
            ResumeLayout(true);

            tX.Box.Text = g.SpacingX; tY.Box.Text = g.SpacingY; tFirstX.Box.Text = g.FirstLabelX; tFirstY.Box.Text = g.FirstLabelY;
            tOx.Box.Text = g.OriginX.ToString("0.##", Br); tOy.Box.Text = g.OriginY.ToString("0.##", Br); tAng.Box.Text = g.AngleDeg.ToString("0.##", Br);
            tExt.Box.Text = g.Extension.ToString("0", Br); tBub.Box.Text = g.BubbleDiameter.ToString("0", Br);
            foreach (var t in new[] { tX, tY, tFirstX, tFirstY, tOx, tOy, tAng, tExt, tBub }) t.Box.TextChanged += (s, e) => UpdatePreview();
            Load += (s, e) => { UpdatePreview(); ActiveControl = tX.Box; tX.Box.SelectionStart = tX.Box.Text.Length; };
        }

        string Build(out AxisGrid g)
        {
            g = new AxisGrid { SpacingX = tX.Box.Text.Trim(), SpacingY = tY.Box.Text.Trim(),
                FirstLabelX = string.IsNullOrWhiteSpace(tFirstX.Box.Text) ? "1" : tFirstX.Box.Text.Trim(), FirstLabelY = string.IsNullOrWhiteSpace(tFirstY.Box.Text) ? "A" : tFirstY.Box.Text.Trim() };
            if (!Catalog.TryNum(tOx.Box.Text, out g.OriginX) || !Catalog.TryNum(tOy.Box.Text, out g.OriginY)) return "Origem: digite números.";
            if (!Catalog.TryNum(tAng.Box.Text, out g.AngleDeg)) return "Ângulo: digite um número em graus.";
            if (!Catalog.TryNum(tExt.Box.Text, out g.Extension) || g.Extension < 0) return "Prolongamento: número ≥ 0.";
            if (!Catalog.TryNum(tBub.Box.Text, out g.BubbleDiameter) || g.BubbleDiameter <= 0) return "Ø do balão: número > 0.";
            string err = g.Rebuild(); if (err != null) return err;
            if (g.IsEmpty) return "Digite os vãos em pelo menos uma direção.";
            return null;
        }

        void UpdatePreview()
        {
            string err = Build(out var g); _work = err == null ? g : null;
            chip.Set(err == null ? 0 : 2, err ?? $"{g.AxesX.Count + g.AxesY.Count} eixos · {g.AxesX.Count * g.AxesY.Count} cruzamentos");
            GridParser.Parse(tX.Box.Text, out var px); GridParser.Parse(tY.Box.Text, out var py);
            lSumX.Text = px.Count > 1 ? $"{px.Count} eixos: {GridParser.Describe(px)}" : ""; lSumX.ForeColor = T2.Accent;
            lSumY.Text = py.Count > 1 ? $"{py.Count} eixos: {GridParser.Describe(py)}" : ""; lSumY.ForeColor = T2.Accent;
            preview.Invalidate();
        }

        void PaintPreview(object sender, PaintEventArgs e)
        {
            var gr = e.Graphics; gr.SmoothingMode = SmoothingMode.AntiAlias; gr.Clear(Color.White);
            var g = _work;
            if (g == null)
            {
                TextRenderer.DrawText(gr, "A pré-visualização aparece quando os vãos estiverem corretos.", T2.Small, preview.ClientRectangle, Color.FromArgb(0x5A, 0x65, 0x6B),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            double lx = Math.Max(g.LengthX, 1), ly = Math.Max(g.LengthY, 1);
            if (g.AxesX.Count == 0) lx = ly * 0.5; if (g.AxesY.Count == 0) ly = lx * 0.5;
            float m = T2.S(50f), s = (float)Math.Min((preview.Width - 2 * m) / lx, (preview.Height - 2 * m) / ly);
            float ox = (preview.Width - (float)lx * s) / 2f, oy = (preview.Height + (float)ly * s) / 2f;
            PointF P(double x, double y) => new PointF(ox + (float)x * s, oy - (float)y * s);
            float r = T2.S(11f); var ink = Color.FromArgb(0x0F, 0x14, 0x17);
            using (var axisPen = new Pen(Color.FromArgb(150, 150, 150), 1) { DashStyle = DashStyle.DashDot })
            using (var bubPen = new Pen(ink, 1.2f)) using (var txt = new SolidBrush(ink))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                foreach (var a in g.AxesX)
                {
                    var p1 = P(a.Position, -ly * 0.06); var p2 = P(a.Position, ly * 1.06); gr.DrawLine(axisPen, p1, p2);
                    var c = new PointF(p1.X, p1.Y + r + T2.S(2f)); gr.FillEllipse(Brushes.White, c.X - r, c.Y - r, 2 * r, 2 * r); gr.DrawEllipse(bubPen, c.X - r, c.Y - r, 2 * r, 2 * r); gr.DrawString(a.Label, T2.MonoS, txt, c, sf);
                }
                foreach (var a in g.AxesY)
                {
                    var p1 = P(-lx * 0.06, a.Position); var p2 = P(lx * 1.06, a.Position); gr.DrawLine(axisPen, p1, p2);
                    var c = new PointF(p1.X - r - T2.S(2f), p1.Y); gr.FillEllipse(Brushes.White, c.X - r, c.Y - r, 2 * r, 2 * r); gr.DrawEllipse(bubPen, c.X - r, c.Y - r, 2 * r, 2 * r); gr.DrawString(a.Label, T2.MonoS, txt, c, sf);
                }
                using (var dot = new SolidBrush(Color.FromArgb(0x1D, 0x5F, 0xB0)))
                    foreach (var a in g.AxesX) foreach (var b in g.AxesY) { var c = P(a.Position, b.Position); gr.FillEllipse(dot, c.X - T2.S(2.5f), c.Y - T2.S(2.5f), T2.S(5f), T2.S(5f)); }
            }
            string dim = string.Format(Br, "{0:0.00} × {1:0.00} m", g.LengthX / 1000, g.LengthY / 1000);
            TextRenderer.DrawText(gr, dim, T2.MonoS, new Point(T2.S(10), T2.S(8)), Color.FromArgb(0x5A, 0x65, 0x6B));
        }
    }
}
