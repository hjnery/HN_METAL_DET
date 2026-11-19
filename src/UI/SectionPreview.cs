using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Desenho da seção do perfil (com giro e alinhamento), para as janelas de escolha e edição.</summary>
    public class SectionPreview : Control
    {
        Profile _profile;
        double _rot;
        Justify _just = Justify.Centro;
        string _caption = "";

        public SectionPreview()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Size = new Size(180, 180);
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void Set(Profile p, double rotationDeg = 0, Justify j = Justify.Centro, string caption = null)
        {
            _profile = p; _rot = rotationDeg; _just = j; _caption = caption ?? (p?.Name ?? "");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var pen = new Pen(Theme.Line)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            if (_profile == null)
            {
                TextRenderer.DrawText(g, "Escolha um perfil", Theme.Small, ClientRectangle, Theme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var loops = SectionGeometry.Loops(_profile, _just);
            double ext = Math.Max(_profile.D, _profile.Bf) * 1.15;
            float margin = 22;
            float scale = (float)((Math.Min(Width, Height - 18) - 2 * margin) / ext);
            float cx = Width / 2f, cy = (Height - 18) / 2f;

            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)-_rot);   // giro anti-horário visto da ponta inicial
            g.ScaleTransform(scale, -scale);   // Y para cima

            using (var path = new GraphicsPath(FillMode.Alternate))
            {
                foreach (var l in loops)
                {
                    if (l.IsCircle)
                        path.AddEllipse((float)(l.Center.X - l.Radius), (float)(l.Center.Y - l.Radius), (float)(2 * l.Radius), (float)(2 * l.Radius));
                    else
                        path.AddPolygon(l.Points.Select(p => new PointF((float)p.X, (float)p.Y)).ToArray());
                }
                using (var br = new SolidBrush(Color.FromArgb(200, Theme.Navy2))) g.FillPath(br, path);
                using (var pen = new Pen(Theme.Navy, 1.5f / scale)) g.DrawPath(pen, path);
            }

            // linha de lançamento (ponto de inserção) — cruz ciano na origem local
            float k = (float)(ext * 0.08);
            using (var pen = new Pen(Theme.Cyan, 2f / scale))
            {
                g.DrawLine(pen, -k, 0, k, 0);
                g.DrawLine(pen, 0, -k, 0, k);
            }
            g.Restore(state);

            // seta "para cima" (vertical do mundo)
            using (var pen = new Pen(Theme.TextMuted, 1) { EndCap = LineCap.ArrowAnchor })
                g.DrawLine(pen, 12, Height - 30, 12, Height - 60);
            TextRenderer.DrawText(g, "cima", Theme.Small, new Point(2, Height - 30), Theme.TextMuted);

            var cap = new Rectangle(0, Height - 18, Width, 16);
            TextRenderer.DrawText(g, _caption, Theme.Small, cap, Theme.Text, TextFormatFlags.HorizontalCenter);
        }
    }
}
