using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    public struct P2
    {
        public double X, Y;
        public P2(double x, double y) { X = x; Y = y; }
        public static P2 operator +(P2 a, P2 b) => new P2(a.X + b.X, a.Y + b.Y);
    }

    /// <summary>Um contorno fechado da seção: polígono ou círculo; Hole = furo (subtrair).</summary>
    public class Loop
    {
        public List<P2> Points = new List<P2>();
        public bool IsCircle;
        public P2 Center;
        public double Radius;
        public bool Hole;
    }

    /// <summary>Como a seção se posiciona em relação à linha de lançamento.</summary>
    public enum Justify
    {
        Centro,   // linha no centro da seção
        Topo,     // linha na face de cima (padrão para vigas: topo da viga no nível)
        Base      // linha na face de baixo
    }

    /// <summary>
    /// Contornos da seção no plano local XY.
    /// Convenção: Y = altura da seção (alma vertical para I/U), X = largura.
    /// A seção é centrada no retângulo envolvente; o alinhamento desloca em Y.
    /// Simplificação: cantos vivos (sem raios de laminação/dobra).
    /// </summary>
    public static class SectionGeometry
    {
        public static List<Loop> Loops(Profile p, Justify j = Justify.Centro)
        {
            var loops = Raw(p);
            double dy = 0;
            double h = p.D;
            if (p.Shape == ShapeKind.L) h = p.D; // L também centrada no retângulo envolvente
            if (j == Justify.Topo) dy = -h / 2.0;
            else if (j == Justify.Base) dy = h / 2.0;
            if (dy != 0)
            {
                foreach (var l in loops)
                {
                    if (l.IsCircle) l.Center = new P2(l.Center.X, l.Center.Y + dy);
                    for (int i = 0; i < l.Points.Count; i++) l.Points[i] = new P2(l.Points[i].X, l.Points[i].Y + dy);
                }
            }
            return loops;
        }

        static List<Loop> Raw(Profile p)
        {
            double d = p.D, b = p.Bf, h = d / 2.0, x0 = -b / 2.0, x1 = b / 2.0;
            var r = new List<Loop>();
            switch (p.Shape)
            {
                case ShapeKind.I:
                {
                    double tw = p.Tw / 2.0, tf = p.Tf;
                    r.Add(Poly(
                        new P2(x0, h), new P2(x1, h), new P2(x1, h - tf), new P2(tw, h - tf),
                        new P2(tw, -h + tf), new P2(x1, -h + tf), new P2(x1, -h), new P2(x0, -h),
                        new P2(x0, -h + tf), new P2(-tw, -h + tf), new P2(-tw, h - tf), new P2(x0, h - tf)));
                    break;
                }
                case ShapeKind.U:
                case ShapeKind.UD:
                {
                    double tw = p.Shape == ShapeKind.U ? p.Tw : p.T;
                    double tf = p.Shape == ShapeKind.U ? p.Tf : p.T;
                    r.Add(Poly(
                        new P2(x0, h), new P2(x1, h), new P2(x1, h - tf), new P2(x0 + tw, h - tf),
                        new P2(x0 + tw, -h + tf), new P2(x1, -h + tf), new P2(x1, -h), new P2(x0, -h)));
                    break;
                }
                case ShapeKind.UE:
                {
                    double t = p.T, c = p.C;
                    r.Add(Poly(
                        new P2(x0, h), new P2(x1, h), new P2(x1, h - c), new P2(x1 - t, h - c),
                        new P2(x1 - t, h - t), new P2(x0 + t, h - t), new P2(x0 + t, -h + t),
                        new P2(x1 - t, -h + t), new P2(x1 - t, -h + c), new P2(x1, -h + c),
                        new P2(x1, -h), new P2(x0, -h)));
                    break;
                }
                case ShapeKind.L:
                {
                    double t = p.T;
                    r.Add(Poly(
                        new P2(x0, -h), new P2(x1, -h), new P2(x1, -h + t), new P2(x0 + t, -h + t),
                        new P2(x0 + t, h), new P2(x0, h)));
                    break;
                }
                case ShapeKind.TR:
                {
                    double t = p.T;
                    r.Add(Poly(new P2(x0, h), new P2(x1, h), new P2(x1, -h), new P2(x0, -h)));
                    var hole = Poly(new P2(x0 + t, h - t), new P2(x1 - t, h - t), new P2(x1 - t, -h + t), new P2(x0 + t, -h + t));
                    hole.Hole = true; r.Add(hole);
                    break;
                }
                case ShapeKind.TC:
                    r.Add(new Loop { IsCircle = true, Center = new P2(0, 0), Radius = d / 2.0 });
                    r.Add(new Loop { IsCircle = true, Center = new P2(0, 0), Radius = d / 2.0 - p.T, Hole = true });
                    break;
                case ShapeKind.BR:
                    r.Add(new Loop { IsCircle = true, Center = new P2(0, 0), Radius = d / 2.0 });
                    break;
                case ShapeKind.FB:
                    r.Add(Poly(new P2(x0, h), new P2(x1, h), new P2(x1, -h), new P2(x0, -h)));
                    break;
                default:
                    r.AddRange(SectionExtra.Raw(p));
                    break;
            }
            return r;
        }

        static Loop Poly(params P2[] pts) => new Loop { Points = pts.ToList() };

        /// <summary>Área líquida da seção (mm²), cantos vivos.</summary>
        /// <summary>
        /// Perímetro externo da seção (mm), para a área de pintura: soma dos contornos de fora; furos internos de
        /// tubos fechados não contam (não são pintados).
        /// </summary>
        public static double PaintPerimeter(Profile p)
        {
            double per = 0;
            foreach (var l in Loops(p, Justify.Centro))
            {
                if (l.Hole) continue;
                if (l.IsCircle) { per += 2 * Math.PI * l.Radius; continue; }
                var pts = l.Points;
                if (pts == null || pts.Count < 3) continue;
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                    per += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                }
            }
            return per;
        }

        public static double Area(Profile p)
        {
            double a = 0;
            foreach (var l in Raw(p))
            {
                double la = l.IsCircle ? Math.PI * l.Radius * l.Radius : Math.Abs(Shoelace(l.Points));
                a += l.Hole ? -la : la;
            }
            return a;
        }


        /// <summary>Propriedades geométricas da seção (cantos vivos): área, inércias e raio de giração mínimo.</summary>
        public static SectionProps Props(Profile p)
        {
            double A = 0, Sx = 0, Sy = 0, Ixx = 0, Iyy = 0, Ixy = 0;   // em relação à origem
            foreach (var l in Raw(p))
            {
                double sg = l.Hole ? -1 : 1;
                if (l.IsCircle)
                {
                    double a = Math.PI * l.Radius * l.Radius, i0 = Math.PI * Math.Pow(l.Radius, 4) / 4;
                    double cx = l.Center.X, cy = l.Center.Y;
                    A += sg * a; Sx += sg * a * cy; Sy += sg * a * cx;
                    Ixx += sg * (i0 + a * cy * cy); Iyy += sg * (i0 + a * cx * cx); Ixy += sg * a * cx * cy;
                    continue;
                }
                double a2 = 0, sx = 0, sy = 0, ixx = 0, iyy = 0, ixy = 0;
                var pts = l.Points;
                for (int i = 0; i < pts.Count; i++)
                {
                    var q1 = pts[i]; var q2 = pts[(i + 1) % pts.Count];
                    double cr = q1.X * q2.Y - q2.X * q1.Y;
                    a2 += cr;
                    sy += (q1.X + q2.X) * cr;
                    sx += (q1.Y + q2.Y) * cr;
                    ixx += (q1.Y * q1.Y + q1.Y * q2.Y + q2.Y * q2.Y) * cr;
                    iyy += (q1.X * q1.X + q1.X * q2.X + q2.X * q2.X) * cr;
                    ixy += (q1.X * q2.Y + 2 * q1.X * q1.Y + 2 * q2.X * q2.Y + q2.X * q1.Y) * cr;
                }
                double orient = a2 >= 0 ? 1 : -1;   // contorno horário ou anti-horário
                A += sg * orient * a2 / 2; Sy += sg * orient * sy / 6; Sx += sg * orient * sx / 6;
                Ixx += sg * orient * ixx / 12; Iyy += sg * orient * iyy / 12; Ixy += sg * orient * ixy / 24;
            }
            var r = new SectionProps { A = A };
            if (A <= 0) return r;
            double xc = Sy / A, yc = Sx / A;
            r.Ix = Ixx - A * yc * yc;
            r.Iy = Iyy - A * xc * xc;
            double ixyc = Ixy - A * xc * yc;
            double avg = (r.Ix + r.Iy) / 2, dif = Math.Sqrt(Math.Pow((r.Ix - r.Iy) / 2, 2) + ixyc * ixyc);
            r.Imin = avg - dif;
            r.rx = Math.Sqrt(r.Ix / A); r.ry = Math.Sqrt(r.Iy / A); r.rmin = Math.Sqrt(Math.Max(r.Imin, 0) / A);
            return r;
        }

        static double Shoelace(List<P2> pts)
        {
            double s = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p1 = pts[i]; var p2 = pts[(i + 1) % pts.Count];
                s += p1.X * p2.Y - p2.X * p1.Y;
            }
            return s / 2.0;
        }
    }

    public class SectionProps
    {
        public double A, Ix, Iy, Imin, rx, ry, rmin;   // mm², mm⁴, mm
    }
}
