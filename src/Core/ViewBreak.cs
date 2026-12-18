using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Vista interrompida: numa peça longa de seção constante, o trecho onde não há chapa, furo nem outra peça é
    /// retirado do desenho (duas linhas de ruptura no lugar), para as pontas ficarem numa escala legível.
    /// O que cruza o corte é recortado; o lado de lá é deslocado. As cotas que atravessam o corte mostram o
    /// comprimento real (SheetView.BreakCut é somado ao valor medido).
    /// </summary>
    public static class ViewBreak
    {
        /// <summary>Elem das linhas de ruptura: elas passam da peça e não entram na medida dela.</summary>
        public const int RupturaElem = int.MaxValue;

        /// <param name="minLen">só interrompe peça com mais que isso (mm)</param>
        /// <param name="keep">trecho liso mantido de cada lado do corte (mm)</param>
        public static bool Apply(SheetView v, double minLen = 3000, double keep = 300)
        {
            if (v.Prims == null || v.Prims.Count == 0 || v.BreakAxis >= 0) return false;
            var bb = Draw2D.Bounds(v.Prims);
            int ax = (bb[2] - bb[0]) >= (bb[3] - bb[1]) ? 0 : 1;
            double lo = bb[ax], hi = bb[ax + 2], len = hi - lo;
            if (len < minLen) return false;
            // coordenadas "ocupadas" ao longo da peça: todo vértice e todo círculo
            var cs = new List<double>();
            foreach (var p in v.Prims)
                for (int i = 0; i + 1 < p.Pts.Length; i += 2)
                {
                    double c = p.Pts[i + ax], rr = p.Kind == 2 ? p.R : 0;
                    cs.Add(c - rr); cs.Add(c + rr);
                }
            cs.Sort();
            double g0 = 0, g1 = 0;
            for (int i = 0; i + 1 < cs.Count; i++)
                if (cs[i + 1] - cs[i] > g1 - g0) { g0 = cs[i]; g1 = cs[i + 1]; }
            double gap = g1 - g0;
            if (gap < 0.4 * len || gap < 1500 + 2 * keep) return false;
            double a = g0 + keep, b = g1 - keep;                 // retira (a, b)
            double cross = ax == 0 ? bb[3] - bb[1] : bb[2] - bb[0];
            double vis = Math.Max(40, Math.Min(0.25 * cross, 120)); // folga visível entre as linhas de ruptura
            double cut = (b - a) - vis;
            if (cut < 500) return false;

            var res = new List<Prim2D>();
            foreach (var p in v.Prims)
            {
                if (p.Kind == 2)
                {
                    if (p.Pts[ax] > (a + b) / 2) { p.Pts = (double[])p.Pts.Clone(); p.Pts[ax] -= cut; }
                    res.Add(p); continue;
                }
                double mn = double.MaxValue, mx = double.MinValue;
                for (int i = 0; i + 1 < p.Pts.Length; i += 2) { mn = Math.Min(mn, p.Pts[i + ax]); mx = Math.Max(mx, p.Pts[i + ax]); }
                if (mx <= a + 1e-6) { res.Add(p); continue; }
                if (mn >= b - 1e-6) { res.Add(Shift(p, ax, -cut)); continue; }
                // atravessa o corte: parte de cá (≤ a) e parte de lá (≥ b)
                foreach (var part in new[] { Clip(p, ax, a, true), Clip(p, ax, b, false) })
                    if (part != null) res.Add(Bound(part, ax) > a + 1e-6 ? Shift(part, ax, -cut) : part);
            }
            // linhas de ruptura (ziguezague) nas duas bordas do corte
            double c0 = ax == 0 ? bb[1] : bb[0], c1 = ax == 0 ? bb[3] : bb[2], ov = Math.Max(15, 0.12 * cross);
            foreach (double at in new[] { a, a + vis })
            {
                double z = vis * 0.28, m = (c0 + c1) / 2;
                var seq = new[] { new[] { at, c0 - ov }, new[] { at, m - z }, new[] { at - z, m - z * 0.4 }, new[] { at + z, m + z * 0.4 }, new[] { at, m + z }, new[] { at, c1 + ov } };
                var pts = new double[seq.Length * 2];
                for (int i = 0; i < seq.Length; i++) { pts[2 * i + ax] = seq[i][0]; pts[2 * i + 1 - ax] = seq[i][1]; }
                res.Add(new Prim2D { Kind = 1, Pts = pts, Rgb = new byte[] { 20, 20, 20 }, Elem = RupturaElem });
            }
            v.Prims = res;
            foreach (var lb in v.Labels.ToList())
            {
                double c = ax == 0 ? lb.Item1 : lb.Item2;
                if (c <= a) continue;
                v.Labels.Remove(lb);
                if (c < b) continue;                                  // nome que estava no trecho retirado: some
                v.Labels.Add(ax == 0 ? Tuple.Create(lb.Item1 - cut, lb.Item2, lb.Item3, lb.Item4) : Tuple.Create(lb.Item1, lb.Item2 - cut, lb.Item3, lb.Item4));
            }
            // recentra a janela
            var nb = Draw2D.Bounds(v.Prims);
            double cx = (nb[0] + nb[2]) / 2, cy = (nb[1] + nb[3]) / 2;
            foreach (var p in v.Prims) for (int i = 0; i + 1 < p.Pts.Length; i += 2) { p.Pts[i] -= cx; p.Pts[i + 1] -= cy; }
            for (int i = 0; i < v.Labels.Count; i++) { var lb = v.Labels[i]; v.Labels[i] = Tuple.Create(lb.Item1 - cx, lb.Item2 - cy, lb.Item3, lb.Item4); }
            v.BasisOf(out V3 r, out V3 u);
            v.Target = v.Target + r * cx + u * cy;
            v.ModelW = nb[2] - nb[0]; v.ModelH = nb[3] - nb[1];
            v.BreakAxis = ax; v.BreakAt = a + vis / 2 - (ax == 0 ? cx : cy); v.BreakCut = cut;
            return true;
        }

        static double Bound(Prim2D p, int ax) { double mx = double.MinValue; for (int i = 0; i + 1 < p.Pts.Length; i += 2) mx = Math.Max(mx, p.Pts[i + ax]); return mx; }

        static Prim2D Copy(Prim2D p, double[] pts) => new Prim2D { Kind = p.Kind, Pts = pts, R = p.R, Fill = p.Fill, Outline = p.Outline, Hidden = p.Hidden, Layer = p.Layer, Rgb = p.Rgb, Elem = p.Elem, Src = p.Src, Part = p.Part, Mem = p.Mem, FaceOn = p.FaceOn, Usin = p.Usin, Corte = p.Corte };

        static Prim2D Shift(Prim2D p, int ax, double d)
        {
            var pts = (double[])p.Pts.Clone();
            for (int i = 0; i + 1 < pts.Length; i += 2) pts[i + ax] += d;
            return Copy(p, pts);
        }

        /// <summary>Recorta pelo semiplano coord ≤ lim (keepLow) ou coord ≥ lim. Polígono: Sutherland–Hodgman; polilinha aberta: trecho a trecho.</summary>
        static Prim2D Clip(Prim2D p, int ax, double lim, bool keepLow)
        {
            int n = p.Pts.Length / 2;
            bool In(int i) => keepLow ? p.Pts[2 * i + ax] <= lim + 1e-9 : p.Pts[2 * i + ax] >= lim - 1e-9;
            double[] X(int i, int j)
            {
                double ci = p.Pts[2 * i + ax], cj = p.Pts[2 * j + ax], t = Math.Abs(cj - ci) < 1e-12 ? 0 : (lim - ci) / (cj - ci);
                var q = new double[2];
                q[ax] = lim; q[1 - ax] = p.Pts[2 * i + 1 - ax] + t * (p.Pts[2 * j + 1 - ax] - p.Pts[2 * i + 1 - ax]);
                return q;
            }
            var o = new List<double>();
            if (p.Kind == 0)
            {
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (In(i)) { o.Add(p.Pts[2 * i]); o.Add(p.Pts[2 * i + 1]); if (!In(j)) o.AddRange(X(i, j)); }
                    else if (In(j)) o.AddRange(X(i, j));
                }
                return o.Count >= 6 ? Copy(p, o.ToArray()) : null;
            }
            // polilinha aberta: mantém o primeiro trecho contínuo de dentro (basta para arestas retas de perfis)
            for (int i = 0; i < n; i++)
            {
                if (In(i)) { o.Add(p.Pts[2 * i]); o.Add(p.Pts[2 * i + 1]); if (i + 1 < n && !In(i + 1)) { o.AddRange(X(i, i + 1)); break; } }
                else if (i + 1 < n && In(i + 1)) o.AddRange(X(i, i + 1));
            }
            return o.Count >= 4 ? Copy(p, o.ToArray()) : null;
        }
    }
}
