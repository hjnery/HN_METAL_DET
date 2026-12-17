using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.6: editar peças (inverter, unir, quebrar, copiar por vãos) e chapa avulsa.</summary>
    public static partial class Connections
    {
        /// <summary>Troca as pontas da peça: a seção vira de lado (a abertura do U, Ue ou cantoneira passa para o outro lado); a alma fica onde está.</summary>
        public static void FlipMember(Database db, Transaction tr, MemberGeo g)
        {
            var br = (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite);
            Point3d a = g.P1, b = g.P2;
            // perfil aberto para um lado: o giro é em torno do meio da seção; o eixo recua para a alma continuar no mesmo lugar
            var s = g.Profile?.Shape;
            if (s == ShapeKind.U || s == ShapeKind.UD || s == ShapeKind.UE || s == ShapeKind.L)
            {
                var d = g.X * -(g.Bf - (s == ShapeKind.U ? g.Profile.Tw : g.Profile.T));
                a += d; b += d;
            }
            if (!string.IsNullOrEmpty(g.Data.EndCuts))   // cortes de ponta: acompanham a peça (a linha de inserção pode ter recuado em x)
            {
                double xs = (a - g.P1).DotProduct(g.X);
                var ecs = EndCuts.Parse(g.Data.EndCuts);
                foreach (var c in ecs) { if (c.Kind == 'P' && Math.Abs(c.Nz) > 1e-9) c.Z += c.Nx * xs / c.Nz; c.Px -= xs; }
                g.Data.EndCuts = EndCuts.Reverse(EndCuts.Serialize(ecs), g.Length);
            }
            g.Data.RotationDeg = -g.Data.RotationDeg;
            if (!string.IsNullOrEmpty(g.Data.Holes))   // os furos acompanham: a distância passa a contar da outra ponta e o lado das mesas troca
                g.Data.Holes = MemberHoles.Serialize(MemberHoles.Parse(g.Data.Holes).Select(h => new MemberHole { Face = h.Face, X = g.Length - h.X, Y = h.Face == 'A' ? h.Y : -h.Y, D = h.D, L = h.L, T = h.T }));
            if (!string.IsNullOrEmpty(g.Data.Cuts)) g.Data.Cuts = MemberCuts.Reverse(g.Data.Cuts, g.Length);
            MemberFactory.Rebuild(db, tr, br, g.Data, newP1: b, newP2: a);
        }

        /// <summary>
        /// Une peças alinhadas, do mesmo perfil, aço, alinhamento e giro, que estão ponta com ponta (folga até
        /// <paramref name="maxGap"/>). A primeira de cada sequência é esticada e as outras são apagadas.
        /// Devolve quantas peças foram absorvidas.
        /// </summary>
        public static int JoinMembers(Database db, Transaction tr, IList<MemberGeo> geos, double maxGap, List<string> msgs)
        {
            int joined = 0;
            var rest = geos.Where(g => g != null && g.Profile != null).ToList();
            while (rest.Count > 0)
            {
                var first = rest[0]; rest.RemoveAt(0);
                Vector3d z = first.Z;
                // candidatas: mesmas características e no mesmo eixo
                var same = rest.Where(g => g.Profile.Name == first.Profile.Name && g.Data.Material == first.Data.Material && g.Data.Justify == first.Data.Justify
                                        && Math.Abs(Math.Abs(g.Z.DotProduct(z)) - 1) < 1e-6 && OnAxis(first, g.P1) && OnAxis(first, g.P2)
                                        && SameSection(first, g)).ToList();
                if (same.Count == 0) continue;
                double lo = 0, hi = first.Length; bool grew = true; var used = new List<MemberGeo>();
                while (grew)
                {
                    grew = false;
                    foreach (var g in same.Except(used).ToList())
                    {
                        double a = (g.P1 - first.P1).DotProduct(z), b = (g.P2 - first.P1).DotProduct(z);
                        double g0 = Math.Min(a, b), g1 = Math.Max(a, b);
                        if (g0 >= hi - 1 && g0 - hi <= maxGap) { hi = g1; used.Add(g); grew = true; }
                        else if (g1 <= lo + 1 && lo - g1 <= maxGap) { lo = g0; used.Add(g); grew = true; }
                    }
                }
                if (used.Count == 0) continue;
                Point3d p1 = first.P1 + z * lo, p2 = first.P1 + z * hi;
                if (!string.IsNullOrEmpty(first.Data.Holes) || used.Any(g => !string.IsNullOrEmpty(g.Data.Holes)))   // furos avulsos: todos passam para a peça única
                {
                    var all = MemberHoles.Parse(first.Data.Holes).Select(h => new MemberHole { Face = h.Face, X = h.X - lo, Y = h.Y, D = h.D, L = h.L, T = h.T }).ToList();
                    foreach (var g in used)
                    {
                        bool same2 = g.Z.DotProduct(z) > 0; double g0 = (g.P1 - first.P1).DotProduct(z);
                        all.AddRange(MemberHoles.Parse(g.Data.Holes).Select(h => new MemberHole { Face = h.Face, X = g0 + (same2 ? h.X : -h.X) - lo, Y = same2 || h.Face == 'A' ? h.Y : -h.Y, D = h.D, L = h.L, T = h.T }));
                    }
                    first.Data.Holes = MemberHoles.Serialize(all);
                }
                if (!string.IsNullOrEmpty(first.Data.Cuts) || used.Any(g => !string.IsNullOrEmpty(g.Data.Cuts)))   // recortes: todos passam para a peça única
                {
                    var cs = MemberCuts.Shift(first.Data.Cuts, -lo, true).ToList();
                    foreach (var g in used) { bool same3 = g.Z.DotProduct(z) > 0; cs.AddRange(MemberCuts.Shift(g.Data.Cuts, (g.P1 - first.P1).DotProduct(z) - lo, same3)); }
                    first.Data.Cuts = MemberCuts.Serialize(cs);
                }
                if (!string.IsNullOrEmpty(first.Data.EndCuts))   // cortes de ponta: só ficam os das pontas que continuam sendo pontas
                    first.Data.EndCuts = EndCuts.Serialize(EndCuts.Shift(EndCuts.Parse(first.Data.EndCuts).Where(c => c.End == 1 ? Math.Abs(lo) < 0.5 : Math.Abs(hi - first.Length) < 0.5), -lo));
                var br = (BlockReference)tr.GetObject(first.Id, OpenMode.ForWrite);
                MemberFactory.Rebuild(db, tr, br, first.Data, newP1: p1, newP2: p2);
                foreach (var g in used) { ((BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite)).Erase(); rest.Remove(g); joined++; }
            }
            if (joined == 0) msgs?.Add("Nada para unir: as peças precisam ser do mesmo perfil e aço, estar alinhadas e ponta com ponta.");
            return joined;
        }

        static bool OnAxis(MemberGeo a, Point3d p)
        {
            Vector3d v = p - a.P1;
            return (v - a.Z * v.DotProduct(a.Z)).Length < 1.0;
        }

        /// <summary>A seção fica igual depois de unir: mesma direção da alma e, se a peça está invertida, perfil simétrico.</summary>
        static bool SameSection(MemberGeo a, MemberGeo b)
        {
            if (Math.Abs(Math.Abs(a.Y.DotProduct(b.Y)) - 1) > 1e-4) return false;
            bool sim = a.Profile.Shape == ShapeKind.I || a.Profile.Shape == ShapeKind.TR || a.Profile.Shape == ShapeKind.TC || a.Profile.Shape == ShapeKind.BR || a.Profile.Shape == ShapeKind.FB;
            return sim ? (a.Y.DotProduct(b.Y) > 0 || a.Data.Justify == Justify.Centro) : a.X.DotProduct(b.X) > 0.9999 && a.Y.DotProduct(b.Y) > 0.9999;
        }

        /// <summary>Copia as peças para cada deslocamento dado (as ligações não são copiadas). Devolve as peças novas.</summary>
        public static List<ObjectId> CopyMembers(Database db, Transaction tr, IEnumerable<MemberGeo> geos, Vector3d dir, IEnumerable<double> offsets)
        {
            var ids = new List<ObjectId>();
            dir = dir.GetNormal();
            foreach (double o in offsets.Where(x => Math.Abs(x) > 0.5))
                foreach (var g in geos)
                    ids.Add(MemberFactory.Create(db, tr, g.Data.CloneWithNewId(), g.P1 + dir * o, g.P2 + dir * o));
            return ids;
        }

        static string V3s(Vector3d v) => string.Join(";", new[] { v.X, v.Y, v.Z }.Select(x => x.ToString("R", CultureInfo.InvariantCulture)));
        static bool V3p(string s, out double x, out double y, out double z)
        {
            x = y = z = 0; var a = (s ?? "").Split(';');
            return a.Length == 3 && double.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && double.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && double.TryParse(a[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
        }

        /// <summary>Chapa avulsa: canto em <paramref name="o"/>, largura ao longo de x, comprimento ao longo de y. Guarda a posição para poder editar.</summary>
        public static List<CheckItem> LoosePlate(Database db, Transaction tr, Point3d o, Vector3d x, Vector3d y, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.LoosePlate;
            var checks = ConnectionDefs.Get(T).Check(p);
            double B = p.Num("B"), L = p.Num("L"), t = p.Num("t");
            if (B <= 0 || L <= 0 || t <= 0) return checks;
            var b = Catalog.FindBolt(p["paraf"]);
            var hs = b != null ? ConnectionDefs.LoosePlateHoles(p) : new List<P2>();
            double hole = b != null ? b.D + 1.5 : 0;
            var pl = new Pl(o, x, y, x.CrossProduct(y));
            p["_o"] = V3s(o.GetAsVector()); p["_x"] = V3s(pl.X); p["_y"] = V3s(pl.Y);
            var pd = PlatePart(connId, T, t, B, L, HolesArea(hs.Count, hole));
            if (hs.Count > 0) pd.Spec += $" ({hs.Count} furos Ø{hole.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"))})";
            Main(pd, p, "", checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, B, L), t, hs.Select(h => Tuple.Create(h, hole)).ToList()), pl.Frame);
            return checks;
        }

        /// <summary>Refaz a chapa avulsa na mesma posição com parâmetros novos (edição). Null se a posição gravada se perdeu.</summary>
        public static List<CheckItem> RebuildLoosePlate(Database db, Transaction tr, string oldId, ConnParams p, string newId)
        {
            if (!V3p(p["_o"], out double ox, out double oy, out double oz) || !V3p(p["_x"], out double xx, out double xy, out double xz) || !V3p(p["_y"], out double yx, out double yy, out double yz)) return null;
            Erase(db, tr, oldId);
            return LoosePlate(db, tr, new Point3d(ox, oy, oz), new Vector3d(xx, xy, xz), new Vector3d(yx, yy, yz), p, newId);
        }
    }
}
