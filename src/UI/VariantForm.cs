using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Desenha um croqui de ligação (ConnSketch) num retângulo, mantendo a proporção.</summary>
    public static class SketchPaint
    {
        static readonly Color Main = Color.FromArgb(0x1D, 0x5F, 0xB0), Plate = Color.FromArgb(0xAE, 0xB8, 0xC6), Weld = Color.FromArgb(0xC8, 0x43, 0x2E);

        public static void Draw(Graphics g, Rectangle r, List<Sk> sk)
        {
            if (sk == null || sk.Count == 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = Math.Min(r.Width / (float)ConnSketch.W, r.Height / (float)ConnSketch.H);
            float ox = r.X + (r.Width - k * (float)ConnSketch.W) / 2, oy = r.Y + (r.Height - k * (float)ConnSketch.H) / 2;
            PointF P(double x, double y) => new PointF(ox + (float)x * k, oy + (float)y * k);
            foreach (var s in sk)
            {
                Color fill, line; float w;
                switch (s.S)
                {
                    case "main": fill = Color.FromArgb(0xD9, 0xE4, 0xF2); line = Main; w = 1.5f; break;
                    case "sec": fill = Color.FromArgb(0xEE, 0xF2, 0xF6); line = Color.FromArgb(0x3A, 0x4A, 0x57); w = 1.3f; break;
                    case "plate": fill = Plate; line = Color.FromArgb(0x0F, 0x14, 0x17); w = 1.3f; break;
                    case "bolt": fill = line = Color.FromArgb(0x2D, 0x2D, 0x37); w = 1f; break;
                    case "weld": fill = line = Weld; w = 1.2f; break;
                    case "conc": fill = Color.FromArgb(0xDA, 0xDF, 0xDE); line = Color.FromArgb(0x6B, 0x73, 0x78); w = 1f; break;
                    case "rod": fill = Color.Transparent; line = Color.FromArgb(0x7A, 0x4E, 0x9B); w = 1.8f; break;
                    default: fill = Color.Transparent; line = Color.FromArgb(0x0F, 0x14, 0x17); w = 1f; break;
                }
                using (var pen = new Pen(line, w) { LineJoin = LineJoin.Round })
                using (var br = new SolidBrush(fill))
                {
                    if (s.K == 'C')
                    {
                        var c = P(s.P[0], s.P[1]); float rr = (float)s.P[2] * k;
                        g.FillEllipse(br, c.X - rr, c.Y - rr, 2 * rr, 2 * rr); g.DrawEllipse(pen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr);
                    }
                    else if (s.K == 'T')
                    {
                        using (var tb = new SolidBrush(Color.FromArgb(0x5A, 0x65, 0x6B))) g.DrawString(s.Text, Theme.Small, tb, P(s.P[0], s.P[1] - 8));
                    }
                    else
                    {
                        var pts = new PointF[s.P.Length / 2];
                        for (int i = 0; i < pts.Length; i++) pts[i] = P(s.P[2 * i], s.P[2 * i + 1]);
                        if (pts.Length < 2) continue;
                        if (s.K == 'P' && pts.Length >= 3) { if (fill != Color.Transparent) g.FillPolygon(br, pts); g.DrawPolygon(pen, pts); }
                        else g.DrawLines(pen, pts);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Galeria de opções: um cartão por solução (moldura HN, número, croqui, nome e para que serve). Clique escolhe; duplo
    /// clique (ou o botão) segue para a janela de parâmetros, onde tudo é editável e a figura cotada acompanha os valores.
    /// </summary>
    public class VariantForm : Form
    {
        readonly List<Tuple<string, string, string, List<Sk>, object>> _cards = new List<Tuple<string, string, string, List<Sk>, object>>();
        readonly FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Theme.E4 - 6, Theme.E3, Theme.E4, Theme.E3) };
        readonly Label lDesc = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        int _sel;
        public object Chosen => _cards.Count > 0 ? _cards[_sel].Item5 : null;

        /// <summary>Galeria das variantes de uma ligação.</summary>
        public VariantForm(string title, string subtitle, List<ConnVariant> vars, string current)
        {
            foreach (var v in vars) _cards.Add(Tuple.Create(v.Title, v.Desc, "", ConnSketch.For(v.Type, v.Var), (object)v));
            _sel = Math.Max(0, vars.FindIndex(v => v.Var == current));
            Build(title, subtitle, "Continuar  →");
        }

        /// <summary>Galeria das famílias de ligação (HN_LIGACAO).</summary>
        public VariantForm(string title, string subtitle, string[][] families)
        {
            foreach (var f in families)
            {
                var first = ConnSketch.Variants(f[0]).FirstOrDefault();
                _cards.Add(Tuple.Create(f[1], f[2], f[3], ConnSketch.For(first?.Type ?? f[0], first?.Var ?? ""), (object)f));
            }
            Build(title, subtitle, "Abrir  →");
        }

        void Build(string title, string subtitle, string okText)
        {
            int cols = _cards.Count > 6 ? 4 : Math.Min(3, Math.Max(2, _cards.Count)), cw = 240, ch = 248;
            int rows = (int)Math.Ceiling(_cards.Count / (double)cols);
            Theme.Dialog(this, title, cols * (cw + 12) + 60, Math.Min(780, 64 + 24 + rows * (ch + 12) + 72));
            SuspendLayout();
            flow.BackColor = Theme.Bg; lDesc.ForeColor = Theme.Ink2;
            for (int i = 0; i < _cards.Count; i++)
            {
                int idx = i; var c = _cards[i];
                var p = new DoubleBufferedPanel { Size = new Size(cw, ch), Margin = new Padding(6), BackColor = Theme.Paper, Cursor = Cursors.Hand };
                p.Paint += (s, e) =>
                {
                    // o cartão já foi escalado pelo DPI: desenha nas medidas reais dele
                    var g = e.Graphics; bool sel = idx == _sel; int w = p.Width, h = p.Height, m = Theme.S(10);
                    if (sel) using (var b = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(b, 0, 0, w, h);
                    var paper = new Rectangle(m, Theme.S(30), w - 2 * m, Theme.S(124));
                    using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, paper);
                    SketchPaint.Draw(g, Rectangle.Inflate(paper, -Theme.S(4), -Theme.S(2)), c.Item4);
                    TextRenderer.DrawText(g, (idx + 1).ToString("00"), Theme.MonoS, new Point(m, Theme.S(9)), sel ? Theme.Accent : Theme.Muted);
                    TextRenderer.DrawText(g, c.Item1, Theme.Bold, new Rectangle(m, Theme.S(162), w - 2 * m, Theme.S(20)), Theme.Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, c.Item2, Theme.Small, new Rectangle(m, Theme.S(182), w - 2 * m, h - Theme.S(186)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    Theme.Frame(p, g, sel);
                    int k = Theme.S(12);
                    if (sel) using (var pen = new Pen(Theme.Accent)) g.DrawLines(pen, new[] { new Point(0, 0), new Point(w - 1 - k, 0), new Point(w - 1, k), new Point(w - 1, h - 1), new Point(0, h - 1), new Point(0, 0) });
                };
                p.Click += (s, e) => Select(idx);
                p.DoubleClick += (s, e) => { Select(idx); DialogResult = DialogResult.OK; Close(); };
                flow.Controls.Add(p);
            }
            var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 60, ColumnCount = 2, BackColor = Theme.Bg, Padding = new Padding(Theme.E4, Theme.E3, Theme.E4, Theme.E3) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Paint += (s, e) => { using (var pn = new Pen(Theme.Line)) e.Graphics.DrawLine(pn, 0, 0, foot.Width, 0); };
            foot.Controls.Add(lDesc, 0, 0);
            var btns = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var bCancel = Theme.Btn("Cancelar"); var bOk = Theme.Btn(okText, true); btns.Controls.Add(bCancel); btns.Controls.Add(bOk);
            foot.Controls.Add(btns, 1, 0);
            bOk.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = bOk; CancelButton = bCancel;
            Controls.Add(flow); Controls.Add(foot); Controls.Add(Theme.HeaderBand(title, subtitle));
            ResumeLayout(true);
            Select(_sel);
        }

        void Select(int i)
        {
            if (_cards.Count == 0) { lDesc.Text = ""; return; }
            _sel = i;
            lDesc.Text = $"{i + 1:00} · {_cards[i].Item1}  —  duplo clique ou o botão ao lado para continuar";
            foreach (Control c in flow.Controls) c.Invalidate();
        }
    }
}
