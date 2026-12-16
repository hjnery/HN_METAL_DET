using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Geometria do assistente de cobertura sem depender do CAD (usada pela pré-visualização).
    /// Mesmas regras do CoverBuilder: vão ao longo de Y, banzo inferior em zb, banzo superior em TopZ(y).
    /// </summary>
    public class CoverLayout
    {
        public readonly ConnParams P;
        public List<double> Spans = new List<double>(), SupportsY = new List<double>();
        public double YStart, YEnd, Zb, H0, S, Dbs, Dbi;
        /// <summary>Pontas do banzo inferior: quando a treliça senta SOBRE o apoio, o banzo avança até cobrir a chapa de apoio.</summary>
        public double BotStart, BotEnd;
        /// <summary>Prolongamento dos DOIS banzos além do nó extremo, até a chapa do apoio lateral (mm).</summary>
        public double StubStart, StubEnd;
        public double TopStart => YStart - StubStart;
        public double TopEnd => YEnd + StubEnd;
        public readonly List<string> Warnings = new List<string>();
        public bool Lateral, Cantilever, TwoWaters, Flat;
        /// <summary>Banzo superior em arco (segmentos retos de nó a nó); null = cobertura reta.</summary>
        public RoofArc Arc;
        /// <summary>Arco com o banzo inferior paralelo ao superior.</summary>
        public bool ArcBottom;
        public int N;
        public double Esp;
        public bool Valid => Spans.Count > 0 && H0 > 50 && YEnd - YStart > 500;

        public CoverLayout(ConnParams p)
        {
            P = p;
            Spans = CoverDef.Spans(p);
            Cantilever = p["sistema"].StartsWith("Engastada");
            Lateral = p["apoioPor"].StartsWith("Montante") || Cantilever;
            TwoWaters = p["forma"].StartsWith("2") && !Cantilever;
            bool arco = RoofArc.Is(p["forma"]) && !Cantilever;
            TwoWaters |= arco;                         // terças e travamentos seguem as duas metades, como nas 2 águas
            Flat = p["forma"].StartsWith("Banzos");
            S = Flat || RoofArc.Is(p["forma"]) ? 0 : p.Num("incl") / 100.0;
            H0 = p.Num("h0");
            N = Math.Max(1, p.Int("ntrel"));
            Esp = p.Num("esp");
            Dbs = ChordDepth(Catalog.Find(p["bs"]));
            Dbi = ChordDepth(Catalog.Find(p["bi"]));
            if (p.Bool("h0Fora")) H0 = Math.Max(60, H0 - (Dbs + Dbi) / 2);      // altura dada fora a fora -> entre eixos
            SupportsY.Add(0);
            if (!Cantilever) { double acc = 0; foreach (var v in Spans) { acc += v; SupportsY.Add(acc); } }
            double L = Spans.Sum(), half = SupportHalf;
            // apoio lateral em concreto: a chapa (insert/contínua) fica entre a face do concreto e a ponta da treliça
            if ((p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada")) && !p["apoio"].StartsWith("Pilar met"))
                half += p["engTipo"].StartsWith("Chapa cont") ? p.Num("engT") : p.Num("tApoio");
            YStart = 0; YEnd = L;
            if (p["sistema"].StartsWith("Biapoiada com")) { YStart = -p.Num("balE"); YEnd = L + p.Num("balD"); }
            if (Lateral)
            {
                // apoio pelo montante: os banzos vão até a chapa na face do apoio; o primeiro nó (e o fechamento) pode
                // ficar recuado da chapa ("recuoNo")
                double rec = Cantilever ? 0 : Math.Max(0, p.Num("recuoNo"));
                if (YStart >= 0) { YStart = half + rec; StubStart = rec; }
                if (!Cantilever && YEnd <= L) { YEnd = L - half - rec; StubEnd = rec; }
            }
            double zA = p.Num("zApoio");
            Zb = Lateral ? zA - H0 : zA + p.Num("tApoio") + Dbi / 2;
            if (Lateral && !Cantilever)
            {
                // pela lateral de uma VIGA: a treliça desce para o banzo superior ficar abaixo do topo da viga
                // (concreto: 30 mm de cobrimento da chapa; metálica: abaixo da mesa superior, para a chapa pegar na alma)
                if (CoverDef.ConcBeam(p))
                {
                    Zb = zA - 30 - Dbs / 2 - H0;
                    double livre = p.Num("vigaH") - 60;
                    if (H0 + Dbs / 2 + Dbi / 2 > livre) Warnings.Add($"Treliça ({H0 + Dbs / 2 + Dbi / 2:0} mm) mais alta que a viga de concreto: a chapa lateral pega só {livre:0} mm, no trecho da viga, e o banzo inferior fica solto abaixo dela. Verifique o apoio pelo montante.");
                }
                else if (CoverDef.SteelBeam(p))
                {
                    var vb = Catalog.Find(p["vigaMet"]);
                    double tf = vb?.Tf ?? 10, d = vb?.D ?? 300;
                    Zb = zA - tf - 20 - Dbs / 2 - H0;
                    double livre = d - 2 * tf - 30;
                    if (H0 + Dbs / 2 + Dbi / 2 > livre) Warnings.Add($"Treliça ({H0 + Dbs / 2 + Dbi / 2:0} mm) mais alta que a alma livre da viga {p["vigaMet"]} ({livre:0} mm): a chapa pega só o trecho da alma e o banzo inferior fica abaixo da viga. Verifique o apoio pelo montante ou use viga mais alta.");
                }
            }
            BotStart = YStart - StubStart; BotEnd = YEnd + StubEnd;
            if (!Lateral && !Cantilever)
            {
                double over = BearingHalf;
                if (Math.Abs(YStart - SupportsY.First()) < 1) BotStart = YStart - over;
                if (Math.Abs(YEnd - SupportsY.Last()) < 1) BotEnd = YEnd + over;
            }
            if (arco && YEnd - YStart > 500)
            {
                double f = RoofArc.RiseOf(p.Num("flecha"), YEnd - YStart);
                bool interior = SupportsY.Any(y => y > YStart + 1 && y < YEnd - 1);
                ArcBottom = RoofArc.IsParallel(p["forma"]);
                // sem apoio no meio, segmentos iguais (um corte só); com apoio, os nós têm de cair nos apoios
                int k = Math.Max(2, 2 * (int)Math.Round((YEnd - YStart) / Math.Max(500, p.Num("painel")) / 2));
                Arc = new RoofArc(YStart, YEnd, f, k, interior ? Nodes() : null);
            }
            if (Cantilever)
            {
                double hEnd = H0 - S * (YEnd - YStart);
                if (hEnd < 300) S = Math.Max(0, (H0 - 300) / Math.Max(1, YEnd - YStart));
            }
        }

        static double ChordDepth(Profile p) =>
            p == null ? 150 : (p.Shape == ShapeKind.U || p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE) ? p.Bf : p.D;

        public double SupportHalf
        {
            get
            {
                string a = P["apoio"];
                if (a.StartsWith("Pilar met")) return (Catalog.Find(P["pilar"])?.D ?? 200) / 2 + CoverDef.SteelPlateT(P);
                if (CoverDef.SteelBeam(P)) return ChordInfoWeb(Catalog.Find(P["vigaMet"])) / 2 + CoverDef.SteelPlateT(P);
                if (a.StartsWith("Viga")) return P.Num("vigaB") / 2;
                return P.Num("concH") / 2;
            }
        }

        static double ChordInfoWeb(Profile p) => p == null ? 6 : p.Tw > 0 ? p.Tw : p.T;

        /// <summary>Tamanho automático da chapa de apoio sobre o concreto: largura (X) e comprimento (vão).</summary>
        public void InsertSize(out double bx, out double by)
        {
            string a = P["apoio"];
            if (CoverDef.ConcBeam(P)) { bx = 250; by = P.Num("vigaB") - 40; }
            else if (a.StartsWith("Console")) { bx = P.Num("concB") - 40; by = Math.Max(150, P.Num("consProj") - 40); }
            else { bx = P.Num("concB") - 40; by = P.Num("concH") - 40; }
            if (P.Num("insB") > 0) bx = P.Num("insB");
            if (P.Num("insL") > 0) by = P.Num("insL");
            bx = Math.Max(120, bx); by = Math.Max(120, by);
        }

        /// <summary>Metade do comprimento de apoio (na direção do vão) quando a treliça senta sobre o apoio.</summary>
        public double BearingHalf
        {
            get
            {
                if (CoverDef.SteelCol(P)) return ConnectionDefs.DefaultsCapPlate(Catalog.Find(P["pilar"])).Num("L") / 2;
                if (CoverDef.SteelBeam(P)) return (Catalog.Find(P["vigaMet"])?.Bf ?? 150) / 2;
                InsertSize(out _, out double by);
                return by / 2;
            }
        }

        public double RidgeY => (YStart + YEnd) / 2;

        public double TopZ(double y)
        {
            if (Arc != null) return Zb + H0 + Arc.At(y);
            if (Flat) return Zb + H0;
            if (Cantilever) return Zb + H0 - S * (y - YStart);
            if (TwoWaters) return Zb + H0 + S * Math.Min(y - YStart, YEnd - y);
            return Zb + H0 + S * (y - YStart);
        }

        /// <summary>Inclinação (dz/dy) do banzo superior em y.</summary>
        public double TopSlope(double y) =>
            Arc != null ? Arc.Slope(y) : Flat ? 0 : Cantilever ? -S : TwoWaters && y > RidgeY ? -S : S;

        /// <summary>Vértices do banzo superior, de ponta a ponta (o banzo é reto entre dois vértices).</summary>
        public List<P2> TopPath()
        {
            var ys = new List<double> { TopStart };
            if (Arc != null) ys.AddRange(Arc.Y.Skip(1).Take(Arc.Y.Count - 2));
            else if (TwoWaters) ys.Add(RidgeY);
            ys.Add(TopEnd);
            return ys.Select(y => new P2(y, TopZ(y))).ToList();
        }

        /// <summary>
        /// Vértices do banzo inferior. Em arco e sentado sobre o apoio, o banzo começa com um trecho horizontal do
        /// tamanho da chapa de apoio: a alma assenta plana e só depois o arco sobe.
        /// </summary>
        public List<P2> BotPath()
        {
            if (Arc == null || !ArcBottom) return new List<P2> { new P2(BotStart, Zb), new P2(BotEnd, Zb) };
            var r = new List<P2>();
            int n = Arc.Y.Count - 1;
            double seat = Lateral ? 0 : Math.Min(BearingHalf, (Arc.Y[1] - Arc.Y[0]) / 2);
            r.Add(new P2(BotStart, Lateral ? Zb + Arc.At(BotStart) : Zb));
            if (seat > 1) r.Add(new P2(YStart + seat, Zb));
            for (int k = 1; k < n; k++) r.Add(new P2(Arc.Y[k], Zb + Arc.Z[k]));
            if (seat > 1) r.Add(new P2(YEnd - seat, Zb));
            r.Add(new P2(BotEnd, Lateral ? Zb + Arc.At(BotEnd) : Zb));
            return r;
        }

        /// <summary>Eixo do banzo inferior em y.</summary>
        public double BotZ(double y)
        {
            if (Arc == null || !ArcBottom) return Zb;
            var v = BotPath();
            int k = 0; while (k + 2 < v.Count && y > v[k + 1].X) k++;
            return v[k].Y + (v[k + 1].Y - v[k].Y) / (v[k + 1].X - v[k].X) * (y - v[k].X);
        }

        public List<double> Nodes()
        {
            if (Arc != null) return Arc.Y.ToList();
            var brk = new List<double> { YStart, YEnd };
            brk.AddRange(SupportsY.Where(y => y > YStart + 1 && y < YEnd - 1));
            if (TwoWaters) brk.Add(RidgeY);
            brk = brk.Distinct().OrderBy(y => y).ToList();
            var r = new List<double>();
            double pan = Math.Max(500, P.Num("painel"));
            for (int i = 0; i + 1 < brk.Count; i++)
            {
                double a = brk[i], b = brk[i + 1];
                int k = Math.Max(1, (int)Math.Round((b - a) / pan));
                for (int j = 0; j < k; j++) r.Add(a + (b - a) * j / k);
            }
            r.Add(brk.Last());
            return r;
        }

        /// <summary>Diagonal do painel [ya, yb] sai do banzo superior em ya? (mesma regra do CoverBuilder).</summary>
        public bool DiagonalFromTopA(double ya, double yb, int k)
        {
            string type = P["trel"];
            if (type.StartsWith("Warren")) return k % 2 == 1;
            if (type.StartsWith("Sentido")) return type.EndsWith("início");     // topo no nó inicial = sobe para o início
            double mid = (ya + yb) / 2;
            double left = SupportsY.Where(y => y <= mid).DefaultIfEmpty(double.NaN).Max();
            double right = SupportsY.Where(y => y >= mid).DefaultIfEmpty(double.NaN).Min();
            bool pratt;
            if (!double.IsNaN(left) && !double.IsNaN(right) && right > left) pratt = mid < (left + right) / 2;
            else
            {
                double sup = double.IsNaN(left) ? right : left;
                pratt = Math.Abs(ya - sup) < Math.Abs(yb - sup);
            }
            return type.StartsWith("Howe") ? !pratt : pratt;
        }
    }
}
