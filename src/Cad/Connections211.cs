using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Ligações da 2.11: consolo em toco de perfil, viga apoiada em concreto, flange avulso e travejamento.</summary>
    public static partial class Connections
    {
        static List<CheckItem> Falha(string m) => new List<CheckItem> { new CheckItem(CheckLevel.Erro, m) };

        /// <summary>Meia medida da seção na direção dada (perpendicular ao eixo da peça).</summary>
        static double MeiaSecao(MemberGeo g, Vector3d dir) =>
            g.Profile != null && g.Profile.Shape == ShapeKind.TC ? g.D / 2 : Math.Abs(dir.DotProduct(g.X)) * g.Bf / 2 + Math.Abs(dir.DotProduct(g.Y)) * g.D / 2;

        /// <summary>Par de enrijecedores entre as mesas de um perfil I: plano perpendicular ao eixo, um de cada lado da alma.</summary>
        static void ParEnrijecedor(Database db, Transaction tr, string connId, string type, Point3d centro, Vector3d eixo, Vector3d larg, Vector3d alt, Profile pr, double t, string nome)
        {
            double hy = pr.D / 2 - pr.Tf, x0 = pr.Tw / 2, x1 = pr.Bf / 2;
            if (hy <= 5 || x1 - x0 <= 5) return;
            foreach (int sg in new[] { -1, 1 })
            {
                var pl = new Pl(centro, larg * sg, alt, eixo);
                var cs = RectPts(centro, larg * sg, x0, x1, alt, -hy, hy);
                var pd = PolyPart(connId, type, t, pl, cs, 0, 0, nome);
                PutPlate(db, tr, pd, pl, cs, t, null, 0, -t / 2);
            }
        }

        // ================================================================ CONSOLO EM TOCO DE PERFIL

        public static List<CheckItem> StubBracket(Database db, Transaction tr, MemberGeo beam, int end, MemberGeo col, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.StubBracket;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_ponta", end);
            if (beam.Profile == null || col.Profile == null) return Falha("Peça sem perfil.");
            if (beam.Profile.Shape != ShapeKind.I) return Falha("Consolo em toco é para viga I/H.");
            Vector3d o = OutDir(beam, end);
            Vector3d f = -(o - col.Z * o.DotProduct(col.Z));                 // do pilar para a viga, perpendicular ao pilar
            if (f.Length < 0.3) return Falha("Consolo não criado: a viga está quase paralela ao pilar.");
            f = f.GetNormal();
            Point3d E = EndPt(beam, end);
            Point3d cc = col.P1 + col.Z * col.Param(E) + col.Y * col.YMid;   // centro do pilar na altura da viga
            bool pelaAlma = col.Profile.Shape == ShapeKind.I && Math.Abs(f.DotProduct(col.X)) > 0.7;
            double half = pelaAlma ? col.Profile.Tw / 2 : MeiaSecao(col, f);
            double face = pelaAlma ? col.D - 2 * col.Profile.Tf - 10
                        : col.Profile.Shape == ShapeKind.TC ? col.D * 0.6
                        : Math.Abs(f.DotProduct(col.Y)) > 0.7 ? col.Bf : col.D;
            p.Set("_face", face);
            Point3d pf = cc + f * half;
            double den = o.DotProduct(-f);
            if (den < 0.2) return Falha("Consolo não criado: a viga não chega de frente no pilar.");
            double s = (pf - E).DotProduct(-f) / den;
            Point3d hit = E + o * s;
            if (Math.Abs(s) > 400) return Falha($"Consolo não criado: a ponta da viga está a {Math.Abs(s):0} mm da face do pilar.");
            if (p.Bool("encurtar")) MoveEnd(db, tr, beam, end, hit - o * (p.Num("folga") / den));
            p.Set("encurtar", false);
            var checks = ConnectionDefs.Get(T).Check(p);
            var toco = Catalog.Find(p["perfilToco"]);
            var bolt = Catalog.FindBolt(p["parafc"]);
            if (toco == null || toco.Shape != ShapeKind.I || bolt == null) return checks;

            Vector3d up = beam.Y.Z < -0.1 ? -beam.Y : beam.Y;
            Point3d s0 = hit + beam.Y * (beam.Y.Z < -0.1 ? beam.YTop : beam.YBottom);   // face do pilar, na face de baixo da viga
            up = (up - f * up.DotProduct(f)).GetNormal();
            Vector3d h = up.CrossProduct(f).GetNormal();
            double L = p.Num("L"), gp = p.Num("gp"), xp = p.Num("xp");
            var xs = p["np"] == "4" ? new[] { xp, xp + p.Num("sp") } : new[] { xp };
            var furos = (from x in xs from y in new[] { -gp / 2, gp / 2 } select new P2(x, y)).ToList();

            // toco: mesa de cima (com os furos) + alma + mesa de baixo, no sistema X = para fora do pilar, Y = largura, Z = cima
            var sol = PartFactory.Plate(PartFactory.Rect(0, -toco.Bf / 2, L, toco.Bf / 2), toco.Tf, furos.Select(q => Tuple.Create(q, bolt.Hole)).ToList(), -toco.Tf);
            PartFactory.Unite(sol, PartFactory.Box(0, -toco.Tw / 2, -toco.D + toco.Tf, L, toco.Tw, toco.D - 2 * toco.Tf));
            PartFactory.Unite(sol, PartFactory.Box(0, -toco.Bf / 2, -toco.D, L, toco.Bf, toco.Tf));
            var pd = Part(PartKind.Chapa, connId, T, $"Toco de consolo {toco.Name} x {N(L)} ({furos.Count} furos Ø {N(bolt.Hole)} na mesa)", "Toco " + toco.Name, beam.Data?.Material ?? PlateMat);
            if (string.IsNullOrEmpty(pd.Material)) pd.Material = PlateMat;
            pd.Thickness = toco.Tw; pd.AreaMm2 = L * toco.D; pd.WeightKg = toco.KgM * L / 1000.0;
            Main(pd, p, beam.Handle + "," + col.Handle, checks);
            PartFactory.Create(db, tr, pd, sol, PartFactory.FrameOf(s0, f, h));

            double tfb = p.Num("_tf");
            foreach (var q in furos) AddBolt(db, tr, connId, T, bolt, toco.Tf + tfb, s0 + f * q.X + h * q.Y - up * toco.Tf, up, f);

            if (p.Bool("enrToco"))
            {
                // entre o último parafuso e a ponta, para não bater nas porcas
                double ult = xs[xs.Length - 1], te = p.Num("te");
                double xe = Math.Max((ult + L) / 2, Math.Min(L - te / 2, ult + bolt.D + 10 + te / 2));
                xe = Math.Min(xe, L - te / 2);
                ParEnrijecedor(db, tr, connId, T, s0 + f * xe - up * (toco.D / 2), f, h, up, toco, te, "Enrijecedor do toco");
            }
            if (p.Bool("enrPilar"))
            {
                if (col.Profile.Shape != ShapeKind.I || pelaAlma)
                    checks.Add(new CheckItem(CheckLevel.Atencao, "Enrijecedores no pilar não criados: só quando o toco chega na mesa de um pilar I/H."));
                else
                    foreach (double z in new[] { -toco.Tf / 2, -toco.D + toco.Tf / 2 })
                    {
                        Point3d nivel = col.P1 + col.Z * col.Param(s0 + up * z) + col.Y * col.YMid;
                        ParEnrijecedor(db, tr, connId, T, nivel, col.Z, col.X, col.Y, col.Profile, p.Num("tep"), "Enrijecedor do pilar");
                    }
            }
            return checks;
        }

        // ================================================================ VIGA APOIADA EM CONCRETO

        public static List<CheckItem> BeamOnConcrete(Database db, Transaction tr, MemberGeo beam, int end, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.BeamOnConcrete;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_ponta", end);
            if (beam.Profile == null) return Falha("Peça sem perfil.");
            if (beam.Profile.Shape != ShapeKind.I) return Falha("Viga apoiada em concreto é para viga I/H.");
            Vector3d o = OutDir(beam, end);
            if (Math.Abs(o.Z) > 0.5) return Falha("Viga apoiada em concreto não criada: a peça está muito inclinada para apoiar por baixo.");
            var checks = ConnectionDefs.Get(T).Check(p);
            var a = Catalog.FindAnchor(p["chumb"]);
            if (a == null) return checks;
            bool virada = beam.Y.Z < -0.1;
            Vector3d up = virada ? -beam.Y : beam.Y;
            Vector3d h = up.CrossProduct(o).GetNormal();
            double Lc = p.Num("Lc"), w = p.Num("w"), t = p.Num("t"), g = Math.Max(0, p.Num("graute")), gab = p.Num("gab");
            double tf = beam.Profile.Tf, furo = a.D + 1.5;
            Point3d eb = EndPt(beam, end) + beam.Y * (virada ? beam.YTop : beam.YBottom);   // ponta da viga, face de baixo
            Point3d c = eb + o * (p.Num("recuo") - Lc / 2);                                 // centro da chapa, na face de cima
            var xs = p["n"] == "4" ? new[] { -p.Num("sp") / 2, p.Num("sp") / 2 } : new[] { 0.0 };
            var pos = (from x in xs from y in new[] { -gab / 2, gab / 2 } select Tuple.Create(x, y)).ToList();

            var pl = new Pl(c, o, h, up);
            var cs = RectPts(c, o, -Lc / 2, Lc / 2, h, -w / 2, w / 2);
            var hs = pos.Select(q => c + o * q.Item1 + h * q.Item2).ToList();
            var pd = PlatePart(connId, T, t, w, Lc, HolesArea(hs.Count, furo));
            bool desl = (p["apoio"] ?? "").StartsWith("Desl");
            pd.Spec = "Chapa de apoio " + pd.Spec + (desl ? $" (apoio deslizante: furos oblongos {N(furo)} × {N(furo + a.D)} na mesa da viga)" : "");
            Main(pd, p, beam.Handle, checks);
            PutPlate(db, tr, pd, pl, cs, t, hs, furo, -t);

            // chumbadores: atravessam a mesa de baixo da viga, a chapa e o graute (mesma montagem da placa de base)
            double comp = p.Num("comp"), proj = a.WasherT + a.D + 25;
            string tipo = ConnectionDefs.AnchorKind(p["tipo"]);
            foreach (var q in pos)
            {
                Point3d top = c + o * q.Item1 + h * q.Item2 + up * tf;      // face de cima da mesa
                Vector3d dentro = -h * Math.Sign(q.Item2);                  // gancho virado para a alma
                var s = AnchorSolid(a, comp, proj, tipo, true);
                var fr = Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis, top, dentro, up.CrossProduct(dentro).GetNormal(), up);
                var ap = Part(PartKind.Chumbador, connId, T, AnchorName(tipo, a, comp), AnchorName(tipo, a, comp), "ASTM F1554 Gr.36");
                ap.Length = comp;
                ap.WeightKg = Math.PI * a.D * a.D / 4 * (comp + (tipo == "Reto" ? 0 : 4 * a.D)) * Rho;
                PartFactory.Create(db, tr, ap, s, fr);
            }

            var frame = PartFactory.FrameOf(c - up * t, o, h);              // z = 0 na face de baixo da chapa
            if (frame.CoordinateSystem3d.Zaxis.DotProduct(up) < 0) frame = PartFactory.FrameOf(c - up * t, o, -h);
            if (g > 0)
            {
                double gb = Lc + 100, gl = w + 100;
                var gp = Part(PartKind.Graute, connId, T, $"Graute e = {N(g)} mm", "Graute", "Graute");
                gp.VolumeM3 = gb * gl * g * 1e-9;
                PartFactory.Create(db, tr, gp, PartFactory.Box(-gb / 2, -gl / 2, -g, gb, gl, g), frame);
            }
            if (p.Bool("bloco"))
            {
                // só representação, para compatibilizar: largura pelos chumbadores + a borda informada
                double bL = Lc + 200, bB = gab + 2 * Math.Max(p.Num("bordaConc"), 50), bH = Math.Max(300, comp);
                var bp = Part(PartKind.Bloco, connId, T, $"Concreto de apoio {N(bL)} x {N(bB)} x {N(bH)} (representação)", "Concreto de apoio", "Concreto");
                bp.VolumeM3 = bL * bB * bH * 1e-9;
                PartFactory.Create(db, tr, bp, PartFactory.Box(-bL / 2, -bB / 2, -g - bH, bL, bB, bH), frame);
            }
            if (p.Bool("enr"))
                ParEnrijecedor(db, tr, connId, T, c + up * (beam.D / 2), o, h, up, beam.Profile, p.Num("te"), "Enrijecedor de apoio");
            return checks;
        }

        // ================================================================ FLANGE AVULSO

        public static List<CheckItem> Flange(Database db, Transaction tr, MemberGeo g, int end, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Flange;
            ConnectionDefs.PutHost(p, g.Profile);
            p.Set("_ponta", end);
            if (g.Profile == null) return Falha("Peça sem perfil.");
            bool tc = g.Profile.Shape == ShapeKind.TC;
            p["_forma"] = ConnectionDefs.Forma(g.Profile);
            p.Set("_larg", tc ? g.D : g.Bf);
            var checks = ConnectionDefs.Get(T).Check(p);
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null || checks.Any(k => k.Level == CheckLevel.Erro && k.Text.StartsWith("Peça sem"))) return checks;
            double t = p.Num("t");
            bool vaz = tc && (p["abertura"] ?? "").StartsWith("Vaz");
            Vector3d o = OutDir(g, end);
            // a face de fora do flange fica sempre na ponta original: a peça recua a espessura (cego) ou atravessa (vazado)
            double rec = p.Num("_rec"), quer = vaz ? 0 : t;
            if (Math.Abs(rec - quer) > 0.01) MoveEnd(db, tr, g, end, EndPt(g, end) + o * (rec - quer));
            p.Set("_rec", quer); p.Set("encurtar", false);
            Point3d c = EndPt(g, end) + g.Y * g.YMid + o * (quer - t);        // centro, na face de trás do flange
            bool red = (p["forma"] ?? "").StartsWith("Red");
            var hs2 = ConnectionDefs.FlangeHoles(p);
            double folgaTubo = 3;
            bool first = true;
            foreach (int k in p.Bool("par") ? new[] { 0, 1 } : new[] { 0 })
            {
                Point3d oc = c + o * (k * t);
                var pl = new Pl(oc, g.X, g.Y, o);
                List<Point3d> cs;
                if (red)
                {
                    double rr = p.Num("de") / 2; cs = new List<Point3d>();
                    for (int i = 0; i < 36; i++) { double ang = 2 * Math.PI * i / 36; cs.Add(oc + g.X * (rr * Math.Cos(ang)) + g.Y * (rr * Math.Sin(ang))); }
                }
                else cs = RectPts(oc, g.X, -p.Num("bx") / 2, p.Num("bx") / 2, g.Y, -p.Num("by") / 2, p.Num("by") / 2);
                var pd = PolyPart(connId, T, t, pl, cs, hs2.Count, bolt.Hole, k == 0 ? "Flange" : "Contraflange");
                if (red) { pd.AreaMm2 = Math.PI * p.Num("de") * p.Num("de") / 4 - HolesArea(hs2.Count, bolt.Hole); pd.Spec = $"{(k == 0 ? "Flange" : "Contraflange")} CH {N(t)} Ø{N(p.Num("de"))}"; }
                var hs = hs2.Select(q => Tuple.Create(pl.To(oc + g.X * q.X + g.Y * q.Y), bolt.Hole)).ToList();
                pd.Spec += $" ({hs2.Count} furos Ø {N(bolt.Hole)})";
                if (vaz && k == 0)
                {
                    double da = g.D + folgaTubo;
                    pd.AreaMm2 -= Math.PI * da * da / 4; pd.Spec += $", abertura Ø {N(da)}";
                    hs.Add(Tuple.Create(pl.To(oc), da));
                }
                pd.WeightKg = pd.AreaMm2 * t * Rho;
                if (first) { Main(pd, p, g.Handle, checks); first = false; }
                PartFactory.Create(db, tr, pd, PartFactory.Plate(cs.Select(pl.To).ToList(), t, hs), pl.Frame);
            }
            if (p.Bool("par"))
                foreach (var q in hs2) AddBolt(db, tr, connId, T, bolt, 2 * t, c + g.X * q.X + g.Y * q.Y, o, g.X);
            return checks;
        }

        // ================================================================ TRAVEJAMENTO

        /// <summary>Grava em p as medidas das duas peças que a janela do travejamento precisa para conferir.</summary>
        public static void BattenHost(MemberGeo a, MemberGeo b, ConnParams p)
        {
            ConnectionDefs.PutHost(p, a.Profile);
            p.Set("_paralelo", Math.Abs(a.Z.DotProduct(b.Z))); p.Set("_dL", a.Length - b.Length);
            Vector3d v = (b.P1 + b.Y * b.YMid) - (a.P1 + a.Y * a.YMid); v -= a.Z * v.DotProduct(a.Z);
            double dist = v.Length;
            if (dist < 1) { p.Set("_dist", 0); return; }
            Vector3d u = v.GetNormal();
            double t1 = a.Param(b.P1), t2 = a.Param(b.P2);
            p.Set("_dist", dist); p.Set("_mA", MeiaSecao(a, u)); p.Set("_mB", MeiaSecao(b, u));
            p.Set("_trecho", Math.Max(0, Math.Min(a.Length, Math.Max(t1, t2)) - Math.Max(0, Math.Min(t1, t2))));
        }

        public static List<CheckItem> Batten(Database db, Transaction tr, MemberGeo a, MemberGeo b, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Batten;
            if (a.Profile == null || b.Profile == null) return Falha("Peça sem perfil.");
            BattenHost(a, b, p);
            Vector3d Z = a.Z;
            Point3d ca = a.P1 + a.Y * a.YMid, cb0 = b.P1 + b.Y * b.YMid;
            Vector3d v = cb0 - ca; v -= Z * v.DotProduct(Z);
            double dist = v.Length;
            if (dist < 1) return ConnectionDefs.Get(T).Check(p);
            Vector3d u = v.GetNormal(), n = Z.CrossProduct(u).GetNormal();
            double sobra = p.Num("sobra"), hch = p.Num("h"), t = p.Num("t");
            double x0 = -MeiaSecao(a, u) + sobra, x1 = dist + MeiaSecao(b, u) - sobra;
            // trecho comum, medido ao longo da peça A
            double tb1 = a.Param(b.P1), tb2 = a.Param(b.P2);
            double s0 = Math.Max(0, Math.Min(tb1, tb2)), s1 = Math.Min(a.Length, Math.Max(tb1, tb2));
            bool ext = p.Bool("extremidade"), pres = (p["var"] ?? "").StartsWith("Pres");
            bool emX = (p["var"] ?? "").EndsWith("em X");
            double ini = s0 + (ext ? hch / 2 : 0), fim = s1 - (ext ? hch / 2 : 0);
            var centros = new List<double>();
            double pp = 0; int np = 0;
            ConnectionDefs.BattenCalc(p);
            if (pres)
            {
                for (int i = 1; i <= p.Int("_n"); i++) centros.Add(ini + p.Num("_passo") * i);
            }
            else
            {
                ini = s0 + (ext ? hch : 0); fim = s1 - (ext ? hch : 0);
                np = Math.Max(1, p.Int("_n"));
                pp = (fim - ini) / np;
            }
            var checks = ConnectionDefs.Get(T).Check(p);
            if (checks.Any(k => k.Level == CheckLevel.Erro) || s1 - s0 < hch * 2) 
            {
                if (s1 - s0 < hch * 2 && !checks.Any(k => k.Level == CheckLevel.Erro)) checks.Insert(0, new CheckItem(CheckLevel.Erro, "Travejamento não criado: os perfis não têm trecho lado a lado."));
                return checks;
            }
            double offA = MeiaSecao(a, n), offB = MeiaSecao(b, n);
            if (Math.Abs(offA - offB) > 1) checks.Add(new CheckItem(CheckLevel.Atencao, $"Perfis com alturas diferentes nesta direção ({N(2 * offA)} e {N(2 * offB)} mm): as chapas encostam só no mais alto. Use calço ou confira."));
            double off = Math.Max(offA, offB);
            var faces = (p["faces"] ?? "").StartsWith("Uma") ? new[] { 1 } : new[] { 1, -1 };
            if (ext) { centros.Insert(0, s0 + hch / 2); centros.Add(s1 - hch / 2); }
            bool first = true;
            string hosts = a.Handle + "," + b.Handle;
            foreach (int sg in faces)
            {
                Vector3d nz = n * sg;
                Point3d of = ca + nz * off;
                foreach (double s in centros)
                {
                    Point3d o = of + Z * s;
                    var pl = new Pl(o, u, Z, nz);
                    var cs = RectPts(o, u, x0, x1, Z, -hch / 2, hch / 2);
                    bool ponta = ext && (Math.Abs(s - (s0 + hch / 2)) < 0.01 || Math.Abs(s - (s1 - hch / 2)) < 0.01);
                    var pd = PolyPart(connId, T, t, pl, cs, 0, 0, ponta ? "Chapa de extremidade do travejamento" : "Presilha");
                    if (first) { Main(pd, p, hosts, checks); first = false; }
                    PutPlate(db, tr, pd, pl, cs, t);
                }
                if (pres) continue;
                double bd = p.Num("bd"), td = p.Num("td");
                for (int i = 0; i < np; i++)
                {
                    var pares = new List<Tuple<double, double, double>>();     // (u inicial, u final, afastamento da face)
                    bool ida = i % 2 == 0;
                    // barras seguidas se encontram no mesmo nó: uma passa por cima da outra (alternam a camada), como no X
                    double cam = i % 2 == 0 ? 0.0 : td;
                    pares.Add(Tuple.Create(ida ? 0.0 : dist, ida ? dist : 0.0, cam));
                    if (emX) pares.Add(Tuple.Create(ida ? dist : 0.0, ida ? 0.0 : dist, td - cam));
                    foreach (var par in pares)
                    {
                        Point3d pa = of + Z * (ini + pp * i) + u * par.Item1, pb = of + Z * (ini + pp * (i + 1)) + u * par.Item2;
                        Vector3d d = (pb - pa).GetNormal(), q = nz.CrossProduct(d).GetNormal();
                        double len = pa.DistanceTo(pb);
                        var pl = new Pl(pa, d, q, nz);
                        // a ponta não passa da borda do perfil em que apoia (2 mm para dentro)
                        double du = Math.Abs(d.DotProduct(u)), qu = Math.Abs(q.DotProduct(u));
                        double Sobra(double meia) => du < 1e-6 ? bd / 2 : Math.Min(bd / 2, (meia - 2 - bd / 2 * qu) / du);
                        double mIni = par.Item1 < dist / 2 ? MeiaSecao(a, u) : MeiaSecao(b, u), mFim = par.Item2 < dist / 2 ? MeiaSecao(a, u) : MeiaSecao(b, u);
                        var cs = RectPts(pa, d, -Sobra(mIni), len + Sobra(mFim), q, -bd / 2, bd / 2);
                        var pd = PolyPart(connId, T, td, pl, cs, 0, 0, "Diagonal do travejamento (barra chata)");
                        if (first) { Main(pd, p, hosts, checks); first = false; }
                        PutPlate(db, tr, pd, pl, cs, td, null, 0, par.Item3);
                    }
                }
            }
            return checks;
        }

        // ================================================================ refazer ao editar

        static List<CheckItem> Rebuild211(Database db, Transaction tr, string type, string oldId, MemberGeo g0, MemberGeo g1, ConnParams p, string newId)
        {
            switch (type)
            {
                case ConnectionDefs.StubBracket:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return StubBracket(db, tr, g0, p.Int("_ponta", 1), g1, p, newId);
                case ConnectionDefs.BeamOnConcrete:
                    Erase(db, tr, oldId);
                    return BeamOnConcrete(db, tr, g0, p.Int("_ponta", 1), p, newId);
                case ConnectionDefs.Flange:
                    Erase(db, tr, oldId);
                    return Flange(db, tr, g0, p.Int("_ponta", 1), p, newId);
                case ConnectionDefs.Batten:
                    if (g1 == null) return null;
                    Erase(db, tr, oldId);
                    return Batten(db, tr, g0, g1, p, newId);
                default: return null;
            }
        }
    }
}
