using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.9: mover eixo levando as peças e vigas secundárias entre dois apoios.</summary>
    public static class Macros29
    {
        /// <summary>Desloca as pontas indicadas em <paramref name="d"/>; a peça com as duas pontas no eixo anda inteira, a com uma só estica. Devolve quantas mudaram.</summary>
        public static int MoveEnds(Database db, Transaction tr, IEnumerable<EndMove> ends, Vector3d d)
        {
            var map = ends.ToDictionary(e => e.Handle, e => e);
            int n = 0;
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr).Cast<ObjectId>().ToList())
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null || !map.TryGetValue(br.Handle.ToString(), out var e)) continue;
                var g = MemberGeo.Read(tr, id);
                if (g == null) continue;
                var p1 = e.End1 ? g.P1 + d * e.Factor : g.P1; var p2 = e.End2 ? g.P2 + d * e.Factor : g.P2;
                if (p1.DistanceTo(p2) < 1) continue;      // a peça sumiria: fica como está
                br.UpgradeOpen();
                MemberFactory.Rebuild(db, tr, br, g.Data, p1, p2);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Vigas secundárias entre dois apoios paralelos: uma em cada fração do trecho comum dos apoios, com as pontas no eixo
        /// de cada apoio, na cota do topo. Devolve as peças criadas (vazio se os apoios não são paralelos ou não se sobrepõem).
        /// </summary>
        public static List<ObjectId> SecondaryBeams(Database db, Transaction tr, MemberGeo a, MemberGeo b, IList<double> fractions, string profile, string material, string role)
        {
            var r = new List<ObjectId>();
            var da = (a.P2 - a.P1).GetNormal(); var dbv = (b.P2 - b.P1).GetNormal();
            if (Math.Abs(da.DotProduct(dbv)) < 0.999) return r;
            // trecho comum, medido ao longo do apoio A
            double t0 = (b.P1 - a.P1).DotProduct(da), t1 = (b.P2 - a.P1).DotProduct(da);
            double lo = Math.Max(0, Math.Min(t0, t1)), hi = Math.Min(a.Length, Math.Max(t0, t1));
            if (hi - lo < 1) return r;
            foreach (double f in fractions)
            {
                var pa = a.P1 + da * (lo + (hi - lo) * f);
                var pb = b.P1 + dbv * (pa - b.P1).DotProduct(dbv);
                if (pa.DistanceTo(pb) < 1) continue;
                r.Add(MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = profile, Material = material, Justify = Justify.Topo, Role = role ?? "" }, pa, pb));
            }
            return r;
        }
    }
}
