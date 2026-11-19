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
    /// <summary>Malha de eixos com pré-visualização ao vivo.</summary>
    public class GridForm : Form
    {
        public AxisGrid Result { get; private set; }

        readonly TextBox tX = new TextBox(), tY = new TextBox(), tFirstX = new TextBox(), tFirstY = new TextBox(),
                         tOx = new TextBox(), tOy = new TextBox(), tAng = new TextBox(), tExt = new TextBox(), tBub = new TextBox();
        readonly Label lSumX = Theme.HelpText(""), lSumY = Theme.HelpText("");
        readonly Label lErr = new Label { ForeColor = Theme.Error, AutoSize = true, Font = Theme.Small, MaximumSize = new Size(330, 0) };
        readonly Panel preview = new DoubleBufferedPanel { BackColor = Color.White };
        readonly ComboBox cPreset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        AxisGrid _work;
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        static readonly (string Name, string X, string Y)[] Presets =
        {
            ("— modelos rápidos —", null, null),
            ("Galpão 20 × 40 m (8 pórticos de 5 m)", "8x5000", "20000"),
            ("Galpão 25 × 60 m (10 pórticos de 6 m)", "10x6000", "25000"),
            ("Galpão 2 vãos 2×15 × 48 m (8×6 m)", "8x6000", "2x15000"),
            ("Mezanino 3 × 2 vãos de 5 m", "3x5000", "2x5000"),
            ("Edifício 4 × 3 vãos de 7,5 m", "4x7500", "3x7500")
        };

        public GridForm(AxisGrid g)
        {
            Text = "HN METAL DET — Eixos";
            Theme.StyleDialog(this, 860, 600);
            Controls.Add(Theme.HeaderBand("Malha de eixos", "Digite os vãos em milímetros. A pré-visualização mostra o resultado na hora."));

            var left = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                Location = new Point(18, 76), Size = new Size(360, 460), BackColor = Theme.Concrete
            };
            Controls.Add(left);

            left.Controls.Add(Theme.FieldLabel("Começar de um modelo"));
            foreach (var p in Presets) cPreset.Items.Add(p.Name);
            cPreset.SelectedIndex = 0;
            cPreset.SelectedIndexChanged += (s, e) =>
            {
                var p = Presets[cPreset.SelectedIndex];
                if (p.X == null) return;
                tX.Text = p.X; tY.Text = p.Y;
            };
            left.Controls.Add(cPreset);

            left.Controls.Add(Theme.FieldLabel("Vãos ao longo de X — eixos numerados (1, 2, 3...)"));
            tX.Width = 330; left.Controls.Add(tX);
            left.Controls.Add(Theme.HelpText("Ex.: 5000 3x6000 4500  →  vão de 5 m, três de 6 m e um de 4,5 m. Normalmente é a direção dos pórticos (comprimento do galpão)."));
            left.Controls.Add(lSumX);

            left.Controls.Add(Theme.FieldLabel("Vãos ao longo de Y — eixos com letra (A, B, C...)"));
            tY.Width = 330; left.Controls.Add(tY);
            left.Controls.Add(Theme.HelpText("Ex.: 20000  →  um vão de 20 m (largura do galpão)."));
            left.Controls.Add(lSumY);

            var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 6, 0, 0) };
            row.Controls.Add(Pair("1º eixo numerado", tFirstX, 100));
            row.Controls.Add(Pair("1º eixo com letra", tFirstY, 100));
            left.Controls.Add(row);

            var adv = new Label { Text = "Avançado", Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = true, Margin = new Padding(0, 14, 0, 2) };
            left.Controls.Add(adv);
            var row2 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            row2.Controls.Add(Pair("Origem X", tOx, 70));
            row2.Controls.Add(Pair("Origem Y", tOy, 70));
            row2.Controls.Add(Pair("Ângulo (°)", tAng, 60));
            left.Controls.Add(row2);
            var row3 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            row3.Controls.Add(Pair("Prolongamento (mm)", tExt, 100));
            row3.Controls.Add(Pair("Ø do balão (mm)", tBub, 100));
            left.Controls.Add(row3);
            left.Controls.Add(lErr);

            preview.Location = new Point(394, 76);
            preview.Size = new Size(448, 460);
            preview.Paint += PaintPreview;
            Controls.Add(preview);

            var tip = Theme.TipLabel("Depois de criar a malha, defina os níveis: o HN METAL DET repete os eixos em cada nível e liga os cruzamentos com verticais, formando a malha 3D onde você clica pilares e vigas.");
            tip.Dock = DockStyle.None; tip.Location = new Point(18, 544); tip.Size = new Size(580, 44);
            Controls.Add(tip);

            var ok = Theme.FlatButton("Criar eixos", true, 120);
            var cancel = Theme.FlatButton("Cancelar", false, 100);
            ok.Location = new Point(ClientSize.Width - 240, ClientSize.Height - 44);
            cancel.Location = new Point(ClientSize.Width - 112, ClientSize.Height - 44);
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Save();

            tX.Text = g.SpacingX; tY.Text = g.SpacingY;
            tFirstX.Text = g.FirstLabelX; tFirstY.Text = g.FirstLabelY;
            tOx.Text = g.OriginX.ToString("0.##", Br); tOy.Text = g.OriginY.ToString("0.##", Br);
            tAng.Text = g.AngleDeg.ToString("0.##", Br);
            tExt.Text = g.Extension.ToString("0", Br); tBub.Text = g.BubbleDiameter.ToString("0", Br);

            foreach (var t in new[] { tX, tY, tFirstX, tFirstY, tOx, tOy, tAng, tExt, tBub })
                t.TextChanged += (s, e) => UpdatePreview();
            UpdatePreview();
        }

        static Control Pair(string label, TextBox t, int w)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 0, 12, 0) };
            p.Controls.Add(new Label { Text = label, AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted });
            t.Width = w; p.Controls.Add(t);
            return p;
        }

        string Build(out AxisGrid g)
        {
            g = new AxisGrid
            {
                SpacingX = tX.Text.Trim(), SpacingY = tY.Text.Trim(),
                FirstLabelX = string.IsNullOrWhiteSpace(tFirstX.Text) ? "1" : tFirstX.Text.Trim(),
                FirstLabelY = string.IsNullOrWhiteSpace(tFirstY.Text) ? "A" : tFirstY.Text.Trim()
            };
            if (!Catalog.TryNum(tOx.Text, out g.OriginX) || !Catalog.TryNum(tOy.Text, out g.OriginY)) return "Origem: digite números.";
            if (!Catalog.TryNum(tAng.Text, out g.AngleDeg)) return "Ângulo: digite um número em graus.";
            if (!Catalog.TryNum(tExt.Text, out g.Extension) || g.Extension < 0) return "Prolongamento: número ≥ 0.";
            if (!Catalog.TryNum(tBub.Text, out g.BubbleDiameter) || g.BubbleDiameter <= 0) return "Ø do balão: número > 0.";
            string err = g.Rebuild();
            if (err != null) return err;
            if (g.IsEmpty) return "Digite os vãos em pelo menos uma direção.";
            return null;
        }

        void UpdatePreview()
        {
            string err = Build(out var g);
            _work = err == null ? g : null;
            lErr.Text = err ?? "";
            GridParser.Parse(tX.Text, out var px);
            GridParser.Parse(tY.Text, out var py);
            lSumX.Text = px.Count > 1 ? $"{px.Count} eixos: {GridParser.Describe(px)}" : "";
            lSumY.Text = py.Count > 1 ? $"{py.Count} eixos: {GridParser.Describe(py)}" : "";
            preview.Invalidate();
        }

        void PaintPreview(object sender, PaintEventArgs e)
        {
            var gr = e.Graphics;
            gr.SmoothingMode = SmoothingMode.AntiAlias;
            gr.Clear(Color.White);
            using (var pen = new Pen(Theme.Line)) gr.DrawRectangle(pen, 0, 0, preview.Width - 1, preview.Height - 1);
            var g = _work;
            if (g == null)
            {
                TextRenderer.DrawText(gr, "A pré-visualização aparece quando os vãos estiverem corretos.", Theme.Small,
                    preview.ClientRectangle, Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            double lx = Math.Max(g.LengthX, 1), ly = Math.Max(g.LengthY, 1);
            if (g.AxesX.Count == 0) lx = ly * 0.5;
            if (g.AxesY.Count == 0) ly = lx * 0.5;
            float m = 46;
            float s = (float)Math.Min((preview.Width - 2 * m) / lx, (preview.Height - 2 * m) / ly);
            float ox = (preview.Width - (float)lx * s) / 2f, oy = (preview.Height + (float)ly * s) / 2f;
            PointF P(double x, double y) => new PointF(ox + (float)x * s, oy - (float)y * s);
            float r = 11;

            using (var axisPen = new Pen(Color.FromArgb(150, 150, 150), 1) { DashStyle = DashStyle.DashDot })
            using (var bubPen = new Pen(Theme.Navy, 1.2f))
            using (var txt = new SolidBrush(Theme.Navy))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                foreach (var a in g.AxesX)
                {
                    var p1 = P(a.Position, -ly * 0.06); var p2 = P(a.Position, ly * 1.06);
                    gr.DrawLine(axisPen, p1, p2);
                    var c = new PointF(p1.X, p1.Y + r + 2);
                    gr.FillEllipse(Brushes.White, c.X - r, c.Y - r, 2 * r, 2 * r);
                    gr.DrawEllipse(bubPen, c.X - r, c.Y - r, 2 * r, 2 * r);
                    gr.DrawString(a.Label, Theme.Small, txt, c, sf);
                }
                foreach (var a in g.AxesY)
                {
                    var p1 = P(-lx * 0.06, a.Position); var p2 = P(lx * 1.06, a.Position);
                    gr.DrawLine(axisPen, p1, p2);
                    var c = new PointF(p1.X - r - 2, p1.Y);
                    gr.FillEllipse(Brushes.White, c.X - r, c.Y - r, 2 * r, 2 * r);
                    gr.DrawEllipse(bubPen, c.X - r, c.Y - r, 2 * r, 2 * r);
                    gr.DrawString(a.Label, Theme.Small, txt, c, sf);
                }
                // cruzamentos
                using (var dot = new SolidBrush(Theme.Cyan))
                    foreach (var a in g.AxesX)
                        foreach (var b in g.AxesY)
                        {
                            var c = P(a.Position, b.Position);
                            gr.FillEllipse(dot, c.X - 2.5f, c.Y - 2.5f, 5, 5);
                        }
            }
            string dim = string.Format(Br, "{0:0.00} × {1:0.00} m  ·  {2} cruzamentos", g.LengthX / 1000, g.LengthY / 1000, g.AxesX.Count * g.AxesY.Count);
            TextRenderer.DrawText(gr, dim, Theme.Small, new Point(8, 6), Theme.TextMuted);
        }

        void Save()
        {
            string err = Build(out var g);
            if (err != null) { lErr.Text = err; return; }
            Result = g;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    }
}
