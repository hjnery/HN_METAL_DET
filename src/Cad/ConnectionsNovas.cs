using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Ligações da 2.2: emendas (talas, cantoneira, flange de tubo), consolo, tubo com chapa de ponta e inserto.</summary>
    public static partial class Connections
    {
        /// <summary>Sentido "para fora" da peça na ponta (1 = P1, 2 = P2).</summary>
        public static Vector3d OutDir(MemberGeo g, int end) => end == 1 ? -g.Z : g.Z;
        public static Point3d EndPt(MemberGeo g, int end) => end == 1 ? g.P1 : g.P2;
        /// <summary>Ponta (1 ou 2) mais próxima do ponto.</summary>
        public static int NearEnd(MemberGeo g, Point3d p) => p.DistanceTo(g.P1) <= p.DistanceTo(g.P2) ? 1 : 2;

        static void MoveEnd(Database db, Transaction tr, MemberGeo g, int end, Point3d e)
        {
            var br = (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite);
            if (end == 1) { MemberFactory.Rebuild(db, tr, br, g.Data, newP1: e); g.P1 = e; }
            else { MemberFactory.Rebuild(db, tr, br, g.Data, newP2: e); g.P2 = e; }
        }

        /// <summary>Plano de uma chapa: origem, X e Y (Y é invertido se preciso para Z sair no sentido pedido).</summary>
        sealed class Pl
        {
            public readonly Point3d O; public readonly Vector3d X, Y, Z;
            public Pl(Point3d o, Vector3d x, Vector3d y, Vector3d wantZ)
            {
                x = x.GetNormal(); y = (y - x * y.DotProduct(x)).GetNormal();
                if (x.CrossProduct(y).DotProduct(wantZ) < 0) y = -y;
                O = o; X = x; Y = y; Z = x.CrossProduct(y).GetNormal();
            }
            public P2 To(Point3d p) => new P2((p - O).DotProduct(X), (p - O).DotProduct(Y));
            public Matrix3d Frame => PartFactory.FrameOf(O, X, Y);
        }

        /// <summary>Cria a chapa a partir dos cantos e dos furos dados em 3D (projetados no plano). Espessura de z0 a z0 + t no Z do plano.</summary>
        static ObjectId PutPlate(Database db, Transaction tr, PartData pd, Pl pl, IEnumerable<Point3d> corners, double t,
                                 IEnumerable<Point3d> holes = null, double holeDia = 0, double z0 = 0)
        {
            var outline = corners.Select(pl.To).ToList();
            var hs = holes?.Select(h => Tuple.Create(pl.To(h), holeDia)).ToList();
            return PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, hs, z0), pl.Frame);
        }

        static double PolyArea(Pl pl, IList<Point3d> c)
        {
            double a = 0; var q = c.Select(pl.To).ToList();
            for (int i = 0; i < q.Count; i++) { var u = q[i]; var v = q[(i + 1) % q.Count]; a += u.X * v.Y - v.X * u.Y; }
            return Math.Abs(a) / 2;
        }

        static PartData PolyPart(string connId, string type, double t, Pl pl, IList<Point3d> c, int holes, double dia, string nome)
        {
            var q = c.Select(pl.To).ToList();
            double w = q.Max(v => v.X) - q.Min(v => v.X), h = q.Max(v => v.Y) - q.Min(v => v.Y);
            var pd = PlatePart(connId, type, t, w, h, 0);
            pd.AreaMm2 = PolyArea(pl, c) - HolesArea(holes, dia);
            pd.WeightKg = pd.AreaMm2 * t * Rho;
            if (!string.IsNullOrEmpty(nome)) pd.Spec = nome + " " + pd.Spec;
            return pd;
        }

        static List<Point3d> RectPts(Point3d c, Vector3d x, double x0, double x1, Vector3d y, double y0, double y1) =>
            new List<Point3d> { c + x * x0 + y * y0, c + x * x1 + y * y0, c + x * x1 + y * y1, c + x * x0 + y * y1 };

        /// <summary>Confere se duas peças estão alinhadas ponta com ponta e devolve a junta: ponto médio, direção de A para B e folga real.</summary>
        public static string Joint(MemberGeo a, int endA, MemberGeo b, out int endB, out Point3d j, out Vector3d u, out double gap)
        {
            Point3d ea = EndPt(a, endA);
            endB = NearEnd(b, ea);
            Point3d eb = EndPt(b, endB);
            u = OutDir(a, endA); j = ea + (eb - ea) * 0.5; gap = (eb - ea).DotProduct(u);
            if (a.Profile == null || b.Profile == null) return "peça sem perfil";
            if (a.Profile.Name != b.Profile.Name) return $"os perfis são diferentes ({a.Profile.Name} e {b.Profile.Name})";
            if (Math.Abs(a.Z.DotProduct(b.Z)) < 0.9995) return "as peças não estão alinhadas";
            Vector3d off = (eb - ea) - u * gap;
            if (off.Length > 3) return $"os eixos estão desencontrados em {off.Length:0} mm";
            if (gap < -1) return "as pontas se sobrepõem";
            if (gap > 60) return $"as pontas estão a {gap:0} mm uma da outra (máximo 60 mm)";
            if (OutDir(b, endB).DotProduct(u) > -0.99) return "as peças não estão ponta com ponta";
            return null;
        }

        static List<double> Stations(double gap, int n, double s, double e)
        {
            var l = new List<double>();
            for (int i = 0; i < Math.Max(1, n); i++) { double x = gap / 2 + e + i * s; l.Add(x); l.Add(-x); }
            return l;
        }

        // ================================================================ EMENDA COM TALAS (I/H e U)

        public static List<CheckItem> Splice(Database db, Transaction tr, MemberGeo a, int endA, MemberGeo b, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Splice;
            ConnectionDefs.PutHost(p, a.Profile);
            string err = Joint(a, endA, b, out int endB, out Point3d j, out Vector3d u, out double gap);
            p.Set("_folga", Math.Max(0, gap)); p.Set("_pontaA", endA); p.Set("_pontaB", endB);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (err != null) { checks.Insert(0, new CheckItem(CheckLevel.Erro, "Emenda não criada: " + err + ".")); return checks; }
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null || checks.Any(c => c.Level == CheckLevel.Erro && c.Text.StartsWith("Marque"))) return checks;
            bool isI = p["_forma"] != "U";
            bool isT = a.Profile != null && a.Profile.Shape == ShapeKind.T;   // T: uma mesa só (em cima) e alma abaixo dela
            double d = a.D, bf = a.Bf, tw = p.Num("_tw"), tf = p.Num("_tf"), e = p.Num("e");
            Point3d c = j + a.Y * a.YMid;                      // centro da seção na junta
            Vector3d X = a.X, Y = a.Y;
            bool first = true;
            void Add(PartData pd, Pl pl, List<Point3d> cs, double t, List<Point3d> hs)
            {
                if (first) { Main(pd, p, a.Handle + "," + b.Handle, checks); first = false; }
                PutPlate(db, tr, pd, pl, cs, t, hs, bolt.Hole);
            }

            if (p.Bool("mesas"))
            {
                double tm = p.Num("tm"); int nm = Math.Max(1, p.Int("nm", 2));
                double lm = ConnectionDefs.SpliceLen(Math.Max(0, gap), nm, p.Num("sm"), e);
                var xs = isI ? new[] { -p.Num("gm") / 2, p.Num("gm") / 2 } : new[] { tw / 2 };   // U: meio da parte livre da mesa (alma em x = -bf/2)
                var st = Stations(Math.Max(0, gap), nm, p.Num("sm"), e);
                foreach (int sg in isT ? new[] { 1 } : new[] { 1, -1 })
                {
                    Point3d face = c + Y * (sg * d / 2);
                    var pl = new Pl(face, u, X, Y * sg);
                    var hs = (from s in st from x in xs select face + u * s + X * x).ToList();
                    var pd = PlatePart(connId, T, tm, bf, lm, HolesArea(hs.Count, bolt.Hole));
                    pd.Spec = "Tala de mesa " + pd.Spec;
                    Add(pd, pl, RectPts(face, u, -lm / 2, lm / 2, X, -bf / 2, bf / 2), tm, hs);
                    foreach (var h in hs) AddBolt(db, tr, connId, T, bolt, tm + tf, h + Y * (sg * tm), -Y * sg, u);
                }
            }
            if (p.Bool("alma"))
            {
                double ta = p.Num("ta"), ha = p.Num("ha"), sv = p.Num("sv"); int nl = Math.Max(1, p.Int("nl", 2)), nc = Math.Max(1, p.Int("nc", 2));
                int lados = isI && !(p["lados"] ?? "").StartsWith("1") ? 2 : 1;
                double la = ConnectionDefs.SpliceLen(Math.Max(0, gap), nc, p.Num("sa"), e);
                var st = Stations(Math.Max(0, gap), nc, p.Num("sa"), e);
                var ys = Enumerable.Range(0, nl).Select(k => (k - (nl - 1) / 2.0) * sv - (isT ? tf / 2 : 0)).ToList();
                // faces da alma: I em x = ±tw/2; U com a alma em x = -bf/2 (lado plano para fora)
                double xPos = isI ? tw / 2 : -bf / 2 + tw, xNeg = isI ? -tw / 2 : -bf / 2;
                var sides = lados == 2 ? new[] { 1, -1 } : new[] { isI ? 1 : -1 };
                foreach (int sg in sides)
                {
                    Point3d face = c + X * (sg > 0 ? xPos : xNeg);
                    var pl = new Pl(face, u, Y, X * sg);
                    var hs = (from s in st from y in ys select face + u * s + Y * y).ToList();
                    var pd = PlatePart(connId, T, ta, ha, la, HolesArea(hs.Count, bolt.Hole));
                    pd.Spec = "Tala de alma " + pd.Spec;
                    Add(pd, pl, RectPts(face, u, -la / 2, la / 2, Y, -ha / 2 - (isT ? tf / 2 : 0), ha / 2 - (isT ? tf / 2 : 0)), ta, hs);
                }
                int s0 = sides[0];
                Point3d head = c + X * ((s0 > 0 ? xPos : xNeg) + s0 * ta);
                foreach (var s in st) foreach (var y in ys)
                    AddBolt(db, tr, connId, T, bolt, tw + ta * lados, head + u * s + Y * y, -X * s0, u);
            }
            return checks;
        }

        // ================================================================ EMENDA DE CANTONEIRA

        public static List<CheckItem> SpliceL(Database db, Transaction tr, MemberGeo a, int endA, MemberGeo b, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.SpliceL;
            ConnectionDefs.PutHost(p, a.Profile);
            string err = Joint(a, endA, b, out int endB, out Point3d j, out Vector3d u, out double gap);
            p.Set("_folga", Math.Max(0, gap)); p.Set("_pontaA", endA); p.Set("_pontaB", endB);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (err != null) { checks.Insert(0, new CheckItem(CheckLevel.Erro, "Emenda não criada: " + err + ".")); return checks; }
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null) return checks;
            double av = a.D, ah = a.Bf, tl = a.Profile.T, t = p.Num("t"), e = p.Num("e"); int n = Math.Max(1, p.Int("n", 2));
            double len = ConnectionDefs.SpliceLen(Math.Max(0, gap), n, p.Num("s"), e);
            var st = Stations(Math.Max(0, gap), n, p.Num("s"), e);
            Point3d c = j + a.Y * a.YMid;
            Vector3d X = a.X, Y = a.Y;
            // cantoneira no sistema da seção: aba vertical em x = -ah/2 (face interna em -ah/2 + tl), aba horizontal em y = -av/2 (face interna em -av/2 + tl)
            Point3d canto = c + X * (-ah / 2 + tl) + Y * (-av / 2 + tl);     // canto interno
            string var = p["var"] ?? "";
            bool cobre = var.StartsWith("Cantoneira"), uma = var.StartsWith("Chapa em uma");
            double wv = cobre ? av - tl : Math.Min(p.Num("w"), av - tl), wh = cobre ? ah - tl : Math.Min(p.Num("w"), ah - tl);
            bool first = true;
            // aba vertical: chapa encostada por dentro, do canto para cima
            {
                double y0 = cobre ? 0 : (av - tl - wv) / 2, yc = (av - tl) / 2;
                var pl = new Pl(canto, u, Y, X);
                var hs = st.Select(s => canto + u * s + Y * yc).ToList();
                var pd = PlatePart(connId, T, t, wv, len, HolesArea(hs.Count, bolt.Hole));
                pd.Spec = (cobre ? "Cobrejunta, aba " : "Tala de cantoneira ") + pd.Spec;
                Main(pd, p, a.Handle + "," + b.Handle, checks); first = false;
                PutPlate(db, tr, pd, pl, RectPts(canto, u, -len / 2, len / 2, Y, y0, y0 + wv), t, hs, bolt.Hole);
                foreach (var h in hs) AddBolt(db, tr, connId, T, bolt, t + tl, h + X * t, -X, u);
            }
            if (!uma)
            {
                double x0 = cobre ? t : (ah - tl - wh) / 2, xc = (ah - tl) / 2;   // na cobrejunta a segunda aba começa depois da espessura da primeira
                var pl = new Pl(canto, u, X, Y);
                var hs = st.Select(s => canto + u * s + X * xc).ToList();
                var pd = PlatePart(connId, T, t, cobre ? wh - t : wh, len, HolesArea(hs.Count, bolt.Hole));
                pd.Spec = (cobre ? "Cobrejunta, aba " : "Tala de cantoneira ") + pd.Spec;
                PutPlate(db, tr, pd, pl, RectPts(canto, u, -len / 2, len / 2, X, x0, cobre ? wh : x0 + wh), t, hs, bolt.Hole);
                foreach (var h in hs) AddBolt(db, tr, connId, T, bolt, t + tl, h + Y * t, -Y, u);
            }
            return checks;
        }

        // ================================================================ EMENDA DE TUBO COM FLANGES

        public static List<CheckItem> SpliceTube(Database db, Transaction tr, MemberGeo a, int endA, MemberGeo b, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.SpliceTube;
            ConnectionDefs.PutHost(p, a.Profile);
            bool tc = a.Profile != null && a.Profile.Shape == ShapeKind.TC;
            p["_forma"] = tc ? "TC" : "TR"; if (tc) p.Set("_bf", a.D);
            string err = Joint(a, endA, b, out int endB, out Point3d j, out Vector3d u, out double gap);
            p.Set("_pontaA", endA); p.Set("_pontaB", endB);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (err != null) { checks.Insert(0, new CheckItem(CheckLevel.Erro, "Emenda não criada: " + err + ".")); return checks; }
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null || checks.Any(c => c.Level == CheckLevel.Erro)) return checks;
            double t = p.Num("t"), aba = p.Num("a"), e = p.Num("e"), d = a.D, bf = tc ? a.D : a.Bf;
            // os dois flanges ocupam 2 t entre as pontas: ajusta as pontas na primeira vez
            if (p.Bool("encurtar") || Math.Abs(gap - 2 * t) > 0.5)
            {
                MoveEnd(db, tr, a, endA, j - u * t);
                MoveEnd(db, tr, b, endB, j + u * t);
            }
            p.Set("encurtar", false);
            Point3d c = j + a.Y * a.YMid;
            Vector3d X = a.X, Y = a.Y;
            var pts = ConnectionDefs.FlangeBolts(p).Select(q => c + X * q.X + Y * q.Y).ToList();
            double furo = p.Bool("fechado") ? 0 : Math.Max(0, Math.Min(d, bf) - 2 * a.Profile.T - 10);
            bool first = true;
            foreach (int sg in new[] { -1, 1 })
            {
                Point3d o = c + u * (sg < 0 ? -t : 0);
                var pl = new Pl(o, X, Y, u);
                List<Point3d> cs;
                if (tc)
                {
                    double rr = d / 2 + aba + e; cs = new List<Point3d>();
                    for (int k = 0; k < 36; k++) { double ang = 2 * Math.PI * k / 36; cs.Add(o + X * (rr * Math.Cos(ang)) + Y * (rr * Math.Sin(ang))); }
                }
                else cs = RectPts(o, X, -bf / 2 - aba - e, bf / 2 + aba + e, Y, -d / 2 - aba - e, d / 2 + aba + e);
                var pd = PolyPart(connId, T, t, pl, cs, pts.Count, bolt.Hole, "Flange");
                if (tc) pd.Spec = $"Flange CH {N(t)} Ø{N(d + 2 * (aba + e))}";
                if (furo > 0) { pd.AreaMm2 -= Math.PI * furo * furo / 4; pd.WeightKg = pd.AreaMm2 * t * Rho; }
                if (first) { Main(pd, p, a.Handle + "," + b.Handle, checks); first = false; }
                var outline = cs.Select(pl.To).ToList();
                var hs = pts.Select(h => Tuple.Create(pl.To(h), bolt.Hole)).ToList();
                if (furo > 0) hs.Add(Tuple.Create(pl.To(o), furo));
                PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, hs), pl.Frame);
            }
            foreach (var h in pts) AddBolt(db, tr, connId, T, bolt, 2 * t, h - u * t, u, X);

            string nerv = p["nerv"] ?? "";
            if (!nerv.StartsWith("Nenhuma"))
            {
                double tn = p.Num("tn"), hn = p.Num("hn"), bn = aba + e - 5;
                var dirs = new List<Tuple<Point3d, Vector3d>>();     // pé da nervura na face do tubo e direção para fora
                if (tc) for (int k = 0; k < Math.Max(3, p.Int("n", 4)); k++)
                {
                    double ang = 2 * Math.PI * k / Math.Max(3, p.Int("n", 4));      // entre os parafusos
                    Vector3d r = X * Math.Cos(ang) + Y * Math.Sin(ang);
                    dirs.Add(Tuple.Create(c + r * (d / 2), r));
                }
                else if (nerv.StartsWith("Nos cantos"))
                    foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                        dirs.Add(Tuple.Create(c + X * (sx * bf / 2) + Y * (sy * d / 2), (X * sx + Y * sy).GetNormal()));
                else
                {
                    dirs.Add(Tuple.Create(c + X * (bf / 2), X)); dirs.Add(Tuple.Create(c - X * (bf / 2), -X));
                    dirs.Add(Tuple.Create(c + Y * (d / 2), Y)); dirs.Add(Tuple.Create(c - Y * (d / 2), -Y));
                }
                foreach (int sg in new[] { -1, 1 })
                    foreach (var dr in dirs)
                    {
                        Vector3d ax = u * sg, r = dr.Item2;
                        Point3d pe = dr.Item1 + ax * t;                              // encosto no flange
                        var tri = new List<Point3d> { pe, pe + r * bn, pe + r * Math.Min(10, bn / 3) + ax * hn, pe + ax * hn };
                        var pl = new Pl(pe, r, ax, r.CrossProduct(ax));
                        var pd = PolyPart(connId, T, tn, pl, tri, 0, 0, "Nervura do flange");
                        PutPlate(db, tr, pd, pl, tri, tn, null, 0, -tn / 2);
                    }
            }
            return checks;
        }

        // ================================================================ CONSOLO

        /// <summary>Assento + nervuras + parafusos a partir do ponto S0 (face do apoio, na cota de baixo da viga).</summary>
        static PartData SeatParts(Database db, Transaction tr, string connId, string type, Point3d s0, Vector3d f, Vector3d up, ConnParams p, MemberGeo beam, bool main, string hosts, List<CheckItem> checks)
        {
            var bolt = Catalog.FindBolt(p["parafc"]);
            f = f.GetNormal(); up = (up - f * up.DotProduct(f)).GetNormal();
            Vector3d h = up.CrossProduct(f).GetNormal();
            double L = p.Num("L"), w = p.Num("w"), t = p.Num("t"), gp = p.Num("gp"), xp = p.Num("xp");
            var xs = p["np"] == "4" ? new[] { xp, xp + p.Num("sp") } : new[] { xp };
            var hs = bolt == null ? new List<Point3d>() : (from x in xs from y in new[] { -gp / 2, gp / 2 } select s0 + f * x + h * y).ToList();
            var pl = new Pl(s0, f, h, up);
            var seat = PlatePart(connId, type, t, w, L, HolesArea(hs.Count, bolt?.Hole ?? 0));
            seat.Spec = "Assento do consolo " + seat.Spec + (p.Bool("oblongo") && bolt != null ? $" (furos oblongos {N(bolt.Hole)} × {N(bolt.Hole + bolt.D)})" : "");
            if (main) Main(seat, p, hosts, checks);
            PutPlate(db, tr, seat, pl, RectPts(s0, f, 0, L, h, -w / 2, w / 2), t, hs, bolt?.Hole ?? 0, -t);
            double tfb = p.Num("_tf");
            if (bolt != null) foreach (var q in hs) AddBolt(db, tr, connId, type, bolt, t + tfb, q - up * t, up, f);

            double tn = p.Num("tn"), hn = p.Num("hn"), hp = Math.Min(p.Num("hp"), hn);
            var offs = p["nn"] == "2" ? new[] { -(w / 2 - tn / 2 - 5), w / 2 - tn / 2 - 5 } : new[] { 0.0 };
            foreach (double o in offs)
            {
                Point3d a = s0 + h * o - up * t;
                var tri = new List<Point3d> { a, a + f * (L - 10), a + f * (L - 10) - up * hp, a - up * hn };
                var pn = new Pl(a, f, -up, f.CrossProduct(-up));
                var pd = PolyPart(connId, type, tn, pn, tri, 0, 0, "Nervura do consolo");
                PutPlate(db, tr, pd, pn, tri, tn, null, 0, -tn / 2);
            }
            return seat;
        }

        public static List<CheckItem> Bracket(Database db, Transaction tr, MemberGeo beam, int end, MemberGeo col, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Bracket;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_ponta", end);
            List<CheckItem> Fail(string m) { var r = new List<CheckItem> { new CheckItem(CheckLevel.Erro, m) }; return r; }
            if (beam.Profile == null || col.Profile == null) return Fail("Peça sem perfil.");
            Vector3d o = OutDir(beam, end);
            Vector3d f = -(o - col.Z * o.DotProduct(col.Z));                 // do pilar para a viga, perpendicular ao pilar
            if (f.Length < 0.3) return Fail("Consolo não criado: a viga está quase paralela ao pilar.");
            f = f.GetNormal();
            Point3d E = EndPt(beam, end);
            Point3d cc = col.P1 + col.Z * col.Param(E) + col.Y * col.YMid;   // centro do pilar na altura da viga
            bool pelaAlma = col.Profile.Shape == ShapeKind.I && Math.Abs(f.DotProduct(col.X)) > 0.7;
            double half = pelaAlma ? col.Profile.Tw / 2
                        : col.Profile.Shape == ShapeKind.TC ? col.D / 2
                        : Math.Abs(f.DotProduct(col.X)) * col.Bf / 2 + Math.Abs(f.DotProduct(col.Y)) * col.D / 2;
            double face = pelaAlma ? col.D - 2 * col.Profile.Tf - 10
                        : col.Profile.Shape == ShapeKind.TC ? col.D * 0.6
                        : Math.Abs(f.DotProduct(col.Y)) > 0.7 ? col.Bf : col.D;
            p.Set("_face", face);
            // eixo da viga × plano da face
            Point3d pf = cc + f * half;
            double den = o.DotProduct(-f);
            if (den < 0.2) return Fail("Consolo não criado: a viga não chega de frente no pilar.");
            double s = (pf - E).DotProduct(-f) / den;                        // quanto falta (ou sobra) até a face, ao longo da viga
            Point3d hit = E + o * s;
            if (Math.Abs(s) > 400) return Fail($"Consolo não criado: a ponta da viga está a {Math.Abs(s):0} mm da face do pilar.");
            if (p.Bool("encurtar")) MoveEnd(db, tr, beam, end, hit - o * (p.Num("folga") / den));
            p.Set("encurtar", false);
            var checks = ConnectionDefs.Get(T).Check(p);
            Vector3d up = beam.Y.Z < -0.1 ? -beam.Y : beam.Y;
            Point3d s0 = hit + beam.Y * beam.YBottom;                         // face do pilar, na face de baixo da viga
            if (beam.Y.Z < -0.1) s0 = hit + beam.Y * beam.YTop;
            SeatParts(db, tr, connId, T, s0, f, up, p, beam, true, beam.Handle + "," + col.Handle, checks);
            return checks;
        }

        // ================================================================ TUBO COM CHAPA DE PONTA

        public static List<CheckItem> TubePlate(Database db, Transaction tr, MemberGeo tube, int end, MemberGeo sup, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.TubePlate;
            ConnectionDefs.PutHost(p, tube.Profile);
            List<CheckItem> Fail(string m) => new List<CheckItem> { new CheckItem(CheckLevel.Erro, m) };
            if (tube.Profile == null || sup.Profile == null) return Fail("Peça sem perfil.");
            bool tc = tube.Profile.Shape == ShapeKind.TC;
            if (!tc && tube.Profile.Shape != ShapeKind.TR) return Fail("Tubo com chapa é para tubo quadrado, retangular ou circular.");
            p["_forma"] = tc ? "TC" : "TR"; if (tc) p.Set("_bf", tube.D);
            p.Set("_ponta", end);
            Vector3d o = OutDir(tube, end);
            p.Set("_cos", Math.Abs(o.DotProduct(sup.Z)));
            Vector3d nrm = o.CrossProduct(sup.Z);
            if (nrm.Length < 0.2) return Fail("Tubo com chapa não criado: o tubo está paralelo ao apoio.");
            nrm = nrm.GetNormal();
            Vector3d t2 = nrm.CrossProduct(o).GetNormal();                    // no plano das chapas, perpendicular ao tubo
            Point3d E = EndPt(tube, end) + tube.Y * tube.YMid;                // centro do tubo na ponta
            // face do apoio voltada para o tubo, no plano das chapas
            Vector3d m = -(o - sup.Z * o.DotProduct(sup.Z)).GetNormal();      // do apoio para o tubo
            Point3d sc = sup.P1 + sup.Z * sup.Param(E) + sup.Y * sup.YMid;
            double hs = sup.Profile.Shape == ShapeKind.TC ? sup.D / 2 : Math.Abs(m.DotProduct(sup.X)) * sup.Bf / 2 + Math.Abs(m.DotProduct(sup.Y)) * sup.D / 2;
            if (sup.Profile.Shape == ShapeKind.I && Math.Abs(m.DotProduct(sup.X)) > 0.7) hs = sup.Profile.Tw / 2;
            double em = (E - sc).DotProduct(m), om = o.DotProduct(m);
            if (om > -0.2) return Fail("Tubo com chapa não criado: o tubo não aponta para o apoio.");
            double Lf = (em - hs) / -om;                                      // da ponta do tubo até a face, ao longo do tubo
            double larg = tc ? tube.D : Math.Abs(t2.DotProduct(tube.X)) * tube.Bf + Math.Abs(t2.DotProduct(tube.Y)) * tube.D;
            p.Set("_larg", larg);
            double outLen = ConnectionDefs.TubePlateOut(p);
            // tubo inclinado: o canto da chapa chega ao apoio antes do eixo; a distância pedida vale para o canto
            double canto = p.Num("wp") / 2 * Math.Abs(t2.DotProduct(m)) / -om;
            if (p.Bool("encurtar"))
            {
                double mover = Lf - (outLen + canto + p.Num("dist"));
                if (Math.Abs(mover) > 0.5) { MoveEnd(db, tr, tube, end, EndPt(tube, end) + o * mover); E += o * mover; Lf -= mover; }
            }
            p.Set("encurtar", false);
            var checks = ConnectionDefs.Get(T).Check(p);
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null) return checks;
            if (Lf < outLen + canto + 5) checks.Add(new CheckItem(CheckLevel.Atencao, "A ponta da chapa encosta no apoio: afaste o tubo ou reduza as colunas de parafusos."));

            bool amass = ConnectionDefs.IsTubeFlat(p);
            if (amass && !tc) return checks;                                  // a verificação já disse: só tubo redondo
            bool rasgo = (p["var"] ?? "").StartsWith("Chapa no rasgo");
            double tp = amass ? 2 * tube.Profile.T : p.Num("tp"), wp = p.Num("wp"), e = p.Num("e"), s = p.Num("s"), c = p.Num("c"), tg = p.Num("tg");
            int nl = Math.Max(1, p.Int("nl", 2)), nc = Math.Max(1, p.Int("nc", 2));
            double x0 = rasgo || amass ? 0 : tp;                              // com tampa, a chapa começa depois dela
            var holes = (from i in Enumerable.Range(0, nc) from k in Enumerable.Range(0, nl)
                         select E + o * (x0 + c + e + i * s) + t2 * ((k - (nl - 1) / 2.0) * s)).ToList();
            // chapa de ponta, centrada no eixo do tubo
            var pp = new Pl(E, o, t2, nrm);
            double ini = rasgo ? -p.Num("lr") : x0;
            var cp = RectPts(E, o, ini, outLen, t2, -wp / 2, wp / 2);
            var pd = PlatePart(connId, T, tp, wp, outLen - ini, HolesArea(holes.Count, bolt.Hole));
            if (amass)
            {
                // ponta amassada: é o próprio tubo achatado (parede dobrada), não uma chapa a mais. Entra na lista com o
                // peso do trecho de tubo que passa da ponta redonda; a transição é só desenho, por cima do tubo.
                double trans = Math.Max(0, p.Num("trans"));
                cp = new List<Point3d> { E - o * trans - t2 * (larg / 2), E - t2 * (wp / 2), E + o * outLen - t2 * (wp / 2), E + o * outLen + t2 * (wp / 2), E + t2 * (wp / 2), E - o * trans + t2 * (larg / 2) };
                pd.Spec = $"Ponta amassada do tubo {tube.Profile.Name}: {N(outLen)} mm achatados, largura {N(wp)}, {holes.Count} furo(s) Ø {N(bolt.Hole)}";
                pd.Group = "Ponta amassada (operação no tubo)";
                pd.Material = tube.Data.Material;
                pd.WeightKg = tube.Profile.KgM * outLen / 1000.0;
            }
            else pd.Spec = "Chapa de ponta do tubo " + pd.Spec + (rasgo ? $" (rasgo {N(tp + p.Num("folgar"))} × {N(p.Num("lr"))} no tubo)" : "");
            Main(pd, p, tube.Handle + "," + sup.Handle, checks);
            PutPlate(db, tr, pd, pp, cp, tp, holes, bolt.Hole, -tp / 2);
            if (!rasgo && !amass)
            {
                var pt = new Pl(E, tube.X, tube.Y, o);
                double bx = (tc ? tube.D : tube.Bf) / 2 + 10, by = tube.D / 2 + 10;
                var cap = PlatePart(connId, T, tp, 2 * bx, 2 * by, 0);
                cap.Spec = "Tampa do tubo " + cap.Spec;
                PutPlate(db, tr, cap, pt, RectPts(E, tube.X, -bx, bx, tube.Y, -by, by), tp);
            }
            // gusset: sobreposta à chapa de ponta, da zona dos parafusos até a face do apoio
            double sgn = t2.DotProduct(sup.Z) >= 0 ? 1 : -1;
            Point3d pface = E + o * Lf;                                       // onde o eixo do tubo encontra a face
            double wg = Math.Max(p.Num("wg"), wp);
            Point3d g0 = E + nrm * (tp / 2);
            Vector3d dn = nrm * (tp / 2);
            var gp = new List<Point3d>
            {
                E + o * (x0 + c) + t2 * (wp / 2) + dn, E + o * outLen + t2 * (wp / 2) + dn,
                pface + sup.Z * (sgn * wg / 2) + dn, pface - sup.Z * (sgn * wg / 2) + dn,
                E + o * outLen - t2 * (wp / 2) + dn, E + o * (x0 + c) - t2 * (wp / 2) + dn
            };
            var pg = new Pl(g0, o, t2, nrm);
            // envoltória: com o tubo inclinado os seis pontos podem formar um contorno cruzado, que o ZWCAD recusa
            gp = Hull(gp.Select(pg.To).ToList()).Select(v => g0 + o * v.X + t2 * v.Y).ToList();
            var gd = PolyPart(connId, T, tg, pg, gp, holes.Count, bolt.Hole, "Gusset do tubo");
            PutPlate(db, tr, gd, pg, gp, tg, holes.Select(q => q + dn), bolt.Hole);
            foreach (var q in holes) AddBolt(db, tr, connId, T, bolt, tp + tg, q + nrm * (tp / 2 + tg), -nrm, o);
            return checks;
        }

        // ================================================================ INSERTO EM CONCRETO

        public static List<CheckItem> Insert(Database db, Transaction tr, MemberGeo beam, int end, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Insert;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_ponta", end);
            if (beam.Profile == null) return new List<CheckItem> { new CheckItem(CheckLevel.Erro, "Peça sem perfil.") };
            Vector3d o = OutDir(beam, end);                                   // da viga para o concreto
            Point3d E0 = EndPt(beam, end);                                    // face do concreto = ponta da viga antes do recuo
            if (p.Bool("encurtar")) MoveEnd(db, tr, beam, end, E0 - o * p.Num("folga"));
            else E0 = E0 + o * p.Num("folga");
            p.Set("encurtar", false);
            var checks = ConnectionDefs.Get(T).Check(p);
            Vector3d X = beam.X, Y = beam.Y.Z < -0.1 ? -beam.Y : beam.Y;
            Point3d cv = E0 + beam.Y * beam.YMid;                             // centro da viga na face do concreto
            double hi = p.Num("hi"), wi = p.Num("wi"), ti = p.Num("ti"), dy = p.Num("dy");
            Point3d ci = cv - Y * dy;
            var pl = new Pl(ci, X, Y, o);
            var ins = PlatePart(connId, T, ti, wi, hi, 0);
            ins.Spec = "Inserto " + ins.Spec;
            Main(ins, p, beam.Handle, checks);
            PutPlate(db, tr, ins, pl, RectPts(ci, X, -wi / 2, wi / 2, Y, -hi / 2, hi / 2), ti);

            // barras de ancoragem atrás da chapa
            double da = p.Num("da"), la = p.Num("la"), lg = p.Num("lg"), eb = p.Num("eb");
            int nx = Math.Max(1, p.Int("nx", 2)), ny = Math.Max(1, p.Int("ny", 2));
            string anc = p["anc"] ?? "";
            bool gancho = anc.StartsWith("Barra com gancho"), pino = anc.StartsWith("Pino");
            if (da > 0 && la > 0)
                for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++)
                {
                    double x = nx > 1 ? -wi / 2 + eb + i * (wi - 2 * eb) / (nx - 1) : 0;
                    double y = ny > 1 ? -hi / 2 + eb + k * (hi - 2 * eb) / (ny - 1) : 0;
                    Point3d b0 = ci + X * x + Y * y + o * ti;
                    var s = PartFactory.CylinderBetween(da / 2, Point3d.Origin, new Point3d(0, 0, la));
                    if (gancho && lg > 0) PartFactory.Unite(s, PartFactory.CylinderBetween(da / 2, new Point3d(0, 0, la - da / 2), new Point3d(lg, 0, la - da / 2)));
                    if (pino) PartFactory.Unite(s, PartFactory.CylinderBetween(da * 0.8, new Point3d(0, 0, la - Math.Max(8, da / 2)), new Point3d(0, 0, la)));
                    string spec = pino ? $"Pino com cabeça Ø{N(da)} × {N(la)}" : gancho ? $"Barra Ø{N(da)} × {N(la)} + gancho {N(lg)}" : $"Barra Ø{N(da)} × {N(la)}";
                    var ap = Part(PartKind.Chumbador, connId, T, spec, spec, pino ? "ASTM A108" : "CA-50");
                    ap.Length = la + (gancho ? lg : 0);
                    ap.WeightKg = Math.PI * da * da / 4 * ap.Length * Rho;
                    // gancho para baixo (para cima na fiada de cima, para não sair da peça)
                    Vector3d gx = k == ny - 1 && ny > 1 ? Y : -Y;
                    var fr = Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis, b0, gx, o.CrossProduct(gx).GetNormal(), o);
                    PartFactory.Create(db, tr, ap, s, fr);
                }

            if ((p["apoio"] ?? "").StartsWith("Consolo"))
            {
                Point3d s0 = E0 + beam.Y * (beam.Y.Z < -0.1 ? beam.YTop : beam.YBottom);
                SeatParts(db, tr, connId, T, s0, -o, Y, p, beam, false, null, checks);
                return checks;
            }
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null) return checks;
            double ts = p.Num("ts"), ws = p.Num("ws"), hsx = p.Num("hs"), e = p.Num("e"), sv = p.Num("sv"); int nl = Math.Max(1, p.Int("nl", 2));
            bool isI = beam.Profile.Shape == ShapeKind.I;
            double tw = p.Num("_tw");
            double xf = isI ? tw / 2 : -beam.Bf / 2 + (beam.Profile.Shape == ShapeKind.TR ? 0 : tw);   // face da alma onde a chapa encosta
            if (beam.Profile.Shape == ShapeKind.TR) xf = beam.Bf / 2;
            Point3d a0 = cv + X * xf;
            var ps = new Pl(a0, -o, Y, X);
            var hs2 = Enumerable.Range(0, nl).Select(k => a0 - o * (ws - e) + Y * ((k - (nl - 1) / 2.0) * sv)).ToList();
            var sd = PlatePart(connId, T, ts, ws, hsx, HolesArea(hs2.Count, bolt.Hole));
            sd.Spec = "Chapa simples " + sd.Spec;
            PutPlate(db, tr, sd, ps, RectPts(a0, -o, 0, ws, Y, -hsx / 2, hsx / 2), ts, hs2, bolt.Hole);
            foreach (var q in hs2) AddBolt(db, tr, connId, T, bolt, ts + tw, q + X * ts, -X, Y);
            return checks;
        }
        // ================================================================ ESCOLHA, DIVISÃO E REFAZER

        /// <summary>Tipo de emenda que serve para o perfil (null = o programa não tem emenda para essa forma).</summary>
        public static string SpliceTypeFor(Profile p)
        {
            if (p == null) return null;
            switch (p.Shape)
            {
                case ShapeKind.I: case ShapeKind.U: case ShapeKind.T: return ConnectionDefs.Splice;
                case ShapeKind.L: return ConnectionDefs.SpliceL;
                case ShapeKind.TR: case ShapeKind.TC: return ConnectionDefs.SpliceTube;
                default: return null;
            }
        }

        public static ConnParams SpliceDefaults(Profile p)
        {
            switch (SpliceTypeFor(p))
            {
                case ConnectionDefs.Splice: return ConnectionDefs.DefaultsSplice(p);
                case ConnectionDefs.SpliceL: return ConnectionDefs.DefaultsSpliceL(p);
                case ConnectionDefs.SpliceTube: return ConnectionDefs.DefaultsSpliceTube(p);
                default: return null;
            }
        }

        public static List<CheckItem> SpliceAny(Database db, Transaction tr, string type, MemberGeo a, int endA, MemberGeo b, ConnParams p, string connId)
        {
            switch (type)
            {
                case ConnectionDefs.Splice: return Splice(db, tr, a, endA, b, p, connId);
                case ConnectionDefs.SpliceL: return SpliceL(db, tr, a, endA, b, p, connId);
                case ConnectionDefs.SpliceTube: return SpliceTube(db, tr, a, endA, b, p, connId);
                default: return new List<CheckItem> { new CheckItem(CheckLevel.Erro, "Não há emenda para este perfil.") };
            }
        }

        /// <summary>
        /// Corta a peça em duas no ponto indicado (projetado no eixo), deixando a folga entre as pontas. A primeira metade
        /// continua sendo a peça original; a segunda é uma peça nova com os mesmos dados. Devolve a peça nova
        /// (ObjectId.Null quando o ponto fica a menos de 100 mm de uma das pontas).
        /// </summary>
        public static ObjectId SplitMember(Database db, Transaction tr, MemberGeo g, Point3d at, double gap)
        {
            double L = g.Length, z = (at - g.P1).DotProduct(g.Z);
            if (z < 100 + gap / 2 || z > L - 100 - gap / 2) return ObjectId.Null;
            Point3d fim = g.P2, c1 = g.P1 + g.Z * (z - gap / 2), c2 = g.P1 + g.Z * (z + gap / 2);
            var nova = g.Data.CloneWithNewId();
            if (!string.IsNullOrEmpty(g.Data.Holes))   // os furos avulsos ficam na parte em que caem
            {
                var hs = MemberHoles.Parse(g.Data.Holes);
                g.Data.Holes = MemberHoles.Serialize(hs.Where(h => h.X + h.D / 2 <= z - gap / 2));
                nova.Holes = MemberHoles.Serialize(hs.Where(h => h.X - h.D / 2 >= z + gap / 2).Select(h => new MemberHole { Face = h.Face, X = h.X - (z + gap / 2), Y = h.Y, D = h.D, L = h.L, T = h.T }));
            }
            if (!string.IsNullOrEmpty(g.Data.Cuts))    // os recortes ficam na parte em que caem; o que atravessa o corte é aparado
            {
                string todos = g.Data.Cuts;
                g.Data.Cuts = MemberCuts.Clip(todos, 0, z - gap / 2);
                nova.Cuts = MemberCuts.Clip(todos, z + gap / 2, g.Length);
            }
            if (!string.IsNullOrEmpty(g.Data.EndCuts))  // corte de ponta: o da ponta 1 fica na peça original, o da ponta 2 vai para a nova
            {
                var ecs = EndCuts.Parse(g.Data.EndCuts);
                g.Data.EndCuts = EndCuts.Serialize(ecs.Where(c => c.End == 1));
                nova.EndCuts = EndCuts.Serialize(EndCuts.Shift(ecs.Where(c => c.End == 2), -(z + gap / 2)));
            }
            MoveEnd(db, tr, g, 2, c1);
            return MemberFactory.Create(db, tr, nova, c2, fim);
        }

        /// <summary>Refaz (na edição) uma ligação da 2.2. Devolve null quando o tipo não é dela ou falta peça hospedeira.</summary>
        public static List<CheckItem> RebuildNew(Database db, Transaction tr, string type, string oldId, MemberGeo g0, MemberGeo g1, ConnParams p, string newId, MemberGeo g2 = null)
        {
            switch (type)
            {
                case ConnectionDefs.Splice: case ConnectionDefs.SpliceL: case ConnectionDefs.SpliceTube:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return SpliceAny(db, tr, type, g0, p.Int("_pontaA", 2), g1, p, newId);
                case ConnectionDefs.Bracket:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return Bracket(db, tr, g0, p.Int("_ponta", 1), g1, p, newId);
                case ConnectionDefs.TubePlate:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return TubePlate(db, tr, g0, p.Int("_ponta", 1), g1, p, newId);
                case ConnectionDefs.Insert:
                    Erase(db, tr, oldId);
                    return Insert(db, tr, g0, p.Int("_ponta", 1), p, newId);
                case ConnectionDefs.Studs:
                    Erase(db, tr, oldId);
                    return Studs(db, tr, g0, p, newId);
                case ConnectionDefs.XPlate:
                    if (g1 == null || g2 == null) return null;
                    Erase(db, tr, oldId);
                    return XPlate(db, tr, g0, g1, g2, p, newId);
                case ConnectionDefs.FlangePlates:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return FlangePlates(db, tr, g0, p.Int("_ponta", 1), g1, p, newId);
                default: return Rebuild211(db, tr, type, oldId, g0, g1, p, newId);
            }
        }
    }
}
