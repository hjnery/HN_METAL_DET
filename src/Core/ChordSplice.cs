using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Emenda de fábrica do banzo (padrão HN: emenda soldada, a treliça sai da fábrica em peça única).
    /// Decide ONDE emendar: a barra comercial tem comprimento limitado; cada emenda usa a barra o mais inteira
    /// possível, fica a pelo menos NodeClear de qualquer nó (onde chegam diagonais e montantes) e nunca gera trecho
    /// maior que a barra.
    /// </summary>
    public static class ChordSplice
    {
        /// <summary>
        /// Posições das emendas ao longo do banzo, medidas a partir do início (mm).
        /// length: comprimento do banzo; barLen: barra comercial; nodes: posição dos nós ao longo do banzo (mesma
        /// origem); fromEnd: começa a contar as barras pela outra ponta (para desencontrar as emendas dos dois banzos).
        /// </summary>
        public static List<double> Positions(double length, double barLen, IEnumerable<double> nodes, bool fromEnd)
        {
            var res = new List<double>();
            if (barLen < 500 || length <= barLen + 0.5) return res;
            var ns = (nodes ?? new double[0]).Select(x => fromEnd ? length - x : x).Where(x => x > 1 && x < length - 1).OrderBy(x => x).ToList();
            // trechos livres para emendar: entre dois nós, a NodeClear de cada um
            var free = new List<double[]>();
            var all = new List<double> { 0 }; all.AddRange(ns); all.Add(length);
            for (int i = 0; i + 1 < all.Count; i++)
            {
                double lo = all[i] + (i == 0 ? MinPiece : NodeClear), hi = all[i + 1] - (i + 2 == all.Count ? MinPiece : NodeClear);
                if (hi >= lo) free.Add(new[] { lo, hi });
            }
            // menor número de emendas possível; dentro dele, cada barra o mais inteira possível
            double minPc = MinPiece;
            bool Solve(double start, int left, List<double> acc)
            {
                if (left == 0) return length - start <= barLen + 0.5 && length - start >= minPc - 0.5;
                double lo = Math.Max(start + minPc, length - left * barLen), hi = Math.Min(start + barLen, length - minPc);
                for (int i = free.Count - 1; i >= 0; i--)
                {
                    double c = Math.Min(hi, free[i][1]);
                    if (c < Math.Max(lo, free[i][0]) - 0.5) continue;
                    acc.Add(c);
                    if (Solve(c, left - 1, acc)) return true;
                    acc.RemoveAt(acc.Count - 1);
                }
                return false;
            }
            int kMin = (int)Math.Ceiling((length - 0.5) / barLen) - 1;
            bool found = false;
            for (int k = Math.Max(1, kMin); k <= kMin + 3 && !found; k++)
                // com o mesmo número de emendas, prefere não deixar pedaço curto (um terço da barra, depois 1 m, depois o mínimo)
                foreach (double mp in new[] { barLen / 3, 1000.0, MinPiece })
                {
                    minPc = Math.Max(MinPiece, mp);
                    var acc = new List<double>();
                    if (Solve(0, k, acc)) { res = acc; found = true; break; }
                }
            minPc = MinPiece;
            if (!found)
            {
                // painéis curtos demais para respeitar a distância aos nós: emenda a cada barra, onde cair
                double start = 0;
                while (length - start > barLen + 0.5 && res.Count < 100) { start = Math.Min(start + barLen, length - MinPiece); res.Add(start); }
            }
            if (fromEnd) res = res.Select(x => length - x).OrderBy(x => x).ToList();
            return res;
        }

        /// <summary>Trechos (comprimentos de corte) que resultam das emendas.</summary>
        public static List<double> Segments(double length, IEnumerable<double> splices)
        {
            var pts = new List<double> { 0 }; pts.AddRange(splices.OrderBy(x => x)); pts.Add(length);
            return pts.Zip(pts.Skip(1), (a, b) => b - a).ToList();
        }

        /// <summary>Tala da emenda: chapa por dentro da alma do banzo. Espessura comercial ≥ a do banzo (mínimo 4,75 mm).</summary>
        public static void Plate(Profile chord, out double t, out double w, out double len)
        {
            double tc = chord == null ? 3 : chord.Shape == ShapeKind.U ? Math.Max(chord.Tw, chord.Tf) : chord.T;
            t = Catalog.CommercialThickness(Math.Max(4.75, tc));
            double d = chord?.D ?? 150, tf = chord == null ? 3 : chord.Shape == ShapeKind.U ? chord.Tf : chord.T;
            w = Math.Max(50, Math.Floor((d - 2 * tf - 16) / 5) * 5);        // cabe entre as abas, com folga para o filete
            len = 250;
        }

        /// <summary>Confere um ponto de emenda escolhido à mão (z = distância da ponta 1). Devolve a mensagem de erro, ou null.</summary>
        public static string CheckAt(double length, double z)
        {
            if (z < MinPiece || z > length - MinPiece)
                return $"o ponto tem de ficar a pelo menos {MinPiece:0} mm de cada ponta da peça (menor trecho de barra aceito).";
            return null;
        }

        /// <summary>
        /// Distância, ao longo da peça a → b, do ponto de emenda z até a ponta de diagonal/montante mais próxima que chega nela.
        /// Infinito se nenhuma chega. Abaixo de <see cref="NodeClear"/> a tala fica na zona do nó.
        /// </summary>
        public static double NodeDistance(V3 a, V3 b, double z, IEnumerable<V3> webEnds)
        {
            var d = (b - a).Unit; double len = a.Dist(b), best = double.PositiveInfinity;
            foreach (var e in webEnds)
            {
                double s = (e - a).Dot(d);
                if (s < -150 || s > len + 150 || Audit.DistPointLine(e, a, d) > 150) continue;   // não chega nesta peça
                best = Math.Min(best, Math.Abs(s - z));
            }
            return best;
        }

        public const string ConnType = "EMENDA_BANZO";
        /// <summary>Distância mínima do centro da emenda a um nó: meia tala (125) + zona da ponta da diagonal (~100).</summary>
        public const double NodeClear = 225;
        /// <summary>Menor trecho de barra aceito numa emenda (mm).</summary>
        public const double MinPiece = 600;
    }
}
