using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Cotagem automática de um desenho qualquer (HN_COTAR): a partir dos vértices e dos círculos selecionados monta
    /// as cadeias de cotas no padrão da NBR 10126 — parciais por dentro e total por fora, embaixo e à esquerda —
    /// e propõe a escala pelo tamanho do desenho. As distâncias da linha de cota ao objeto saem em mm de papel.
    /// </summary>
    public static class AutoDim
    {
        public class Result
        {
            /// <summary>x1, y1, x2, y2, posição da linha (y para horizontal, x para vertical), 0 = horizontal / 1 = vertical — em unidades do desenho.</summary>
            public List<double[]> Dims = new List<double[]>();
            /// <summary>centro (x, y), diâmetro e quantidade de furos iguais — para a chamada "n FUROS Ø d".</summary>
            public List<double[]> Holes = new List<double[]>();
            public double Scale;
            public double[] Box;
        }

        /// <summary>Coordenadas distintas (tolerância tol), em ordem.</summary>
        public static List<double> Distinct(IEnumerable<double> cs, double tol)
        {
            var o = new List<double>();
            foreach (var c in cs.OrderBy(x => x)) if (o.Count == 0 || c - o[o.Count - 1] > tol) o.Add(c);
            return o;
        }

        /// <param name="pts">vértices (x, y) dos objetos selecionados</param>
        /// <param name="circles">círculos (cx, cy, raio)</param>
        /// <param name="scale">denominador da escala; 0 = propor pelo tamanho</param>
        /// <param name="maxPerChain">acima disso a cadeia parcial fica só com extremos e furos (evita cota ilegível)</param>
        public static Result Build(List<double[]> pts, List<double[]> circles, double scale = 0, int maxPerChain = 14)
        {
            var r = new Result();
            var all = pts.Select(p => new[] { p[0], p[1], 0.0 }).Concat(circles.Select(c => new[] { c[0], c[1], c[2] })).ToList();
            if (all.Count == 0) return r;
            double x0 = all.Min(p => p[0] - p[2]), x1 = all.Max(p => p[0] + p[2]), y0 = all.Min(p => p[1] - p[2]), y1 = all.Max(p => p[1] + p[2]);
            r.Box = new[] { x0, y0, x1, y1 };
            double w = x1 - x0, h = y1 - y0;
            if (scale <= 0)
            {
                double big = Math.Max(w, h);
                var kind = big > 12000 ? DrawingKind.Planta : big > 2500 ? DrawingKind.Peca : big > 700 ? DrawingKind.Ligacao : big > 150 ? DrawingKind.Chapa : DrawingKind.Ampliado;
                scale = ScaleStd.Pick(kind, w, h);
            }
            r.Scale = scale;
            double tol = Math.Max(0.5, 0.8 * scale);     // pontos a menos de 0,8 mm de papel viram um só
            double first = 10 * scale, step = DrawStd.DimStep * scale;
            void Chain(bool vert)
            {
                int k = vert ? 1 : 0;
                var cs = Distinct(pts.Select(p => p[k]).Concat(circles.Select(c => c[k])), tol);
                var ext = new List<double> { vert ? y0 : x0, vert ? y1 : x1 };
                if (cs.Count > maxPerChain) cs = Distinct(circles.Select(c => c[k]).Concat(ext), tol);
                double edge = vert ? x0 : y0, line = edge - first;
                bool partial = cs.Count > 2;
                if (partial)
                {
                    for (int i = 0; i + 1 < cs.Count; i++)
                        r.Dims.Add(vert ? new[] { edge, cs[i], edge, cs[i + 1], line, 1.0 } : new[] { cs[i], edge, cs[i + 1], edge, line, 0.0 });
                    line -= step;
                }
                if (ext[1] - ext[0] > tol)
                    r.Dims.Add(vert ? new[] { edge, ext[0], edge, ext[1], line, 1.0 } : new[] { ext[0], edge, ext[1], edge, line, 0.0 });
            }
            Chain(false); Chain(true);
            foreach (var g in circles.GroupBy(c => Math.Round(c[2] * 2, 1)))
            {
                var c = g.OrderByDescending(q => q[0]).ThenByDescending(q => q[1]).First();
                r.Holes.Add(new[] { c[0], c[1], g.Key, g.Count() });
            }
            return r;
        }
    }
}
