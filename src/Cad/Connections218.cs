using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.18 (sugestão do dono): suporte para duas terças que chegam em ângulo no mesmo apoio (apoios em leque).</summary>
    public static partial class Connections
    {
        /// <summary>Até este desvio (graus) entre as duas terças o suporte continua reto, como sempre foi.</summary>
        public const double CleatAngleMin = 2.0;

        /// <summary>Desvio em planta/espaço entre os eixos de duas terças, em graus (0 = alinhadas).</summary>
        public static double PurlinAngle(MemberGeo a, MemberGeo b) =>
            Math.Acos(Math.Min(1, Math.Abs(a.Z.DotProduct(b.Z)))) * 180 / Math.PI;

        /// <summary>
        /// Suporte de duas terças em ângulo: chapa dobrada na divisa (padrão) ou duas chapas. Cada metade acompanha a alma da sua terça;
        /// os furos são medidos a partir da dobra.
        /// </summary>
        static List<CheckItem> PurlinCleatAngled(Database db, Transaction tr, MemberGeo pA, MemberGeo pB, MemberGeo support, ConnParams p, string connId, List<CheckItem> checks, BoltSpec b)
        {
            const string T = ConnectionDefs.PurlinCleat;
            double ang = PurlinAngle(pA, pB);
            bool duas = (p["emAngulo"] ?? "").StartsWith("Duas");
            double tc = p.Num("t"), h = p.Num("h"), e = p.Num("e"), yh = p.Num("yfuro"), s = p.Num("s");
            int nb = p.Int("n", 2);
            double e0 = Math.Max(e, 25);
            bool bolted = ConnectionDefs.CleatBolted(p);
            var bB = bolted ? (Catalog.FindBolt(p["parafB"]) ?? b) : null;
            bool supChan = TrussKit.IsChannel(support.Profile);
            double supW = support.Profile == null ? 150 : supChan ? support.Profile.D : support.Profile.Bf;
            double ub = 0, eB = 0;
            if (bolted)
            {
                eB = Math.Max(Nbr8800.MinEdge(bB.D), 20);
                ub = Math.Max(1.5 * bB.D + tc / 2 + 6, Math.Min(supW / 2 - eB, 40));
                if (ub > supW / 2 - eB + 0.5) checks.Add(new CheckItem(CheckLevel.Atencao, $"Apoio estreito ({N(supW)} mm) para 2 parafusos {bB.Name} na aba: borda menor que a mínima. Use parafuso menor ou a cantoneira soldada."));
            }
            p["_lados"] = "2"; p["_hostB"] = pB.Handle; p["_recuo"] = "";
            p["_angulo"] = ang.ToString("0.#", CultureInfo.InvariantCulture);
            if (Math.Abs(p.Num("desl", 0)) > 0.01)
                checks.Add(new CheckItem(CheckLevel.Atencao, "Duas terças em ângulo: a dobra fica na divisa das terças; o deslocamento ao longo da terça não se aplica."));

            double wq = e0 + (nb - 1) * s + e;                       // comprimento de cada metade, da dobra até a borda
            var halves = new List<Half>();
            foreach (var par in new[] { Tuple.Create(pA, pB), Tuple.Create(pB, pA) })
            {
                MemberGeo q = par.Item1, r = par.Item2;
                var hf = new Half { G = q };
                hf.Tw = q.Profile.Shape == ShapeKind.I ? q.Profile.Tw : q.Profile.T;
                hf.XWeb = q.Profile.Shape == ShapeKind.I ? -hf.Tw / 2 : -q.Bf / 2;
                double xr = r.Profile.Shape == ShapeKind.I ? -r.Profile.Tw / 2 : -r.Bf / 2;
                // dobra: onde a face de fora da alma desta terça encontra a face de fora da alma da outra
                Point3d q0 = q.At(hf.XWeb, q.YBottom, 0), o0 = r.At(xr, r.YBottom, 0);
                double den = q.Z.DotProduct(r.X);
                hf.Zb = Math.Abs(den) > 1e-6 ? (o0 - q0).DotProduct(r.X) / den : ClosestParam(q.P1, q.Z, support.P1, support.Z);
                hf.Sg = hf.Zb < q.Length / 2 ? 1 : -1;
                hf.Z0 = hf.Sg > 0 ? hf.Zb : hf.Zb - wq;
                for (int k = 0; k < nb; k++) hf.Zs.Add(hf.Zb + hf.Sg * (e0 + k * s));
                hf.Origin = q.At(hf.XWeb, q.YBottom, hf.Z0);
                hf.Frame = PlateFrame(hf.Origin, q.Z, q.Y, -q.X);
                double ponta = hf.Sg > 0 ? hf.Zs[0] : q.Length - hf.Zs[0];           // 1º furo até a ponta da terça
                if (ponta < Nbr8800.MinEdge(b.D) - 0.5)
                    checks.Add(new CheckItem(CheckLevel.Atencao, $"Primeiro furo a {N(Math.Max(0, ponta))} mm da ponta da terça (mínimo {N(Nbr8800.MinEdge(b.D))} mm): aumente a borda ou diminua a folga entre terças."));
                halves.Add(hf);
            }
            Half A = halves[0], B = halves[1];
            string hosts = pA.Handle + "," + support.Handle + "," + pB.Handle;
            string angTxt = ang.ToString("0.#", Br);

            Solid3d Chapa(Half hf) =>
                PartFactory.Plate(PartFactory.Rect(0, 0, wq, h), tc, hf.Zs.Select(z => Tuple.Create(new P2(z - hf.Z0, yh), b.Hole)).ToList());

            PartData pd;
            if (duas)
            {
                pd = PlatePart(connId, T, tc, wq, h, HolesArea(nb, b.Hole));
                pd.Spec = "Suporte de terça " + pd.Spec;
                Main(pd, p, hosts, checks);
                PartFactory.Create(db, tr, pd, Chapa(A), A.Frame);
                var p2 = PlatePart(connId, T, tc, wq, h, HolesArea(nb, b.Hole));
                p2.Spec = "Suporte de terça (2ª chapa) " + p2.Spec;
                PartFactory.Create(db, tr, p2, Chapa(B), B.Frame);
                checks.Add(new CheckItem(CheckLevel.Ok, $"Duas terças a {angTxt}°: duas chapas, uma por terça; furos medidos a partir da divisa."));
            }
            else
            {
                // uma peça só: as duas metades unidas; na lista e na prancha ela sai planificada (2 × metade), com os furos a partir da dobra
                pd = PlatePart(connId, T, tc, 2 * wq, h, HolesArea(2 * nb, b.Hole));
                pd.Spec = $"Suporte de terça dobrado a {angTxt}° " + pd.Spec;
                Main(pd, p, hosts, checks);
                var sol = Chapa(A); var solB = Chapa(B);
                solB.TransformBy(A.Frame.Inverse() * B.Frame);
                PartFactory.Unite(sol, solB);
                var furos = new List<Tuple<P2, double>>();
                foreach (double z in A.Zs) furos.Add(Tuple.Create(new P2(wq - Math.Abs(z - A.Zb), yh), b.Hole));
                foreach (double z in B.Zs) furos.Add(Tuple.Create(new P2(wq + Math.Abs(z - B.Zb), yh), b.Hole));
                var plana = PartFactory.Plate(PartFactory.Rect(0, 0, 2 * wq, h), tc, furos);
                PartFactory.CopyShape(plana, sol); plana.Dispose();
                PartFactory.Create(db, tr, pd, sol, A.Frame);
                checks.Add(new CheckItem(CheckLevel.Ok, $"Duas terças a {angTxt}°: chapa dobrada na divisa; furos medidos a partir da dobra ({N(e0)} mm até o primeiro)."));
            }

            foreach (var hf in halves)
                foreach (double z in hf.Zs)
                    AddBolt(db, tr, connId, T, b, tc + hf.Tw, hf.G.At(hf.XWeb - tc, hf.G.YBottom + yh, z), hf.G.X, hf.G.Z);

            // variantes: aba deitada em cada metade; parafusos no banzo (um por metade) e enrijecedor ou nervura na dobra
            string vr = p["var"] ?? "";
            if (vr.StartsWith("Cantoneira") || vr.StartsWith("Chapa dobrada"))
            {
                double aba = Math.Max(30, p.Num("aba", 50));
                foreach (var hf in halves)
                {
                    var lp = PlatePart(connId, T, tc, wq, aba, 0);
                    lp.Spec = (vr.StartsWith("Cantoneira") ? "Aba da cantoneira de terça " : "Aba da chapa dobrada ") + lp.Spec;
                    PartFactory.Create(db, tr, lp, PartFactory.Box(0, 0, 0, wq, tc, aba), PartFactory.FrameOf(hf.Origin, hf.G.Z, hf.G.Y));
                }
                if (vr.StartsWith("Cantoneira")) pd.Spec = pd.Spec.Replace("Suporte de terça", "Suporte de terça (cantoneira)");
            }
            Point3d dobra = A.G.At(A.XWeb, A.G.YBottom, A.Zb);
            Vector3d fora = -(A.G.X + B.G.X); fora = fora.Length < 1e-6 ? -A.G.X : fora.GetNormal();      // bissetriz, para fora das almas
            Vector3d cima = A.G.Y;
            if (bolted)
            {
                double aba = Math.Max(30, p.Num("aba", 75));
                double tSup = support.Profile == null ? 6 : supChan ? ChordInfo.Web(support.Profile) : support.Profile.Shape == ShapeKind.I ? support.Profile.Tf : support.Profile.T;
                double zo = tc + Math.Max(eB, (aba - tc) / 2);
                foreach (var hf in halves)
                    AddBolt(db, tr, connId, T, bB, tc + Math.Max(tSup, 1), hf.G.At(hf.XWeb, hf.G.YBottom, hf.Zb + hf.Sg * ub) + hf.G.Y * tc - hf.G.X * zo, -hf.G.Y, hf.G.Z);
                double sw = Math.Max(30, aba - tc - 5), sh = Math.Max(40, h - tc - 10), ts = tc;
                var tri = new List<P2> { new P2(0, 0), new P2(sw, 0), new P2(sw, Math.Min(15, sh / 3)), new P2(Math.Min(15, sw / 3), sh), new P2(0, sh) };
                var sp = PlatePart(connId, T, ts, sw, sh, 0);
                sp.AreaMm2 = sw * sh * 0.6; sp.WeightKg = sp.AreaMm2 * ts * Rho; sp.Spec = "Enrijecedor do suporte " + sp.Spec;
                PartFactory.Create(db, tr, sp, PartFactory.Plate(tri, ts, null, -ts / 2), PartFactory.FrameOf(dobra + fora * tc + cima * tc, fora, cima));
                pd.Spec = pd.Spec.Replace("(cantoneira)", "(cantoneira parafusada)");
            }
            if (vr.Contains("nervura"))
            {
                double nw = Math.Max(40, h * 0.5), nh = h * 0.85, tn = tc;
                var tri = new List<P2> { new P2(0, 0), new P2(nw, 0), new P2(Math.Min(15, nw / 3), nh), new P2(0, nh) };
                var np = PlatePart(connId, T, tn, nw, nh, 0);
                np.AreaMm2 = nw * nh * 0.55; np.WeightKg = np.AreaMm2 * tn * Rho; np.Spec = "Nervura do suporte " + np.Spec;
                PartFactory.Create(db, tr, np, PartFactory.Plate(tri, tn, null, -tn / 2), PartFactory.FrameOf(dobra + fora * tc, fora, cima));
            }
            pd.Params = p.Serialize();
            return checks;
        }

        class Half
        {
            public MemberGeo G; public double Tw, XWeb, Zb, Z0; public int Sg;
            public List<double> Zs = new List<double>(); public Point3d Origin; public Matrix3d Frame;
        }

        /// <summary>
        /// Cria os suportes de todas as terças sobre os apoios dados. Duas terças que terminam no mesmo ponto de um apoio
        /// e fazem mais de <see cref="CleatAngleMin"/> graus entre si recebem um suporte só, em ângulo; o resto fica como sempre.
        /// </summary>
        public static int PurlinCleats(Database db, Transaction tr, IList<MemberGeo> purlins, IList<MemberGeo> sups, ConnParams p, out List<CheckItem> last)
        {
            last = null; int n = 0;
            foreach (var s in sups)
            {
                var cruz = new List<Tuple<MemberGeo, double, double>>();        // terça, parâmetro na terça, parâmetro no apoio
                foreach (var pu in purlins)
                {
                    if (pu.Id == s.Id || Math.Abs(pu.Z.DotProduct(s.Z)) > 0.95) continue;   // paralelas
                    double z = ClosestParam(pu.P1, pu.Z, s.P1, s.Z);
                    double zs = ClosestParam(s.P1, s.Z, pu.P1, pu.Z);
                    if (z < -60 || z > pu.Length + 60 || zs < -60 || zs > s.Length + 60) continue;
                    double gap = (pu.P1 + pu.Z * z).DistanceTo(s.P1 + s.Z * zs);
                    if (gap > (pu.D + s.D) * 1.5 + 100) continue;
                    cruz.Add(Tuple.Create(pu, z, zs));
                }
                var usados = new HashSet<int>();
                for (int i = 0; i < cruz.Count; i++)
                {
                    if (usados.Contains(i)) continue;
                    var a = cruz[i]; bool pontaA = a.Item2 < a.Item1.Length * 0.15 || a.Item2 > a.Item1.Length * 0.85;
                    int par = -1;
                    if (pontaA)
                        for (int j = i + 1; j < cruz.Count && par < 0; j++)
                        {
                            if (usados.Contains(j)) continue;
                            var c = cruz[j]; bool pontaC = c.Item2 < c.Item1.Length * 0.15 || c.Item2 > c.Item1.Length * 0.85;
                            if (pontaC && Math.Abs(c.Item3 - a.Item3) < 100 && PurlinAngle(a.Item1, c.Item1) > CleatAngleMin) par = j;
                        }
                    usados.Add(i);
                    if (par >= 0)
                    {
                        usados.Add(par);
                        last = PurlinCleat(db, tr, a.Item1, s, p.Clone(), NewId(), 2, cruz[par].Item1);
                    }
                    else last = PurlinCleat(db, tr, a.Item1, s, p.Clone(), NewId());
                    n++;
                }
            }
            return n;
        }
    }
}
