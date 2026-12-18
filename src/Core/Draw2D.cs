using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum Fill2D { None, Tint, Section, Concrete }

    /// <summary>Primitiva 2D de uma vista (coordenadas em mm no plano da vista, relativas ao alvo).</summary>
    public class Prim2D
    {
        public int Kind;                 // 0 = polígono fechado, 1 = linha/polilinha aberta, 2 = círculo
        public double[] Pts;             // x0, y0, x1, y1, ... (círculo: centro)
        public double R;                 // raio (círculo)
        public Fill2D Fill;
        public bool Outline = true;
        public bool Hidden;              // linha oculta (tracejada)
        public string Layer = "";        // camada de origem (função da peça)
        public byte[] Rgb = { 60, 60, 60 };
        public int Elem;                 // índice do elemento (para manter a ordem do pintor)
        public string Src = "";          // handle da peça de origem (para chamadas, cotas e solda)
        public PartData Part;            // peça de ligação de origem (null = perfil)
        public MemberSnap Mem;           // perfil de origem
        public bool FaceOn;              // vista de frente/de topo (chapa vista de face, perfil cortado)
        public bool Corte;               // linha de corte de ponta inclinado (2.15): recebe cota de avanço e de ângulo na prancha da peça
        public bool Usin;                // contorno de recorte ou entalhe (2.14): recebe cota na prancha da peça
    }

    /// <summary>
    /// Motor de vistas 2D próprias do HN METAL DET. Projeta perfis (prismas da seção ao longo do eixo) e peças de ligação
    /// (chapas, cilindros, caixas) no plano da vista, separa arestas visíveis e ocultas pela envoltória da seção e
    /// ordena tudo do fundo para a frente (pintor): cada peça é preenchida (tom claro da cor da família), o que cobre
    /// o que está atrás, e contornada. Peças vistas de topo (cortadas) recebem hachura de aço; concreto, AR-CONC.
    /// </summary>
    public static class Draw2D
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly byte[] SteelPlate = { 95, 105, 120 }, BoltRgb = { 45, 45, 55 }, AnchorRgb = { 205, 120, 20 }, ConcreteRgb = { 160, 160, 158 };

        // ------------------------------------------------------------------ geometria básica
        class Prism
        {
            public V3 O, Ex, Ey, Ez;                     // sistema local
            public List<List<P2>> Outer = new List<List<P2>>(), Holes = new List<List<P2>>();
            public List<double[]> HoleCircles = new List<double[]>();   // furos de chapa: cx, cy, d
            public double Z0, Z1;
            public V3 W(P2 q, double z) => O + Ex * q.X + Ey * q.Y + Ez * z;
        }

        class Elem
        {
            public double Depth, DMin, DMax;
            public bool FaceOn;
            public List<Prim2D> Prims = new List<Prim2D>();
        }

        public static List<P2> Circle(double cx, double cy, double r, int n = 16)
        {
            var l = new List<P2>();
            for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n; l.Add(new P2(cx + r * Math.Cos(a), cy + r * Math.Sin(a))); }
            return l;
        }

        /// <summary>Mesmo sistema da peça linear do CAD (MemberFactory.Frame) + justificação.</summary>
        public static void MemberFrame(V3 p1, V3 p2, double rotDeg, out V3 x, out V3 y, out V3 z)
        {
            z = (p2 - p1).Unit;
            V3 up = Math.Abs(z.Z) > 0.999 ? new V3(0, 1, 0) : (new V3(0, 0, 1) - z * z.Z).Unit;
            if (Math.Abs(rotDeg) > 1e-9)
            {
                double a = rotDeg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                up = up * c + z.Cross(up) * s + z * (z.Dot(up) * (1 - c));   // Rodrigues
            }
            x = up.Cross(z).Unit;
            y = z.Cross(x).Unit;
        }

        static string PartLayer(PartData pd)
        {
            if (pd.Kind == PartKind.Telha) return (pd.ConnType ?? "").EndsWith("FECHAMENTO") ? Roles.LyTelhasFech : "HN_TELHAS";
            return pd.Kind == PartKind.Chapa ? "HN_CHAPAS" : pd.Kind == PartKind.Parafuso || pd.Kind == PartKind.Esticador ? "HN_PARAFUSOS"
                : pd.Kind == PartKind.Chumbador ? "HN_CHUMBADORES" : "HN_CONCRETO";
        }

        static byte[] PartRgb(PartData pd) =>
            pd.Kind == PartKind.Parafuso || pd.Kind == PartKind.Esticador ? BoltRgb : pd.Kind == PartKind.Chumbador ? AnchorRgb
            : pd.Kind == PartKind.Bloco || pd.Kind == PartKind.Graute ? ConcreteRgb : pd.Kind == PartKind.Telha ? new byte[] { 150, 170, 190 } : SteelPlate;

        static V3 Mul(double[] m, V3 p) =>
            new V3(m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3], m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7], m[8] * p.X + m[9] * p.Y + m[10] * p.Z + m[11]);
        static V3 MulV(double[] m, V3 v) =>
            new V3(m[0] * v.X + m[1] * v.Y + m[2] * v.Z, m[4] * v.X + m[5] * v.Y + m[6] * v.Z, m[8] * v.X + m[9] * v.Y + m[10] * v.Z);

        static double D(string s) { double.TryParse(s, NumberStyles.Float, Inv, out double v); return v; }
        static V3 V(string s) { var a = s.Split(','); return a.Length >= 3 ? new V3(D(a[0]), D(a[1]), D(a[2])) : new V3(0, 0, 0); }

        /// <summary>Converte a forma gravada da peça em prismas no mundo.</summary>
        static List<Prism> PartPrisms(PartSnap ps)
        {
            var list = new List<Prism>();
            double[] m = ps.M;
            if (m == null || m.Length < 16) return list;
            V3 o = Mul(m, new V3(0, 0, 0)), ex = MulV(m, new V3(1, 0, 0)), ey = MulV(m, new V3(0, 1, 0)), ez = MulV(m, new V3(0, 0, 1));
            string shape = ps.Data.Shape ?? "";
            if (shape.Length > 0)
                foreach (var item in shape.Split('&'))
                {
                    var f = item.Split('|');
                    try
                    {
                        switch (f[0])
                        {
                            case "PL":
                            {
                                double z0 = D(f[1]), t = D(f[2]);
                                var pr = new Prism { O = o, Ex = ex, Ey = ey, Ez = ez, Z0 = z0, Z1 = z0 + t };
                                var poly = f[3].Split(';').Where(x => x.Length > 0).Select(x => { var a = x.Split(','); return new P2(D(a[0]), D(a[1])); }).ToList();
                                if (poly.Count >= 3) pr.Outer.Add(poly);
                                if (f.Length > 4)
                                    foreach (var h in f[4].Split(';').Where(x => x.Length > 0))
                                    { var a = h.Split(','); if (a.Length >= 3) pr.HoleCircles.Add(new[] { D(a[0]), D(a[1]), D(a[2]) }); }
                                if (pr.Outer.Count > 0) list.Add(pr);
                                break;
                            }
                            case "CY":
                            {
                                double r = D(f[1]), h = D(f[3]); V3 b = V(f[2]);
                                var pr = new Prism { O = o + ex * b.X + ey * b.Y + ez * b.Z, Ex = ex, Ey = ey, Ez = ez, Z0 = 0, Z1 = h };
                                pr.Outer.Add(Circle(0, 0, r));
                                list.Add(pr);
                                break;
                            }
                            case "CB":
                            {
                                double r = D(f[1]); V3 a = V(f[2]), b = V(f[3]);
                                V3 wa = Mul(m, a), wb = Mul(m, b);
                                V3 z = (wb - wa).Unit;
                                V3 x = Math.Abs(z.X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0);
                                x = (x - z * x.Dot(z)).Unit;
                                var pr = new Prism { O = wa, Ex = x, Ey = z.Cross(x), Ez = z, Z0 = 0, Z1 = (wb - wa).Len };
                                pr.Outer.Add(Circle(0, 0, r));
                                list.Add(pr);
                                break;
                            }
                            case "BX":
                            {
                                V3 c = V(f[1]), d = V(f[2]);
                                var pr = new Prism { O = o, Ex = ex, Ey = ey, Ez = ez, Z0 = c.Z, Z1 = c.Z + d.Z };
                                pr.Outer.Add(new List<P2> { new P2(c.X, c.Y), new P2(c.X + d.X, c.Y), new P2(c.X + d.X, c.Y + d.Y), new P2(c.X, c.Y + d.Y) });
                                list.Add(pr);
                                break;
                            }
                        }
                    }
                    catch { }
                }
            if (list.Count == 0 && ps.LocalMin != null && ps.LocalMax != null)
            {
                // sem forma gravada: caixa do sólido no sistema local
                var a = ps.LocalMin; var b = ps.LocalMax;
                var pr = new Prism { O = o, Ex = ex, Ey = ey, Ez = ez, Z0 = a[2], Z1 = b[2] };
                pr.Outer.Add(new List<P2> { new P2(a[0], a[1]), new P2(b[0], a[1]), new P2(b[0], b[1]), new P2(a[0], b[1]) });
                list.Add(pr);
            }
            return list;
        }

        /// <summary>Caixa da peça no mundo, pela forma gravada (ou pela caixa local do sólido). false = sem geometria.</summary>
        public static bool PartBox(PartSnap ps, out V3 lo, out V3 hi)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
            foreach (var pr in PartPrisms(ps))
                foreach (var loop in pr.Outer)
                    foreach (var q in loop)
                        foreach (double z in new[] { pr.Z0, pr.Z1 })
                        {
                            V3 w = pr.O + pr.Ex * q.X + pr.Ey * q.Y + pr.Ez * z;
                            x0 = Math.Min(x0, w.X); y0 = Math.Min(y0, w.Y); z0 = Math.Min(z0, w.Z); x1 = Math.Max(x1, w.X); y1 = Math.Max(y1, w.Y); z1 = Math.Max(z1, w.Z);
                        }
            lo = new V3(x0, y0, z0); hi = new V3(x1, y1, z1);
            return x1 >= x0;
        }

        static Prism MemberPrism(MemberSnap m, out Profile prof)
        {
            prof = Catalog.Find(m.Data.Profile);
            if (prof == null) return null;
            var p1 = new V3(m.X1, m.Y1, m.Z1); var p2 = new V3(m.X2, m.Y2, m.Z2);
            if ((p2 - p1).Len < 1) return null;
            MemberFrame(p1, p2, m.Data.RotationDeg, out V3 x, out V3 y, out V3 z);
            var pr = new Prism { O = p1, Ex = x, Ey = y, Ez = z, Z0 = 0, Z1 = (p2 - p1).Len };
            foreach (var l in SectionGeometry.Loops(prof, m.Data.Justify))
            {
                var pts = l.IsCircle ? Circle(l.Center.X, l.Center.Y, l.Radius, 20) : l.Points;
                if (pts == null || pts.Count < 3) continue;
                if (l.Hole) pr.Holes.Add(pts); else pr.Outer.Add(pts);
            }
            return pr.Outer.Count > 0 ? pr : null;
        }

        // ------------------------------------------------------------------ projeção de um prisma

        class Viewer
        {
            public V3 T, R, U, Dir;
            public double X(V3 p) => (p - T).Dot(R);
            public double Y(V3 p) => (p - T).Dot(U);
            public double Dp(V3 p) => (p - T).Dot(Dir);
        }

        static Prim2D Poly(IEnumerable<double[]> pts, Fill2D fill, string layer, byte[] rgb, int kind = 0, bool hidden = false, bool outline = true)
        {
            var arr = new List<double>();
            foreach (var p in pts) { arr.Add(p[0]); arr.Add(p[1]); }
            return new Prim2D { Kind = kind, Pts = arr.ToArray(), Fill = fill, Layer = layer, Rgb = rgb, Hidden = hidden, Outline = outline };
        }

        /// <summary>Envoltória convexa (Andrew) de pontos 2D.</summary>
        public static List<double[]> Hull(List<double[]> pts)
        {
            var p = pts.OrderBy(a => a[0]).ThenBy(a => a[1]).ToList();
            if (p.Count < 3) return p;
            double Cr(double[] o, double[] a, double[] b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
            var lower = new List<double[]>();
            foreach (var q in p) { while (lower.Count >= 2 && Cr(lower[lower.Count - 2], lower[lower.Count - 1], q) <= 1e-9) lower.RemoveAt(lower.Count - 1); lower.Add(q); }
            var upper = new List<double[]>();
            for (int i = p.Count - 1; i >= 0; i--) { var q = p[i]; while (upper.Count >= 2 && Cr(upper[upper.Count - 2], upper[upper.Count - 1], q) <= 1e-9) upper.RemoveAt(upper.Count - 1); upper.Add(q); }
            lower.RemoveAt(lower.Count - 1); upper.RemoveAt(upper.Count - 1);
            lower.AddRange(upper);
            return lower;
        }

        /// <summary>Profundidade máxima da seção (rumo ao observador) na posição lateral s: interseção da reta com as arestas.</summary>
        static double Envelope(List<P2> poly, double dsx, double dsy, double wsx, double wsy, double s)
        {
            double best = double.NegativeInfinity;
            for (int i = 0; i < poly.Count; i++)
            {
                P2 a = poly[i], b = poly[(i + 1) % poly.Count];
                double sa = a.X * wsx + a.Y * wsy, sb = b.X * wsx + b.Y * wsy;
                double da = a.X * dsx + a.Y * dsy, db = b.X * dsx + b.Y * dsy;
                double lo = Math.Min(sa, sb), hi = Math.Max(sa, sb);
                if (s < lo - 1e-6 || s > hi + 1e-6) continue;
                if (Math.Abs(sb - sa) < 1e-9) best = Math.Max(best, Math.Max(da, db));
                else { double t = (s - sa) / (sb - sa); best = Math.Max(best, da + (db - da) * t); }
            }
            return best;
        }

        /// <summary>Projeta um prisma: preenchimento + contorno + arestas longitudinais visíveis/ocultas.</summary>
        static Elem Project(Prism pr, Viewer v, string layer, byte[] rgb, Fill2D sideFill, Fill2D endFill, bool hiddenLines)
        {
            var e = new Elem();
            double cosA = pr.Ez.Dot(v.Dir);
            var all = new List<V3>();
            foreach (var l in pr.Outer) foreach (var q in l) { all.Add(pr.W(q, pr.Z0)); all.Add(pr.W(q, pr.Z1)); }
            if (all.Count == 0) return null;
            e.DMin = all.Min(v.Dp); e.DMax = all.Max(v.Dp);
            e.Depth = (e.DMin + e.DMax) / 2;
            double[] P(V3 w) => new[] { v.X(w), v.Y(w) };

            if (Math.Abs(cosA) > 0.97)
            {
                // de topo (olhando ao longo do eixo): a seção verdadeira
                double zn = cosA > 0 ? pr.Z1 : pr.Z0;
                e.FaceOn = true;
                foreach (var l in pr.Outer) e.Prims.Add(Poly(l.Select(q => P(pr.W(q, zn))), endFill, layer, rgb));
                foreach (var l in pr.Holes) e.Prims.Add(Poly(l.Select(q => P(pr.W(q, zn))), Fill2D.None, layer, rgb));
                foreach (var h in pr.HoleCircles)
                {
                    var c = P(pr.W(new P2(h[0], h[1]), zn));
                    e.Prims.Add(new Prim2D { Kind = 2, Pts = c, R = h[2] / 2, Fill = Fill2D.None, Layer = layer, Rgb = rgb });
                }
                return e;
            }

            // silhueta = envoltória dos vértices projetados das duas pontas
            var pts = all.Select(P).ToList();
            var hull = Hull(pts);
            if (hull.Count >= 3) e.Prims.Add(Poly(hull, sideFill, layer, rgb));

            // arestas longitudinais: posição lateral na seção e visibilidade pela envoltória
            double dsx = v.Dir.Dot(pr.Ex), dsy = v.Dir.Dot(pr.Ey);
            double dl = Math.Sqrt(dsx * dsx + dsy * dsy);
            if (dl > 1e-6)
            {
                dsx /= dl; dsy /= dl;
                double wsx = -dsy, wsy = dsx;
                foreach (var l in pr.Outer)
                {
                    double smin = l.Min(q => q.X * wsx + q.Y * wsy), smax = l.Max(q => q.X * wsx + q.Y * wsy);
                    var done = new Dictionary<long, bool>();
                    foreach (var q in l.OrderByDescending(q0 => q0.X * dsx + q0.Y * dsy))   // visíveis primeiro
                    {
                        double s = q.X * wsx + q.Y * wsy;
                        if (s - smin < 0.3 || smax - s < 0.3) continue;              // é a silhueta (já contornada)
                        long key = (long)Math.Round(s * 2);
                        double env = Envelope(l, dsx, dsy, wsx, wsy, s);
                        bool vis = q.X * dsx + q.Y * dsy >= env - 0.05;
                        if (done.TryGetValue(key, out bool was) && (was || !vis)) continue;
                        if (!vis && !hiddenLines) continue;
                        done[key] = vis;
                        e.Prims.Add(Poly(new[] { P(pr.W(q, pr.Z0)), P(pr.W(q, pr.Z1)) }, Fill2D.None, layer, rgb, 1, !vis));
                    }
                }
                // furos da chapa vistos de lado: linhas de centro ocultas não ajudam; ignorados
            }
            // ponta mais próxima, quando a peça está inclinada em relação à vista (perspectiva/isométrica)
            if (Math.Abs(cosA) > 0.2)
            {
                double zn = cosA > 0 ? pr.Z1 : pr.Z0;
                foreach (var l in pr.Outer) e.Prims.Add(Poly(l.Select(q => P(pr.W(q, zn))), Fill2D.None, layer, rgb));
            }
            return e;
        }

        // ------------------------------------------------------------------ recorte na janela

        static List<double[]> ClipPoly(List<double[]> poly, double x0, double y0, double x1, double y1)
        {
            List<double[]> Clip(List<double[]> inp, Func<double[], bool> inside, Func<double[], double[], double[]> cut)
            {
                var o = new List<double[]>();
                for (int i = 0; i < inp.Count; i++)
                {
                    var a = inp[i]; var b = inp[(i + 1) % inp.Count];
                    bool ia = inside(a), ib = inside(b);
                    if (ia && ib) o.Add(b);
                    else if (ia && !ib) o.Add(cut(a, b));
                    else if (!ia && ib) { o.Add(cut(a, b)); o.Add(b); }
                }
                return o;
            }
            double[] Lx(double[] a, double[] b, double x) { double t = (x - a[0]) / (b[0] - a[0]); return new[] { x, a[1] + (b[1] - a[1]) * t }; }
            double[] Ly(double[] a, double[] b, double y) { double t = (y - a[1]) / (b[1] - a[1]); return new[] { a[0] + (b[0] - a[0]) * t, y }; }
            var r = poly;
            r = Clip(r, p => p[0] >= x0, (a, b) => Lx(a, b, x0)); if (r.Count < 3) return r;
            r = Clip(r, p => p[0] <= x1, (a, b) => Lx(a, b, x1)); if (r.Count < 3) return r;
            r = Clip(r, p => p[1] >= y0, (a, b) => Ly(a, b, y0)); if (r.Count < 3) return r;
            r = Clip(r, p => p[1] <= y1, (a, b) => Ly(a, b, y1));
            return r;
        }

        static bool ClipSeg(ref double ax, ref double ay, ref double bx, ref double by, double x0, double y0, double x1, double y1)
        {
            double t0 = 0, t1 = 1, dx = bx - ax, dy = by - ay;
            double[] p = { -dx, dx, -dy, dy }, q = { ax - x0, x1 - ax, ay - y0, y1 - ay };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12) { if (q[i] < 0) return false; continue; }
                double t = q[i] / p[i];
                if (p[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            double nax = ax + t0 * dx, nay = ay + t0 * dy, nbx = ax + t1 * dx, nby = ay + t1 * dy;
            ax = nax; ay = nay; bx = nbx; by = nby;
            return true;
        }

        static void ClipElem(Elem e, double w, double h)
        {
            if (w <= 0 || h <= 0) return;
            double x0 = -w / 2, x1 = w / 2, y0 = -h / 2, y1 = h / 2;
            var keep = new List<Prim2D>();
            foreach (var p in e.Prims)
            {
                if (p.Kind == 2) { if (p.Pts[0] >= x0 && p.Pts[0] <= x1 && p.Pts[1] >= y0 && p.Pts[1] <= y1) keep.Add(p); continue; }
                if (p.Kind == 1)
                {
                    for (int i = 0; i + 3 < p.Pts.Length; i += 2)
                    {
                        double ax = p.Pts[i], ay = p.Pts[i + 1], bx = p.Pts[i + 2], by = p.Pts[i + 3];
                        if (ClipSeg(ref ax, ref ay, ref bx, ref by, x0, y0, x1, y1))
                            keep.Add(new Prim2D { Kind = 1, Pts = new[] { ax, ay, bx, by }, Fill = Fill2D.None, Layer = p.Layer, Rgb = p.Rgb, Hidden = p.Hidden, Src = p.Src, Part = p.Part, Mem = p.Mem, FaceOn = p.FaceOn, Usin = p.Usin, Corte = p.Corte });
                    }
                    continue;
                }
                var poly = new List<double[]>();
                for (int i = 0; i + 1 < p.Pts.Length; i += 2) poly.Add(new[] { p.Pts[i], p.Pts[i + 1] });
                bool inside = poly.All(q => q[0] >= x0 && q[0] <= x1 && q[1] >= y0 && q[1] <= y1);
                if (!inside) poly = ClipPoly(poly, x0, y0, x1, y1);
                if (poly.Count < 3) continue;
                p.Pts = poly.SelectMany(q => q).ToArray();
                keep.Add(p);
            }
            e.Prims = keep;
        }

        // ------------------------------------------------------------------ vista inteira

        /// <summary>
        /// Desenha a vista: só peças aceitas pelos filtros (null = todas), cortadas pela profundidade da vista
        /// (se houver corte) e pela janela. Devolve as primitivas já na ordem do pintor (fundo → frente).
        /// </summary>
        public static List<Prim2D> Render(ModelSnapshot snap, SheetView sv, Func<MemberSnap, bool> mf = null, Func<PartSnap, bool> pf = null, bool hiddenLines = true)
        {
            sv.BasisOf(out V3 r, out V3 u);
            var v = new Viewer { T = sv.Target, R = r, U = u, Dir = sv.Dir.Unit };
            var frozen = new HashSet<string>(sv.Freeze ?? new List<string>());
            if (mf == null && sv.OnlyMembers != null) mf = m => sv.OnlyMembers.Contains(m.Handle);
            if (pf == null && sv.OnlyParts != null) pf = q => sv.OnlyParts.Contains(q.Handle);
            var elems = new List<Elem>();
            bool InDepth(Elem e) => !sv.Clip || !(e.DMax < sv.BackClip || e.DMin > sv.FrontClip);

            // elevações: contraventos/correntes que atravessam o plano da vista na diagonal não são desenhados
            // (apareciam como traços grossos em cima dos pilares); as chapas e esticadores deles saem junto
            var skipped = new HashSet<string>();
            foreach (var m in snap.Members) if (SheetPlanner.ObliqueToView(m, sv)) skipped.Add(m.Handle);

            foreach (var m in snap.Members)
            {
                if (mf != null && !mf(m)) continue;
                if (skipped.Contains(m.Handle)) continue;
                string ly = Roles.Layer(Roles.Of(m.Data));
                if (frozen.Contains(ly)) continue;
                var pr = MemberPrism(m, out Profile prof);
                if (pr == null) continue;
                var rgb = Roles.LayerColors.TryGetValue(ly, out var c) ? c : new byte[] { 70, 150, 180 };
                var e = Project(pr, v, ly, rgb, Fill2D.Tint, Fill2D.Section, hiddenLines);
                if (e == null || !InDepth(e)) continue;
                // recortes e entalhes (2.14): o contorno do recorte é desenhado sobre a peça, na vista em que a altura aparece
                if (!e.FaceOn && !string.IsNullOrEmpty(m.Data.Cuts))
                {
                    double dyj = m.Data.Justify == Justify.Topo ? -prof.D / 2.0 : m.Data.Justify == Justify.Base ? prof.D / 2.0 : 0, len = pr.Z1 - pr.Z0;
                    double[] Pv(double y, double z) { var w = pr.W(new P2(0, y), z); return new[] { v.X(w), v.Y(w) }; }
                    foreach (var ct in MemberCuts.Parse(m.Data.Cuts))
                    {
                        double borda = (ct.Side == 'C' ? prof.D / 2.0 : -prof.D / 2.0) + dyj, fundo = (ct.Side == 'C' ? prof.D / 2.0 - ct.Depth : -prof.D / 2.0 + ct.Depth) + dyj;
                        var a0 = Pv(borda, ct.X); var a1 = Pv(fundo, ct.X);
                        if (Math.Sqrt(Math.Pow(a0[0] - a1[0], 2) + Math.Pow(a0[1] - a1[1], 2)) < 0.25 * ct.Depth) continue;   // vista por cima: o recorte não aparece
                        var pts = new List<double[]>();
                        if (!ct.AtEnd1) pts.Add(a0);
                        pts.Add(a1); pts.Add(Pv(fundo, ct.X + ct.Len));
                        if (!ct.AtEnd2(len)) pts.Add(Pv(borda, ct.X + ct.Len));
                        { var pc = Poly(pts, Fill2D.None, ly, rgb, 1); pc.Usin = true; e.Prims.Add(pc); }
                    }
                }
                // cortes de ponta por plano (2.15): a linha do corte é desenhada sobre a peça (o retângulo que envolve a seção cortado pelo plano)
                if (!e.FaceOn && !string.IsNullOrEmpty(m.Data.EndCuts))
                {
                    double dyj = m.Data.Justify == Justify.Topo ? -prof.D / 2.0 : m.Data.Justify == Justify.Base ? prof.D / 2.0 : 0;
                    double hx = (prof.Shape == ShapeKind.TC || prof.Shape == ShapeKind.BR ? prof.D : prof.Bf) / 2.0;
                    foreach (var ec in EndCuts.Parse(m.Data.EndCuts).Where(c => c.Kind == 'P' && Math.Abs(c.Nz) > 1e-6))
                    {
                        var pts = new List<double[]>();
                        foreach (var cq in new[] { new[] { -hx, -prof.D / 2.0 + dyj }, new[] { hx, -prof.D / 2.0 + dyj }, new[] { hx, prof.D / 2.0 + dyj }, new[] { -hx, prof.D / 2.0 + dyj }, new[] { -hx, -prof.D / 2.0 + dyj } })
                        {
                            double zc = ec.Z - (ec.Nx * cq[0] + ec.Ny * cq[1]) / ec.Nz;
                            var w = pr.W(new P2(cq[0], cq[1]), zc);
                            pts.Add(new[] { v.X(w), v.Y(w) });
                        }
                        { var pc = Poly(pts, Fill2D.None, ly, rgb, 1); pc.Corte = true; e.Prims.Add(pc); }
                    }
                }
                foreach (var q in e.Prims) { q.Src = m.Handle; q.Mem = m; q.FaceOn = e.FaceOn; }
                elems.Add(e);
            }
            foreach (var ps in snap.Parts)
            {
                if (pf != null && !pf(ps)) continue;
                if (skipped.Count > 0)
                {
                    string h0 = (ps.Data.Hosts ?? "").Split(',')[0].Trim();
                    if (h0.Length > 0 && skipped.Contains(h0)) continue;
                }
                string ly = PartLayer(ps.Data);
                if (frozen.Contains(ly)) continue;
                var rgb = PartRgb(ps.Data);
                bool conc = ps.Data.Kind == PartKind.Bloco || ps.Data.Kind == PartKind.Graute;
                foreach (var pr in PartPrisms(ps))
                {
                    // chapa vista de frente = tom claro; de topo/cortada = hachura de aço; concreto sempre AR-CONC
                    var e = Project(pr, v, ly, rgb, conc ? Fill2D.Concrete : Fill2D.Tint, conc ? Fill2D.Concrete : Fill2D.Tint, false);
                    if (e == null || !InDepth(e)) continue;
                    if (ps.Data.Kind != PartKind.Chapa) e.Depth += 0.5;          // parafusos ficam por cima da chapa em que estão
                    foreach (var q in e.Prims) { q.Src = ps.Handle; q.Part = ps.Data; q.FaceOn = e.FaceOn; }
                    elems.Add(e);
                }
            }
            var result = new List<Prim2D>();
            int k = 0;
            foreach (var e in elems.OrderBy(x => x.Depth))
            {
                ClipElem(e, sv.ModelW, sv.ModelH);
                foreach (var p in e.Prims) { p.Elem = k; result.Add(p); }
                k++;
            }
            return result;
        }

        /// <summary>Tom claro (preenchimento) de uma cor da família: mistura com branco.</summary>
        public static byte[] Tint(byte[] c, double k = 0.62) =>
            new[] { (byte)(c[0] + (255 - c[0]) * k), (byte)(c[1] + (255 - c[1]) * k), (byte)(c[2] + (255 - c[2]) * k) };

        /// <summary>Tom escuro (contorno).</summary>
        public static byte[] Dark(byte[] c, double k = 0.35) =>
            new[] { (byte)(c[0] * (1 - k)), (byte)(c[1] * (1 - k)), (byte)(c[2] * (1 - k)) };

        /// <summary>Caixa (x0, y0, x1, y1) das primitivas.</summary>
        public static double[] Bounds(IEnumerable<Prim2D> prims)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var p in prims)
                for (int i = 0; i + 1 < p.Pts.Length; i += 2)
                {
                    double rr = p.Kind == 2 ? p.R : 0;
                    x0 = Math.Min(x0, p.Pts[i] - rr); x1 = Math.Max(x1, p.Pts[i] + rr);
                    y0 = Math.Min(y0, p.Pts[i + 1] - rr); y1 = Math.Max(y1, p.Pts[i + 1] + rr);
                }
            return x0 > x1 ? new double[] { -500, -500, 500, 500 } : new[] { x0, y0, x1, y1 };
        }
    }
}
