using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Cortes de ponta da 2.15: corte por plano, meia-esquadria e boca de lobo. Só geometria; nenhuma verificação de resistência.</summary>
    public static partial class Connections
    {
        /// <summary>Menor cosseno aceito entre o plano de corte e o esquadro da peça (corte até 80° do esquadro).</summary>
        public const double EndCutMinCos = 0.17;

        /// <summary>Pontos do contorno da seção, como deslocamentos a partir da linha da peça (no espaço do modelo).</summary>
        /// <summary>2.20.12: apoio virtual "chapa de topo do pilar" para o suporte do frechal nas treliças
        /// (o frechal fica sobre a chapa de topo, fora da ponta da treliça). Barra horizontal ao longo de
        /// <paramref name="ao"/> (direção do pórtico), face de cima em <paramref name="topo"/>.</summary>
        public static MemberGeo CapSupport(Point3d topo, Vector3d ao, double largura, double comprimento, double t, string handle)
        {
            Vector3d z = new Vector3d(ao.X, ao.Y, 0).GetNormal(), y = Vector3d.ZAxis, x = y.CrossProduct(z).GetNormal();
            t = Math.Max(t, 1);
            var prof = new Profile { Family = "Chapa de topo", Name = "Chapa de topo", Shape = ShapeKind.I, D = t, Bf = largura, Tw = t, Tf = t / 2 };
            Point3d c = topo - y * (t / 2);
            return new MemberGeo
            {
                Handle = handle, Profile = prof, Data = new MemberData { Justify = Justify.Centro, Profile = prof.Name },
                P1 = c - z * (comprimento / 2), P2 = c + z * (comprimento / 2), X = x, Y = y, Z = z, YBottom = -t / 2
            };
        }

        /// <summary>Guarda o apoio virtual nos parâmetros, para refazer a ligação depois.</summary>
        public static void PutCapSupport(ConnParams p, Point3d topo, Vector3d ao, double largura, double comprimento, double t)
        {
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            p["_apoioTopo"] = string.Join(";", new[] { topo.X, topo.Y, topo.Z, ao.X, ao.Y, largura, comprimento, t }.Select(v => v.ToString("R", ic)));
        }

        public static MemberGeo CapSupportFrom(ConnParams p, string handle)
        {
            var s = p["_apoioTopo"];
            if (string.IsNullOrEmpty(s)) return null;
            var v = s.Split(';').Select(q => double.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (v.Length < 8) return null;
            return CapSupport(new Point3d(v[0], v[1], v[2]), new Vector3d(v[3], v[4], 0), v[5], v[6], v[7], handle);
        }

        static List<Vector3d> SectionOffsets(MemberGeo g)
        {
            var r = new List<Vector3d>();
            foreach (var l in HnMetal.Core.SectionGeometry.Loops(g.Profile, g.Data.Justify))
            {
                if (l.Hole) continue;
                if (l.IsCircle) for (int i = 0; i < 48; i++) { double a = 2 * Math.PI * i / 48; r.Add(g.X * (l.Center.X + l.Radius * Math.Cos(a)) + g.Y * (l.Center.Y + l.Radius * Math.Sin(a))); }
                else foreach (var p in l.Points) r.Add(g.X * p.X + g.Y * p.Y);
            }
            return r;
        }

        /// <summary>Ponta original (sem a extensão do corte que já existe nela) e direção para dentro da peça.</summary>
        public static Point3d EndBase(MemberGeo g, int end, out Vector3d into)
        {
            into = end == 1 ? g.Z : -g.Z;
            var old = EndCuts.Parse(g.Data.EndCuts).FirstOrDefault(c => c.End == end);
            return (end == 1 ? g.P1 : g.P2) + into * (old?.Ext ?? 0);
        }

        /// <summary>Leva a ponta para <paramref name="e"/>, grava o corte e refaz o sólido. Furos, recortes e o corte da outra ponta acompanham a ponta 1.</summary>
        static void StoreEndCut(Database db, Transaction tr, MemberGeo g, int end, Point3d e, EndCut novo)
        {
            var outros = EndCuts.Parse(g.Data.EndCuts).Where(c => c.End != end).ToList();
            if (end == 1)
            {
                double dz = (g.P1 - e).DotProduct(g.Z);          // quanto a ponta 1 recuou (positivo = a peça cresceu para trás)
                if (Math.Abs(dz) > 1e-6)
                {
                    if (!string.IsNullOrEmpty(g.Data.Holes)) g.Data.Holes = MemberHoles.Serialize(MemberHoles.Parse(g.Data.Holes).Select(h => new MemberHole { Face = h.Face, X = h.X + dz, Y = h.Y, D = h.D, L = h.L, T = h.T }));
                    if (!string.IsNullOrEmpty(g.Data.Cuts)) g.Data.Cuts = MemberCuts.Serialize(MemberCuts.Shift(g.Data.Cuts, dz, true));
                    EndCuts.Shift(outros, dz);
                }
            }
            if (novo != null) outros.Add(novo);
            g.Data.EndCuts = EndCuts.Serialize(outros);
            MoveEnd(db, tr, g, end, e);
        }

        /// <summary>
        /// Corta a ponta por um plano (ponto <paramref name="q"/>, normal <paramref name="n"/>), deixando <paramref name="folga"/> mm
        /// entre o plano e a peça. A ponta vai até o ponto mais comprido do corte. Devolve o erro, ou null.
        /// </summary>
        public static string CutEndByPlane(Database db, Transaction tr, MemberGeo g, int end, Point3d q, Vector3d n, double folga)
        {
            if (g.Profile == null) return "Peça sem perfil.";
            if (g.Profile.Shape == ShapeKind.COMP) return "Perfil composto não aceita corte de ponta.";
            if (n.Length < 1e-9) return "Plano de corte indefinido.";
            n = n.GetNormal();
            Point3d b0 = EndBase(g, end, out Vector3d d);
            if (d.DotProduct(n) < 0) n = -n;                       // a normal aponta para o lado da peça que fica
            double dn = d.DotProduct(n);
            if (dn < EndCutMinCos) return "O plano está quase paralelo à peça (mais de 80° do esquadro).";
            double k = (q - b0).DotProduct(n) + folga, tMin = double.MaxValue;
            foreach (var o in SectionOffsets(g)) tMin = Math.Min(tMin, (k - o.DotProduct(n)) / dn);
            double tEixo = k / dn;
            double resto = (end == 1 ? g.P2 : g.P1).DistanceTo(b0 + d * tMin);
            if (tMin > g.Length - 50 || resto < 50) return "O plano corta a peça inteira (sobram menos de 50 mm).";
            Point3d e = b0 + d * tMin;
            double zEixo = end == 1 ? tEixo - tMin : (b0 - g.P1).DotProduct(g.Z) - tEixo;
            var c = new EndCut { Kind = 'P', End = end, Z = zEixo, Nx = n.DotProduct(g.X), Ny = n.DotProduct(g.Y), Nz = n.DotProduct(g.Z), Ext = -tMin };
            StoreEndCut(db, tr, g, end, e, c);
            return null;
        }

        /// <summary>Corte por ângulo: gira o esquadro da ponta em torno da altura da seção (em planta) ou da largura (em elevação).</summary>
        public static string CutEndByAngle(Database db, Transaction tr, MemberGeo g, int end, double graus, bool planta)
        {
            if (Math.Abs(graus) < 0.05) return ClearEndCut(db, tr, g, end) ? null : "A ponta já está no esquadro.";
            Point3d b0 = EndBase(g, end, out Vector3d d);
            Vector3d eixo = planta ? g.Y : g.X;
            Vector3d n = d.RotateBy(graus * Math.PI / 180, eixo);
            return CutEndByPlane(db, tr, g, end, b0, n, 0);
        }

        /// <summary>Corte pela face de outra peça: a face (das quatro do retângulo que envolve a seção) que olha para a peça cortada.</summary>
        public static string CutEndByFace(Database db, Transaction tr, MemberGeo g, int end, MemberGeo outra, double folga)
        {
            if (outra.Profile == null) return "A peça de referência não tem perfil.";
            EndBase(g, end, out Vector3d d);
            var offs = SectionOffsets(outra);
            Vector3d m = default; double best = -2;
            foreach (var cand in new[] { outra.X, -outra.X, outra.Y, -outra.Y })
                if (cand.DotProduct(d) > best) { best = cand.DotProduct(d); m = cand; }
            double fora = offs.Max(o => o.DotProduct(m));
            return CutEndByPlane(db, tr, g, end, outra.P1 + m * fora, m, folga);
        }

        /// <summary>Meia-esquadria: as duas pontas vão até o canto e são cortadas na bissetriz. Devolve o erro, ou null; avisos em <paramref name="avisos"/>.</summary>
        public static string Miter(Database db, Transaction tr, MemberGeo a, MemberGeo b, Point3d pickA, Point3d pickB, double folga, List<string> avisos)
        {
            if (a.Id == b.Id) return "Clique duas peças diferentes.";
            if (Math.Abs(a.Z.DotProduct(b.Z)) > 0.985) return "As duas peças estão quase alinhadas: não há canto para a meia-esquadria (use HN_CORTEPLANO ou HN_EMENDA).";
            double ta = ClosestParam(a.P1, a.Z, b.P1, b.Z), tb = ClosestParam(b.P1, b.Z, a.P1, a.Z);
            Point3d xa = a.P1 + a.Z * ta, xb = b.P1 + b.Z * tb, x = xa + (xb - xa) * 0.5;
            double desvio = xa.DistanceTo(xb);
            if (desvio > 1) avisos.Add($"As linhas das duas peças não se cruzam (passam a {desvio.ToString("0.#", Br)} mm uma da outra): o canto foi tomado no meio.");
            int ea = a.P1.DistanceTo(x) <= a.P2.DistanceTo(x) ? 1 : 2, eb = b.P1.DistanceTo(x) <= b.P2.DistanceTo(x) ? 1 : 2;
            Vector3d da = ea == 1 ? a.Z : -a.Z, dbb = eb == 1 ? b.Z : -b.Z;
            Vector3d n = da - dbb;
            if (n.Length < 0.26) return "As duas peças saem do canto quase na mesma direção.";
            n = n.GetNormal();
            string e1 = CutEndByPlane(db, tr, a, ea, x, n, folga / 2);
            if (e1 != null) return e1;
            return CutEndByPlane(db, tr, b, eb, x, -n, folga / 2);
        }

        /// <summary>Boca de lobo: a ponta é cortada pelo cilindro do tubo redondo de apoio (raio + folga). Devolve o erro, ou null.</summary>
        public static string Saddle(Database db, Transaction tr, MemberGeo g, int end, MemberGeo apoio, double folga, List<string> avisos)
        {
            if (g.Profile == null || apoio.Profile == null) return "Peça sem perfil.";
            if (apoio.Profile.Shape != ShapeKind.TC) return "A peça de apoio precisa ser tubo redondo.";
            if (g.Profile.Shape == ShapeKind.COMP) return "Perfil composto não aceita boca de lobo.";
            Point3d b0 = EndBase(g, end, out Vector3d d);
            Vector3d ax = apoio.Z; Point3d c = apoio.P1 + apoio.Y * apoio.YMid;
            double r = apoio.Profile.D / 2.0 + Math.Max(0, folga);
            Vector3d v = d - ax * d.DotProduct(ax);
            double A = v.DotProduct(v);
            if (A < 0.03) return "O tubo chega quase paralelo ao tubo de apoio.";
            double tMin = double.MaxValue; int fora = 0, total = 0;
            foreach (var o in SectionOffsets(g))
            {
                total++;
                Vector3d w0 = (b0 + o) - c, w = w0 - ax * w0.DotProduct(ax);
                double B = 2 * w.DotProduct(v), C = w.DotProduct(w) - r * r, disc = B * B - 4 * A * C;
                if (disc < 0) { fora++; continue; }
                tMin = Math.Min(tMin, (-B + Math.Sqrt(disc)) / (2 * A));
            }
            if (fora == total) return "A peça não encontra o tubo de apoio.";
            if (fora > 0) avisos.Add("Parte da seção passa por fora do tubo de apoio: a peça é mais larga que ele, ou está fora do eixo.");
            double resto = (end == 1 ? g.P2 : g.P1).DistanceTo(b0 + d * tMin);
            if (resto < 50) return "A boca de lobo come a peça inteira (sobram menos de 50 mm).";
            Point3d e = b0 + d * tMin;
            // cilindro nas coordenadas da peça depois de a ponta andar (a ponta 1 nova é "e"; a ponta 2 não muda a origem)
            Point3d o1 = end == 1 ? e : g.P1;
            Vector3d rel = c - o1;
            var cut = new EndCut { Kind = 'S', End = end, Px = rel.DotProduct(g.X), Py = rel.DotProduct(g.Y), Pz = rel.DotProduct(g.Z), Ax = ax.DotProduct(g.X), Ay = ax.DotProduct(g.Y), Az = ax.DotProduct(g.Z), R = r, Ext = -tMin };
            StoreEndCut(db, tr, g, end, e, cut);
            return null;
        }

        /// <summary>Tira o corte da ponta e devolve a ponta à posição original (no esquadro). False quando não havia corte.</summary>
        public static bool ClearEndCut(Database db, Transaction tr, MemberGeo g, int end)
        {
            var old = EndCuts.Parse(g.Data.EndCuts).FirstOrDefault(c => c.End == end);
            if (old == null) return false;
            Point3d b0 = EndBase(g, end, out Vector3d _);
            StoreEndCut(db, tr, g, end, b0, null);
            return true;
        }

        /// <summary>
        /// Prolonga (delta positivo) ou encurta (negativo) a peça só na ponta dada (2.16). Furos, recortes e cortes de ponta
        /// continuam no mesmo lugar físico; o corte da ponta mexida acompanha a ponta. Devolve o erro, ou null.
        /// </summary>
        public static string AdjustEnd(Database db, Transaction tr, MemberGeo g, int end, double delta, List<string> avisos = null)
        {
            if (g == null || g.Profile == null) return "Peça sem perfil no catálogo.";
            if (Math.Abs(delta) < 0.01) return "Valor zero: nada muda.";
            if (g.Length + delta < 50) return $"A peça tem {g.Length.ToString("0", Br)} mm: encurtando {(-delta).ToString("0.#", Br)} mm sobrariam menos de 50 mm.";
            var cuts = EndCuts.Parse(g.Data.EndCuts);
            if (end == 1)
            {
                // a origem das medidas (ponta 1) anda delta para trás: tudo o que é medido dela soma delta, menos o corte da própria ponta
                if (!string.IsNullOrEmpty(g.Data.Holes)) g.Data.Holes = MemberHoles.Serialize(MemberHoles.Parse(g.Data.Holes).Select(h => new MemberHole { Face = h.Face, X = h.X + delta, Y = h.Y, D = h.D, L = h.L, T = h.T }));
                if (!string.IsNullOrEmpty(g.Data.Cuts)) g.Data.Cuts = MemberCuts.Serialize(MemberCuts.Shift(g.Data.Cuts, delta, true));
                EndCuts.Shift(cuts.Where(c => c.End != 1), delta);
            }
            else EndCuts.Shift(cuts.Where(c => c.End == 2), delta);
            g.Data.EndCuts = EndCuts.Serialize(cuts);
            double novo = g.Length + delta;
            if (avisos != null)
            {
                if (MemberHoles.Parse(g.Data.Holes).Any(h => h.X < 0 || h.X > novo)) avisos.Add("Há furo que ficou fora da peça: confira com HN_FUROS.");
                if (MemberCuts.Parse(g.Data.Cuts).Any(c => c.X < -0.5 || c.X + c.Len > novo + 0.5)) avisos.Add("Há recorte que ficou fora da peça: refaça o recorte.");
                else if (!string.IsNullOrEmpty(g.Data.Cuts) && MemberCuts.Parse(g.Data.Cuts).Any(c => (end == 1 && Math.Abs(c.X - delta) < 0.5) || (end == 2 && Math.Abs(c.X + c.Len - g.Length) < 0.5)))
                    avisos.Add("O recorte desta ponta ficou no lugar antigo e não acompanha a ponta nova: refaça o recorte.");
                if (ConnsOfHosts(db, tr, new[] { g.Handle }).Count > 0) avisos.Add("A peça faz parte de ligação: as chapas e os parafusos não acompanham. Edite ou refaça a ligação.");
            }
            MoveEnd(db, tr, g, end, end == 1 ? g.P1 - g.Z * delta : g.P2 + g.Z * delta);
            return null;
        }
    }
}
