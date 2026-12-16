using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Banzo em arco de circunferência feito de segmentos RETOS de nó a nó (decisão HN: corte e solda de topo no nó,
    /// sem calandra). As cotas z são relativas às pontas do arco (z = 0 em Y0 e em Y1).
    /// Fora do arco (beiral, trecho até a chapa do apoio) vale o prolongamento reto do primeiro/último segmento.
    /// </summary>
    public class RoofArc
    {
        public const string StraightBottom = "Arco, banzo inferior reto", ParallelBottom = "Arco, banzos paralelos";
        public static bool Is(string forma) => (forma ?? "").StartsWith("Arco");
        public static bool IsParallel(string forma) => (forma ?? "").StartsWith("Arco, banzos");

        public readonly double Y0, Y1, Rise, R;
        public readonly List<double> Y = new List<double>(), Z = new List<double>();

        /// <summary>Flecha: a informada ou, com 0, vão/8.</summary>
        public static double RiseOf(double given, double span) => given > 0 ? Math.Min(given, span / 2) : span / 8;

        /// <summary>nodes = posições dos nós (com as duas pontas); null = "panels" segmentos iguais ao longo do arco.</summary>
        public RoofArc(double y0, double y1, double rise, int panels, List<double> nodes = null)
        {
            Y0 = y0; Y1 = y1; Rise = rise;
            double s = y1 - y0, yc = (y0 + y1) / 2;
            R = (s * s / 4 + rise * rise) / (2 * rise);
            double half = Math.Asin(Math.Min(1, s / 2 / R));
            if (nodes == null)
                for (int k = 0; k <= panels; k++) Y.Add(k == 0 ? y0 : k == panels ? y1 : 2 * k == panels ? yc : yc + R * Math.Sin(-half + 2 * half * k / panels));
            else Y.AddRange(nodes);
            foreach (var y in Y) Z.Add(Math.Sqrt(Math.Max(0, R * R - (y - yc) * (y - yc))) - (R - rise));
            Z[0] = 0; Z[Z.Count - 1] = 0;
        }

        /// <summary>Segmento que contém y (no nó, o da esquerda; antes do primeiro nó, o primeiro).</summary>
        public int Facet(double y)
        {
            for (int k = 0; k + 1 < Y.Count; k++) if (y <= Y[k + 1] + 1e-6) return k;
            return Y.Count - 2;
        }
        public double Slope(double y) { int k = Facet(y); return (Z[k + 1] - Z[k]) / (Y[k + 1] - Y[k]); }
        public double At(double y) { int k = Facet(y); return Z[k] + (Z[k + 1] - Z[k]) / (Y[k + 1] - Y[k]) * (y - Y[k]); }

        /// <summary>Maior mudança de direção entre dois segmentos (graus): o ângulo a cortar e soldar no nó.</summary>
        public double KinkDeg
        {
            get
            {
                double m = 0;
                for (int k = 1; k + 1 < Y.Count; k++)
                    m = Math.Max(m, Math.Abs(Math.Atan2(Z[k + 1] - Z[k], Y[k + 1] - Y[k]) - Math.Atan2(Z[k] - Z[k - 1], Y[k] - Y[k - 1])));
                return m * 180 / Math.PI;
            }
        }

        /// <summary>Distância mínima da terça à quina do nó (mm), para ela sentar num segmento só.</summary>
        public const double PurlinClear = 80;

        /// <summary>
        /// Terças de meia cobertura, do beiral (ya) para o topo (yb), por igual ao longo do banzo e sem passar de smax.
        /// A que cair em cima da quina de um nó é recuada para o lado do beiral.
        /// </summary>
        public List<double> Purlins(double ya, double yb, double smax)
        {
            double sg = yb > ya ? 1 : -1;
            // distância desenvolvida ao longo do banzo, a partir de ya
            var pts = new List<double> { ya };
            pts.AddRange(Y.Where(y => (y - ya) * sg > 1e-6 && (yb - y) * sg > 1e-6).OrderBy(y => y * sg));
            pts.Add(yb);
            var acc = new List<double> { 0 };
            for (int i = 1; i < pts.Count; i++) acc.Add(acc[i - 1] + Dist(pts[i - 1], pts[i]));
            double len = acc[acc.Count - 1];
            List<double> Try(int m)
            {
                var r = new List<double>();
                for (int j = 0; j <= m; j++)
                {
                    double d = len * j / m;
                    if (j > 0 && j < m)
                        for (int i = 1; i + 1 < acc.Count; i++)
                            if (Math.Abs(d - acc[i]) < PurlinClear) { d = acc[i] - PurlinClear; break; }
                    r.Add(d);
                }
                return r;
            }
            int m0 = Math.Max(1, (int)Math.Ceiling(len / smax - 1e-9));
            var best = Try(m0);
            for (int m = m0; m <= m0 + 4; m++)
            {
                best = Try(m);
                if (best.Zip(best.Skip(1), (a, b) => b - a).Max() <= smax + 0.5) break;
            }
            return best.Select(d =>
            {
                int i = 1; while (i + 1 < acc.Count && d > acc[i] + 1e-6) i++;
                double t = (d - acc[i - 1]) / Math.Max(1e-9, acc[i] - acc[i - 1]);
                return pts[i - 1] + (pts[i] - pts[i - 1]) * t;
            }).ToList();
        }

        double Dist(double a, double b) { double dz = At(b) - At(a); return Math.Sqrt((b - a) * (b - a) + dz * dz); }

        /// <summary>Comprimento desenvolvido entre duas posições.</summary>
        public double Length(double a, double b)
        {
            var p = new List<double> { a }; p.AddRange(Y.Where(y => y > a + 1e-6 && y < b - 1e-6)); p.Add(b);
            double s = 0; for (int i = 0; i + 1 < p.Count; i++) s += Dist(p[i], p[i + 1]);
            return s;
        }

        /// <summary>Avisos do arco, iguais nos dois assistentes.</summary>
        public static void Check(List<CheckItem> r, RoofArc a, bool parallel, bool sheet, bool slideSupport)
        {
            double span = a.Y1 - a.Y0;
            r.Add(new CheckItem(CheckLevel.Ok, $"Arco: flecha {a.Rise:0} mm (vão/{span / a.Rise:0.#}), raio {a.R / 1000:0.00} m, {a.Y.Count - 1} segmentos retos, quina de {a.KinkDeg:0.0}° em cada nó"));
            if (a.Rise < span / 20) r.Add(new CheckItem(CheckLevel.Atencao, $"Flecha menor que vão/20 ({span / 20:0} mm): o arco fica quase reto e a água corre pouco."));
            if (a.Rise > span / 3) r.Add(new CheckItem(CheckLevel.Atencao, $"Flecha maior que vão/3 ({span / 3:0} mm): pontas muito inclinadas, confira terças e telha."));
            r.Add(new CheckItem(CheckLevel.Atencao, "Banzo em arco: solda de topo em cada nó, a dimensionar no cálculo (o banzo fica emendado em todos os nós)."));
            if (sheet) r.Add(new CheckItem(CheckLevel.Atencao, $"Telha em arco com raio de {a.R / 1000:0.0} m: confirme com o fabricante se o modelo aceita esse raio (telha calandrada). No topo a inclinação é quase zero."));
            if (parallel && !slideSupport) r.Add(new CheckItem(CheckLevel.Atencao, "Arco com banzos paralelos e os dois apoios fixos: os apoios recebem empuxo horizontal. Confira pilares e chumbadores no cálculo."));
        }
    }

    /// <summary>
    /// Correntes desencontradas: a corrente que chega e a que sai da terça usam furos diferentes, afastados entre si
    /// (antes as duas usavam o mesmo furo e as porcas ficavam sobrepostas).
    /// </summary>
    public static class SagRods
    {
        /// <summary>Distância entre os dois furos na terça (mm).</summary>
        public const double Gap = 60;
        /// <summary>Deslocamento da corrente do trecho j (entre a terça j e a j+1) em relação à linha teórica.</summary>
        public static double Offset(int j) => (j % 2 == 0 ? -1 : 1) * Gap / 2;
    }

    public static class PathGeo
    {
        /// <summary>Linha paralela para cima (normal de cada trecho); as quinas ficam na bissetriz.</summary>
        public static List<P2> Offset(this List<P2> v, double d)
        {
            var r = new List<P2>();
            P2 Nor(int i) { double dx = v[i + 1].X - v[i].X, dy = v[i + 1].Y - v[i].Y, l = Math.Sqrt(dx * dx + dy * dy); return new P2(-dy / l, dx / l); }
            for (int i = 0; i < v.Count; i++)
            {
                P2 a = Nor(Math.Max(0, i - 1)), b = Nor(Math.Min(v.Count - 2, i));
                double k = 1 + a.X * b.X + a.Y * b.Y;                 // bissetriz: (a + b) / (1 + a·b)
                r.Add(new P2(v[i].X + d * (a.X + b.X) / k, v[i].Y + d * (a.Y + b.Y) / k));
            }
            return r;
        }
    }

    /// <summary>
    /// Mão-francesa que cruza o contravento de cobertura no arco: o contravento vai reto de uma terça a outra, por baixo do arco,
    /// e a mão-francesa comprida passa por ele. Decisão do Henrique (16/12/2026): só ela fica mais em pé, até livrar o contravento.
    /// </summary>
    public static class KneeClear
    {
        /// <summary>Folga entre as faces da mão-francesa e do contravento (mm).</summary>
        public const double Play = 10;
        /// <summary>Distância mínima entre eixos: cantoneira por qualquer lado (meia diagonal) + meio contravento + folga.</summary>
        public static double AxisGap(double leg, double brace) => leg * Math.Sqrt(2) / 2 + brace / 2 + Play;

        /// <summary>
        /// Afastamento horizontal do topo da mão-francesa. Devolve <paramref name="reach"/> quando nada encosta; senão o maior valor que livra
        /// os contraventos, sem passar de <paramref name="min"/>. <paramref name="ok"/> = false: não coube, fica o valor original.
        /// </summary>
        public static double Reach(double reach, double min, Func<double, Tuple<V3, V3>> axis, IList<Tuple<V3, V3>> braces, double gap, out bool ok)
        {
            bool Free(double a, double gp)
            {
                var k = axis(a);
                foreach (var b in braces) if (Audit.SegSegDist(k.Item1, k.Item2, b.Item1, b.Item2, out _, out _) < gp) return false;
                return true;
            }
            ok = true;
            if (Free(reach, gap - Play)) return reach;                    // só passa perto: não mexe
            for (double a = reach - 25; a >= min; a -= 25) if (Free(a, gap)) return a;
            ok = false; return reach;
        }
    }

    /// <summary>
    /// Mão-francesa de treliça alta: a 45° ela fica comprida demais para a cantoneira (L/r > 200, o limite que a auditoria cobra
    /// de peça comprimida). Pedido do Henrique (16/12/2026): agir melhor na mão-francesa. Ela fica mais em pé, só o necessário
    /// para caber em L/r ≤ 200, sem passar de 2 na vertical para 1 na horizontal; se nem assim couber, fica a 45° e o assistente avisa.
    /// </summary>
    public class KneeSlender
    {
        public const double Limit = 200;
        readonly string knee; readonly double lmax;
        public int Steeper, Failed; public double Worst;

        public KneeSlender(string knee)
        {
            this.knee = knee;
            var pk = Catalog.Find(knee);
            double rmin = pk == null ? 0 : SectionGeometry.Props(pk).rmin;
            lmax = rmin > 0 ? Limit * rmin : double.MaxValue;
        }

        /// <summary>Afastamento horizontal do topo. length(reach) = comprimento da peça para esse afastamento; rise = desnível terça × banzo.</summary>
        public double Reach(double reach, double rise, Func<double, double> length)
        {
            if (length(reach) <= lmax) return reach;
            double min = Math.Max(300, rise / 2);
            for (double a = reach - 25; a >= min; a -= 25)
                if (length(a) <= lmax) { Steeper++; return a; }
            Failed++; Worst = Math.Max(Worst, length(reach));
            return reach;
        }

        /// <summary>Aviso para o relatório do assistente, ou null se todas couberam.</summary>
        public string Warning()
        {
            if (Failed == 0) return null;
            var inv = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
            var pk = Catalog.Find(knee); var fam = pk == null ? null : Catalog.FamilyOf(pk);
            // sugestão: a mais leve da mesma família (laminada continua laminada), com espessura igual ou maior
            var sug = (fam?.Profiles ?? new List<Profile>()).Where(q => q.Shape == ShapeKind.L && Limit * SectionGeometry.Props(q).rmin >= Worst && Math.Max(q.T, q.Tf) >= Math.Max(pk.T, pk.Tf) - 0.01)
                          .OrderBy(q => q.KgM).FirstOrDefault();
            return string.Format(inv, "{0} mão(s)-francesa(s) {1} ficam com L/r > {2:0} (até {3:0.00} m; o perfil atende até {4:0.00} m), mesmo mais em pé. ",
                       Failed, knee, Limit, Worst / 1000, lmax / 1000) +
                   (sug != null ? $"Use {sug.Name} ou maior, cantoneira dupla, ou diminua a altura da treliça." : "Use cantoneira dupla ou diminua a altura da treliça.");
        }
    }
}
