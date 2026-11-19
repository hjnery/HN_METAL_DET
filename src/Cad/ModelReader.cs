using System.Linq;
using System.Collections.Generic;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Monta o retrato do desenho (projeto + peças) para o roteiro, avisos e listas.</summary>
    public static class ModelReader
    {
        /// <summary>Matriz da peça (local → mundo) por linhas, a partir do sistema de coordenadas do bloco.</summary>
        static double[] Rows(Matrix3d m)
        {
            var cs = m.CoordinateSystem3d;
            Point3d o = cs.Origin; Vector3d x = cs.Xaxis, y = cs.Yaxis, z = cs.Zaxis;
            return new[] { x.X, y.X, z.X, o.X, x.Y, y.Y, z.Y, o.Y, x.Z, y.Z, z.Z, o.Z, 0, 0, 0, 1.0 };
        }

        public static ModelSnapshot Snapshot(Database db)
        {
            var s = new ModelSnapshot();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                s.Project = DwgStore.LoadProject(db, tr);
                s.UnitsAreMm = db.Insunits == UnitsValue.Millimeters || db.Insunits == UnitsValue.Undefined;
                s.UnitsName = db.Insunits.ToString();
                var ms = DwgStore.ModelSpace(db, tr);
                foreach (ObjectId id in ms)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null || br.IsErased) continue;
                    var dict = DwgStore.ReadDict(br, tr);
                    if (dict == null) continue;
                    if (PartData.IsPartDict(dict))
                    {
                        var o = Point3d.Origin.TransformBy(br.BlockTransform);
                        var ps = new PartSnap { Handle = br.Handle.ToString(), Data = PartData.FromDict(dict), X = o.X, Y = o.Y, Z = o.Z, M = Rows(br.BlockTransform) };
                        try
                        {
                            // caixa do sólido no sistema local do bloco (para peças sem forma gravada, ex.: telhas, desenhos antigos)
                            var def = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                            foreach (ObjectId eid in def)
                            {
                                var so = tr.GetObject(eid, OpenMode.ForRead) as Solid3d;
                                if (so == null) continue;
                                var ex = so.GeometricExtents;
                                ps.LocalMin = new[] { ex.MinPoint.X, ex.MinPoint.Y, ex.MinPoint.Z };
                                ps.LocalMax = new[] { ex.MaxPoint.X, ex.MaxPoint.Y, ex.MaxPoint.Z };
                                break;
                            }
                        }
                        catch { }
                        s.Parts.Add(ps);
                        continue;
                    }
                    var m = MemberData.FromDict(dict);
                    MemberFactory.Ends(br, m, out Point3d p1, out Point3d p2, out bool dist);
                    s.Members.Add(new MemberSnap
                    {
                        Handle = br.Handle.ToString(),
                        Data = m,
                        X1 = p1.X, Y1 = p1.Y, Z1 = p1.Z,
                        X2 = p2.X, Y2 = p2.Y, Z2 = p2.Z,
                        Distorted = dist
                    });
                }
                tr.Commit();
            }
            // marcas de peça: iguais recebem a mesma, as já gravadas são respeitadas
            Marks.Assign(s.Members.Select(m => m.Data).ToList());
            return s;
        }

        /// <summary>Peças (ObjectIds) de uma seleção, ignorando o resto.</summary>
        public static List<ObjectId> MembersIn(Database db, IEnumerable<ObjectId> ids)
        {
            var list = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && DwgStore.IsMember(e, tr)) list.Add(id);
                }
                tr.Commit();
            }
            return list;
        }
    }
}
