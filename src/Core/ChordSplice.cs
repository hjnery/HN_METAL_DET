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
            double start = 0;
            int guard = 0;
            while (length - start > barLen + 0.5 && guard++ < 200)
            {
                // o ponto mais distante que ainda cabe numa barra e fica livre dos nós (tala + ponta das diagonais)
                // nunca deixa um toco no fim: o último trecho tem pelo menos MinPiece
                double at = Math.Min(start + barLen, length - MinPiece);
                for (int it = 0; it < 50; it++)
                {
                    var near = ns.Where(x => Math.Abs(x - at) < NodeClear - 0.01).ToList();
                    if (near.Count == 0) break;
                    at = near.Min() - NodeClear;                            // recua para antes do nó
                }
                if (at <= start + 300) at = Math.Min(start + barLen, length - MinPiece);   // painéis curtos demais: emenda no fim da barra
                res.Add(at); start = at;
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

        public const string ConnType = "EMENDA_BANZO";
        /// <summary>Distância mínima do centro da emenda a um nó: meia tala (125) + zona da ponta da diagonal (~100).</summary>
        public const double NodeClear = 225;
        /// <summary>Menor trecho de barra aceito numa emenda (mm).</summary>
        public const double MinPiece = 600;
    }
}
