using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Recorte de um contorno de chapa por uma faixa convexa que entra pela borda (2.20.6: chapa do gusset recortada onde passa
    /// a aba deitada do perfil composto). O contorno pode ser côncavo; a faixa tem de atravessar a borda uma vez só (entra e sai
    /// por dois pontos do contorno). Devolve null quando a faixa não corta a chapa desse jeito.
    /// </summary>
    public static class PolyCut
    {
        public static double SignedArea(IList<P2> o)
        {
            double a = 0;
            for (int i = 0; i < o.Count; i++) { var p = o[i]; var q = o[(i + 1) % o.Count]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }

        static List<P2> Ccw(IList<P2> o) { var l = o.ToList(); if (SignedArea(l) < 0) l.Reverse(); return l; }

        /// <summary>Ponto dentro do polígono convexo anti-horário (com tolerância).</summary>
        static bool InConvex(IList<P2> r, P2 p, double tol = 1e-7)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var a = r[i]; var b = r[(i + 1) % r.Count];
                if ((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X) < -tol) return false;
            }
            return true;
        }

        /// <summary>Interseção dos segmentos pq e ab: parâmetro em pq e em ab, ou false.</summary>
        static bool Cross(P2 p, P2 q, P2 a, P2 b, out double t, out double u)
        {
            t = u = 0;
            double rx = q.X - p.X, ry = q.Y - p.Y, sx = b.X - a.X, sy = b.Y - a.Y, den = rx * sy - ry * sx;
            if (Math.Abs(den) < 1e-12) return false;
            double qx = a.X - p.X, qy = a.Y - p.Y;
            t = (qx * sy - qy * sx) / den; u = (qx * ry - qy * rx) / den;
            return t > 1e-9 && t < 1 - 1e-9 && u >= -1e-9 && u <= 1 + 1e-9;
        }

        public static List<P2> Notch(IList<P2> outline, IList<P2> faixa)
        {
            var P = Ccw(outline); var R = Ccw(faixa);
            int n = P.Count, m = R.Count;
            // pontos de cruzamento ao longo do contorno, na ordem
            var hits = new List<(int edge, double t, int redge, P2 pt, bool entra)>();
            for (int i = 0; i < n; i++)
            {
                var a = P[i]; var b = P[(i + 1) % n];
                var local = new List<(int, double, int, P2, bool)>();
                for (int j = 0; j < m; j++)
                    if (Cross(a, b, R[j], R[(j + 1) % m], out double t, out _))
                    {
                        var pt = new P2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                        var dentro = new P2(a.X + (b.X - a.X) * Math.Min(1, t + 1e-6), a.Y + (b.Y - a.Y) * Math.Min(1, t + 1e-6));
                        local.Add((i, t, j, pt, InConvex(R, dentro)));
                    }
                hits.AddRange(local.OrderBy(h => h.Item2));
            }
            if (hits.Count != 2 || !hits[0].entra == !hits[1].entra) return null;
            // começa num vértice fora da faixa
            int s0 = Enumerable.Range(0, n).FirstOrDefault(i => !InConvex(R, P[i], -1e-7));
            if (InConvex(R, P[s0], -1e-7)) return null;
            var res = new List<P2>();
            for (int k = 0; k < n; k++)
            {
                int i = (s0 + k) % n;
                if (!InConvex(R, P[i], -1e-7)) res.Add(P[i]);
                foreach (var h in hits.Where(h => h.edge == i).OrderBy(h => h.t))
                {
                    res.Add(h.pt);
                    if (h.entra)
                    {
                        // segue a borda da faixa no sentido horário, por dentro da chapa, até o ponto de saída
                        var sai = hits.First(x => !x.entra);
                        int j = h.redge;
                        for (int c = 0; c < m && j != sai.redge; c++)
                        {
                            res.Add(R[j]);
                            j = (j - 1 + m) % m;
                        }
                        res.Add(sai.pt);
                    }
                }
            }
            // tira pontos repetidos seguidos
            var lim = new List<P2>();
            foreach (var q in res) if (lim.Count == 0 || Math.Abs(lim[lim.Count - 1].X - q.X) > 1e-6 || Math.Abs(lim[lim.Count - 1].Y - q.Y) > 1e-6) lim.Add(q);
            if (lim.Count > 1 && Math.Abs(lim[0].X - lim[lim.Count - 1].X) < 1e-6 && Math.Abs(lim[0].Y - lim[lim.Count - 1].Y) < 1e-6) lim.RemoveAt(lim.Count - 1);
            return lim.Count >= 3 ? lim : null;
        }
    }
}
