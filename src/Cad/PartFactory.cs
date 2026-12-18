using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>Geometria de uma peça linear já lançada: pontas, sistema local e faixa da seção.</summary>
    public class MemberGeo
    {
        public ObjectId Id;
        public string Handle;
        public MemberData Data;
        public Profile Profile;
        public Point3d P1, P2;
        public Vector3d X, Y, Z;    // X = largura da seção, Y = altura ("cima" da seção), Z = eixo da peça
        public double YBottom;       // y da face de baixo da seção no sistema local (depende do alinhamento)

        public double Length => P1.DistanceTo(P2);
        public double D => Profile?.D ?? 0;
        public double Bf => Profile?.Bf ?? 0;
        public double YTop => YBottom + D;
        public double YMid => YBottom + D / 2;

        /// <summary>Ponto no sistema local da peça: x (largura), y (altura, com o alinhamento), z (ao longo).</summary>
        public Point3d At(double x, double y, double z) => P1 + X * x + Y * y + Z * z;

        /// <summary>Distância ao longo da peça do ponto mais próximo de p.</summary>
        public double Param(Point3d p) => (p - P1).DotProduct(Z);

        public static MemberGeo Read(Transaction tr, ObjectId id)
        {
            var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
            if (br == null) return null;
            var m = DwgStore.ReadMember(br, tr);
            if (m == null) return null;
            MemberFactory.Ends(br, m, out var p1, out var p2, out _);
            var mt = MemberFactory.Frame(p1, p2, m.RotationDeg);
            var g = new MemberGeo
            {
                Id = id, Handle = br.Handle.ToString(), Data = m, Profile = Catalog.Find(m.Profile), P1 = p1, P2 = p2,
                X = Vector3d.XAxis.TransformBy(mt).GetNormal(),
                Y = Vector3d.YAxis.TransformBy(mt).GetNormal(),
                Z = Vector3d.ZAxis.TransformBy(mt).GetNormal()
            };
            double d = g.D;
            g.YBottom = m.Justify == Justify.Topo ? -d : m.Justify == Justify.Centro ? -d / 2 : 0;
            return g;
        }

        public bool IsVertical => Math.Abs(Z.DotProduct(Vector3d.ZAxis)) > 0.99;
        public Point3d Bottom => P1.Z <= P2.Z ? P1 : P2;
        public Point3d Top => P1.Z <= P2.Z ? P2 : P1;
    }

    /// <summary>Cria as peças de ligação (blocos com sólido em coordenadas locais) e as formas básicas.</summary>
    public static class PartFactory
    {
        // ------------------------------------------------ forma paramétrica (para as vistas 2D próprias)
        // Cada sólido criado aqui leva uma descrição simples: PL (chapa), CY (cilindro em Z), CB (cilindro entre
        // pontos), BX (caixa); uniões juntam com '&'. Ela é gravada na peça e o motor 2D desenha a partir dela.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Solid3d, string> Shapes =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Solid3d, string>();
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.###", Inv);

        static Solid3d Tag(Solid3d s, string shape)
        {
            Shapes.Remove(s);
            if (shape != null) Shapes.Add(s, shape);
            return s;
        }

        public static string ShapeOf(Solid3d s) => s != null && Shapes.TryGetValue(s, out var v) ? v : null;

        /// <summary>Grava a peça: sólido em coordenadas locais + sistema local → referência de bloco.</summary>
        public static ObjectId Create(Database db, Transaction tr, PartData pd, Solid3d localSolid, Matrix3d frame)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var btr = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            ObjectId defId = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            localSolid.SetDatabaseDefaults(db);
            localSolid.Layer = "0";
            localSolid.ColorIndex = 0;
            btr.AppendEntity(localSolid);
            tr.AddNewlyCreatedDBObject(localSolid, true);
            if (pd.Kind == PartKind.Bloco) ConcreteHatch(db, tr, btr, localSolid);

            var ms = DwgStore.ModelSpace(db, tr, OpenMode.ForWrite);
            var br = new BlockReference(Point3d.Origin, defId);
            br.SetDatabaseDefaults(db);
            br.Layer = DwgStore.LayerFor(pd);
            br.BlockTransform = frame;
            ObjectId id = ms.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);
            if (string.IsNullOrEmpty(pd.Shape)) pd.Shape = ShapeOf(localSolid) ?? "";
            DwgStore.WritePart(br, tr, pd);
            return id;
        }

        public static string ConcretePattern = "AR-CONC";
        public static double ConcretePatternScale = 20;

        /// <summary>
        /// Hachura de concreto (AR-CONC) nas faces laterais e no topo do bloco, dentro do próprio bloco da peça:
        /// a hachura acompanha a peça (mover/apagar) e aparece nas elevações, cortes e no DWG plotado.
        /// </summary>
        static void ConcreteHatch(Database db, Transaction tr, BlockTableRecord btr, Solid3d solid)
        {
            Extents3d e;
            try { e = solid.GeometricExtents; } catch { return; }
            Point3d a = e.MinPoint, b = e.MaxPoint;
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            if (dx < 1 || dy < 1 || dz < 1) return;
            // (origem, eixo u, eixo v, largura, altura) de cada face; o fundo fica sem hachura
            var faces = new List<Tuple<Point3d, Vector3d, Vector3d, double, double>>
            {
                Tuple.Create(a, Vector3d.XAxis, Vector3d.ZAxis, dx, dz),                                  // y mín
                Tuple.Create(new Point3d(a.X, b.Y, a.Z), Vector3d.XAxis, Vector3d.ZAxis, dx, dz),           // y máx
                Tuple.Create(a, Vector3d.YAxis, Vector3d.ZAxis, dy, dz),                                  // x mín
                Tuple.Create(new Point3d(b.X, a.Y, a.Z), Vector3d.YAxis, Vector3d.ZAxis, dy, dz),           // x máx
                Tuple.Create(new Point3d(a.X, a.Y, b.Z), Vector3d.XAxis, Vector3d.YAxis, dx, dy),           // topo
            };
            foreach (var f in faces)
            {
                try
                {
                    var h = new Hatch();
                    h.SetDatabaseDefaults(db);
                    h.Layer = "0"; h.ColorIndex = 0;                 // PorBloco: cinza da camada de concreto
                    btr.AppendEntity(h);
                    tr.AddNewlyCreatedDBObject(h, true);
                    h.PatternScale = ConcretePatternScale;
                    try { h.SetHatchPattern(HatchPatternType.PreDefined, ConcretePattern); }
                    catch { h.PatternScale = ConcretePatternScale * 1.5; h.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31"); }
                    h.Associative = false;
                    var pc = new Point2dCollection();
                    pc.Add(new Point2d(0, 0)); pc.Add(new Point2d(f.Item4, 0)); pc.Add(new Point2d(f.Item4, f.Item5)); pc.Add(new Point2d(0, f.Item5)); pc.Add(new Point2d(0, 0));
                    var bulges = new DoubleCollection();
                    for (int i = 0; i < 5; i++) bulges.Add(0);
                    h.AppendLoop(HatchLoopTypes.Polyline, pc, bulges);
                    h.EvaluateHatch(true);
                    // leva do plano XY para a face (afastada 0,5 mm para não brigar com a face do sólido)
                    Vector3d n = f.Item2.CrossProduct(f.Item3).GetNormal();
                    Point3d c0 = new Point3d((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
                    if ((f.Item1 - c0).DotProduct(n) < 0) n = -n;
                    var m = Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        f.Item1 + n * 0.5, f.Item2, f.Item3, f.Item2.CrossProduct(f.Item3));
                    h.TransformBy(m);
                }
                catch { }
            }
        }

        /// <summary>Sistema local: origem, X e Y dados (Z = X × Y).</summary>
        public static Matrix3d FrameOf(Point3d origin, Vector3d x, Vector3d y)
        {
            x = x.GetNormal();
            Vector3d z = x.CrossProduct(y).GetNormal();
            y = z.CrossProduct(x).GetNormal();
            return Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis, origin, x, y, z);
        }

        // ------------------------------------------------ formas

        /// <summary>Chapa: contorno no plano XY local, espessura de z = z0 a z0 + t, furos circulares (centro, diâmetro).</summary>
        public static Solid3d Plate(IList<P2> outline, double t, IList<Tuple<P2, double>> holes = null, double z0 = 0)
        {
            var pl = new Polyline();
            for (int i = 0; i < outline.Count; i++) pl.AddVertexAt(i, new Point2d(outline[i].X, outline[i].Y), 0, 0, 0);
            pl.Closed = true;
            var regs = Region.CreateFromCurves(new DBObjectCollection { pl });
            var solid = new Solid3d();
            solid.Extrude((Region)regs[0], t, 0);
            foreach (DBObject o in regs) o.Dispose();
            pl.Dispose();
            if (holes != null)
                foreach (var h in holes)
                {
                    var c = Cylinder(h.Item2 / 2, t + 2, new Point3d(h.Item1.X, h.Item1.Y, -1));
                    solid.BooleanOperation(BooleanOperationType.BoolSubtract, c);
                    c.Dispose();
                }
            if (Math.Abs(z0) > 1e-9) solid.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, z0)));
            var sb = new System.Text.StringBuilder("PL|" + F(z0) + "|" + F(t) + "|");
            sb.Append(string.Join(";", outline.Select(q => F(q.X) + "," + F(q.Y))));
            sb.Append("|");
            if (holes != null) sb.Append(string.Join(";", holes.Select(h => F(h.Item1.X) + "," + F(h.Item1.Y) + "," + F(h.Item2))));
            return Tag(solid, sb.ToString());
        }

        public static List<P2> Rect(double x0, double y0, double x1, double y1) =>
            new List<P2> { new P2(x0, y0), new P2(x1, y0), new P2(x1, y1), new P2(x0, y1) };

        /// <summary>Cilindro de raio r ao longo de +Z local, base no ponto dado.</summary>
        public static Solid3d Cylinder(double r, double h, Point3d basePt)
        {
            var s = new Solid3d();
            s.CreateFrustum(h, r, r, r);   // centrado na origem, eixo Z
            s.TransformBy(Matrix3d.Displacement(new Vector3d(basePt.X, basePt.Y, basePt.Z + h / 2)));
            return Tag(s, $"CY|{F(r)}|{F(basePt.X)},{F(basePt.Y)},{F(basePt.Z)}|{F(h)}");
        }

        /// <summary>Cilindro entre dois pontos quaisquer (coordenadas locais).</summary>
        public static Solid3d CylinderBetween(double r, Point3d a, Point3d b)
        {
            double h = a.DistanceTo(b);
            var s = Cylinder(r, h, Point3d.Origin);
            Vector3d z = (b - a).GetNormal();
            Vector3d x = Math.Abs(z.DotProduct(Vector3d.XAxis)) < 0.9 ? Vector3d.XAxis : Vector3d.YAxis;
            x = (x - z * x.DotProduct(z)).GetNormal();
            Vector3d y = z.CrossProduct(x);
            s.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis, a, x, y, z));
            return Tag(s, $"CB|{F(r)}|{F(a.X)},{F(a.Y)},{F(a.Z)}|{F(b.X)},{F(b.Y)},{F(b.Z)}");
        }

        /// <summary>Caixa com canto inferior em (x0,y0,z0) e dimensões dx, dy, dz.</summary>
        public static Solid3d Box(double x0, double y0, double z0, double dx, double dy, double dz)
        {
            var s = new Solid3d();
            s.CreateBox(dx, dy, dz);
            s.TransformBy(Matrix3d.Displacement(new Vector3d(x0 + dx / 2, y0 + dy / 2, z0 + dz / 2)));
            return Tag(s, $"BX|{F(x0)},{F(y0)},{F(z0)}|{F(dx)},{F(dy)},{F(dz)}");
        }

        /// <summary>Faz o desenho 2D de <paramref name="para"/> seguir a forma de <paramref name="de"/> (ex.: chapa dobrada desenhada planificada).</summary>
        public static void CopyShape(Solid3d de, Solid3d para) => Tag(para, ShapeOf(de));

        public static void Unite(Solid3d a, Solid3d b)
        {
            string ta = ShapeOf(a), tb = ShapeOf(b);
            a.BooleanOperation(BooleanOperationType.BoolUnite, b);
            b.Dispose();
            Tag(a, ta != null && tb != null ? ta + "&" + tb : null);
        }

        /// <summary>
        /// Parafuso no sistema local: eixo +Z, origem na face de apoio da cabeça.
        /// Cabeça em z &lt; 0; arruela e porca depois da pega.
        /// </summary>
        public static Solid3d Bolt(BoltSpec b, double length, double grip)
        {
            double r = b.D / 2;
            var s = Cylinder(r, length, Point3d.Origin);
            Unite(s, Cylinder(r * 1.7, b.HeadH, new Point3d(0, 0, -b.HeadH)));
            Unite(s, Cylinder(r * 2.0, b.WasherT, new Point3d(0, 0, grip)));
            Unite(s, Cylinder(r * 1.7, b.NutH, new Point3d(0, 0, grip + b.WasherT)));
            return s;
        }
    }
}
