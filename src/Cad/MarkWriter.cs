using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Cad
{
    /// <summary>
    /// Grava nas peças do desenho as marcas calculadas (Marks). Depois de gravada, a marca não muda mais sozinha:
    /// peça nova igual a uma existente herda a marca dela; peça nova diferente recebe o próximo número livre.
    /// </summary>
    public static class MarkWriter
    {
        /// <summary>Devolve quantas peças receberam marca agora. renumber = apaga todas as marcas antes (renumeração geral).</summary>
        public static int Apply(Database db, Transaction tr, bool renumber = false)
        {
            var items = new List<KeyValuePair<BlockReference, MemberData>>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null || br.IsErased || !DwgStore.IsMember(br, tr)) continue;
                var m = DwgStore.ReadMember(br, tr);
                if (m == null) continue;
                // o comprimento gravado pode estar velho (peça esticada): vale o da peça no desenho
                try { MemberFactory.Ends(br, m, out var p1, out var p2, out bool _); m.Length = p1.DistanceTo(p2); } catch { }
                items.Add(new KeyValuePair<BlockReference, MemberData>(br, m));
            }
            var before = items.Select(kv => kv.Value.Mark ?? "").ToList();
            if (renumber) foreach (var kv in items) kv.Value.Mark = "";
            Marks.Assign(items.Select(kv => kv.Value).ToList());
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if ((items[i].Value.Mark ?? "") == before[i]) continue;
                var br = items[i].Key;
                if (!br.IsWriteEnabled) br.UpgradeOpen();
                DwgStore.WriteMember(br, tr, items[i].Value);
                n++;
            }
            return n;
        }
    }
}
