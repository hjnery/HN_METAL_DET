using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Desenhos ao vivo das janelas de ligação e do assistente de galpão.</summary>
    public static partial class Previews
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static readonly Font F = new Font("Segoe UI", 7.5f);

        /// <summary>Converte coordenadas em mm (Y para cima) para a tela, encaixando a caixa [x0..x1]×[y0..y1].</summary>
        class Map
        {
            public float S, Ox, Oy;
            public Map(Rectangle r, double x0, double y0, double x1, double y1, float margin = 26)
            {
                double w = Math.Max(x1 - x0, 1), h = Math.Max(y1 - y0, 1);
                S = (float)Math.Min((r.Width - 2 * margin) / w, (r.Height - 2 * margin) / h);
                Ox = r.X + (float)((r.Width - w * S) / 2 - x0 * S);
                Oy = r.Y + (float)((r.Height + h * S) / 2 + y0 * S);
            }
            public PointF P(double x, double y) => new PointF(Ox + (float)x * S, Oy - (float)y * S);
            public RectangleF R(double x0, double y0, double x1, double y1)
            {
                var a = P(Math.Min(x0, x1), Math.Max(y0, y1));
                return new RectangleF(a.X, a.Y, (float)Math.Abs(x1 - x0) * S, (float)Math.Abs(y1 - y0) * S);
            }
        }

        static readonly Pen Steel = new Pen(Theme.Navy, 1.4f);
        static readonly Brush SteelFill = new SolidBrush(Color.FromArgb(70, Theme.Navy2));
        static readonly Brush PlateFill = new SolidBrush(Color.FromArgb(60, 192, 57, 43));
        static readonly Pen PlatePen = new Pen(Color.FromArgb(192, 57, 43), 1.4f);
        static readonly Pen BoltPen = new Pen(Color.FromArgb(150, 0, 150), 1.2f);
        static readonly Pen DimPen = new Pen(Theme.TextMuted, 1f);
        static readonly Brush TextBrush = new SolidBrush(Theme.Text);
        static readonly Brush MutedBrush = new SolidBrush(Theme.TextMuted);

        static void Label(Graphics g, string s, PointF at, bool center = true, Brush b = null)
        {
            var sz = g.MeasureString(s, F);
            g.DrawString(s, F, b ?? MutedBrush, center ? at.X - sz.Width / 2 : at.X, at.Y - sz.Height / 2);
        }

        static void DimH(Graphics g, Map m, double x0, double x1, double y, string txt)
        {
            var a = m.P(x0, y); var b = m.P(x1, y);
            g.DrawLine(DimPen, a, b);
            g.DrawLine(DimPen, a.X, a.Y - 3, a.X, a.Y + 3); g.DrawLine(DimPen, b.X, b.Y - 3, b.X, b.Y + 3);
            Label(g, txt, new PointF((a.X + b.X) / 2, a.Y + 9));   // texto abaixo da linha de cota
        }

        static void DimV(Graphics g, Map m, double y0, double y1, double x, string txt)
        {
            var a = m.P(x, y0); var b = m.P(x, y1);
            g.DrawLine(DimPen, a, b);
            g.DrawLine(DimPen, a.X - 3, a.Y, a.X + 3, a.Y); g.DrawLine(DimPen, b.X - 3, b.Y, b.X + 3, b.Y);
            var st = g.Save();
            g.TranslateTransform(a.X - 8, (a.Y + b.Y) / 2);
            g.RotateTransform(-90);
            Label(g, txt, new PointF(0, 0));
            g.Restore(st);
        }

        static string N(double v) => v.ToString("0.#", Br);

        /// <summary>Contorno de perfil I em planta (x = mesas, y = alma).</summary>
        static void DrawI(Graphics g, Map m, double d, double bf, double tw, double tf)
        {
            var pts = new[]
            {
                m.P(-bf / 2, d / 2), m.P(bf / 2, d / 2), m.P(bf / 2, d / 2 - tf), m.P(tw / 2, d / 2 - tf),
                m.P(tw / 2, -d / 2 + tf), m.P(bf / 2, -d / 2 + tf), m.P(bf / 2, -d / 2), m.P(-bf / 2, -d / 2),
                m.P(-bf / 2, -d / 2 + tf), m.P(-tw / 2, -d / 2 + tf), m.P(-tw / 2, d / 2 - tf), m.P(-bf / 2, d / 2 - tf)
            };
            g.FillPolygon(SteelFill, pts);
            g.DrawPolygon(Steel, pts);
        }

        // ================================================================ PLACA DE BASE (planta)

        public static void BasePlate(Graphics g, Rectangle r, ConnParams p)
        {
            double B = p.Num("B"), L = p.Num("L"), ex = p.Num("ex"), ey = p.Num("ey");
            var a = Catalog.FindAnchor(p["chumb"]);
            var m = new Map(r, -B / 2 - 40, -L / 2 - 40, B / 2 + 40, L / 2 + 40, 30);
            var rect = m.R(-B / 2, -L / 2, B / 2, L / 2);
            g.FillRectangle(PlateFill, rect); g.DrawRectangle(PlatePen, rect.X, rect.Y, rect.Width, rect.Height);
            string rc = ConnectionDefs.RibCode(p);
            double d = p.Num("_d"), bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf"), tn = p.Num("tn");
            if (rc != "0")
                using (var pn = new Pen(Color.FromArgb(192, 57, 43), Math.Max(1, (float)tn * m.S)))
                {
                    if (rc == "2" || rc == "4" || rc == "Q") { g.DrawLine(pn, m.P(0, d / 2), m.P(0, L / 2)); g.DrawLine(pn, m.P(0, -d / 2), m.P(0, -L / 2)); }
                    if (rc == "4") { g.DrawLine(pn, m.P(tw / 2, 0), m.P(B / 2, 0)); g.DrawLine(pn, m.P(-tw / 2, 0), m.P(-B / 2, 0)); }
                    if (rc == "M" || rc == "Q")
                        foreach (int sy in new[] { 1, -1 }) foreach (int sx in new[] { 1, -1 })
                            g.DrawLine(pn, m.P(sx * bf / 2, sy * (d / 2 - tf / 2)), m.P(sx * B / 2, sy * (d / 2 - tf / 2)));
                }
            string cis = p["cis"] ?? "";
            if (cis.StartsWith("Chapa") || cis.StartsWith("Perfil"))
                using (var dash = new Pen(Color.FromArgb(120, 120, 118), 1.2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    double ky = Math.Min(L * 0.6, d * 0.8), kx = cis.StartsWith("Perfil") ? Math.Min(B * 0.5, bf * 0.6) : 19;
                    var kr = m.R(-kx / 2, -ky / 2, kx / 2, ky / 2); g.DrawRectangle(dash, kr.X, kr.Y, kr.Width, kr.Height);
                }
            if (d > 0) DrawI(g, m, d, bf, tw, tf);
            if (a != null)
            {
                var pos = ConnectionDefs.AnchorLayout(p).Select(q => new[] { q.X, q.Y }).ToList();
                bool std = p["furo"].StartsWith("Padr");
                foreach (var q in pos)
                {
                    if (!std) { var wr = m.R(q[0] - a.WasherSide / 2, q[1] - a.WasherSide / 2, q[0] + a.WasherSide / 2, q[1] + a.WasherSide / 2); g.DrawRectangle(Pens.Gray, wr.X, wr.Y, wr.Width, wr.Height); }
                    var c = m.P(q[0], q[1]); float rr = (float)(a.D / 2 * m.S);
                    g.FillEllipse(Brushes.DarkOrange, c.X - rr, c.Y - rr, 2 * rr, 2 * rr);
                }
            }
            DimH(g, m, -B / 2, B / 2, -L / 2 - 22, "B = " + N(B));
            DimV(g, m, -L / 2, L / 2, -B / 2 - 22, "L = " + N(L));
            DimH(g, m, B / 2 - ex, B / 2, L / 2 + 14, N(ex));
            DimV(g, m, L / 2 - ey, L / 2, B / 2 + 14, N(ey));
            Label(g, $"Placa {N(p.Num("t"))} mm · {p["n"]} chumbadores Ø {p["chumb"]} {p["tipo"]} × {N(p.Num("comp"))}", new PointF(r.X + 4, r.Bottom - 6), false, TextBrush);
        }

        // ================================================================ CHAPA DE TOPO (planta)

        public static void CapPlate(Graphics g, Rectangle r, ConnParams p)
        {
            double B = p.Num("B"), L = p.Num("L"), ex = p.Num("ex"), ey = p.Num("ey");
            var b = Catalog.FindBolt(p["paraf"]);
            var m = new Map(r, -B / 2 - 40, -L / 2 - 40, B / 2 + 40, L / 2 + 40, 30);
            var rect = m.R(-B / 2, -L / 2, B / 2, L / 2);
            g.FillRectangle(PlateFill, rect); g.DrawRectangle(PlatePen, rect.X, rect.Y, rect.Width, rect.Height);
            using (var dash = new Pen(Theme.Navy, 1) { DashStyle = DashStyle.Dash })
            {
                double d = p.Num("_d"), bf = p.Num("_bf");
                var cr = m.R(-bf / 2, -d / 2, bf / 2, d / 2);
                g.DrawRectangle(dash, cr.X, cr.Y, cr.Width, cr.Height);
            }
            if (b != null)
            {
                var pos = p.Int("n") == 2 ? new[] { new[] { 0.0, L / 2 - ey }, new[] { 0.0, -(L / 2 - ey) } }
                    : new[] { new[] { B / 2 - ex, L / 2 - ey }, new[] { -(B / 2 - ex), L / 2 - ey }, new[] { B / 2 - ex, -(L / 2 - ey) }, new[] { -(B / 2 - ex), -(L / 2 - ey) } };
                foreach (var q in pos) { var c = m.P(q[0], q[1]); float rr = (float)(b.Hole / 2 * m.S); g.DrawEllipse(BoltPen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr); }
            }
            DimH(g, m, -B / 2, B / 2, -L / 2 - 22, "B = " + N(B));
            DimV(g, m, -L / 2, L / 2, -B / 2 - 22, "L = " + N(L));
            Label(g, "Tracejado: projeção do pilar", new PointF(r.X + 4, r.Bottom - 6), false);
        }

        // ================================================================ CHAPA DE EXTREMIDADE (vista frontal)

        public static void EndPlate(Graphics g, Rectangle r, ConnParams p)
        {
            double d = p.Num("_d"), bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf");
            double lat = p.Num("lat"), sup = p.Num("sup"), inf = p.Num("inf"), gg = p.Num("g"), pf = p.Num("pf");
            double W = bf + 2 * lat;
            var b = Catalog.FindBolt(p["paraf"]);
            var m = new Map(r, -W / 2 - 40, -d / 2 - inf - 30, W / 2 + 40, d / 2 + sup + 30, 30);
            var rect = m.R(-W / 2, -d / 2 - inf, W / 2, d / 2 + sup);
            g.FillRectangle(PlateFill, rect); g.DrawRectangle(PlatePen, rect.X, rect.Y, rect.Width, rect.Height);
            // seção da viga (vista de frente: I com alma vertical)
            var pts = new[]
            {
                m.P(-bf / 2, d / 2), m.P(bf / 2, d / 2), m.P(bf / 2, d / 2 - tf), m.P(tw / 2, d / 2 - tf),
                m.P(tw / 2, -d / 2 + tf), m.P(bf / 2, -d / 2 + tf), m.P(bf / 2, -d / 2), m.P(-bf / 2, -d / 2),
                m.P(-bf / 2, -d / 2 + tf), m.P(-tw / 2, -d / 2 + tf), m.P(-tw / 2, d / 2 - tf), m.P(-bf / 2, d / 2 - tf)
            };
            g.FillPolygon(SteelFill, pts); g.DrawPolygon(Steel, pts);
            if (b != null)
            {
                var rows = new List<double>();
                if (p.Bool("extsup")) rows.Add(d / 2 + pf);
                int nint = p.Int("nint", 1);
                double iTop = d / 2 - tf - pf, iBot = -d / 2 + tf + pf;
                if (nint == 1) rows.Add(iTop); else for (int i = 0; i < nint; i++) rows.Add(iTop + (iBot - iTop) * i / (nint - 1));
                if (p.Bool("extinf")) rows.Add(-d / 2 - pf);
                foreach (var y in rows)
                    foreach (var x in new[] { -gg / 2, gg / 2 })
                    { var c = m.P(x, y); float rr = (float)(b.Hole / 2 * m.S); g.DrawEllipse(BoltPen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr); }
            }
            DimH(g, m, -gg / 2, gg / 2, -d / 2 - inf - 16, "g = " + N(gg));
            DimV(g, m, -d / 2 - inf, d / 2 + sup, -W / 2 - 16, N(d + inf + sup));
            Label(g, $"Chapa {N(W)} × {N(d + inf + sup)} × {N(p.Num("t"))} · {p["paraf"]}", new PointF(r.X + 4, r.Bottom - 6), false, TextBrush);
        }

        // ================================================================ SUPORTE DE TERÇA (vista lateral)

        public static void Cleat(Graphics g, Rectangle r, ConnParams p)
        {
            double h = p.Num("h"), e = p.Num("e"), s = p.Num("s"), y = p.Num("yfuro"), dT = p.Num("_d");
            int n = p.Int("n", 2);
            double w = 2 * (25 + (n - 1) * s + e);
            var b = Catalog.FindBolt(p["paraf"]);
            var m = new Map(r, -w / 2 - 80, -60, w / 2 + 80, Math.Max(dT, h) + 40, 30);
            // topo da viga
            g.FillRectangle(SteelFill, m.R(-w / 2 - 70, -40, w / 2 + 70, 0));
            Label(g, "viga / banzo", m.P(0, -20));
            // terça (alma) tracejada
            using (var dash = new Pen(Theme.Navy, 1) { DashStyle = DashStyle.Dash })
            { var tr = m.R(-w / 2 - 70, 0, w / 2 + 70, dT); g.DrawRectangle(dash, tr.X, tr.Y, tr.Width, tr.Height); }
            var rect = m.R(-w / 2, 0, w / 2, h);
            g.FillRectangle(PlateFill, rect); g.DrawRectangle(PlatePen, rect.X, rect.Y, rect.Width, rect.Height);
            if (b != null)
                foreach (int sg in new[] { -1, 1 })
                    for (int k = 0; k < n; k++)
                    { var c = m.P(sg * (25 + k * s), y); float rr = (float)(b.Hole / 2 * m.S); g.DrawEllipse(BoltPen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr); }
            DimV(g, m, 0, h, -w / 2 - 14, "h = " + N(h));
            DimV(g, m, 0, y, w / 2 + 14, N(y));
            Label(g, "Tracejado: alma da terça. Furos dos dois lados = duas terças no mesmo suporte.", new PointF(r.X + 4, r.Bottom - 6), false);
        }

        // ================================================================ CHAPA DE CONTRAVENTO (elevação)

        public static void RodPlate(Graphics g, Rectangle r, ConnParams p)
        {
            double d = Math.Max(p.Num("_d"), 8), t = p.Num("t"), b = p.Num("b"), sobra = p.Num("sobra");
            bool two = p["porcas"].StartsWith("Porca dos dois");
            var m = new Map(r, -60, -b * 0.9, b * 1.6 + 120, b * 1.1, 30);
            // pilar (face em x = 0)
            g.FillRectangle(SteelFill, m.R(-55, -b * 0.85, 0, b * 1.05));
            Label(g, "pilar / viga", m.P(-28, b * 0.95));
            // barra a 45°
            double ang = Math.PI / 4, cx = b / 2 * Math.Cos(ang) + 8, cy = 0;   // centro do furo
            double ux = Math.Cos(ang), uy = Math.Sin(ang);                     // direção da barra (sai do pilar)
            double vx = -uy, vy = ux;                                         // plano da chapa
            PointF Q(double a, double c) => m.P(cx + ux * a + vx * c, cy + uy * a + vy * c);
            var plate = new[] { Q(-t / 2, -b / 2), Q(t / 2, -b / 2), Q(t / 2, b / 2), Q(-t / 2, b / 2) };
            g.FillPolygon(PlateFill, plate); g.DrawPolygon(PlatePen, plate);
            using (var rod = new Pen(Theme.Navy, (float)Math.Max(2, d * m.S)))
                g.DrawLine(rod, Q(-t / 2 - 2 * d * 0.9 - 6 - sobra, 0), Q(b * 1.5, 0));
            // porcas e arruela do lado do pilar (lado de fora da chapa = em direção ao pilar)
            double a0 = -t / 2 - 3;
            for (int k = 0; k < 2; k++)
            {
                var nut = new[] { Q(a0 - k * d * 0.9, -d * 0.85), Q(a0 - (k + 1) * d * 0.9, -d * 0.85), Q(a0 - (k + 1) * d * 0.9, d * 0.85), Q(a0 - k * d * 0.9, d * 0.85) };
                g.FillPolygon(Brushes.DimGray, nut);
            }
            if (two)
            {
                var nut = new[] { Q(t / 2, -d * 0.85), Q(t / 2 + d * 0.9, -d * 0.85), Q(t / 2 + d * 0.9, d * 0.85), Q(t / 2, d * 0.85) };
                g.FillPolygon(Brushes.DimGray, nut);
            }
            Label(g, $"CH {N(t)} × {N(b)} × {N(b)}", Q(b * 0.2, b * 0.75));
            Label(g, $"furo Ø{N(d + p.Num("folga"))}", Q(b * 0.6, -b * 0.5));
            Label(g, two ? "porca dos dois lados" : "arruela + porca + contraporca", Q(-t / 2 - 20, -b * 0.75));
            Label(g, "Chapa perpendicular à barra, soldada no apoio (filete mínimo NBR 8800 Tab. 10).", new PointF(r.X + 4, r.Bottom - 6), false);
        }

        // ================================================================ ENRIJECEDOR (seção)

        public static void Stiffener(Graphics g, Rectangle r, ConnParams p)
        {
            double d = p.Num("_d"), bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf"), c = p.Num("c");
            var m = new Map(r, -bf / 2 - 40, -d / 2 - 30, bf / 2 + 40, d / 2 + 30, 30);
            bool both = !p["lados"].StartsWith("S");
            foreach (int sg in both ? new[] { 1, -1 } : new[] { 1 })
            {
                double x0 = sg * tw / 2, x1 = sg * bf / 2, yb = -d / 2 + tf, yt = d / 2 - tf;
                var pts = new[] { m.P(x0, yb + c), m.P(x0 + sg * c, yb), m.P(x1, yb), m.P(x1, yt), m.P(x0 + sg * c, yt), m.P(x0, yt - c) };
                g.FillPolygon(PlateFill, pts); g.DrawPolygon(PlatePen, pts);
            }
            using (var pen = new Pen(Theme.Navy, 1.4f))
            {
                var pts = new[]
                {
                    m.P(-bf / 2, d / 2), m.P(bf / 2, d / 2), m.P(bf / 2, d / 2 - tf), m.P(tw / 2, d / 2 - tf),
                    m.P(tw / 2, -d / 2 + tf), m.P(bf / 2, -d / 2 + tf), m.P(bf / 2, -d / 2), m.P(-bf / 2, -d / 2),
                    m.P(-bf / 2, -d / 2 + tf), m.P(-tw / 2, -d / 2 + tf), m.P(-tw / 2, d / 2 - tf), m.P(-bf / 2, d / 2 - tf)
                };
                g.DrawPolygon(pen, pts);
            }
            Label(g, $"{p["_perfil"]} · enrijecedor {N(p.Num("t"))} mm, chanfro {N(c)} mm", new PointF(r.X + 4, r.Bottom - 6), false, TextBrush);
        }

        // ================================================================ GALPÃO (pórtico + planta)

        public static void Shed(Graphics g, Rectangle r, ConnParams p)
        {
            var L = new ShedLayout(p);
            if (!L.Valid) { Label(g, "Preencha vão, vãos entre pórticos, espaçamento e altura.", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            var top = new Rectangle(r.X, r.Y, r.Width, r.Height * 55 / 100);
            var bot = new Rectangle(r.X, r.Y + r.Height * 55 / 100 + 4, r.Width, r.Height * 45 / 100 - 4);

            // ---- pórtico (elevação, plano Y-Z)
            double zr = L.RidgeZ;
            var m = new Map(top, -1000, -500, L.W + 1000, zr + 800, 18);
            using (var col = new Pen(Theme.Navy, 3))
            {
                g.DrawLine(col, m.P(0, 0), m.P(0, L.ColumnTop(0)));
                g.DrawLine(col, m.P(L.W, 0), m.P(L.W, L.ColumnTop(1)));
                if (!L.Truss)
                {
                    g.DrawLine(col, m.P(0, L.RoofZ(0)), m.P(L.RidgeY, L.RoofZ(L.RidgeY)));
                    if (L.TwoWaters) g.DrawLine(col, m.P(L.W, L.RoofZ(L.W)), m.P(L.RidgeY, L.RoofZ(L.RidgeY)));
                }
            }
            if (L.Truss)
                using (var ch = new Pen(Theme.Navy, 2))
                using (var web = new Pen(Theme.Navy2, 1))
                {
                    var nodes = L.TrussNodes();
                    foreach (var path in new[] { L.BotPath(), L.TopPath(0, L.W) }) g.DrawLines(ch, path.Select(q => m.P(q.X, q.Y)).ToArray());
                    for (int k = 0; k < nodes.Count; k++) g.DrawLine(web, m.P(nodes[k], L.BotZ(nodes[k])), m.P(nodes[k], L.TopChordZ(nodes[k])));
                    string tp = p["trel"];
                    for (int k = 0; k + 1 < nodes.Count; k++)
                    {
                        bool left = !L.TwoWaters || nodes[k + 1] <= L.W / 2 + 1;
                        double ya = nodes[k], yb = nodes[k + 1];
                        PointF bA = m.P(ya, L.BotZ(ya)), bB = m.P(yb, L.BotZ(yb)), tA = m.P(ya, L.TopChordZ(ya)), tB = m.P(yb, L.TopChordZ(yb));
                        if (tp.StartsWith("Pratt")) g.DrawLine(web, left ? tA : bA, left ? bB : tB);
                        else if (tp.StartsWith("Howe")) g.DrawLine(web, left ? bA : tA, left ? tB : bB);
                        else g.DrawLine(web, k % 2 == 0 ? bA : tA, k % 2 == 0 ? tB : bB);
                    }
                }
            using (var pb = new SolidBrush(Theme.Cyan))
                foreach (var y in L.PurlinYLeft.Concat(L.PurlinYRight))
                { var c = m.P(y, L.RoofZ(y)); g.FillRectangle(pb, c.X - 2, c.Y - 4, 4, 4); }
            g.DrawLine(DimPen, m.P(-800, 0), m.P(L.W + 800, 0));
            DimH(g, m, 0, L.W, -350, "vão " + N(L.W / 1000) + " m");
            DimV(g, m, 0, L.H, -500, N(L.H / 1000) + " m");
            Label(g, $"{(L.Arc != null ? $"arco: flecha {N(L.Arc.Rise)}, raio {N(L.Arc.R / 1000)} m · topo" : "cumeeira")} {N(zr / 1000)} m · {L.PurlinLinesTotal} terças por vão", new PointF(top.X + 4, top.Y + 8), false, TextBrush);

            // ---- planta da cobertura
            double len = L.N * L.Lb;
            var m2 = new Map(bot, -800, -800, len + 800, L.W + 800, 14);
            using (var fr = new Pen(Theme.Navy, 2))
                for (int i = 0; i <= L.N; i++) g.DrawLine(fr, m2.P(i * L.Lb, 0), m2.P(i * L.Lb, L.W));
            using (var pp = new Pen(Theme.Cyan, 1))
                foreach (var y in L.PurlinYLeft.Concat(L.PurlinYRight)) g.DrawLine(pp, m2.P(0, y), m2.P(len, y));
            int lines = ShedDef.SagRodLines(p);
            using (var sr = new Pen(Color.FromArgb(150, 150, 150), 1) { DashStyle = DashStyle.Dot })
                for (int i = 0; i < L.N; i++)
                    for (int k = 1; k <= lines; k++)
                    { double x = i * L.Lb + L.Lb * k / (lines + 1); g.DrawLine(sr, m2.P(x, 0), m2.P(x, L.W)); }
            if (p.Bool("cvCob"))
            {
                var bays = new List<int> { 0 }; if (L.N > 1) bays.Add(L.N - 1);
                if (p["cvVaos"].StartsWith("Extremos e") && L.N >= 5) bays.Add(L.N / 2);
                using (var cv = new Pen(Color.FromArgb(214, 140, 0), 1.2f))
                    foreach (int i in bays.Distinct())
                    {
                        double half = L.TwoWaters ? L.W / 2 : L.W;
                        foreach (double y0 in L.TwoWaters ? new[] { 0.0, half } : new[] { 0.0 })
                        {
                            g.DrawLine(cv, m2.P(i * L.Lb, y0), m2.P((i + 1) * L.Lb, y0 + half));
                            g.DrawLine(cv, m2.P((i + 1) * L.Lb, y0), m2.P(i * L.Lb, y0 + half));
                        }
                    }
            }
            DimH(g, m2, 0, len, -450, $"{L.N} × {N(L.Lb / 1000)} = {N(len / 1000)} m");
            Label(g, "Planta: pórticos, terças (ciano), correntes (pontilhado), contraventos (laranja)", new PointF(bot.X + 4, bot.Bottom - 6), false);
        }

        public static Action<Graphics, Rectangle, ConnParams> For(string type)
        {
            switch (type)
            {
                case ConnectionDefs.BasePlate: return BasePlate;
                case ConnectionDefs.CapPlate: return CapPlate;
                case ConnectionDefs.EndPlate:
                case ConnectionDefs.Ridge: return EndPlate;
                case ConnectionDefs.PurlinCleat: return Cleat;
                case ConnectionDefs.Stiffener: return Stiffener;
                case ConnectionDefs.RodPlate: return RodPlate;
                case ConnectionDefs.GirtCleat: return GirtCleat;
                case ConnectionDefs.KneeBrace: return KneeBrace;
                case ConnectionDefs.RodWeb: return RodWeb;
                case ConnectionDefs.Strut: return Strut;
                // tipos novos: o croqui da solução escolhida (acompanha o campo "Solução")
                case ConnectionDefs.BeamBeam:
                case ConnectionDefs.Gusset: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["var"]));
                case ConnectionDefs.Splice: case ConnectionDefs.SpliceL: case ConnectionDefs.Bracket: case ConnectionDefs.TubePlate:
                case ConnectionDefs.FlangePlates: case ConnectionDefs.XPlate: case ConnectionDefs.Studs: case ConnectionDefs.LoosePlate: case ConnectionDefs.ContourPlate: case ConnectionDefs.TaperBeam:
                case ConnectionDefs.StubBracket: case ConnectionDefs.BeamOnConcrete: case ConnectionDefs.Flange: case ConnectionDefs.Batten:
                case ConnectionDefs.CurvedSheets:
                case ConnectionDefs.FlatSheets:
                case ConnectionDefs.Rail:
                    return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["var"]));
                case ConnectionDefs.Cope: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["lados"]));
                case ConnectionDefs.Notch: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["lado"]));
                case ConnectionDefs.Eave: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["estrutura"]));
                case ConnectionDefs.Stair: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["tipo"]));
                case ConnectionDefs.SpliceTube: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["nerv"]));
                case ConnectionDefs.Insert: return (g, r, p) => SketchPaint.Draw(g, Rectangle.Inflate(r, -20, -20), ConnSketch.For(type, p["apoio"]));
                default: return null;
            }
        }
    }
}
