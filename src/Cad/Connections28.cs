using System.Collections.Generic;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Cad
{
    public static partial class Connections
    {
        /// <summary>
        /// Marca onde a ligação é montada: <paramref name="bolts"/> vale para parafusos, chumbadores e esticadores;
        /// <paramref name="welds"/>, para as chapas. null = não mexe; "" = volta ao padrão. Devolve quantas peças mudaram.
        /// </summary>
        public static int SetSite(Database db, Transaction tr, string connId, string bolts, string welds, List<ObjectId> parts = null)
        {
            int n = 0;
            foreach (ObjectId id in parts ?? PartsOf(db, tr, connId))
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                var pd = DwgStore.ReadPart(br, tr);
                if (pd == null) continue;
                string novo = Erection.IsFastener(pd.Kind) ? bolts : pd.Kind == PartKind.Chapa ? welds : null;
                if (novo == null || novo == pd.Site) continue;
                pd.Site = novo;
                br.UpgradeOpen();
                DwgStore.WritePart(br, tr, pd);
                n++;
            }
            return n;
        }

        /// <summary>Os identificadores das ligações que têm peça ligada a alguma das barras dadas (pelo handle).</summary>
        public static List<string> ConnsOfHosts(Database db, Transaction tr, ICollection<string> handles)
        {
            var r = new List<string>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null) continue;
                var pd = DwgStore.ReadPart(br, tr);
                if (pd == null || string.IsNullOrEmpty(pd.ConnId) || r.Contains(pd.ConnId)) continue;
                foreach (var h in (pd.Hosts ?? "").Split(','))
                    if (h.Length > 0 && handles.Contains(h.Trim())) { r.Add(pd.ConnId); break; }
            }
            return r;
        }
    }
}
