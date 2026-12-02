using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI.Proposta
{
    /// <summary>PROPOSTA — galeria de soluções: cartões com moldura HN (canto recortado), número mono, croqui, nome e uso.</summary>
    public class VariantForm2 : Form
    {
        readonly List<ConnVariant> _vars; int _sel;
        readonly FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(T2.E4 - 6, T2.E3, T2.E4, T2.E3), BackColor = T2.Bg };
        readonly Label lDesc = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = T2.Ink2, TextAlign = ContentAlignment.MiddleLeft };

        public VariantForm2(string title, string subtitle, List<ConnVariant> vars, string current)
        {
            _vars = vars; _sel = Math.Max(0, vars.FindIndex(v => v.Var == current));
            int cols = vars.Count > 6 ? 4 : Math.Min(3, Math.Max(2, vars.Count)), cw = 240, ch = 248;
            int rows = (int)Math.Ceiling(vars.Count / (double)cols);
            T2.Dialog(this, title, cols * (cw + 12) + 60, Math.Min(780, 64 + 24 + rows * (ch + 12) + 72));
            SuspendLayout();
            for (int i = 0; i < vars.Count; i++)
            {
                int idx = i; var v = vars[i];
                var p = new T2.DbPanel { Size = new Size(cw, ch), Margin = new Padding(6), BackColor = T2.Paper, Cursor = Cursors.Hand };
                p.Paint += (s, e) =>
                {
                    var g = e.Graphics; bool sel = idx == _sel;
                    if (sel) using (var b = new SolidBrush(T2.AccentSoft)) g.FillRectangle(b, 0, 0, cw, ch);
                    using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, 10, 30, cw - 20, 124);
                    SketchPaint.Draw(g, new Rectangle(14, 32, cw - 28, 120), ConnSketch.For(v.Type, v.Var));
                    TextRenderer.DrawText(g, (idx + 1).ToString("00"), T2.MonoS, new Point(10, 9), sel ? T2.Accent : T2.Muted);
                    TextRenderer.DrawText(g, v.Title, T2.Bold, new Rectangle(10, 162, cw - 20, 20), T2.Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, v.Desc, T2.Small, new Rectangle(10, 182, cw - 20, ch - 186), T2.Muted, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    T2.Frame(p, g, sel);
                    if (sel) using (var pen = new Pen(T2.Accent)) g.DrawLines(pen, new[] { new Point(0, 0), new Point(cw - 13, 0), new Point(cw - 1, 12), new Point(cw - 1, ch - 1), new Point(0, ch - 1), new Point(0, 0) });
                };
                p.Click += (s, e) => Select(idx);
                p.DoubleClick += (s, e) => { Select(idx); DialogResult = DialogResult.OK; Close(); };
                flow.Controls.Add(p);
            }
            var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 60, ColumnCount = 2, BackColor = T2.Bg, Padding = new Padding(T2.E4, T2.E3, T2.E4, T2.E3) };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Paint += (s, e) => { using (var pn = new Pen(T2.Line)) e.Graphics.DrawLine(pn, 0, 0, foot.Width, 0); };
            foot.Controls.Add(lDesc, 0, 0);
            var btns = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var cancel = T2.Btn("Cancelar"); var ok = T2.Btn("Continuar  →", true); btns.Controls.Add(cancel); btns.Controls.Add(ok);
            foot.Controls.Add(btns, 1, 0);
            AcceptButton = ok; CancelButton = cancel;
            Controls.Add(flow); Controls.Add(foot); Controls.Add(T2.Header(title, subtitle, SchemaForm2.Symbol));
            ResumeLayout(true);
            Select(_sel);
        }

        void Select(int i)
        {
            _sel = i; var v = _vars[i];
            lDesc.Text = $"{i + 1:00} · {v.Title}  —  duplo clique ou Continuar para os parâmetros";
            foreach (Control c in flow.Controls) c.Invalidate();
        }
    }
}
