using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Ligações da 2.3: viga × pilar com talas de mesa e contravento em X de cantoneira com chapa central.</summary>
    public static partial class Connections
    {
        // ================================================================ VIGA × PILAR COM TALAS DE MESA

        public static List<CheckItem> FlangePlates(Database db, Transaction tr, MemberGeo beam, int end, MemberGeo col, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.FlangePlates;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_ponta", end);
            List<CheckItem> Fail(string m) => new List<CheckItem> { new CheckItem(CheckLevel.Erro, m) };
            if (beam.Profile == null || col.Profile == null) return Fail("Peça sem perfil.");
            if (beam.Profile.Shape != ShapeKind.I) return Fail("Ligação não criada: as talas de mesa são para viga de perfil I/H.");
            Vector3d o = OutDir(beam, end);
            Vector3d f = -(o - col.Z * o.DotProduct(col.Z));
            if (f.Length < 0.3) return Fail("Ligação não criada: a viga está quase paralela ao pilar.");
            f = f.GetNormal();
            if (o.DotProduct(-f) < 0.985) return Fail("Ligação não criada: a viga chega inclinada no pilar (use a chapa de extremidade).");
            Point3d E = EndPt(beam, end);
            Point3d cc = col.P1 + col.Z * col.Param(E) + col.Y * col.YMid;
            bool colI = col.Profile.Shape == ShapeKind.I;
            bool pelaAlma = colI && Math.Abs(f.DotProduct(col.X)) > 0.7;
            double half = pelaAlma ? col.Profile.Tw / 2
                        : col.Profile.Shape == ShapeKind.TC ? col.D / 2
                        : Math.Abs(f.DotProduct(col.X)) * col.Bf / 2 + Math.Abs(f.DotProduct(col.Y)) * col.D / 2;
            double face = pelaAlma ? col.D - 2 * col.Profile.Tf - 10
                        : col.Profile.Shape == ShapeKind.TC ? col.D * 0.6
                        : Math.Abs(f.DotProduct(col.Y)) > 0.7 ? col.Bf : col.D;
            p.Set("_face", face);
            double s0 = (cc + f * half - E).DotProduct(-f) / o.DotProduct(-f);
            if (Math.Abs(s0) > 400) return Fail($"Ligação não criada: a ponta da viga está a {Math.Abs(s0):0} mm da face do pilar.");
            Point3d hit = E + o * s0;                                         // eixo da viga × face do pilar
            double folga = Math.Max(0, p.Num("folga"));
            if (p.Bool("encurtar")) MoveEnd(db, tr, beam, end, hit - o * folga);
            p.Set("encurtar", false);
            var checks = ConnectionDefs.Get(T).Check(p);
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null) return checks;

            Vector3d X = beam.X, Y = beam.Y, bk = -o;                         // bk: da face do pilar para dentro da viga
            double d = beam.D, tw = beam.Profile.Tw, tf = beam.Profile.Tf, e = p.Num("e");
            Point3d F0 = hit + Y * beam.YMid;                                 // centro da seção da viga, na face do pilar
            double tm = p.Num("tm"), sm = p.Num("sm"), gm = p.Num("gm"); int nm = Math.Max(1, p.Int("nm", 3));
            double lm = ConnectionDefs.TabLen(folga, nm, sm, e);
            bool first = true;
            foreach (int sg in new[] { 1, -1 })
            {
                double wm = sg > 0 ? p.Num("wsup") : p.Num("winf");
                Point3d c = F0 + Y * (sg * d / 2);
                var pl = new Pl(c, bk, X, Y * sg);
                var hs = (from i in Enumerable.Range(0, nm) from x in new[] { -gm / 2, gm / 2 } select c + bk * (folga + e + i * sm) + X * x).ToList();
                var pd = PlatePart(connId, T, tm, wm, lm, HolesArea(hs.Count, bolt.Hole));
                pd.Spec = (sg > 0 ? "Tala de mesa superior " : "Tala de mesa inferior ") + pd.Spec;
                if (first) { Main(pd, p, beam.Handle + "," + col.Handle, checks); first = false; }
                PutPlate(db, tr, pd, pl, RectPts(c, bk, 0, lm, X, -wm / 2, wm / 2), tm, hs, bolt.Hole);
                foreach (var h in hs) AddBolt(db, tr, connId, T, bolt, tm + tf, h + Y * (sg * tm), -Y * sg, bk);
            }
            if (p.Bool("alma"))
            {
                double ta = p.Num("ta"), sv = p.Num("sv"), sa = p.Num("sa"); int nl = Math.Max(1, p.Int("nl", 3)), nc = Math.Max(1, p.Int("nc", 1));
                double ha = (nl - 1) * sv + 2 * e, la = ConnectionDefs.TabLen(folga, nc, sa, e);
                Point3d c = F0 + X * (tw / 2);
                var pl = new Pl(c, bk, Y, X);
                var hs = (from i in Enumerable.Range(0, nc) from k in Enumerable.Range(0, nl) select c + bk * (folga + e + i * sa) + Y * ((k - (nl - 1) / 2.0) * sv)).ToList();
                var pd = PlatePart(connId, T, ta, ha, la, HolesArea(hs.Count, bolt.Hole));
                pd.Spec = "Chapa de alma " + pd.Spec;
                PutPlate(db, tr, pd, pl, RectPts(c, bk, 0, la, Y, -ha / 2, ha / 2), ta, hs, bolt.Hole);
                foreach (var h in hs) AddBolt(db, tr, connId, T, bolt, ta + tw, h + X * ta, -X, Y);
            }
            if (p.Bool("enrij"))
            {
                if (!colI || pelaAlma) checks.Add(new CheckItem(CheckLevel.Atencao, "Enrijecedores não criados: só quando a viga chega na mesa de um pilar I/H."));
                else
                {
                    double te = p.Num("te"), twc = col.Profile.Tw, tfc = col.Profile.Tf;
                    double we = (col.Bf - twc) / 2, he = col.D - 2 * tfc, clip = Math.Min(20, we / 3);
                    foreach (int sg in new[] { 1, -1 })
                    {
                        // na altura do meio da espessura da mesa da viga
                        Point3d lvl = F0 + Y * (sg * (d / 2 - tf / 2));
                        Point3d cz = cc + col.Z * (lvl - cc).DotProduct(col.Z);
                        foreach (int sx in new[] { 1, -1 })
                        {
                            Vector3d ex = col.X * sx;
                            Point3d a = cz + ex * (twc / 2);
                            var pl = new Pl(a, ex, col.Y, col.Z);
                            // retângulo com os dois cantos junto à alma chanfrados (para a solda de composição do pilar)
                            var cs = new List<Point3d>
                            {
                                a + ex * clip - col.Y * (he / 2), a + ex * we - col.Y * (he / 2), a + ex * we + col.Y * (he / 2),
                                a + ex * clip + col.Y * (he / 2), a + col.Y * (he / 2 - clip), a - col.Y * (he / 2 - clip)
                            };
                            var pd = PolyPart(connId, T, te, pl, cs, 0, 0, "Enrijecedor do pilar");
                            PutPlate(db, tr, pd, pl, cs, te, null, 0, -te / 2);
                        }
                    }
                    checks.Add(new CheckItem(CheckLevel.Ok, $"Enrijecedores do pilar: 4 × CH {N(te)} × {N(we)} × {N(he)}, na altura das mesas da viga"));
                }
            }
            return checks;
        }

        // ================================================================ CONTRAVENTO EM X DE CANTONEIRA

        public class XBraceResult
        {
            public ObjectId Whole, HalfA, HalfB;
            public int Gussets;
            public List<CheckItem> Checks = new List<CheckItem>();
        }

        /// <summary>
        /// Contravento em X com perfil (cantoneira, U ou barra chata) entre 4 cantos: a diagonal 1–3 passa inteira, a 2–4 é
        /// cortada no cruzamento e as metades parafusam numa chapa central. Em cada ponta entra a gusset no apoio mais próximo.
        /// </summary>
        public static XBraceResult XBrace(Database db, Transaction tr, string profile, string material, IList<Point3d> pts, ConnParams pCenter, ConnParams pGusset)
        {
            var res = new XBraceResult();
            var prof = Catalog.Find(profile);
            if (prof == null) { res.Checks.Add(new CheckItem(CheckLevel.Erro, "Perfil do contravento não está no catálogo.")); return res; }
            Point3d a1 = pts[0], a2 = pts[2], b1 = pts[1], b2 = pts[3];
            Vector3d d1 = (a2 - a1), d2 = (b2 - b1);
            if (d1.Length < 300 || d2.Length < 300) { res.Checks.Add(new CheckItem(CheckLevel.Erro, "Painel pequeno demais para o contravento.")); return res; }
            d1 = d1.GetNormal(); d2 = d2.GetNormal();
            Vector3d nrm = d1.CrossProduct(d2);
            if (nrm.Length < 0.2) { res.Checks.Add(new CheckItem(CheckLevel.Erro, "Os 4 cantos não formam um X: clique em volta do painel, em sequência.")); return res; }
            // cruzamento (ponto mais próximo entre as duas diagonais); os cantos têm de estar no mesmo plano
            double t1 = ClosestParam(a1, d1, b1, d2), t2 = ClosestParam(b1, d2, a1, d1);
            Point3d c1 = a1 + d1 * t1, c2 = b1 + d2 * t2;
            if (c1.DistanceTo(c2) > 30) { res.Checks.Add(new CheckItem(CheckLevel.Erro, $"As diagonais não se cruzam: passam a {c1.DistanceTo(c2):0} mm uma da outra. Os 4 cantos têm de estar no mesmo plano.")); return res; }

            MemberData Dados() => new MemberData { Kind = MemberKind.Barra, Profile = prof.Name, Material = material ?? "", Role = Roles.Contravento, Justify = Justify.Centro, Note = "Contraventos" };
            res.Whole = MemberFactory.Create(db, tr, Dados(), a1, a2);
            var gw = MemberGeo.Read(tr, res.Whole);
            // a outra diagonal é lançada no sentido em que a seção fica do mesmo lado do plano que a primeira
            res.HalfA = MemberFactory.Create(db, tr, Dados(), b1, b2);
            var gt = MemberGeo.Read(tr, res.HalfA);
            Vector3d legN = LegNormal(gw, nrm);
            if (LegNormal(gt, nrm).DotProduct(legN) < 0)
            {
                Erase(tr, res.HalfA);
                var t = b1; b1 = b2; b2 = t; d2 = -d2;
                res.HalfA = MemberFactory.Create(db, tr, Dados(), b1, b2);
                gt = MemberGeo.Read(tr, res.HalfA);
            }
            // corta a segunda no cruzamento: cada ponta recua até a borda da primeira + folga
            double sin = Math.Abs(d1.CrossProduct(d2).Length), folga = Math.Max(5, pCenter.Num("folga", 15));
            double rec = InPlaneWidth(gw, nrm) / 2 / Math.Max(0.3, sin) + folga;
            Point3d C = c1;
            Point3d fimB = b2;
            MoveEnd(db, tr, gt, 2, C - d2 * rec);
            res.HalfB = MemberFactory.Create(db, tr, Dados(), C + d2 * rec, fimB);
            var ga = MemberGeo.Read(tr, res.HalfA); var gb = MemberGeo.Read(tr, res.HalfB);

            res.Checks.AddRange(XPlate(db, tr, gw, ga, gb, pCenter, NewId()));
            if (pGusset != null)
                foreach (var g in new[] { gw, ga, gb })
                {
                    var pc = pGusset.Clone(); ConnectionDefs.PutHost(pc, g.Profile);
                    // a gusset fica do mesmo lado da chapa central: encostada por fora da aba que está no plano
                    Vector3d ln = LegNormal(g, nrm);
                    pc["_abaN"] = string.Join(";", new[] { ln.X, ln.Y, ln.Z }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
                    pc.Set("_abaOff", (Math.Abs(g.X.DotProduct(nrm)) >= Math.Abs(g.Y.DotProduct(nrm)) ? g.Bf : g.D) / 2);
                    foreach (int end in new[] { 0, 1 })
                    {
                        Point3d pt = end == 0 ? g.P1 : g.P2;
                        if (pt.DistanceTo(C) < rec + 5) continue;             // ponta do cruzamento: é da chapa central
                        var sup = NearestSupport(db, tr, pt, g.Handle, 600, s => s.Handle != gw.Handle && s.Handle != ga.Handle && s.Handle != gb.Handle);
                        if (sup == null) continue;
                        var c = Gusset(db, tr, g, end, sup, pc.Clone(), NewId());
                        if (!c.Any(x => x.Block)) res.Gussets++;          // criada, mesmo com aviso de borda
                        res.Checks.AddRange(c.Where(x => x.Level == CheckLevel.Erro));
                    }
                }
            return res;
        }

        static void Erase(Transaction tr, ObjectId id) { var e = (Entity)tr.GetObject(id, OpenMode.ForWrite); e.Erase(); }

        /// <summary>Normal (para fora) da face da aba que fica no plano do contravento: -X (aba em pé) ou -Y (aba deitada).</summary>
        static Vector3d LegNormal(MemberGeo g, Vector3d planeN) =>
            Math.Abs(g.X.DotProduct(planeN)) >= Math.Abs(g.Y.DotProduct(planeN)) ? -g.X : -g.Y;

        /// <summary>Largura da seção medida no plano do contravento (a aba que encosta na chapa).</summary>
        static double InPlaneWidth(MemberGeo g, Vector3d planeN) =>
            Math.Abs(g.X.DotProduct(planeN)) >= Math.Abs(g.Y.DotProduct(planeN)) ? g.D : g.Bf;

        /// <summary>Chapa central do X: 'whole' passa inteira; 'ha' e 'hb' são as metades da diagonal cortada.</summary>
        public static List<CheckItem> XPlate(Database db, Transaction tr, MemberGeo whole, MemberGeo ha, MemberGeo hb, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.XPlate;
            ConnectionDefs.PutHost(p, whole.Profile);
            double tb = whole.Profile.T > 0 ? whole.Profile.T : whole.Profile.Tw; if (tb <= 0) tb = 4.75;
            p.Set("_tf", tb);
            var checks = ConnectionDefs.Get(T).Check(p);
            var bolt = Catalog.FindBolt(p["paraf"]);
            if (bolt == null) return checks;
            Vector3d d1 = whole.Z;
            // pontas das metades voltadas para o cruzamento
            Point3d ea = ha.P1.DistanceTo(hb.P1) + ha.P1.DistanceTo(hb.P2) < ha.P2.DistanceTo(hb.P1) + ha.P2.DistanceTo(hb.P2) ? ha.P1 : ha.P2;
            Point3d eb = hb.P1.DistanceTo(ea) < hb.P2.DistanceTo(ea) ? hb.P1 : hb.P2;
            Vector3d d2 = (eb - ea); if (d2.Length < 1) { checks.Add(new CheckItem(CheckLevel.Erro, "Chapa central não criada: as metades da diagonal não têm folga entre si.")); return checks; }
            double rec = d2.Length / 2; d2 = d2.GetNormal();
            Vector3d nrm = d1.CrossProduct(d2);
            if (nrm.Length < 0.2) { checks.Add(new CheckItem(CheckLevel.Erro, "Chapa central não criada: as diagonais estão quase paralelas.")); return checks; }
            Point3d mid = ea + d2 * rec;
            Point3d C = whole.P1 + d1 * (mid - whole.P1).DotProduct(d1);       // cruzamento, no eixo da diagonal inteira
            if (C.DistanceTo(mid) > 30) { checks.Add(new CheckItem(CheckLevel.Erro, "Chapa central não criada: a diagonal cortada não cruza a inteira.")); return checks; }
            Vector3d legN = LegNormal(whole, nrm);                             // para fora da aba = lado da chapa
            double offW = (Math.Abs(whole.X.DotProduct(nrm)) >= Math.Abs(whole.Y.DotProduct(nrm)) ? whole.Bf : whole.D) / 2;
            Point3d O = C + legN * offW;                                       // cruzamento, na face de fora da aba
            double t = p.Num("t"), s = p.Num("s"), e = p.Num("e"); int n = Math.Max(1, p.Int("n", 2));
            double aba = InPlaneWidth(whole, nrm), hw = Math.Max(aba / 2, e);
            Vector3d q1 = legN.CrossProduct(d1).GetNormal(), q2 = legN.CrossProduct(d2).GetNormal();
            double r2 = rec + e + (n - 1) * s + e, r1 = Math.Max(s / 2 + e, hw / Math.Max(0.3, Math.Abs(d1.CrossProduct(d2).Length)) + e);
            var pl = new Pl(O, d1, q1, legN);
            var cand = new List<Point3d>();
            foreach (int sg in new[] { 1, -1 })
            {
                cand.Add(O + d1 * (sg * r1) + q1 * hw); cand.Add(O + d1 * (sg * r1) - q1 * hw);
                cand.Add(O + d2 * (sg * r2) + q2 * hw); cand.Add(O + d2 * (sg * r2) - q2 * hw);
            }
            var hull = Hull(cand.Select(pl.To).ToList()).Select(v => O + pl.X * v.X + pl.Y * v.Y).ToList();
            var holes = new List<Point3d> { O + d1 * (s / 2), O - d1 * (s / 2) };
            var hHalf = new List<Point3d>();
            foreach (int sg in new[] { 1, -1 }) for (int i = 0; i < n; i++) hHalf.Add(O + d2 * (sg * (rec + e + i * s)));
            holes.AddRange(hHalf);
            var pd = PolyPart(connId, T, t, pl, hull, holes.Count, bolt.Hole, "Chapa central do X");
            Main(pd, p, whole.Handle + "," + ha.Handle + "," + hb.Handle, checks);
            PutPlate(db, tr, pd, pl, hull, t, holes, bolt.Hole);
            foreach (var h in holes) AddBolt(db, tr, connId, T, bolt, t + tb, h - legN * tb, legN, d1);
            if (rec * 2 > 6 * aba) checks.Add(new CheckItem(CheckLevel.Atencao, "Folga grande entre as metades da diagonal: confira o cruzamento."));
            return checks;
        }

        /// <summary>Envoltória convexa (cadeia monótona), no sentido anti-horário.</summary>
        static List<P2> Hull(List<P2> pts)
        {
            var p = pts.OrderBy(v => v.X).ThenBy(v => v.Y).ToList();
            if (p.Count < 3) return p;
            double Cr(P2 o, P2 a, P2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            var h = new List<P2>();
            foreach (var v in p) { while (h.Count >= 2 && Cr(h[h.Count - 2], h[h.Count - 1], v) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(v); }
            int lo = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var v = p[i]; while (h.Count >= lo && Cr(h[h.Count - 2], h[h.Count - 1], v) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(v); }
            h.RemoveAt(h.Count - 1);
            return h;
        }
    }
}
