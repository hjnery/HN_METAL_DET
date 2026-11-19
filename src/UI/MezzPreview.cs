using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Figura do assistente de mezanino: planta (pilares, principais, secundárias) e corte esquemático.</summary>
    public static class MezzPreview
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static void Draw(Graphics g, Rectangle r, ConnParams p)
        {
            var L = new MezzLayout(p);
            if (!L.Valid)
            {
                TextRenderer.Draw(g, "Preencha comprimento, largura e nível do piso.", r);
                return;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var top = new Rectangle(r.X, r.Y, r.Width, r.Height * 62 / 100);
            var bot = new Rectangle(r.X, r.Y + r.Height * 62 / 100 + 2, r.Width, r.Height * 38 / 100 - 2);
            Profile vp = Catalog.Find(p["vigaP"]), vs = Catalog.Find(p["vigaS"]);

            // ---------------- planta
            float m = 38;
            float s = (float)Math.Min((top.Width - 2 * m) / L.Comp, (top.Height - 2 * m) / L.Larg);
            float ox = top.X + (top.Width - (float)L.Comp * s) / 2, oy = top.Y + (top.Height + (float)L.Larg * s) / 2;
            PointF Pt(double x, double y) => new PointF(ox + (float)x * s, oy - (float)y * s);
            MezzDef.Floor(p["piso"], out double tf, out _, out _);
            if (tf > 0)
                using (var br = new SolidBrush(Color.FromArgb(28, Theme.Accent)))
                {
                    var a = Pt(0, L.Larg); g.FillRectangle(br, a.X, a.Y, (float)L.Comp * s, (float)L.Larg * s);
                }
            using (var pSec = new Pen(Color.FromArgb(107, 166, 238), 1.3f))
            using (var pMain = new Pen(Theme.Accent, 3f))
            {
                var ws = L.MainAt;
                for (int j = 0; j + 1 < ws.Count; j++)
                    foreach (double u in L.SecPos)
                        if (L.MainAlongX) g.DrawLine(pSec, Pt(u, ws[j]), Pt(u, ws[j + 1])); else g.DrawLine(pSec, Pt(ws[j], u), Pt(ws[j + 1], u));
                foreach (double w in ws)
                    if (L.MainAlongX) g.DrawLine(pMain, Pt(0, w), Pt(L.Comp, w)); else g.DrawLine(pMain, Pt(w, 0), Pt(w, L.Larg));
            }
            using (var bc = new SolidBrush(Color.FromArgb(200, 55, 45)))
                foreach (double x in L.Xs) foreach (double y in L.Ys) { var c = Pt(x, y); g.FillRectangle(bc, c.X - 4, c.Y - 4, 8, 8); }
            if (p.Bool("cv"))
                using (var pc = new Pen(Color.FromArgb(160, 0, 120), 2f) { DashStyle = DashStyle.Dash })
                {
                    string onde = p["cvOnde"] ?? "";
                    if (!onde.Contains("ao longo de Y")) foreach (double y in new[] { 0.0, L.Larg }) g.DrawLine(pc, Pt(L.Xs[0], y), Pt(L.Xs[1], y));
                    if (!onde.Contains("ao longo de X")) foreach (double x in new[] { 0.0, L.Comp }) g.DrawLine(pc, Pt(x, L.Ys[0]), Pt(x, L.Ys[1]));
                }
            // cotas simples
            using (var f = new Font(Theme.Small.FontFamily, 8f))
            using (var tb = new SolidBrush(Theme.Text))
            using (var pd = new Pen(Color.FromArgb(214, 43, 58), 1f))
            {
                var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                float yb = Pt(0, 0).Y + 16;
                for (int i = 0; i + 1 < L.Xs.Count; i++)
                {
                    var a = Pt(L.Xs[i], 0); var b = Pt(L.Xs[i + 1], 0);
                    g.DrawLine(pd, a.X, yb, b.X, yb); g.DrawLine(pd, a.X, yb - 4, a.X, yb + 4); g.DrawLine(pd, b.X, yb - 4, b.X, yb + 4);
                    g.DrawString((L.Xs[i + 1] - L.Xs[i]).ToString("0", Br), f, tb, (a.X + b.X) / 2, yb + 9, fmt);
                }
                float xl = Pt(0, 0).X - 16;
                for (int j = 0; j + 1 < L.Ys.Count; j++)
                {
                    var a = Pt(0, L.Ys[j]); var b = Pt(0, L.Ys[j + 1]);
                    g.DrawLine(pd, xl, a.Y, xl, b.Y); g.DrawLine(pd, xl - 4, a.Y, xl + 4, a.Y); g.DrawLine(pd, xl - 4, b.Y, xl + 4, b.Y);
                    var st = g.Save(); g.TranslateTransform(xl - 10, (a.Y + b.Y) / 2); g.RotateTransform(-90);
                    g.DrawString((L.Ys[j + 1] - L.Ys[j]).ToString("0", Br), f, tb, 0, 0, fmt); g.Restore(st);
                }
                g.DrawString("PLANTA  ·  vermelho: pilares  ·  azul forte: principais  ·  azul claro: secundárias a cada " + L.SecStep.ToString("0", Br) + " mm", f, tb, top.X + 6, top.Y + 2);
            }

            // ---------------- corte esquemático (ao longo das principais)
            double span = L.MainAlongX ? L.Comp : L.Larg, H = L.H, dP = vp?.D ?? 300, dS = vs?.D ?? 200;
            var us = L.MainAlongX ? L.Xs : L.Ys;
            float m2 = 30;
            float s2 = (float)Math.Min((bot.Width - 2 * m2) / span, (bot.Height - 2 * m2 + 6) / (H + tf + 200));
            float ox2 = bot.X + (bot.Width - (float)span * s2) / 2, oy2 = bot.Bottom - 16;
            PointF P2(double x, double z) => new PointF(ox2 + (float)x * s2, oy2 - (float)z * s2);
            bool over = (p["topo"] ?? "").StartsWith("Viga principal passando");
            using (var pcol = new Pen(Color.FromArgb(200, 55, 45), 3f))
            using (var pbeam = new SolidBrush(Theme.Accent))
            using (var pfloor = new SolidBrush(Color.FromArgb(120, 120, 120)))
            using (var pg = new Pen(Color.FromArgb(120, 120, 120), 1f))
            using (var f = new Font(Theme.Small.FontFamily, 8f))
            using (var tb = new SolidBrush(Theme.Text))
            {
                g.DrawLine(pg, P2(-300, 0), P2(span + 300, 0));
                foreach (double u in us) g.DrawLine(pcol, P2(u, 0), P2(u, over ? H - dP : H));
                var a = P2(0, H); g.FillRectangle(pbeam, a.X, a.Y, (float)span * s2, Math.Max(3f, (float)dP * s2));
                if (tf > 0) { var b = P2(0, H + tf); g.FillRectangle(pfloor, b.X, b.Y, (float)span * s2, Math.Max(2f, (float)tf * s2)); }
                g.DrawString("CORTE  ·  topo das vigas +" + (H / 1000).ToString("0.000", Br) + "  ·  livre sob a viga " + ((H - dP) / 1000).ToString("0.00", Br) + " m", f, tb, bot.X + 6, bot.Y);
            }
        }

        static class TextRenderer
        {
            public static void Draw(Graphics g, string s, Rectangle r)
            {
                using (var b = new SolidBrush(Theme.TextMuted))
                    g.DrawString(s, Theme.Small, b, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            }
        }
    }
}
