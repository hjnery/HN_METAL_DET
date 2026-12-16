using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Pré-visualizações da v0.6: apoios (placa de base em planta + elevação), cobertura, chapa contínua no montante,
    /// mão-francesa, suporte de longarina, corrente na alma, agulha e o corte do banzo com as diagonais encaixadas.
    /// Todas recebem os mesmos parâmetros da janela; a aba ativa chega em p["_tab"].
    /// </summary>
    public static partial class Previews
    {
        static readonly Brush ConcreteFill = new SolidBrush(Color.FromArgb(200, 200, 196));
        static readonly Pen ConcretePen = new Pen(Color.FromArgb(120, 120, 116), 1.2f);
        static readonly Brush AnchorBrush = new SolidBrush(Color.FromArgb(214, 120, 0));

        static string Tab(ConnParams p) => p["_tab"] ?? "";

        static void Hatch(Graphics g, RectangleF rc)
        {
            using (var hb = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(150, 150, 146), Color.FromArgb(214, 214, 210)))
                g.FillRectangle(hb, rc);
            g.DrawRectangle(ConcretePen, rc.X, rc.Y, rc.Width, rc.Height);
        }

        static void Hole(Graphics g, PointF c, float rr) => g.DrawEllipse(BoltPen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr);

        static void Caption(Graphics g, Rectangle r, string s) => Label(g, s, new PointF(r.X + 4, r.Bottom - 6), false, TextBrush);

        /// <summary>Contorno de U/Ue: alma em x = -bf/2 (vertical na tela), abas para +x. rot90 = alma horizontal embaixo, abas para cima.</summary>
        static PointF[] Channel(Map m, double cx, double cy, double d, double bf, double t, bool webBottom)
        {
            var pts = new List<double[]>
            {
                new[] { -bf / 2, -d / 2 }, new[] { bf / 2, -d / 2 }, new[] { bf / 2, -d / 2 + t }, new[] { -bf / 2 + t, -d / 2 + t },
                new[] { -bf / 2 + t, d / 2 - t }, new[] { bf / 2, d / 2 - t }, new[] { bf / 2, d / 2 }, new[] { -bf / 2, d / 2 }
            };
            // webBottom: gira 90° (x → y): alma horizontal embaixo, abas subindo
            return pts.Select(q => webBottom ? m.P(cx + q[1], cy + q[0]) : m.P(cx + q[0], cy + q[1])).ToArray();
        }

        // ================================================================ APOIO (placa de base: planta + elevação)

        public static void Support(Graphics g, Rectangle r, ConnParams p, Profile col)
        {
            if (col == null) { Label(g, "Escolha o perfil do pilar para ver a placa de base.", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            var bp = SupportDef.ToBasePlate(p, col);
            var left = new Rectangle(r.X, r.Y, r.Width * 52 / 100, r.Height - 14);
            var right = new Rectangle(r.X + r.Width * 52 / 100 + 6, r.Y, r.Width * 48 / 100 - 6, r.Height - 14);
            BasePlate(g, left, bp);
            Label(g, "PLANTA", new PointF(left.X + 4, left.Y + 6), false, TextBrush);

            // elevação (corte pela alma)
            double L = bp.Num("L"), t = bp.Num("t"), gr = bp.Num("graute"), hn = bp.Num("hn"), d = col.D;
            var a = Catalog.FindAnchor(bp["chumb"]);
            double emb = Math.Min(bp.Num("comp"), 700);
            var m = new Map(right, -L / 2 - 80, -gr - emb * 0.55, L / 2 + 80, Math.Max(hn, 200) + 120, 16);
            Hatch(g, m.R(-L / 2 - 70, -gr - emb * 0.5, L / 2 + 70, -gr));
            g.FillRectangle(new SolidBrush(Color.FromArgb(230, 228, 222)), m.R(-L / 2 - 40, -gr, L / 2 + 40, 0));
            g.DrawRectangle(ConcretePen, m.R(-L / 2 - 40, -gr, L / 2 + 40, 0).X, m.R(-L / 2 - 40, -gr, L / 2 + 40, 0).Y, m.R(-L / 2 - 40, -gr, L / 2 + 40, 0).Width, m.R(-L / 2 - 40, -gr, L / 2 + 40, 0).Height);
            var pr = m.R(-L / 2, 0, L / 2, t);
            g.FillRectangle(PlateFill, pr); g.DrawRectangle(PlatePen, pr.X, pr.Y, pr.Width, pr.Height);
            // pilar (mesas em ± d/2)
            double tf = col.Shape == ShapeKind.I || col.Shape == ShapeKind.U ? col.Tf : col.T;
            double top = Math.Max(hn, 200) + 100;
            foreach (int sg in new[] { -1, 1 })
            {
                var fr = m.R(sg * d / 2 - (sg > 0 ? tf : 0), t, sg * d / 2 + (sg < 0 ? tf : 0), top);
                g.FillRectangle(SteelFill, fr); g.DrawRectangle(Steel, fr.X, fr.Y, fr.Width, fr.Height);
            }
            string rcode = ConnectionDefs.RibCode(bp);
            if (rcode != "0")
                foreach (int sg in new[] { -1, 1 })
                {
                    double x0 = sg * d / 2, x1 = sg * L / 2;
                    var pts = new[] { m.P(x0, t), m.P(x1, t), m.P(x1, t + Math.Min(20, hn / 4)), m.P(x0, t + hn) };
                    g.FillPolygon(PlateFill, pts); g.DrawPolygon(PlatePen, pts);
                }
            if (a != null)
            {
                int n = bp.Int("n", 4);
                double xa = n == 2 ? 0 : L / 2 - bp.Num("ey");
                var xs = n == 2 ? new[] { -Math.Min(d / 2 - tf - a.D, 40), Math.Min(d / 2 - tf - a.D, 40) } : new[] { -xa, xa };
                string tipo = bp["tipo"];
                using (var pen = new Pen(Color.FromArgb(214, 120, 0), (float)Math.Max(1.5, a.D * m.S)))
                    foreach (var x in xs)
                    {
                        double proj = a.WasherT + a.D + 25, below = emb * 0.5 - 20;
                        g.DrawLine(pen, m.P(x, t + proj), m.P(x, -gr - below));
                        double dir = x < 0 ? 1 : -1;
                        if (ConnectionDefs.AnchorKind(tipo) == "J") { g.DrawLine(pen, m.P(x, -gr - below), m.P(x + dir * 3 * a.D, -gr - below)); g.DrawLine(pen, m.P(x + dir * 3 * a.D, -gr - below), m.P(x + dir * 3 * a.D, -gr - below + 4 * a.D)); }
                        else if (ConnectionDefs.AnchorKind(tipo) == "L") g.DrawLine(pen, m.P(x, -gr - below), m.P(x + dir * 4 * a.D, -gr - below));
                        var nut = m.R(x - a.D * 0.9, t + a.WasherT, x + a.D * 0.9, t + a.WasherT + a.D);
                        g.FillRectangle(Brushes.DimGray, nut);
                    }
            }
            DimV(g, m, -gr, 0, -L / 2 - 50, "graute " + N(gr));
            Label(g, "CORTE", new PointF(right.X + 4, right.Y + 6), false, TextBrush);
            string tipoAp = p["apTipo"].StartsWith("Rotulado") ? "Rotulado" : p["apTipo"].StartsWith("Engastado refor") ? "Engastado reforçado" : "Engastado";
            Caption(g, r, $"{tipoAp}: placa {N(bp.Num("B"))} × {N(L)} × {N(t)} · {bp["n"]} chumbadores Ø {bp["chumb"]} {bp["tipo"]} · nervuras: {(string.IsNullOrEmpty(bp["nervTipo"]) ? bp["nerv"] : bp["nervTipo"])}");
        }

        // ================================================================ CORTE DO BANZO COM AS DIAGONAIS

        /// <summary>Banzo U/Ue com a alma horizontal e as abas para cima; diagonais/montantes encaixados entre as abas.</summary>
        public static void ChordSection(Graphics g, Rectangle r, string chordName, string webName, double folga)
        {
            var c = Catalog.Find(chordName); var w = Catalog.Find(webName);
            if (c == null || w == null) { Label(g, "Banzo/diagonal fora do catálogo", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            bool chan = c.Shape == ShapeKind.U || c.Shape == ShapeKind.UE || c.Shape == ShapeKind.UD;
            double D = c.D, Bf = c.Bf, tc = c.Shape == ShapeKind.U ? Math.Max(c.Tw, c.Tf) : c.T;
            var m = new Map(r, -D / 2 - 30, -20, D / 2 + 30, Bf + Math.Max(w.D, w.Bf) * 0.9 + 20, 10);
            using (var bg = new SolidBrush(Color.FromArgb(248, 248, 246))) g.FillRectangle(bg, r);
            g.DrawRectangle(Pens.Silver, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (!chan) { Label(g, "Banzo não é U/Ue: diagonais centradas.", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            // banzo (alma embaixo, abas para cima)
            var pts = Channel(m, 0, Bf / 2, D, Bf, tc, true);
            g.FillPolygon(SteelFill, pts); g.DrawPolygon(Steel, pts);
            double gap = D - 2 * tc, y0 = tc + folga;
            if (w.Shape == ShapeKind.L)
            {
                double leg = Math.Max(w.Bf, w.D), tw = w.T;
                bool dbl = gap >= 2 * leg + 2;
                foreach (int sg in dbl ? new[] { -1, 1 } : new[] { 0 })
                {
                    double xf = sg == 0 ? -leg / 2 : sg * gap / 2;          // face interna da aba do banzo
                    double xin = sg == 0 ? leg / 2 : xf - sg * leg;          // ponta da perna horizontal
                    var L = sg == 0
                        ? new[] { m.P(-leg / 2, y0), m.P(leg / 2, y0), m.P(leg / 2, y0 + tw), m.P(-leg / 2 + tw, y0 + tw), m.P(-leg / 2 + tw, y0 + leg), m.P(-leg / 2, y0 + leg) }
                        : new[] { m.P(xf, y0), m.P(xin, y0), m.P(xin, y0 + tw), m.P(xf - sg * tw, y0 + tw), m.P(xf - sg * tw, y0 + leg), m.P(xf, y0 + leg) };
                    g.FillPolygon(PlateFill, L); g.DrawPolygon(PlatePen, L);
                }
                Label(g, dbl ? $"2 × {w.Name} encostadas nas abas · sobra {gap - 2 * leg:0} mm" : $"{w.Name} simples (dupla não cabe: vão {gap:0} mm)", new PointF(r.X + r.Width / 2f, r.Y + 8));
            }
            else if (w.Shape == ShapeKind.U || w.Shape == ShapeKind.UE || w.Shape == ShapeKind.UD)
            {
                double tw = w.Shape == ShapeKind.U ? Math.Max(w.Tw, w.Tf) : w.T;
                // altura do U atravessando o plano (horizontal na tela), abas paralelas às do banzo
                var u = Channel(m, 0, y0 + w.Bf / 2, w.D, w.Bf, tw, true);
                g.FillPolygon(PlateFill, u); g.DrawPolygon(PlatePen, u);
                string fit = w.D > gap + 0.5 ? $"não cabe (vão {gap:0} mm)" : $"folga {(gap - w.D) / 2:0.#} mm por lado";
                Label(g, $"{w.Name} entre as abas · {fit}", new PointF(r.X + r.Width / 2f, r.Y + 8));
            }
            DimH(g, m, -gap / 2, gap / 2, -10, "vão livre " + N(gap));
            Label(g, $"folga {N(folga)} até a alma", m.P(D / 2 + 4, y0), false);
        }

        // ================================================================ GALPÃO: despacho por aba

        public static void ShedTabbed(Graphics g, Rectangle r, ConnParams p)
        {
            string tab = Tab(p);
            if (tab == "Apoios")
            {
                bool lattice = p["pilarTipo"].StartsWith("Pilar tre");
                Profile col = lattice ? LatticeEnvelope(p) : Catalog.Find(p["pilar"]);
                Support(g, r, p, col);
                return;
            }
            if (tab == "Fechamento") { Wall(g, r, p); return; }
            Shed(g, r, p);
            if (tab == "Pórtico" && !p["tipo"].StartsWith("Alma"))
            {
                var inset = new Rectangle(r.Right - r.Width * 36 / 100 - 2, r.Y + 2, r.Width * 36 / 100, r.Height * 30 / 100);
                ChordSection(g, inset, p["bi"], p["diag"], p.Num("folga", 5));
            }
        }

        static Profile LatticeEnvelope(ConnParams p)
        {
            var c = Catalog.Find(p["ptBanzo"]);
            if (c == null) return null;
            return new Profile { Name = "Pilar treliçado 2×" + c.Name, Shape = ShapeKind.I, D = p.Num("ptLarg") + c.Bf, Bf = c.D, Tw = 1, Tf = c.Shape == ShapeKind.U ? c.Tw : c.T };
        }

        /// <summary>Elevação da parede lateral: pilares, longarinas (faixa) e telhas.</summary>
        static void Wall(Graphics g, Rectangle r, ConnParams p)
        {
            double esp = p.Num("esp"), H = p.Num("altura");
            int n = Math.Max(1, p.Int("npor"));
            if (esp <= 0 || H <= 0) return;
            int show = Math.Min(n, 4);
            double len = show * esp;
            double z0 = p["fechAltura"].StartsWith("Faixa") ? p.Num("fechDe") : 0;
            double z1 = p["fechAltura"].StartsWith("Faixa") && p.Num("fechAte") > 0 ? Math.Min(p.Num("fechAte"), H) : H;
            var m = new Map(r, -600, -400, len + 600, H + 500, 18);
            if (z0 > 0) Hatch(g, m.R(0, 0, len, z0));
            using (var sheet = new SolidBrush(Color.FromArgb(40, Theme.Cyan))) g.FillRectangle(sheet, m.R(0, z0, len, z1));
            using (var col = new Pen(Theme.Navy, 3))
                for (int i = 0; i <= show; i++) g.DrawLine(col, m.P(i * esp, 0), m.P(i * esp, H));
            double smax = Math.Max(500, p.Num("smaxLong"));
            int k = Math.Max(1, (int)Math.Ceiling((z1 - z0) / smax));
            using (var gp = new Pen(Color.FromArgb(0, 128, 160), 2))
                for (int j = 0; j <= k; j++)
                {
                    double z = z0 + (z1 - z0) * j / k;
                    if (j == 0 && z0 == 0) z = Math.Min(300, z1);
                    g.DrawLine(gp, m.P(0, z), m.P(len, z));
                }
            g.DrawLine(DimPen, m.P(-500, 0), m.P(len + 500, 0));
            DimV(g, m, z0, z1, -350, "fechamento " + N((z1 - z0) / 1000) + " m");
            if (z0 > 0) Label(g, "alvenaria", m.P(len / 2, z0 / 2));
            Caption(g, r, $"Parede lateral (primeiros {show} vãos): {k + 1} linhas de longarina {p["perfilLong"]} · máx. {N(smax)} mm");
        }

        // ================================================================ COBERTURA

        public static void Cover(Graphics g, Rectangle r, ConnParams p)
        {
            string tab = Tab(p);
            if (tab == "Placa de base" && p["apoio"].StartsWith("Pilar met")) { Support(g, r, p, Catalog.Find(p["pilar"])); return; }
            if (tab == "Ligação no montante" && (p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada"))) { EndPlateContinuous(g, r, p); return; }
            var L = new CoverLayout(p);
            if (!L.Valid) { Label(g, "Preencha vão(s), altura da treliça e número de treliças.", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            var top = new Rectangle(r.X, r.Y, r.Width, r.Height * 62 / 100);
            var bot = new Rectangle(r.X, r.Y + r.Height * 62 / 100 + 4, r.Width, r.Height * 38 / 100 - 18);
            double zTopMax = L.Nodes().Max(y => L.TopZ(y)) + L.Dbs;
            double zA = p.Num("zApoio");
            var m = new Map(top, L.YStart - 900, -300, L.YEnd + 900, zTopMax + 400, 16);
            // apoios
            foreach (var ys in L.SupportsY.Count > 0 ? L.SupportsY : new List<double> { 0 })
                DrawCoverSupport(g, m, p, L, ys);
            // treliça
            var nodes = L.Nodes();
            double zb = L.Zb;
            using (var ch = new Pen(Theme.Navy, 2.2f))
            using (var web = new Pen(Theme.Navy2, 1))
            {
                foreach (var path in new[] { L.BotPath(), L.TopPath() }) g.DrawLines(ch, path.Select(q => m.P(q.X, q.Y)).ToArray());
                foreach (var y in nodes) g.DrawLine(web, m.P(y, L.BotZ(y)), m.P(y, L.TopZ(y)));
                for (int k = 0; k + 1 < nodes.Count; k++)
                {
                    double ya = nodes[k], yb = nodes[k + 1];
                    bool fromTopA = L.DiagonalFromTopA(ya, yb, k);
                    g.DrawLine(web, fromTopA ? m.P(ya, L.TopZ(ya)) : m.P(ya, L.BotZ(ya)), fromTopA ? m.P(yb, L.BotZ(yb)) : m.P(yb, L.TopZ(yb)));
                }
            }
            g.DrawLine(DimPen, m.P(L.YStart - 800, 0), m.P(L.YEnd + 800, 0));
            double acc = 0;
            foreach (var s in L.Spans) { DimH(g, m, acc, acc + s, -180, N(s / 1000) + " m"); acc += s; }
            DimV(g, m, zb, zb + L.H0, L.YStart - 250, "h " + N(L.H0));
            string sys = p["sistema"];
            Label(g, $"{sys} · {p["apoio"]} · apoiada pelo {(L.Lateral ? "montante" : "banzo inferior")}{(L.Arc != null ? $" · arco: flecha {N(L.Arc.Rise)}, raio {N(L.Arc.R / 1000)} m" : "")}", new PointF(top.X + 4, top.Y + 8), false, TextBrush);
            // corte do banzo
            var inset = new Rectangle(top.Right - top.Width * 30 / 100 - 2, top.Y + 22, top.Width * 30 / 100, top.Height * 34 / 100);
            if (tab == "Treliça") ChordSection(g, inset, p["bi"], p["diag"], p.Num("folga", 5));

            // planta
            double len = (L.N - 1) * L.Esp;
            var m2 = new Map(bot, -600, L.YStart - 600, len + 600, L.YEnd + 600, 12);
            using (var tp = new Pen(Theme.Navy, 2))
                for (int i = 0; i < L.N; i++) g.DrawLine(tp, m2.P(i * L.Esp, L.YStart), m2.P(i * L.Esp, L.YEnd));
            bool onlyT = CoverDef.OnlyTrusses(p) || L.N < 2;
            double smax = Math.Max(300, p.Num("smax"));
            int nl = Math.Max(2, (int)Math.Ceiling((L.YEnd - L.YStart) / smax) + 1);
            if (!onlyT)
                using (var pp = new Pen(Theme.Cyan, 1))
                    for (int k = 0; k < nl; k++) { double y = L.YStart + (L.YEnd - L.YStart) * k / (nl - 1); g.DrawLine(pp, m2.P(0, y), m2.P(len, y)); }
            foreach (var ys in L.SupportsY)
                foreach (int i in Enumerable.Range(0, L.N))
                {
                    var c = m2.P(i * L.Esp, ys);
                    if (p["apoio"].StartsWith("Pilar met")) g.FillRectangle(SteelFill, c.X - 3, c.Y - 3, 6, 6);
                    else g.FillRectangle(ConcreteFill, c.X - 4, c.Y - 4, 8, 8);
                }
            Caption(g, r, onlyT ? $"Planta: {L.N} treliça(s), sem terças, travamentos e telha" : $"Planta: {L.N} treliças a cada {N(L.Esp / 1000)} m · terças (ciano) · concreto em cinza");
        }

        static void DrawCoverSupport(Graphics g, Map m, ConnParams p, CoverLayout L, double ys)
        {
            string a = p["apoio"];
            double zA = p.Num("zApoio");
            int face = ys <= (L.YStart + L.YEnd) / 2 ? 1 : -1;
            double topCol = L.Lateral ? L.Zb + L.H0 + 150 : zA;
            if (a.StartsWith("Pilar met"))
            {
                double d = Catalog.Find(p["pilar"])?.D ?? 200;
                var rc = m.R(ys - d / 2, 0, ys + d / 2, topCol);
                g.FillRectangle(SteelFill, rc); g.DrawRectangle(Steel, rc.X, rc.Y, rc.Width, rc.Height);
                if (!L.Lateral) { var pl = m.R(ys - d / 2 - 30, zA, ys + d / 2 + 30, zA + p.Num("tApoio")); g.FillRectangle(PlateFill, pl); }
                else { double t = CoverDef.SteelPlateT(p); var pl = m.R(ys + face * d / 2, L.Zb - L.Dbi / 2 - p.Num("engExt"), ys + face * (d / 2 + t), L.TopZ(ys + face * d / 2) + L.Dbs / 2 + p.Num("engExt")); g.FillRectangle(PlateFill, pl); g.DrawRectangle(PlatePen, pl.X, pl.Y, pl.Width, pl.Height); }
                return;
            }
            if (CoverDef.SteelBeam(p))
            {
                // viga metálica vista em corte (perfil I): mesas e alma
                var vb = Catalog.Find(p["vigaMet"]);
                double d = vb?.D ?? 300, bf = vb?.Bf ?? 150, tf = Math.Max(vb?.Tf ?? 10, 8), tw = Math.Max(vb?.Tw ?? 6, 6);
                foreach (var rc in new[] { m.R(ys - bf / 2, zA - tf, ys + bf / 2, zA), m.R(ys - bf / 2, zA - d, ys + bf / 2, zA - d + tf), m.R(ys - tw / 2, zA - d, ys + tw / 2, zA) })
                { g.FillRectangle(SteelFill, rc); g.DrawRectangle(Steel, rc.X, rc.Y, Math.Max(1, rc.Width), Math.Max(1, rc.Height)); }
                if (L.Lateral)
                {
                    double t = CoverDef.SteelPlateT(p);
                    var pl = m.R(ys + face * tw / 2, Math.Max(L.Zb - L.Dbi / 2 - p.Num("engExt"), zA - d + tf + 15), ys + face * (tw / 2 + t), Math.Min(L.TopZ(ys) + L.Dbs / 2 + p.Num("engExt"), zA - tf - 15));
                    g.FillRectangle(PlateFill, pl);
                }
                return;
            }
            if (a.StartsWith("Viga"))
            {
                double b = p.Num("vigaB"), h = p.Num("vigaH");
                Hatch(g, m.R(ys - b / 2, zA - h, ys + b / 2, zA));
                Label(g, "viga", m.P(ys, zA - h / 2));
                return;
            }
            double cb = p.Num("concH");
            if (a.StartsWith("Console"))
            {
                double proj = p.Num("consProj"), alt = p.Num("consAlt");
                double yc = ys - face * (proj / 2 + cb / 2);
                Hatch(g, m.R(yc - cb / 2, 0, yc + cb / 2, zA + 900));
                double y0 = face > 0 ? yc + cb / 2 : yc - cb / 2 - proj;
                Hatch(g, m.R(y0, zA - alt, y0 + proj, zA));
                return;
            }
            Hatch(g, m.R(ys - cb / 2, 0, ys + cb / 2, L.Lateral ? topCol : zA));
        }

        // ================================================================ CHAPA CONTÍNUA NO MONTANTE (vista de frente)

        public static void EndPlateContinuous(Graphics g, Rectangle r, ConnParams p)
        {
            double w = Math.Max(120, p.Num("engW")), ext = p.Num("engExt"), e = p.Num("engE"), h0 = p.Num("h0");
            var bs = Catalog.Find(p["bs"]); var bi = Catalog.Find(p["bi"]);
            double dbs = bs == null ? 60 : (TrussKitDepth(bs)), dbi = bi == null ? 60 : TrussKitDepth(bi);
            double zBot = 0, zTop = h0, z0 = zBot - dbi / 2 - ext, h = (zTop + dbs / 2 + ext) - z0;
            bool cont = p["engTipo"].StartsWith("Chapa cont");
            var m = new Map(r, -w / 2 - 140, z0 - 60, w / 2 + 140, z0 + h + 60, 22);
            bool steel = p["apoio"].StartsWith("Pilar met");
            if (steel) { double bfc = Catalog.Find(p["pilar"])?.Bf ?? w; var cr = m.R(-bfc / 2, z0 - 50, bfc / 2, z0 + h + 50); g.FillRectangle(SteelFill, cr); g.DrawRectangle(Steel, cr.X, cr.Y, cr.Width, cr.Height); }
            else Hatch(g, m.R(-w / 2 - 120, z0 - 50, w / 2 + 120, z0 + h + 50));
            double dBolt = steel ? (Catalog.FindBolt(p["engParaf"])?.Hole ?? 17.5) : ((Catalog.FindAnchor(p["chumb"])?.D ?? 19) + 1.5);
            if (cont)
            {
                var pr = m.R(-w / 2, z0, w / 2, z0 + h);
                g.FillRectangle(PlateFill, pr); g.DrawRectangle(PlatePen, pr.X, pr.Y, pr.Width, pr.Height);
                CoverDef.EndBolts(p, h, out int rows, out double pitch);
                int cols = p.Int("engCol", 2);
                var xs = cols == 4 ? new[] { -w / 2 + e, -w / 2 + e + (w - 2 * e) / 3, w / 2 - e - (w - 2 * e) / 3, w / 2 - e } : new[] { -w / 2 + e, w / 2 - e };
                for (int i = 0; i < rows; i++) foreach (var x in xs) Hole(g, m.P(x, z0 + e + i * pitch), (float)(dBolt / 2 * m.S));
                DimV(g, m, z0, z0 + h, -w / 2 - 30, "h = " + N(h));
                DimH(g, m, -w / 2, w / 2, z0 - 30, "w = " + N(w));
                if (rows > 1) DimV(g, m, z0 + e, z0 + e + pitch, w / 2 + 30, N(pitch));
                Caption(g, r, $"Chapa contínua {N(p.Num("engT"))} × {N(w)} × {N(h)} · {cols} × {rows} {(steel ? p["engParaf"] : "chumbadores Ø " + p["chumb"])}");
            }
            else
            {
                foreach (var zc in new[] { zBot, zTop })
                {
                    double hh = (zc == zBot ? dbi : dbs) + 80;
                    var pr = m.R(-w / 2, zc - hh / 2, w / 2, zc + hh / 2);
                    g.FillRectangle(PlateFill, pr); g.DrawRectangle(PlatePen, pr.X, pr.Y, pr.Width, pr.Height);
                    foreach (var x in new[] { -w / 2 + 40, w / 2 - 40 }) foreach (var dz in new[] { -hh / 2 + 40, hh / 2 - 40 }) Hole(g, m.P(x, zc + dz), (float)(dBolt / 2 * m.S));
                }
                Caption(g, r, "Duas chapas: uma na altura de cada banzo.");
            }
            // banzos e montante (tracejado, por trás)
            using (var dash = new Pen(Theme.Navy, 1.2f) { DashStyle = DashStyle.Dash })
            {
                double bw = bs?.D ?? 150, bwi = bi?.D ?? 150;
                var t1 = m.R(-bw / 2, zTop - dbs / 2, bw / 2, zTop + dbs / 2); g.DrawRectangle(dash, t1.X, t1.Y, t1.Width, t1.Height);
                var t2 = m.R(-bwi / 2, zBot - dbi / 2, bwi / 2, zBot + dbi / 2); g.DrawRectangle(dash, t2.X, t2.Y, t2.Width, t2.Height);
                var mt = m.R(-25, zBot + dbi / 2, 25, zTop - dbs / 2); g.DrawRectangle(dash, mt.X, mt.Y, mt.Width, mt.Height);
            }
            Label(g, "banzo sup.", m.P(w / 2 + 70, zTop)); Label(g, "banzo inf.", m.P(w / 2 + 70, zBot));
        }

        static double TrussKitDepth(Profile p) => (p.Shape == ShapeKind.U || p.Shape == ShapeKind.UE || p.Shape == ShapeKind.UD) ? p.Bf : p.D;

        // ================================================================ MÃO-FRANCESA (no plano da alma da terça)

        public static void KneeBrace(Graphics g, Rectangle r, ConnParams p)
        {
            double t = p.Num("t"), u0 = p.Num("u0"), vb = p.Num("vb"), ep = p.Num("ep"), e = p.Num("e");
            double leg = Math.Max(p.Num("_bf"), 38), legT = Math.Max(p.Num("_tw"), 3);
            var b = Catalog.FindBolt(p["paraf"]);
            double hole = b?.Hole ?? 14;
            bool cleat = p["tipo"].StartsWith("Cantoneira");
            double cw = 150, ch = 60;                         // banzo genérico (U com alma embaixo)
            double rise = 700, run = 700;
            var m = new Map(r, -run - 120, -vb - ep - 80, run + 120, ch + rise + 60, 20);
            // banzo em corte
            var c = Channel(m, 0, ch / 2, cw, ch, 3, true);
            g.FillPolygon(SteelFill, c); g.DrawPolygon(Steel, c);
            Label(g, "banzo inferior (corte)", m.P(0, ch + 18));
            // furos (1 ou 2 por ponta, o 2º abaixo ao longo da barra)
            int nb = Math.Max(1, Math.Min(2, p.Int("nparaf", 2)));
            double sb = Math.Max(40, Math.Ceiling(3 * (b?.D ?? 12.7) / 5) * 5);
            var holesPl = new List<PointF>(); var holesD = new List<double[]>();
            foreach (int sg in new[] { -1, 1 })
            {
                double hx0 = sg * u0, hy0 = -vb, dx0 = sg * run - hx0, dy0 = ch + rise - hy0, L0 = Math.Sqrt(dx0 * dx0 + dy0 * dy0);
                for (int k = 0; k < nb; k++) holesD.Add(new[] { hx0 - dx0 / L0 * sb * k, hy0 - dy0 / L0 * sb * k });
            }
            // chapa (envolve todos os furos)
            double wH = holesD.Max(q => Math.Abs(q[0])) + ep, hP = -holesD.Min(q => q[1]) + ep, wTop = Math.Max(cw / 2, wH);
            PointF[] plate = cleat
                ? new[] { m.P(-wH, 0), m.P(wH, 0), m.P(wH, -hP), m.P(-wH, -hP) }
                : new[] { m.P(-wTop, 0), m.P(wTop, 0), m.P(wH, -Math.Min(hP * 0.45, vb - ep * 0.5)), m.P(wH, -hP), m.P(-wH, -hP), m.P(-wH, -Math.Min(hP * 0.45, vb - ep * 0.5)) };
            g.FillPolygon(PlateFill, plate); g.DrawPolygon(PlatePen, plate);
            if (cleat)
            {
                var nerv = new[] { m.P(-6, 0), m.P(6, 0), m.P(6, -hP + 10), m.P(-6, -hP + 10) };
                g.FillPolygon(PlateFill, nerv);
                Label(g, "nervura (atrás)", m.P(0, -hP - 16));
            }
            // terças (alma) nas pontas
            double angDeg = 0, Lcut = 0;
            foreach (int sg in new[] { -1, 1 })
            {
                double xt = sg * run;
                var web = m.R(xt - 45, ch + rise - 75, xt + 45, ch + rise + 75);
                using (var dash = new Pen(Theme.Navy, 1) { DashStyle = DashStyle.Dash }) g.DrawRectangle(dash, web.X, web.Y, web.Width, web.Height);
                Label(g, "alma da terça", m.P(xt, ch + rise + 95));
                // cantoneira
                double hx = sg * u0, hy = -vb, tx = xt, ty = ch + rise;
                double dx = tx - hx, dy = ty - hy, L = Math.Sqrt(dx * dx + dy * dy), ux = dx / L, uy = dy / L, vx = -uy, vy = ux;
                PointF Q(double s, double o) => m.P(hx + ux * s + vx * o, hy + uy * s + vy * o);
                double sLow = -(nb - 1) * sb;
                var ang = new[] { Q(sLow - e, -leg / 2), Q(L + e, -leg / 2), Q(L + e, leg / 2), Q(sLow - e, leg / 2) };
                using (var af = new SolidBrush(Color.FromArgb(70, Theme.Cyan))) g.FillPolygon(af, ang);
                using (var ap = new Pen(Color.FromArgb(0, 128, 160), 1.3f)) g.DrawPolygon(ap, ang);
                for (int k = 0; k < nb; k++)
                {
                    Hole(g, Q(-k * sb, 0), (float)(hole / 2 * m.S));
                    Hole(g, Q(L - k * sb, 0), (float)(hole / 2 * m.S));
                }
                angDeg = Math.Atan2(Math.Abs(dy), Math.Abs(dx)) * 180 / Math.PI;
                Lcut = L + e * 2 + (nb - 1) * sb;
                if (sg > 0) Label(g, $"C = {N(Math.Round(Lcut))}", Q(L * 0.5, leg / 2 + 40));
            }
            Label(g, $"{angDeg:0}° com o banzo", m.P(0, ch + 60));
            DimH(g, m, -u0, u0, -hP - 40, "2 × " + N(u0));
            DimV(g, m, -vb, 0, wTop + 40, N(vb));
            Caption(g, r, (cleat ? "Cantoneira com nervura" : "Chapa transversal") + $" {N(t)} mm sob o banzo · {nb} parafuso(s) {p["paraf"]} em cada ponta (passo {N(sb)}) · aba plana na chapa e na alma da terça");
        }

        // ================================================================ SUPORTE DE LONGARINA (corte)

        public static void GirtCleat(Graphics g, Rectangle r, ConnParams p)
        {
            double t = p.Num("t"), w = p.Num("w"), s = p.Num("s");
            int n = p.Int("n", 2);
            double d = Math.Max(p.Num("_d"), 100), bf = Math.Max(p.Num("_bf"), 40), tg = Math.Max(p.Num("_tw"), 2);
            var b = Catalog.FindBolt(p["paraf"]);
            var m = new Map(r, -140, -d / 2 - 60, d + 80, bf + 120, 24);
            // pilar (face em x = 0)
            g.FillRectangle(SteelFill, m.R(-120, -d / 2 - 50, 0, bf + 100)); g.DrawRectangle(Steel, m.R(-120, -d / 2 - 50, 0, bf + 100).X, m.R(-120, -d / 2 - 50, 0, bf + 100).Y, m.R(-120, -d / 2 - 50, 0, bf + 100).Width, m.R(-120, -d / 2 - 50, 0, bf + 100).Height);
            Label(g, "pilar", m.P(-60, bf + 85));
            // longarina Ue com abertura para baixo: alma horizontal em cima, abas descendo
            double gx = 20 + d / 2;
            var u = new[]
            {
                m.P(gx - d / 2, bf), m.P(gx + d / 2, bf), m.P(gx + d / 2, 0), m.P(gx + d / 2 - tg, 0), m.P(gx + d / 2 - tg, bf - tg),
                m.P(gx - d / 2 + tg, bf - tg), m.P(gx - d / 2 + tg, 0), m.P(gx - d / 2, 0)
            };
            g.FillPolygon(SteelFill, u); g.DrawPolygon(Steel, u);
            Label(g, "longarina (abertura para baixo)", m.P(gx, -18));
            // chapa sobre a alma
            double len = gx + d / 2 - 5;
            var pl = m.R(0, bf, len, bf + t);
            g.FillRectangle(PlateFill, pl); g.DrawRectangle(PlatePen, pl.X, pl.Y, pl.Width, pl.Height);
            if (b != null)
                using (var bp = new Pen(Color.FromArgb(150, 0, 150), (float)Math.Max(1.5, b.D * m.S)))
                    g.DrawLine(bp, m.P(gx, bf + t + b.HeadH), m.P(gx, bf - tg - b.NutH));
            DimH(g, m, 0, len, bf + t + 40, "chapa " + N(len));
            Caption(g, r, $"Chapa {N(t)} × {N(w)} soldada no pilar · {n} parafuso(s) {p["paraf"]}" + (n == 2 ? $" a {N(s)} mm" : ""));
        }

        // ================================================================ CORRENTE NA ALMA DA TERÇA (corte)

        public static void RodWeb(Graphics g, Rectangle r, ConnParams p)
        {
            double d = Math.Max(p.Num("_d"), 8), tw = Math.Max(p.Num("_tws", 2.25), 2), dw = Math.Max(p.Num("_dw"), 100), sobra = p.Num("sobra");
            var m = new Map(r, -150, -dw / 2 - 30, 150, dw / 2 + 30, 26);
            var web = m.R(-tw / 2, -dw / 2, tw / 2, dw / 2);
            g.FillRectangle(SteelFill, web); g.DrawRectangle(Steel, web.X, web.Y, web.Width, web.Height);
            Label(g, "alma da terça", m.P(0, dw / 2 + 14));
            using (var rod = new Pen(Theme.Navy, (float)Math.Max(2, d * m.S)))
                g.DrawLine(rod, m.P(-140, 0), m.P(tw / 2 + 3 + 0.9 * d + sobra, 0));
            double x = tw / 2;
            g.FillRectangle(Brushes.Gray, m.R(x, -d * 1.1, x + 3, d * 1.1));
            g.FillRectangle(Brushes.DimGray, m.R(x + 3, -d * 0.85, x + 3 + 0.9 * d, d * 0.85));
            if (p.Bool("porca2"))
            {
                g.FillRectangle(Brushes.Gray, m.R(-x - 3, -d * 1.1, -x, d * 1.1));
                g.FillRectangle(Brushes.DimGray, m.R(-x - 3 - 0.9 * d, -d * 0.85, -x - 3, d * 0.85));
            }
            DimH(g, m, x + 3 + 0.9 * d, x + 3 + 0.9 * d + sobra, -d * 2, "sobra " + N(sobra));
            Caption(g, r, $"Furo Ø{N(d + p.Num("folga"))} na alma · arruela + porca" + (p.Bool("porca2") ? " dos dois lados" : ""));
        }

        // ================================================================ AGULHA / ESCORA (planta)

        public static void Strut(Graphics g, Rectangle r, ConnParams p)
        {
            double e = p.Num("e"), leg = Math.Max(p.Num("_bf"), 38);
            var b = Catalog.FindBolt(p["paraf"]);
            double span = 900;
            var m = new Map(r, -100, -150, span + 100, 150, 24);
            foreach (var x in new[] { 0.0, span })
            {
                var w = m.R(x - 2, -140, x + 2, 140);
                g.FillRectangle(SteelFill, w); g.DrawRectangle(Steel, w.X, w.Y, w.Width, w.Height);
            }
            Label(g, "alma", m.P(0, -125)); Label(g, "alma", m.P(span, -125));
            var a = m.R(-e - 10, -leg / 2, span + e + 10, leg / 2);
            using (var af = new SolidBrush(Color.FromArgb(70, Theme.Cyan))) g.FillRectangle(af, a);
            using (var ap = new Pen(Color.FromArgb(0, 128, 160), 1.3f)) g.DrawRectangle(ap, a.X, a.Y, a.Width, a.Height);
            if (b != null) { Hole(g, m.P(e, 0), (float)(b.Hole / 2 * m.S)); Hole(g, m.P(span - e, 0), (float)(b.Hole / 2 * m.S)); }
            Caption(g, r, $"Agulha parafusada nas almas · 1 {p["paraf"]} em cada ponta (borda {N(e)} mm)");
        }
    }
}
