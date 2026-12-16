// Simulador mínimo da API .NET do ZWCAD, só para EXECUTAR os geradores do HN METAL DET fora do CAD e conferir a
// geometria (posição e orientação de peças e ligações). Matemática real; banco de dados em memória; sólidos sem forma.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace ZwSoft.ZwCAD.Geometry
{
    public struct Tolerance { public static Tolerance Global; }
    public struct Point2d { public double X, Y; public Point2d(double x, double y) { X = x; Y = y; } }
    public struct Vector3d
    {
        public double X, Y, Z;
        public Vector3d(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vector3d XAxis => new Vector3d(1, 0, 0); public static Vector3d YAxis => new Vector3d(0, 1, 0); public static Vector3d ZAxis => new Vector3d(0, 0, 1);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public double LengthSqrd => X * X + Y * Y + Z * Z;
        public Vector3d GetNormal() { double l = Length; if (l < 1e-12) throw new InvalidOperationException("eInvalidInput: vetor nulo em GetNormal"); return new Vector3d(X / l, Y / l, Z / l); }
        public double DotProduct(Vector3d o) => X * o.X + Y * o.Y + Z * o.Z;
        public Vector3d CrossProduct(Vector3d o) => new Vector3d(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        public Vector3d Negate() => new Vector3d(-X, -Y, -Z);
        public double GetAngleTo(Vector3d o) { double c = DotProduct(o) / (Length * o.Length); return Math.Acos(Math.Max(-1, Math.Min(1, c))); }
        public bool IsParallelTo(Vector3d o) => CrossProduct(o).Length < 1e-9 * Math.Max(1, Length * o.Length);
        public bool IsPerpendicularTo(Vector3d o) => Math.Abs(DotProduct(o)) < 1e-9 * Math.Max(1, Length * o.Length);
        public bool IsEqualTo(Vector3d o) => (this - o).Length < 1e-9;
        public Vector3d RotateBy(double ang, Vector3d axis)
        {
            var k = axis.GetNormal(); double c = Math.Cos(ang), s = Math.Sin(ang);
            return this * c + k.CrossProduct(this) * s + k * (k.DotProduct(this) * (1 - c));      // Rodrigues
        }
        public Vector3d TransformBy(Matrix3d m) => m.Apply(this);
        public static Vector3d operator +(Vector3d a, Vector3d b) => new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3d operator -(Vector3d a, Vector3d b) => new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3d operator -(Vector3d a) => new Vector3d(-a.X, -a.Y, -a.Z);
        public static Vector3d operator *(Vector3d a, double k) => new Vector3d(a.X * k, a.Y * k, a.Z * k);
        public static Vector3d operator *(double k, Vector3d a) => new Vector3d(a.X * k, a.Y * k, a.Z * k);
        public static Vector3d operator /(Vector3d a, double k) => new Vector3d(a.X / k, a.Y / k, a.Z / k);
        public override string ToString() => $"({X:0.##},{Y:0.##},{Z:0.##})";
    }
    public struct Point3d
    {
        public double X, Y, Z;
        public Point3d(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Point3d Origin => new Point3d(0, 0, 0);
        public double DistanceTo(Point3d o) => (this - o).Length;
        public Vector3d GetAsVector() => new Vector3d(X, Y, Z);
        public Vector3d GetVectorTo(Point3d o) => o - this;
        public Point3d TransformBy(Matrix3d m) => m.Apply(this);
        public Point3d Add(Vector3d v) => this + v;
        public static Point3d operator +(Point3d a, Vector3d b) => new Point3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Point3d operator -(Point3d a, Vector3d b) => new Point3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3d operator -(Point3d a, Point3d b) => new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public override string ToString() => $"({X:0.##},{Y:0.##},{Z:0.##})";
    }
    public struct CoordinateSystem3d { public Point3d Origin; public Vector3d Xaxis, Yaxis, Zaxis; }
    public struct Matrix3d
    {
        // colunas: imagem de X, Y, Z e a origem
        public Vector3d Cx, Cy, Cz; public Point3d O; bool set;
        public static Matrix3d Identity => new Matrix3d { Cx = Vector3d.XAxis, Cy = Vector3d.YAxis, Cz = Vector3d.ZAxis, O = Point3d.Origin, set = true };
        Matrix3d N => set ? this : Identity;
        public static Matrix3d Displacement(Vector3d v) { var m = Identity; m.O = new Point3d(v.X, v.Y, v.Z); return m; }
        public static Matrix3d Rotation(double ang, Vector3d axis, Point3d center)
        {
            var m = new Matrix3d { Cx = Vector3d.XAxis.RotateBy(ang, axis), Cy = Vector3d.YAxis.RotateBy(ang, axis), Cz = Vector3d.ZAxis.RotateBy(ang, axis), set = true };
            var c = center.GetAsVector(); var rc = m.Apply(c); m.O = Point3d.Origin + (c - rc); return m;
        }
        public static Matrix3d AlignCoordinateSystem(Point3d fo, Vector3d fx, Vector3d fy, Vector3d fz, Point3d to, Vector3d tx, Vector3d ty, Vector3d tz)
        {
            // só o caso usado: origem = sistema do mundo
            if ((fo - Point3d.Origin).Length > 1e-9 || !fx.IsEqualTo(Vector3d.XAxis) || !fy.IsEqualTo(Vector3d.YAxis) || !fz.IsEqualTo(Vector3d.ZAxis)) throw new NotSupportedException("AlignCoordinateSystem: origem ≠ WCS");
            return new Matrix3d { Cx = tx, Cy = ty, Cz = tz, O = to, set = true };
        }
        public Vector3d Apply(Vector3d v) { var n = N; return n.Cx * v.X + n.Cy * v.Y + n.Cz * v.Z; }
        public Point3d Apply(Point3d p) { var n = N; return n.O + n.Cx * p.X + n.Cy * p.Y + n.Cz * p.Z; }
        public static Matrix3d operator *(Matrix3d a, Matrix3d b) => new Matrix3d { Cx = a.Apply(b.N.Cx), Cy = a.Apply(b.N.Cy), Cz = a.Apply(b.N.Cz), O = a.Apply(b.N.O), set = true };
        public Matrix3d PreMultiplyBy(Matrix3d a) => a * this;
        public Matrix3d PostMultiplyBy(Matrix3d a) => this * a;
        public CoordinateSystem3d CoordinateSystem3d { get { var n = N; return new CoordinateSystem3d { Origin = n.O, Xaxis = n.Cx, Yaxis = n.Cy, Zaxis = n.Cz }; } }
        public Vector3d Translation => N.O.GetAsVector();
        public Matrix3d Inverse()
        {
            var n = N; double det = n.Cx.DotProduct(n.Cy.CrossProduct(n.Cz));
            var r0 = n.Cy.CrossProduct(n.Cz) / det; var r1 = n.Cz.CrossProduct(n.Cx) / det; var r2 = n.Cx.CrossProduct(n.Cy) / det;
            var m = new Matrix3d { Cx = new Vector3d(r0.X, r1.X, r2.X), Cy = new Vector3d(r0.Y, r1.Y, r2.Y), Cz = new Vector3d(r0.Z, r1.Z, r2.Z), set = true };
            var t = m.Apply(n.O.GetAsVector()); m.O = new Point3d(-t.X, -t.Y, -t.Z); return m;
        }
    }
    public class Point2dCollection : List<Point2d> { }
    public class Point3dCollection : List<Point3d> { }
    public class DoubleCollection : List<double> { }
}

namespace ZwSoft.ZwCAD.Colors
{
    public enum ColorMethod { ByAci, ByColor, ByLayer, ByBlock }
    public class Color
    {
        public byte Red, Green, Blue; public short ColorIndex; public bool IsByAci, IsByColor;
        public static Color FromRgb(byte r, byte g, byte b) => new Color { Red = r, Green = g, Blue = b, IsByColor = true };
        public static Color FromColorIndex(ColorMethod m, short i) => new Color { ColorIndex = i, IsByAci = true };
    }
}

namespace ZwSoft.ZwCAD.DatabaseServices
{
    using ZwSoft.ZwCAD.Geometry;
    using ZwSoft.ZwCAD.Colors;

    public enum UnitsValue { Undefined = 0, Inches = 1, Millimeters = 4, Meters = 6 }
    public enum OpenMode { ForRead, ForWrite, ForNotify }
    public enum DxfCode { Text = 1, ExtendedDataRegAppName = 1001, ExtendedDataAsciiString = 1000, ExtendedDataReal = 1040, ExtendedDataInteger32 = 1071, ExtendedDataInteger16 = 1070, Int32 = 90, Real = 40, Handle = 5, Start = 0, LayerName = 8, ExtendedDataControlString = 1002, ExtendedDataHandle = 1005 }
    public enum BooleanOperationType { BoolUnite, BoolIntersect, BoolSubtract }
    public enum HatchPatternType { UserDefined, PreDefined, CustomDefined }
    public enum HatchLoopTypes { Default = 0, External = 1, Polyline = 2 }
    public enum LineWeight { ByLineWeightDefault = -3, ByBlock = -2, ByLayer = -1, LineWeight000 = 0, LineWeight005 = 5, LineWeight009 = 9, LineWeight013 = 13, LineWeight015 = 15, LineWeight018 = 18, LineWeight020 = 20, LineWeight025 = 25, LineWeight030 = 30, LineWeight035 = 35, LineWeight040 = 40, LineWeight050 = 50, LineWeight053 = 53, LineWeight060 = 60, LineWeight070 = 70, LineWeight080 = 80, LineWeight090 = 90, LineWeight100 = 100 }

    public struct Handle { public long Value; public Handle(long v) { Value = v; } public override string ToString() => Value.ToString("X"); }
    public struct TypedValue { public short TypeCode; public object Value; public TypedValue(int code, object v) { TypeCode = (short)code; Value = v; } public TypedValue(int code) { TypeCode = (short)code; Value = null; } }
    public class ResultBuffer : IEnumerable<TypedValue>, IDisposable
    {
        readonly List<TypedValue> l = new List<TypedValue>();
        public ResultBuffer() { } public ResultBuffer(params TypedValue[] v) { l.AddRange(v); }
        public void Add(TypedValue v) => l.Add(v);
        public TypedValue[] AsArray() => l.ToArray();
        public IEnumerator<TypedValue> GetEnumerator() => l.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => l.GetEnumerator();
        public void Dispose() { }
    }
    public struct Extents3d { public Point3d MinPoint, MaxPoint; public Extents3d(Point3d a, Point3d b) { MinPoint = a; MaxPoint = b; } }

    public struct ObjectId : IEquatable<ObjectId>
    {
        internal DBObject Obj;
        public static ObjectId Null => default(ObjectId);
        public bool IsNull => Obj == null; public bool IsValid => Obj != null; public bool IsErased => Obj != null && Obj.IsErased;
        public Database Database => Obj?.Database; public Handle Handle => Obj == null ? default(Handle) : Obj.Handle;
        public bool Equals(ObjectId o) => ReferenceEquals(Obj, o.Obj);
        public override bool Equals(object o) => o is ObjectId i && Equals(i); public override int GetHashCode() => Obj == null ? 0 : Obj.GetHashCode();
        public static bool operator ==(ObjectId a, ObjectId b) => a.Equals(b); public static bool operator !=(ObjectId a, ObjectId b) => !a.Equals(b);
        public DBObject GetObject(OpenMode m) => Obj;
    }
    public class ObjectIdCollection : List<ObjectId> { }
    public class DBObjectCollection : List<DBObject>, IDisposable { public void Dispose() { } }

    public class DBObject : IDisposable
    {
        static long next = 0x100;
        public Database Database; public Handle Handle = new Handle(++next); public bool IsErased;
        public ObjectId Id => new ObjectId { Obj = this }; public ObjectId ObjectId => Id;
        public ResultBuffer XData { get => xd; set => xd = value; } ResultBuffer xd;
        public ResultBuffer GetXDataForApplication(string app) => xd;
        public ObjectId ExtensionDictionary => ext == null ? ObjectId.Null : ext.Id; DBDictionary ext;
        public void CreateExtensionDictionary() { if (ext == null) ext = new DBDictionary { Database = Database }; }
        public bool IsWriteEnabled => true; public bool IsNewObject => false;
        public void UpgradeOpen() { } public void DowngradeOpen() { }
        public virtual void Erase() { IsErased = true; } public void Erase(bool e) { IsErased = e; }
        public void Dispose() { }
    }
    public class SymbolTableRecord : DBObject { public virtual string Name { get; set; } }
    public class SymbolTable : DBObject, IEnumerable<ObjectId>
    {
        protected readonly Dictionary<string, SymbolTableRecord> items = new Dictionary<string, SymbolTableRecord>(StringComparer.OrdinalIgnoreCase);
        int anon;
        public bool Has(string name) => items.ContainsKey(name);
        public ObjectId this[string name] => items[name].Id;
        public ObjectId Add(SymbolTableRecord r) { r.Database = Database; string k = r.Name; if (k == "*U") { k = "*U" + (++anon); r.Name = k; } items[k] = r; return r.Id; }
        public IEnumerator<ObjectId> GetEnumerator() => items.Values.Where(v => !v.IsErased).Select(v => v.Id).GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    public class BlockTable : SymbolTable { }
    public class LayerTable : SymbolTable { }
    public class RegAppTable : SymbolTable { }
    public class LinetypeTable : SymbolTable { }
    public class RegAppTableRecord : SymbolTableRecord { }
    public class LinetypeTableRecord : SymbolTableRecord { }
    public class LayerTableRecord : SymbolTableRecord { public Color Color = new Color(); public LineWeight LineWeight; public bool IsFrozen, IsOff, IsLocked, IsPlottable = true; public ObjectId LinetypeObjectId; public string Description = ""; }
    public class BlockTableRecord : SymbolTableRecord, IEnumerable<ObjectId>
    {
        public const string ModelSpace = "*Model_Space"; public const string PaperSpace = "*Paper_Space";
        public Point3d Origin; public readonly List<Entity> Entities = new List<Entity>();
        public bool IsAnonymous => (Name ?? "").StartsWith("*U");
        public ObjectId AppendEntity(Entity e) { e.Database = Database; e.Owner = this; Entities.Add(e); return e.Id; }
        public ObjectIdCollection GetBlockReferenceIds(bool direct, bool force)
        {
            var c = new ObjectIdCollection();
            foreach (var e in Database.Model.Entities) if (e is BlockReference br && !br.IsErased && br.BlockTableRecord == Id) c.Add(br.Id);
            return c;
        }
        public IEnumerator<ObjectId> GetEnumerator() => Entities.Where(e => !e.IsErased).Select(e => e.Id).ToList().GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    public class DBDictionary : DBObject
    {
        readonly Dictionary<string, DBObject> d = new Dictionary<string, DBObject>();
        public bool Contains(string k) => d.ContainsKey(k) && !d[k].IsErased;
        public ObjectId GetAt(string k) => d[k].Id;
        public ObjectId SetAt(string k, DBObject o) { o.Database = Database; d[k] = o; return o.Id; }
        public void Remove(string k) => d.Remove(k);
        public int Count => d.Count;
    }
    public class Xrecord : DBObject { public ResultBuffer Data; }

    public class Entity : DBObject
    {
        public BlockTableRecord Owner; public string Layer = "0"; public int ColorIndex = 256; public Color Color = new Color(); public LineWeight LineWeight; public bool Visible = true;
        public ObjectId OwnerId => Owner == null ? ObjectId.Null : Owner.Id; public ObjectId BlockId => OwnerId;
        public void SetDatabaseDefaults(Database db) { Database = db; } public void SetDatabaseDefaults() { }
        public virtual void TransformBy(Matrix3d m) { }
        public virtual Extents3d GeometricExtents => throw new InvalidOperationException("sem extensão no simulador");
    }
    public class Curve : Entity { }
    public class Polyline : Curve { public bool Closed; public readonly List<Point2d> V = new List<Point2d>(); public void AddVertexAt(int i, Point2d p, double b, double sw, double ew) => V.Insert(i, p); public int NumberOfVertices => V.Count; }
    public class Circle : Curve { public Circle() { } public Circle(Point3d c, Vector3d n, double r) { } }
    public class Line : Curve { public Line() { } public Line(Point3d a, Point3d b) { } }
    public class Region : Entity
    {
        // o ZWCAD recusa contorno que se cruza ou de área nula ("Failed createFromCurves!"): o stub recusa igual
        static void Conferir(List<Point2d> v)
        {
            int n = v.Count; double area = 0;
            double Lado(Point2d a, Point2d b, Point2d c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            for (int i = 0; i < n; i++) { var a = v[i]; var b = v[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
            if (n < 3 || System.Math.Abs(area) < 1e-6) throw new System.InvalidOperationException("Failed createFromCurves! (área nula)");
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    Point2d a = v[i], b = v[(i + 1) % n], c = v[j], d = v[(j + 1) % n];
                    if (Lado(a, b, c) * Lado(a, b, d) < -1e-6 && Lado(c, d, a) * Lado(c, d, b) < -1e-6)
                        throw new System.InvalidOperationException("Failed createFromCurves! (contorno cruzado)");
                }
        }
        public static DBObjectCollection CreateFromCurves(DBObjectCollection c) { foreach (var o in c) if (o is Polyline pl) Conferir(pl.V); var r = new DBObjectCollection(); r.Add(new Region()); return r; } }
    public class Hatch : Entity
    {
        public double PatternScale; public bool Associative;
        public void SetHatchPattern(HatchPatternType t, string n) { } public void AppendLoop(HatchLoopTypes t, Point2dCollection p, DoubleCollection b) { } public void EvaluateHatch(bool b) { }
    }
    public class Solid3d : Entity
    {
        public void Extrude(Region r, double h, double taper) { } public void CreateBox(double x, double y, double z) { } public void CreateFrustum(double h, double rx, double ry, double top) { }
        public void BooleanOperation(BooleanOperationType t, Solid3d o) { }
    }
    public class BlockReference : Entity
    {
        public Matrix3d BlockTransform = Matrix3d.Identity; public ObjectId BlockTableRecord; public Point3d Position;
        public BlockReference(Point3d p, ObjectId def) { Position = p; BlockTableRecord = def; }
        public override void TransformBy(Matrix3d m) { BlockTransform = m * BlockTransform; }
    }

    public class TransactionManager { readonly Database db; public TransactionManager(Database d) { db = d; } public Transaction StartTransaction() => new Transaction(); public Transaction TopTransaction => null; }
    public class Transaction : IDisposable
    {
        public DBObject GetObject(ObjectId id, OpenMode m) => id.Obj; public DBObject GetObject(ObjectId id, OpenMode m, bool openErased) => id.Obj;
        public void AddNewlyCreatedDBObject(DBObject o, bool add) { } public void Commit() { } public void Abort() { } public void Dispose() { }
    }
    public class Database
    {
        public readonly BlockTable Blocks = new BlockTable(); public readonly LayerTable Layers = new LayerTable(); public readonly RegAppTable RegApps = new RegAppTable(); public readonly LinetypeTable Linetypes = new LinetypeTable();
        public readonly DBDictionary Nod = new DBDictionary(); public readonly BlockTableRecord Model = new BlockTableRecord { Name = BlockTableRecord.ModelSpace };
        public TransactionManager TransactionManager; public ObjectId Clayer; public UnitsValue Insunits = UnitsValue.Millimeters;
        public void LoadLineTypeFile(string name, string file) { if (!Linetypes.Has(name)) Linetypes.Add(new LinetypeTableRecord { Name = name }); }
        public Database()
        {
            foreach (DBObject o in new DBObject[] { Blocks, Layers, RegApps, Linetypes, Nod }) o.Database = this;
            Blocks.Add(Model); var l0 = new LayerTableRecord { Name = "0" }; Layers.Add(l0); Clayer = l0.Id; Linetypes.Add(new LinetypeTableRecord { Name = "Continuous" });
            TransactionManager = new TransactionManager(this);
        }
        public ObjectId BlockTableId => Blocks.Id; public ObjectId LayerTableId => Layers.Id; public ObjectId RegAppTableId => RegApps.Id; public ObjectId LinetypeTableId => Linetypes.Id;
        public ObjectId NamedObjectsDictionaryId => Nod.Id; public ObjectId CurrentSpaceId => Model.Id; public ObjectId ContinuousLinetype => Linetypes["Continuous"];
        public bool TryGetObjectId(Handle h, out ObjectId id)
        {
            foreach (var e in Model.Entities) if (e.Handle.Value == h.Value) { id = e.Id; return true; }
            id = ObjectId.Null; return false;
        }
        public ObjectId GetObjectId(bool create, Handle h, int x) { TryGetObjectId(h, out var id); return id; }
    }
    public static class SymbolUtilityServices { public static ObjectId GetBlockModelSpaceId(Database db) => db.Model.Id; }
}
