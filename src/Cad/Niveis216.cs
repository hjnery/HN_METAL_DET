using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Níveis guardados no pilar (2.16): leva base e topo ao nível pedido e faz os pilares acompanharem o nível que mudou.</summary>
    public static class ColumnLevelOps
    {
        /// <summary>Pilar em pé (eixo vertical): devolve a ponta de baixo (1 ou 2) e as cotas da base e do topo. Peça inclinada devolve 0.</summary>
        public static int Vertical(MemberGeo g, out double zb, out double zt)
        {
            zb = Math.Min(g.P1.Z, g.P2.Z); zt = Math.Max(g.P1.Z, g.P2.Z);
            if (Math.Abs(g.Z.Z) < 0.9999) return 0;
            return g.P1.Z <= g.P2.Z ? 1 : 2;
        }

        /// <summary>
        /// Leva a base e/ou o topo do pilar para o nível e o deslocamento pedidos (null = não muda) e grava os nomes dos níveis.
        /// Devolve o erro, ou null.
        /// </summary>
        public static string SetColumnLevels(Database db, Transaction tr, MemberGeo g, IList<Level> levels, string nomeBase, double? offBase, string nomeTopo, double? offTopo, List<string> avisos = null)
        {
            int baixo = Vertical(g, out double zb, out double zt);
            if (baixo == 0) return "Pilar inclinado: os níveis só valem para pilar em pé.";
            var lb = ColumnLevels.Resolve(levels, nomeBase ?? g.Data.LevelBase, zb);
            var lt = ColumnLevels.Resolve(levels, nomeTopo ?? g.Data.LevelTop, zt);
            if (lb == null || lt == null) return "Não há níveis definidos (HN_NIVEIS).";
            double nzb = nomeBase != null || offBase.HasValue ? lb.Elevation + (offBase ?? (nomeBase != null ? 0 : zb - lb.Elevation)) : zb;
            double nzt = nomeTopo != null || offTopo.HasValue ? lt.Elevation + (offTopo ?? (nomeTopo != null ? 0 : zt - lt.Elevation)) : zt;
            if (nzt - nzb < 50) return $"O topo ({ColumnLevels.Describe(lt, nzt)}) precisa ficar acima da base ({ColumnLevels.Describe(lb, nzb)}).";
            g.Data.LevelBase = lb.Name; g.Data.LevelTop = lt.Name;
            bool mexeu = false;
            if (Math.Abs(nzb - zb) > 0.01) { var e = Connections.AdjustEnd(db, tr, g, baixo, zb - nzb, avisos); if (e != null) return e; mexeu = true; g = MemberGeo.Read(tr, g.Id); g.Data.LevelBase = lb.Name; g.Data.LevelTop = lt.Name; }
            if (Math.Abs(nzt - zt) > 0.01) { var e = Connections.AdjustEnd(db, tr, g, 3 - baixo, nzt - zt, avisos); if (e != null) return e; mexeu = true; }
            if (!mexeu) MemberFactory.Rebuild(db, tr, (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite), g.Data);   // só grava os nomes
            return null;
        }

        /// <summary>
        /// Depois do HN_NIVEIS: os pilares presos (pelo nome gravado) a um nível que mudou de cota acompanham o nível,
        /// mantendo o deslocamento de cada um. Devolve quantos pilares mudaram.
        /// </summary>
        public static int FollowLevels(Database db, Transaction tr, Dictionary<string, double> mudou, List<string> avisos = null)
        {
            int n = 0;
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr).Cast<ObjectId>().ToList())
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference; if (br == null) continue;
                var d = DwgStore.ReadMember(br, tr); if (d == null || d.Kind != MemberKind.Pilar) continue;
                double db_ = 0, dt = 0;
                bool tb = !string.IsNullOrEmpty(d.LevelBase) && mudou.TryGetValue(d.LevelBase, out db_);
                bool tt = !string.IsNullOrEmpty(d.LevelTop) && mudou.TryGetValue(d.LevelTop, out dt);
                if (!tb && !tt) continue;
                var g = MemberGeo.Read(tr, id);
                int baixo = Vertical(g, out _, out _); if (baixo == 0) continue;
                if (g.Length - (tb ? db_ : 0) + (tt ? dt : 0) < 50) { avisos?.Add($"Pilar {d.Mark ?? d.Profile}: ficaria sem comprimento; não foi mexido."); continue; }
                // primeiro a ponta que alonga, para a peça nunca passar por comprimento negativo
                var passos = new List<Tuple<int, double>>();
                if (tb) passos.Add(Tuple.Create(baixo, -db_));
                if (tt) passos.Add(Tuple.Create(3 - baixo, dt));
                foreach (var p in passos.OrderByDescending(x => x.Item2))
                {
                    if (Math.Abs(p.Item2) < 0.01) continue;
                    Connections.AdjustEnd(db, tr, g, p.Item1, p.Item2, avisos);
                    g = MemberGeo.Read(tr, id);
                }
                n++;
            }
            return n;
        }

        /// <summary>Quantos pilares estão presos (pelo nome gravado) a algum dos níveis dados.</summary>
        public static int CountAttached(Database db, Transaction tr, ICollection<string> nomes)
        {
            int n = 0;
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference; if (br == null) continue;
                var d = DwgStore.ReadMember(br, tr);
                if (d != null && d.Kind == MemberKind.Pilar && (nomes.Contains(d.LevelBase ?? "") || nomes.Contains(d.LevelTop ?? ""))) n++;
            }
            return n;
        }
    }
}
