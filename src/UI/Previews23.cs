using System;
using System.Drawing;
using System.Linq;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Prévia da macro de terças (2.3): planta com os apoios e as linhas de terça, e vista de lado da água.</summary>
    public static partial class Previews
    {
        public static void Purlins(Graphics g, Rectangle r, ConnParams p)
        {
            double water = p.Num("_agua");
            var vaos = PurlinDef.Spans(p);
            var sp = PurlinSpacing.Parse(p["esp"], water);
            if (water <= 0 || vaos.Count == 0) { Label(g, "Selecione os apoios para ver a prévia.", new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f)); return; }
            bool deCima = p["origem"] == PurlinDef.Origens[1];
            var pos = sp.Pos.Select(v => deCima ? water - v : v).OrderBy(v => v).ToList();    // sempre medido do beiral
            double total = vaos.Sum(), b0 = p.Num("balEsq"), b1 = p.Num("balDir"), folga = Math.Max(p.Num("folga"), 0);
            var top = new Rectangle(r.X, r.Y, r.Width, r.Height * 60 / 100);
            var bot = new Rectangle(r.X, r.Y + r.Height * 60 / 100 + 4, r.Width, r.Height * 40 / 100 - 20);
            var pt = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

            // ---------------- planta: apoios na vertical (beiral embaixo), terças na horizontal
            double lo = Math.Min(0, pos.Count > 0 ? pos[0] : 0), hi = Math.Max(water, pos.Count > 0 ? pos[pos.Count - 1] : water);
            var m = new Map(top, -b0 - total * 0.06, lo - water * 0.22, total + b1 + total * 0.06, hi + water * 0.12, 22);
            double x = 0;
            using (var sup = new Pen(Theme.Navy, 2.4f))
                for (int i = 0; i <= vaos.Count; i++) { g.DrawLine(sup, m.P(x, 0), m.P(x, water)); if (i < vaos.Count) x += vaos[i]; }
            using (var ter = new Pen(PlatePen.Color, 1.6f))
                foreach (double y in pos)
                {
                    x = 0;
                    for (int i = 0; i < vaos.Count; i++)
                    {
                        double xa = i == 0 ? -b0 : x + folga / 2, xb = i == vaos.Count - 1 ? x + vaos[i] + b1 : x + vaos[i] - folga / 2;
                        g.DrawLine(ter, m.P(xa, y), m.P(xb, y));
                        x += vaos[i];
                    }
                }
            x = 0;
            for (int i = 0; i < vaos.Count; i++) { DimH(g, m, x, x + vaos[i], lo - water * 0.12, vaos[i].ToString("0.#", pt)); x += vaos[i]; }
            Label(g, "Planta · beiral embaixo, cumeeira em cima", new PointF(top.X + 4, top.Y + 8), false, TextBrush);

            // ---------------- lado: a água inclinada, com as terças em cima do apoio
            double incl = p.Num("_incl") / 100.0, ang = Math.Atan(incl), cs = Math.Cos(ang), sn = Math.Sin(ang);
            var prof = Catalog.Find(p["perfil"]);
            double d = prof?.D ?? 150, bf = prof?.Bf ?? 60;
            var m2 = new Map(bot, lo * cs - 200, -250, hi * cs + 200, water * sn + d + 350, 18);
            using (var sup = new Pen(Theme.Navy, 3f)) g.DrawLine(sup, m2.P(0, 0), m2.P(water * cs, water * sn));
            bool prumo = p["alma"] == PurlinDef.Almas[1], praCima = p["abertura"] == PurlinDef.Aberturas[0];
            using (var ter = new Pen(PlatePen.Color, 1.8f))
                foreach (double s in pos)
                {
                    double px = s * cs, py = s * sn;
                    double ux = prumo ? 0 : -sn, uy = prumo ? 1 : cs;          // direção da alma
                    double ax = cs * (praCima ? 1 : -1), ay = sn * (praCima ? 1 : -1);   // direção das abas
                    g.DrawLine(ter, m2.P(px, py), m2.P(px + ux * d, py + uy * d));
                    g.DrawLine(ter, m2.P(px, py), m2.P(px + ax * bf, py + ay * bf));
                    g.DrawLine(ter, m2.P(px + ux * d, py + uy * d), m2.P(px + ux * d + ax * bf, py + uy * d + ay * bf));
                }
            for (int i = 0; i + 1 < pos.Count && pos.Count <= 14; i++)
            {
                var a = m2.P((pos[i] + pos[i + 1]) / 2 * cs, (pos[i] + pos[i + 1]) / 2 * sn);
                Label(g, (pos[i + 1] - pos[i]).ToString("0.#", pt), new PointF(a.X, a.Y + 12));
            }
            Label(g, "beiral", m2.P(0, -160)); Label(g, "cumeeira", m2.P(water * cs, water * sn - 160));
            Caption(g, r, sp.Ok ? "Lado · terças sobre o apoio, na inclinação da água" : "Lado · " + (sp.Error ?? ""));
        }
    }
}
