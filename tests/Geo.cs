using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;

namespace HnMetal.Tests
{
    /// <summary>Geometria 2D para conferir interferência entre barras no plano da treliça (coordenadas: vão, altura).</summary>
    public static class Geo
    {
        public static List<double[]> Faixa(MemberSnap m, double largura)
        {
            double y1 = m.Y1, z1 = m.Z1, y2 = m.Y2, z2 = m.Z2;
            double dy = y2 - y1, dz = z2 - z1, l = Math.Sqrt(dy * dy + dz * dz);
            double ny = -dz / l * largura / 2, nz = dy / l * largura / 2;
            return new List<double[]> { new[] { y1 + ny, z1 + nz }, new[] { y2 + ny, z2 + nz }, new[] { y2 - ny, z2 - nz }, new[] { y1 - ny, z1 - nz } };
        }
        static double SegSeg(double[] a, double[] b, double[] c, double[] d)
        {
            double Cross(double[] o, double[] p, double[] q) => (p[0] - o[0]) * (q[1] - o[1]) - (p[1] - o[1]) * (q[0] - o[0]);
            bool inter = Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0;
            if (inter) return 0;
            double PS(double[] p, double[] s0, double[] s1)
            {
                double vx = s1[0] - s0[0], vy = s1[1] - s0[1], t = ((p[0] - s0[0]) * vx + (p[1] - s0[1]) * vy) / Math.Max(1e-9, vx * vx + vy * vy);
                t = Math.Max(0, Math.Min(1, t));
                return Math.Sqrt(Math.Pow(p[0] - s0[0] - vx * t, 2) + Math.Pow(p[1] - s0[1] - vy * t, 2));
            }
            return Math.Min(Math.Min(PS(a, c, d), PS(b, c, d)), Math.Min(PS(c, a, b), PS(d, a, b)));
        }
        static bool Dentro(double[] p, List<double[]> poly)
        {
            bool s = false, first = true;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                double c = (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]);
                if (Math.Abs(c) < 1e-9) continue;
                if (first) { s = c > 0; first = false; } else if ((c > 0) != s) return false;
            }
            return true;
        }
        /// <summary>Distância entre dois polígonos convexos (0 se encostam ou se sobrepõem).</summary>
        public static double Dist(List<double[]> p, List<double[]> q)
        {
            if (p.Any(v => Dentro(v, q)) || q.Any(v => Dentro(v, p))) return 0;
            double d = double.MaxValue;
            for (int i = 0; i < p.Count; i++)
                for (int j = 0; j < q.Count; j++)
                    d = Math.Min(d, SegSeg(p[i], p[(i + 1) % p.Count], q[j], q[(j + 1) % q.Count]));
            return d;
        }
    }
}
