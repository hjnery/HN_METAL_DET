using System;
using System.Collections.Generic;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Cria e refaz peças lineares.
    /// Cada peça é uma referência de bloco (anônimo) que contém o sólido 3D em coordenadas locais:
    /// seção no plano XY local, extrudada ao longo de +Z local. O BlockTransform guarda a posição,
    /// então MOVER/COPIAR/GIRAR/ESPELHAR do CAD funcionam e as pontas são sempre lidas da peça.
    /// </summary>
    public static class MemberFactory
    {
        /// <summary>Sistema local da peça: origem em p1, Z ao longo da peça, Y = "para cima" da seção.</summary>
        public static Matrix3d Frame(Point3d p1, Point3d p2, double rotationDeg)
        {
            Vector3d z = (p2 - p1).GetNormal();
            Vector3d up;
            if (Math.Abs(z.DotProduct(Vector3d.ZAxis)) > 0.999)
                up = Vector3d.YAxis;                       // peça vertical (pilar): alma ao longo de Y
            else
                up = (Vector3d.ZAxis - z * z.DotProduct(Vector3d.ZAxis)).GetNormal(); // vertical projetada
            if (Math.Abs(rotationDeg) > 1e-9)
                up = up.RotateBy(rotationDeg * Math.PI / 180.0, z);
            Vector3d x = up.CrossProduct(z).GetNormal();
            Vector3d y = z.CrossProduct(x).GetNormal();
            return Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                p1, x, y, z);
        }

        /// <summary>Pontas atuais da peça, lidas do BlockTransform.</summary>
        public static void Ends(BlockReference br, MemberData m, out Point3d p1, out Point3d p2, out bool distorted)
        {
            Matrix3d mt = br.BlockTransform;
            p1 = Point3d.Origin.TransformBy(mt);
            Vector3d zl = Vector3d.ZAxis.TransformBy(mt);
            Vector3d xl = Vector3d.XAxis.TransformBy(mt);
            Vector3d yl = Vector3d.YAxis.TransformBy(mt);
            distorted = Math.Abs(zl.Length - 1) > 1e-4 || Math.Abs(xl.Length - 1) > 1e-4 || Math.Abs(yl.Length - 1) > 1e-4;
            // comprimento real = comprimento gravado × escala ao longo do eixo (se alguém escalou)
            p2 = p1 + zl.GetNormal() * (m.Length * zl.Length);
        }

        /// <summary>Lança uma peça nova. Retorna o ObjectId da referência.</summary>
        public static ObjectId Create(Database db, Transaction tr, MemberData m, Point3d p1, Point3d p2)
        {
            double len = p1.DistanceTo(p2);
            if (len < 1.0) throw new InvalidOperationException("As duas pontas são o mesmo ponto.");
            var prof = Catalog.Find(m.Profile);
            if (prof == null) throw new InvalidOperationException($"Perfil \"{m.Profile}\" não está no catálogo.");

            m.Length = Math.Round(len, 1);
            ObjectId defId = CreateDefinition(db, tr, prof, m.Justify, m.Length, m.Machining);

            var ms = DwgStore.ModelSpace(db, tr, OpenMode.ForWrite);
            var br = new BlockReference(Point3d.Origin, defId);
            br.SetDatabaseDefaults(db);
            br.Layer = DwgStore.LayerFor(m);
            br.BlockTransform = Frame(p1, p2, m.RotationDeg);
            ObjectId id = ms.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);
            DwgStore.WriteMember(br, tr, m);
            return id;
        }

        /// <summary>Refaz a peça com os dados atuais (perfil, giro, alinhamento), mantendo as pontas.</summary>
        public static void Rebuild(Database db, Transaction tr, BlockReference br, MemberData m, Point3d? newP1 = null, Point3d? newP2 = null)
        {
            Ends(br, m, out var p1, out var p2, out _);
            if (newP1.HasValue) p1 = newP1.Value;
            if (newP2.HasValue) p2 = newP2.Value;
            var prof = Catalog.Find(m.Profile);
            if (prof == null) throw new InvalidOperationException($"Perfil \"{m.Profile}\" não está no catálogo.");

            m.Length = Math.Round(p1.DistanceTo(p2), 1);
            ObjectId oldDef = br.BlockTableRecord;
            ObjectId newDef = CreateDefinition(db, tr, prof, m.Justify, m.Length, m.Machining);

            if (!br.IsWriteEnabled) br.UpgradeOpen();
            br.BlockTableRecord = newDef;
            br.BlockTransform = Frame(p1, p2, m.RotationDeg);
            br.Layer = DwgStore.LayerFor(m);
            DwgStore.WriteMember(br, tr, m);

            // apaga a definição antiga se ninguém mais usa (cópias compartilham a mesma)
            var old = (BlockTableRecord)tr.GetObject(oldDef, OpenMode.ForRead);
            if (old.IsAnonymous && old.GetBlockReferenceIds(true, false).Count == 0)
            {
                old.UpgradeOpen();
                old.Erase();
            }
        }

        // peças iguais (perfil, alinhamento e comprimento) compartilham a mesma definição: desenho mais leve e rápido
        static readonly Dictionary<string, ObjectId> DefCache = new Dictionary<string, ObjectId>();

        static ObjectId CreateDefinition(Database db, Transaction tr, Profile prof, Justify j, double length, string holes = null)
        {
            string key = db.GetHashCode() + "|" + prof.Name + "|" + j + "|" + Math.Round(length, 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
                + (string.IsNullOrEmpty(holes) ? "" : "|" + holes);
            if (DefCache.TryGetValue(key, out var cached) && !cached.IsNull && !cached.IsErased && cached.Database == db)
            {
                try { if (tr.GetObject(cached, OpenMode.ForRead) is BlockTableRecord) return cached; } catch { }
            }
            var created = CreateDefinitionNew(db, tr, prof, j, length, holes);
            DefCache[key] = created;
            return created;
        }

        static ObjectId CreateDefinitionNew(Database db, Transaction tr, Profile prof, Justify j, double length, string holes)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var btr = new BlockTableRecord();
            try { btr.Name = "*U"; }
            catch { btr.Name = "HN_PECA_" + Guid.NewGuid().ToString("N").Substring(0, 10); }
            btr.Origin = Point3d.Origin;
            ObjectId id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            Solid3d solid = BuildSolid(prof, j, length, holes);
            solid.SetDatabaseDefaults(db);
            solid.Layer = "0";
            solid.ColorIndex = 0; // PorBloco: pega a cor da camada da peça
            btr.AppendEntity(solid);
            tr.AddNewlyCreatedDBObject(solid, true);
            return id;
        }

        /// <summary>Sólido da seção extrudado em +Z local.</summary>
        public static Solid3d BuildSolid(Profile prof, Justify j, double length, string memberHoles = null)
        {
            Solid3d result = null;
            var holes = new List<Solid3d>();
            foreach (var loop in HnMetal.Core.SectionGeometry.Loops(prof, j))
            {
                Solid3d s = ExtrudeLoop(loop, length);
                if (loop.Hole) holes.Add(s);
                else if (result == null) result = s;
                else { result.BooleanOperation(BooleanOperationType.BoolUnite, s); s.Dispose(); }
            }
            if (result == null) throw new InvalidOperationException("Seção sem contorno: " + prof.Name);
            foreach (var h in holes)
            {
                result.BooleanOperation(BooleanOperationType.BoolSubtract, h);
                h.Dispose();
            }
            // furos avulsos da peça (HN_FURO): cilindros subtraídos na alma ou nas mesas
            // "furos#recortes" (MemberData.Machining): os recortes vêm depois do #
            string memberCuts = null;
            if (memberHoles != null && memberHoles.IndexOf('#') >= 0) { memberCuts = memberHoles.Substring(memberHoles.IndexOf('#') + 1); memberHoles = memberHoles.Substring(0, memberHoles.IndexOf('#')); }
            // "furos#recortes#cortes de ponta" (2.15): plano = meio-espaço retirado; boca de lobo = cilindro do tubo de apoio
            if (memberCuts != null && memberCuts.IndexOf('#') >= 0)
            {
                string ends = memberCuts.Substring(memberCuts.IndexOf('#') + 1); memberCuts = memberCuts.Substring(0, memberCuts.IndexOf('#'));
                double big = 12 * (prof.D + Math.Max(prof.Bf, prof.D)) + 300;
                foreach (var ec in EndCuts.Parse(ends))
                {
                    Solid3d cut;
                    if (ec.Kind == 'S')
                    {
                        var c = new Point3d(ec.Px, ec.Py, ec.Pz); var ax = new Vector3d(ec.Ax, ec.Ay, ec.Az);
                        if (ax.Length < 1e-6 || ec.R <= 0) continue;
                        ax = ax.GetNormal();
                        cut = PartFactory.CylinderBetween(ec.R, c - ax * big, c + ax * big);
                    }
                    else
                    {
                        var nrm = new Vector3d(ec.Nx, ec.Ny, ec.Nz);
                        if (nrm.Length < 1e-6) continue;
                        nrm = nrm.GetNormal();
                        var q = new Point3d(0, 0, ec.Z);
                        cut = PartFactory.CylinderBetween(big, q, q - nrm * big);     // disco grosso com a face no plano: tudo o que está do lado de fora sai
                    }
                    result.BooleanOperation(BooleanOperationType.BoolSubtract, cut);
                    cut.Dispose();
                }
            }
            if (!string.IsNullOrEmpty(memberCuts))
            {
                double dy = j == Justify.Topo ? -prof.D / 2.0 : j == Justify.Base ? prof.D / 2.0 : 0;
                double w = Math.Max(prof.Bf, prof.D) + 10;
                foreach (var c in MemberCuts.Parse(memberCuts))
                {
                    bool e1 = c.AtEnd1, e2 = c.AtEnd2(length);
                    double r = c.Radius(length), z0 = e1 ? -1 : c.X, z1 = e2 ? length + 1 : c.X + c.Len;
                    bool cima = c.Side == 'C';
                    // y da borda de fora (com 1 mm de sobra) e do fundo do recorte
                    double fora = (cima ? prof.D / 2.0 + 1 : -prof.D / 2.0 - 1) + dy, fundo = (cima ? prof.D / 2.0 - c.Depth : -prof.D / 2.0 + c.Depth) + dy;
                    double raso = fundo + (cima ? r : -r);                    // fundo sem a faixa dos cantos arredondados
                    var cut = PartFactory.Box(-w, Math.Min(fora, raso), z0, 2 * w, Math.Abs(fora - raso), z1 - z0);
                    if (r > 0.05)
                    {
                        double za = e1 ? z0 : z0 + r, zb = e2 ? z1 : z1 - r;
                        if (zb - za > 0.05)
                        {
                            var meio = PartFactory.Box(-w, Math.Min(fundo, raso), za, 2 * w, Math.Abs(fundo - raso), zb - za);
                            cut.BooleanOperation(BooleanOperationType.BoolUnite, meio); meio.Dispose();
                        }
                        foreach (double zc in new[] { e1 ? double.NaN : z0 + r, e2 ? double.NaN : z1 - r })
                        {
                            if (double.IsNaN(zc)) continue;
                            var cyl = PartFactory.CylinderBetween(r, new Point3d(-w, raso, zc), new Point3d(w, raso, zc));
                            cut.BooleanOperation(BooleanOperationType.BoolUnite, cyl); cyl.Dispose();
                        }
                    }
                    result.BooleanOperation(BooleanOperationType.BoolSubtract, cut);
                    cut.Dispose();
                }
            }
            if (!string.IsNullOrEmpty(memberHoles))
            {
                double dy = j == Justify.Topo ? -prof.D / 2.0 : j == Justify.Base ? prof.D / 2.0 : 0;
                foreach (var mh in MemberHoles.Parse(memberHoles))
                {
                    var c = MemberHoles.Cut(prof, mh);
                    if (c == null) continue;
                    var k = c.Value;
                    Point3d a = k.AlongX ? new Point3d(k.A0, k.U + dy, mh.X) : new Point3d(k.U, k.A0 + dy, mh.X);
                    Point3d b = k.AlongX ? new Point3d(k.A1, k.U + dy, mh.X) : new Point3d(k.U, k.A1 + dy, mh.X);
                    if (mh.Oblong)
                    {
                        // rasgo: dois cilindros nas pontas e uma caixa entre eles; "ao longo" anda em Z, "transversal" na outra coordenada da face
                        double meio = (mh.L - mh.D) / 2.0, uy = k.U + (k.AlongX ? dy : 0);
                        foreach (int sg in new[] { -1, 1 })
                        {
                            double dz = mh.T ? 0 : sg * meio, du = mh.T ? sg * meio : 0;
                            Point3d a2 = k.AlongX ? new Point3d(k.A0, uy + du, mh.X + dz) : new Point3d(k.U + du, k.A0 + dy, mh.X + dz);
                            Point3d b2 = k.AlongX ? new Point3d(k.A1, uy + du, mh.X + dz) : new Point3d(k.U + du, k.A1 + dy, mh.X + dz);
                            var c2 = PartFactory.CylinderBetween(mh.D / 2.0, a2, b2);
                            result.BooleanOperation(BooleanOperationType.BoolSubtract, c2); c2.Dispose();
                        }
                        double hu = mh.T ? meio : mh.D / 2.0, hz = mh.T ? mh.D / 2.0 : meio;
                        var cx = k.AlongX ? PartFactory.Box(k.A0, uy - hu, mh.X - hz, k.A1 - k.A0, 2 * hu, 2 * hz)
                                          : PartFactory.Box(k.U - hu, k.A0 + dy, mh.X - hz, 2 * hu, k.A1 - k.A0, 2 * hz);
                        result.BooleanOperation(BooleanOperationType.BoolSubtract, cx); cx.Dispose();
                        continue;
                    }
                    var cyl = PartFactory.CylinderBetween(mh.D / 2.0, a, b);
                    result.BooleanOperation(BooleanOperationType.BoolSubtract, cyl);
                    cyl.Dispose();
                }
            }
            return result;
        }

        static Solid3d ExtrudeLoop(Loop loop, double length)
        {
            Curve curve;
            if (loop.IsCircle)
                curve = new Circle(new Point3d(loop.Center.X, loop.Center.Y, 0), Vector3d.ZAxis, loop.Radius);
            else
            {
                var pl = new Polyline();
                for (int i = 0; i < loop.Points.Count; i++)
                    pl.AddVertexAt(i, new Point2d(loop.Points[i].X, loop.Points[i].Y), 0, 0, 0);
                pl.Closed = true;
                curve = pl;
            }
            var curves = new DBObjectCollection { curve };
            DBObjectCollection regions = Region.CreateFromCurves(curves);
            if (regions.Count == 0) throw new InvalidOperationException("Não consegui fechar a seção.");
            var region = (Region)regions[0];
            var solid = new Solid3d();
            solid.Extrude(region, length, 0.0);
            foreach (DBObject o in regions) o.Dispose();
            curve.Dispose();
            return solid;
        }
    }
}
