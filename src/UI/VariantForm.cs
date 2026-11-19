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
    /// Galeria de opções: um cartão por solução, com o croqui, o nome e para que serve. Clique escolhe; duplo clique
    /// (ou "Continuar") segue para a janela de parâmetros, onde tudo é editável e a figura cotada acompanha os valores.
    /// </summary>
    public class VariantForm : Form
    {
        readonly List<Tuple<string, string, string, List<Sk>, object>> _cards = new List<Tuple<string, string, string, List<Sk>, object>>();
        readonly FlowLayoutPanel flow = new FlowLayoutPanel { AutoScroll = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight };
        readonly Label lDesc = new Label { AutoSize = false, Font = Theme.Base };
        int _sel;
        public object Chosen => _cards.Count > 0 ? _cards[_sel].Item5 : null;

        /// <summary>Galeria das variantes de uma ligação.</summary>
        public VariantForm(string title, string subtitle, List<ConnVariant> vars, string current)
        {
            foreach (var v in vars) _cards.Add(Tuple.Create(v.Title, v.Desc, "", ConnSketch.For(v.Type, v.Var), (object)v));
            _sel = Math.Max(0, vars.FindIndex(v => v.Var == current));
            Build(title, subtitle, "Continuar");
        }

        /// <summary>Galeria das famílias de ligação (HN_LIGACAO).</summary>
        public VariantForm(string title, string subtitle, string[][] families)
        {
            foreach (var f in families)
            {
                var first = ConnSketch.Variants(f[0]).FirstOrDefault();
                _cards.Add(Tuple.Create(f[1], f[2], f[3], ConnSketch.For(first?.Type ?? f[0], first?.Var ?? ""), (object)f));
            }
            Build(title, subtitle, "Abrir");
        }

        void Build(string title, string subtitle, string okText)
        {
            Text = "HN METAL DET — " + title;
            int cols = _cards.Count > 6 ? 4 : Math.Min(3, Math.Max(2, _cards.Count));
            int cw = 250, ch = 236, w = cols * (cw + 10) + 46, rows = (int)Math.Ceiling(_cards.Count / (double)cols);
            int h = Math.Min(760, 74 + rows * (ch + 10) + 110);
            Theme.StyleDialog(this, w, h);
            Controls.Add(Theme.HeaderBand(title, subtitle));
            flow.Location = new Point(14, 78); flow.Size = new Size(w - 28, h - 78 - 100); flow.BackColor = Theme.Bg;
            for (int i = 0; i < _cards.Count; i++)
            {
                int idx = i; var c = _cards[i];
                var p = new Panel { Size = new Size(cw, ch), Margin = new Padding(5), BackColor = Color.White, Cursor = Cursors.Hand, Tag = idx };
                p.Paint += (s, e) =>
                {
                    var g = e.Graphics; bool sel = idx == _sel;
                    SketchPaint.Draw(g, new Rectangle(8, 8, cw - 16, 150), c.Item4);
                    using (var tb = new SolidBrush(Color.FromArgb(0x0F, 0x14, 0x17))) g.DrawString(c.Item1, Theme.Bold, tb, new RectangleF(10, 162, cw - 20, 20));
                    using (var tb = new SolidBrush(Color.FromArgb(0x5A, 0x65, 0x6B))) g.DrawString(c.Item2, Theme.Small, tb, new RectangleF(10, 182, cw - 20, ch - 186));
                    using (var pen = new Pen(sel ? Theme.Accent : Theme.Line, sel ? 3 : 1)) g.DrawRectangle(pen, sel ? 1 : 0, sel ? 1 : 0, cw - (sel ? 3 : 1), ch - (sel ? 3 : 1));
                };
                p.Click += (s, e) => Select(idx);
                p.DoubleClick += (s, e) => { Select(idx); DialogResult = DialogResult.OK; Close(); };
                flow.Controls.Add(p);
            }
            Controls.Add(flow);
            lDesc.Location = new Point(18, h - 96); lDesc.Size = new Size(w - 300, 36);
            Controls.Add(lDesc);
            var bOk = Theme.FlatButton(okText, true, 130); var bCancel = Theme.FlatButton("Cancelar", false, 100);
            bOk.Location = new Point(w - 262, h - 92); bCancel.Location = new Point(w - 124, h - 92);
            bOk.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            bCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(bOk); Controls.Add(bCancel);
            AcceptButton = bOk; CancelButton = bCancel;
            Select(_sel);
        }

        void Select(int i)
        {
            _sel = i;
            lDesc.Text = _cards.Count > 0 ? _cards[i].Item1 + ": " + _cards[i].Item2 : "";
            foreach (Control c in flow.Controls) c.Invalidate();
        }
    }
}
