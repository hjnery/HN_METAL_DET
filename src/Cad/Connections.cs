using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>
    /// Constrói as ligações paramétricas. Cada método cria as peças (chapas, parafusos, chumbadores...)
    /// com o mesmo ConnId e devolve as verificações NBR 8800 da ligação.
    /// </summary>
    public static partial class Connections
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        const double Rho = 7.85e-6;   // kg/mm³
        const string PlateMat = "ASTM A36";

        static string N(double v) => v.ToString("0.#", Br);

        static PartData Part(PartKind k, string connId, string type, string spec, string group, string mat = PlateMat) =>
            new PartData { Kind = k, ConnId = connId, ConnType = type, Spec = spec, Group = group, Material = mat };

        /// <summary>Peça principal: guarda parâmetros, hospedeiros e resumo das verificações.</summary>
        static void Main(PartData pd, ConnParams p, string hosts, List<CheckItem> checks)
        {
            pd.Params = p.Serialize();
            pd.Hosts = hosts;
            pd.Checks = ConnectionDefs.Summary(checks);
        }

        static PartData PlatePart(string connId, string type, double t, double w, double h, double holesArea)
        {
            var pd = Part(PartKind.Chapa, connId, type, $"CH {N(t)} x {N(Math.Min(w, h))} x {N(Math.Max(w, h))}", $"CH {N(t)}");
            pd.Thickness = t;
            pd.AreaMm2 = w * h - holesArea;
            pd.WeightKg = pd.AreaMm2 * t * Rho;
            return pd;
        }

        static double HolesArea(int n, double dia) => n * Math.PI * dia * dia / 4;

        public static ObjectId AddBolt(Database db, Transaction tr, string connId, string type, BoltSpec b, double grip, Point3d origin, Vector3d axis, Vector3d anyPerp)
        {
            double len = b.LengthFor(grip, out string lab);
            var pd = Part(PartKind.Parafuso, connId, type, $"{b.Name} x {lab}", $"{b.Name} x {lab}", b.Standard);
            pd.Length = len;
            pd.WeightKg = Math.PI * b.D * b.D / 4 * len * Rho * 1.25;   // + cabeça, porca e arruela
            Vector3d x = (anyPerp - axis * anyPerp.DotProduct(axis)).GetNormal();
            Vector3d y = axis.CrossProduct(x);
            var frame = Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis, origin, x, y, axis.GetNormal());
            return PartFactory.Create(db, tr, pd, PartFactory.Bolt(b, len, grip), frame);
        }

        /// <summary>Sistema da chapa garantindo Z no sentido pedido.</summary>
        static Matrix3d PlateFrame(Point3d origin, Vector3d x, Vector3d y, Vector3d wantZ)
        {
            if (x.CrossProduct(y).DotProduct(wantZ) < 0) x = -x;
            return PartFactory.FrameOf(origin, x, y);
        }

        // ================================================================ PLACA DE BASE

        public static List<CheckItem> BasePlate(Database db, Transaction tr, MemberGeo col, ConnParams p, string connId)
        {
            var checks = ConnectionDefs.Get(ConnectionDefs.BasePlate).Check(p);
            var a = Catalog.FindAnchor(p["chumb"]);
            if (a == null) return checks;
            const string T = ConnectionDefs.BasePlate;
            double B = p.Num("B"), L = p.Num("L"), t = p.Num("t"), ex = p.Num("ex"), ey = p.Num("ey");
            double g = p.Num("graute");
            int n = p.Int("n", 4);
            bool std = p["furo"].StartsWith("Padr");
            double hole = std ? a.D + 1.5 : a.HoleInPlate;

            Vector3d up = Vector3d.ZAxis;
            Vector3d X = (col.X - up * col.X.DotProduct(up)).GetNormal();
            Vector3d Y = (col.Y - up * col.Y.DotProduct(up)).GetNormal();
            Point3d c = col.Bottom + col.Y * col.YMid;           // centro da seção na base
            Matrix3d frame = PlateFrame(c - up * t, X, Y, up);   // z = 0..t → topo da placa na base do pilar
            Vector3d fx = Vector3d.XAxis.TransformBy(frame), fy = Vector3d.YAxis.TransformBy(frame);

            var pos = ConnectionDefs.AnchorLayout(p);

            // placa
            var holes = pos.Select(q => Tuple.Create(q, hole)).ToList();
            var pd = PlatePart(connId, T, t, B, L, HolesArea(pos.Count, hole));
            pd.Spec = "Placa de base " + pd.Spec;
            Main(pd, p, col.Handle, checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(-B / 2, -L / 2, B / 2, L / 2), t, holes), frame);

            // chumbadores (cada um com arruela de chapa e porca)
            double Lc = p.Num("comp");
            double proj = a.WasherT + a.D + 25;
            string tipo = ConnectionDefs.AnchorKind(p["tipo"]);
            double perna = p.Num("perna");
            double angL = p.Num("angL", 90);
            foreach (var q in pos)
            {
                Point3d top = c + fx * q.X + fy * q.Y;   // centro do furo na face de cima da placa
                Vector3d inward = (q.X == 0 && q.Y == 0) ? fx : -(fx * Math.Sign(q.X) + fy * Math.Sign(q.Y)).GetNormal();
                if (inward.Length < 1e-6) inward = fx;
                var s = AnchorSolid(a, Lc, proj, tipo, std, angL, perna);
                // sistema do chumbador: Z = cima, X = para dentro da placa (gancho), Y = cima × X
                var fr = Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        top, inward, up.CrossProduct(inward).GetNormal(), up);
                var ap = Part(PartKind.Chumbador, connId, T, AnchorName(tipo, a, Lc, angL), AnchorName(tipo, a, Lc, angL), "ASTM F1554 Gr.36");
                ap.Length = Lc;
                ap.WeightKg = Math.PI * a.D * a.D / 4 * (Lc + (tipo == "Reto" ? 0 : 4 * a.D)) * Rho;
                PartFactory.Create(db, tr, ap, s, fr);
            }

            // nervuras: lateral (plano da alma), cruz (+ entre as mesas), mesas (continuação das mesas), quadro (mesas + alma)
            string rc = ConnectionDefs.RibCode(p);
            if (rc != "0")
            {
                double hn = p.Num("hn"), tn = p.Num("tn"), dC = col.D, tw = col.Profile?.Tw ?? 6, bfc = col.Bf;
                double tfc = col.Profile != null && (col.Profile.Shape == ShapeKind.I || col.Profile.Shape == ShapeKind.U) ? col.Profile.Tf : (col.Profile?.T ?? 10);
                double ln = L / 2 - dC / 2;
                if ((rc == "2" || rc == "4" || rc == "Q") && ln > 10)
                    foreach (int sg in new[] { 1, -1 })
                        AddGusset(db, tr, connId, T, c + fy * (sg * dC / 2), fy * sg, up, ln, hn, tn);
                double lx = B / 2 - tw / 2;
                if (rc == "4" && lx > 10)
                    foreach (int sg in new[] { 1, -1 })
                        AddGusset(db, tr, connId, T, c + fx * (sg * tw / 2), fx * sg, up, lx, Math.Min(hn, dC - 2 * tfc), tn);
                double lm = B / 2 - bfc / 2;
                if ((rc == "M" || rc == "Q") && lm > 10)
                    foreach (int sy in new[] { 1, -1 })
                        foreach (int sx in new[] { 1, -1 })
                            AddGusset(db, tr, connId, T, c + fy * (sy * (dC / 2 - tfc / 2)) + fx * (sx * bfc / 2), fx * sx, up, lm, hn, Math.Max(tn, tfc));
            }

            // barra de cisalhamento sob a placa (nicho com graute)
            string cis = p["cis"] ?? "";
            if (cis.StartsWith("Chapa") || cis.StartsWith("Perfil"))
            {
                double hk = Math.Max(50, p.Num("cisH", 100));
                bool prof = cis.StartsWith("Perfil");
                double kx = prof ? Math.Min(B * 0.5, col.Bf * 0.6) : Catalog.CommercialThickness(Math.Max(t, 19));
                double ky = Math.Min(L * 0.6, col.D * 0.8);
                var kp = Part(PartKind.Chapa, connId, T, prof ? $"Toco de cisalhamento {N(kx)} x {N(ky)} x {N(hk)}" : $"Barra de cisalhamento CH {N(kx)} x {N(ky)} x {N(hk)}", prof ? "Toco de cisalhamento" : $"CH {N(kx)}");
                kp.Thickness = kx; kp.AreaMm2 = ky * hk; kp.WeightKg = kx * ky * hk * Rho * (prof ? 0.35 : 1);
                PartFactory.Create(db, tr, kp, PartFactory.Box(-kx / 2, -ky / 2, -hk, kx, ky, hk), frame);
            }

            // graute
            if (g > 0)
            {
                double gb = B + 100, gl = L + 100;
                var gp = Part(PartKind.Graute, connId, T, $"Graute e = {N(g)} mm", "Graute", "Graute");
                gp.VolumeM3 = gb * gl * g * 1e-9;
                PartFactory.Create(db, tr, gp, PartFactory.Box(-gb / 2, -gl / 2, -g, gb, gl, g), frame);
            }

            // bloco
            if (p.Bool("bloco"))
            {
                double bB = p.Num("bB"), bL = p.Num("bL"), bH = p.Num("bH");
                var bp = Part(PartKind.Bloco, connId, T, $"Bloco {N(bB)} x {N(bL)} x {N(bH)}", "Bloco de concreto", "Concreto");
                bp.VolumeM3 = bB * bL * bH * 1e-9;
                PartFactory.Create(db, tr, bp, PartFactory.Box(-bB / 2, -bL / 2, -g - bH, bB, bL, bH), frame);
            }
            return checks;
        }

        /// <summary>Nome do chumbador na lista: forma da ponta, diâmetro e comprimento.</summary>
        public static string AnchorName(string kind, AnchorSpec a, double length, double angDeg = 90) =>
            "Chumbador " + (kind == "J" ? "gancho 180°" : kind == "L" ? $"dobra {N(angDeg)}°" : kind == "Rosc" ? "reto roscado" : "reto") + $" Ø {a.Name} x {N(length)}";

        /// <summary>
        /// Ponta embutida do chumbador, a partir do fim do fuste em "end" (coordenadas locais), fuste ao longo de "down"
        /// e dobra para "side": gancho de 180° (J), dobra de 90° ou outro ângulo (L).
        /// </summary>
        public static void AnchorHook(Solid3d s, AnchorSpec a, string kind, Point3d end, Vector3d down, Vector3d side, double angDeg = 90, double leg = 0)
        {
            double r = a.D / 2;
            if (kind == "J")
            {
                double off = 3 * a.D, tail = leg > 0 ? leg : 4 * a.D;       // afastamento entre eixos e ponta reta de volta
                PartFactory.Unite(s, PartFactory.CylinderBetween(r, end, end + side * off));
                PartFactory.Unite(s, PartFactory.CylinderBetween(r, end + side * off, end + side * off - down * tail));
            }
            else if (kind == "L")
            {
                // ângulo entre o prolongamento do fuste e a perna: 90° = esquadro
                double ang = Math.Max(30, Math.Min(150, angDeg <= 0 ? 90 : angDeg)) * Math.PI / 180, lg = leg > 0 ? leg : 4 * a.D;
                PartFactory.Unite(s, PartFactory.CylinderBetween(r, end, end + side * (lg * Math.Sin(ang)) + down * (lg * Math.Cos(ang))));
            }
        }

        /// <summary>
        /// Chumbador de insert: soldado atrás da chapa (sem porca), entra "length" no concreto na direção "into" e
        /// termina em dobra de 90° ou gancho de 180° virado para "hook". "at" = ponto na face de trás da chapa.
        /// </summary>
        public static void InsertAnchor(Database db, Transaction tr, string connId, string connType, AnchorSpec a, double length, string kind, Point3d at, Vector3d into, Vector3d hook, double proj = 0, double leg = 0)
        {
            into = into.GetNormal();
            Vector3d side = hook - into * hook.DotProduct(into);
            side = side.Length < 1e-6 ? (Math.Abs(into.DotProduct(Vector3d.XAxis)) < 0.9 ? Vector3d.XAxis : Vector3d.YAxis) : side;
            side = (side - into * side.DotProduct(into)).GetNormal();
            // sólido no sistema da própria peça (origem em "at"): a peça fica localizada no ponto do chumbador
            Point3d o = Point3d.Origin;
            var s = PartFactory.CylinderBetween(a.D / 2, o - into * proj, o + into * length);
            AnchorHook(s, a, kind, o + into * length, into, side, 90, leg);
            if (proj > 0) PartFactory.Unite(s, PartFactory.CylinderBetween(a.D / 2 * 1.7, o - into * (proj - 4), o - into * (proj - 4 - a.D)));   // porca
            var ap = Part(PartKind.Chumbador, connId, connType, AnchorName(kind, a, length + proj), AnchorName(kind, a, length + proj), "ASTM F1554 Gr.36");
            ap.Length = length + proj;
            ap.WeightKg = Math.PI * a.D * a.D / 4 * (length + proj + (kind == "J" ? 7 * a.D : kind == "L" ? 4 * a.D : 0)) * Rho;
            PartFactory.Create(db, tr, ap, s, Matrix3d.Displacement(at - Point3d.Origin));
        }

        /// <summary>Chumbador no sistema local: Z para cima, origem na face de cima da placa, gancho para +X.</summary>
        static Solid3d AnchorSolid(AnchorSpec a, double length, double proj, string tipo, bool stdHole, double angDeg = 90, double leg = 0)
        {
            double r = a.D / 2, below = length - proj;
            var s = PartFactory.Cylinder(r, length, new Point3d(0, 0, -below));
            if (tipo == "J" || tipo == "L")
                AnchorHook(s, a, tipo, new Point3d(0, 0, -below), -Vector3d.ZAxis, Vector3d.XAxis, angDeg, leg);
            else if (tipo == "Rosc")
            {
                // reto roscado: arruela de chapa + porca na ponta de baixo
                PartFactory.Unite(s, PartFactory.Box(-1.5 * a.D, -1.5 * a.D, -below + 1.2 * a.D, 3 * a.D, 3 * a.D, 8));
                PartFactory.Unite(s, PartFactory.Cylinder(r * 1.7, a.D, new Point3d(0, 0, -below + 0.2 * a.D)));
            }
            else
                PartFactory.Unite(s, PartFactory.Box(-2 * a.D, -2 * a.D, -below + 2 * a.D, 4 * a.D, 4 * a.D, 12.5));
            double z = 0;
            if (!stdHole)
            {
                PartFactory.Unite(s, PartFactory.Box(-a.WasherSide / 2, -a.WasherSide / 2, 0, a.WasherSide, a.WasherSide, a.WasherT));
                z = a.WasherT;
            }
            PartFactory.Unite(s, PartFactory.Cylinder(r * 1.7, a.D, new Point3d(0, 0, z)));   // porca
            return s;
        }

        /// <summary>Nervura trapezoidal: base no plano 'start', comprimento ao longo de 'outDir', altura ao longo de 'up'.</summary>
        static void AddGusset(Database db, Transaction tr, string connId, string type, Point3d start, Vector3d outDir, Vector3d up, double len, double h, double t)
        {
            double tip = Math.Min(20, h / 4);
            var outline = new List<P2> { new P2(0, 0), new P2(len, 0), new P2(len, tip), new P2(0, h) };
            var frame = PartFactory.FrameOf(start, outDir, up);
            var pd = PlatePart(connId, type, t, len, h, 0);
            pd.AreaMm2 = len * (h + tip) / 2;
            pd.WeightKg = pd.AreaMm2 * t * Rho;
            pd.Spec = "Nervura " + pd.Spec;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, null, -t / 2), frame);
        }

        // ================================================================ CHAPA DE TOPO DO PILAR

        public static List<CheckItem> CapPlate(Database db, Transaction tr, MemberGeo col, ConnParams p, string connId)
        {
            var checks = ConnectionDefs.Get(ConnectionDefs.CapPlate).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null) return checks;
            const string T = ConnectionDefs.CapPlate;
            double B = p.Num("B"), L = p.Num("L"), t = p.Num("t"), ex = p.Num("ex"), ey = p.Num("ey");
            Vector3d up = Vector3d.ZAxis;
            Vector3d X = (col.X - up * col.X.DotProduct(up)).GetNormal();
            Vector3d Y = (col.Y - up * col.Y.DotProduct(up)).GetNormal();
            Point3d c = col.Top + col.Y * col.YMid;
            Matrix3d frame = PlateFrame(c, X, Y, up);
            Vector3d fx = Vector3d.XAxis.TransformBy(frame), fy = Vector3d.YAxis.TransformBy(frame);

            var pos = new List<P2>();
            double ya = L / 2 - ey, xa = B / 2 - ex;
            bool welded = ConnectionDefs.CapWelded(p);
            if (welded) { }                                   // soldada: chapa sem furos nem parafusos
            else if (p.Int("n") == 2) { pos.Add(new P2(0, ya)); pos.Add(new P2(0, -ya)); }
            else { pos.Add(new P2(xa, ya)); pos.Add(new P2(-xa, ya)); pos.Add(new P2(xa, -ya)); pos.Add(new P2(-xa, -ya)); }

            var pd = PlatePart(connId, T, t, B, L, HolesArea(pos.Count, b.Hole));
            pd.Spec = (welded ? "Chapa de topo (soldada) " : "Chapa de topo ") + pd.Spec;
            Main(pd, p, col.Handle, checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(-B / 2, -L / 2, B / 2, L / 2), t,
                pos.Select(q => Tuple.Create(q, b.Hole)).ToList()), frame);
            double grip = t + p.Num("pega");
            foreach (var q in pos)
                AddBolt(db, tr, connId, T, b, grip, c + fx * q.X + fy * q.Y, up, fx);
            if ((p["var"] ?? "").Contains("nervura"))
            {
                // nervuras sob a chapa, no plano da alma, nos balanços além das mesas
                double ln = L / 2 - col.D / 2, hn = Math.Max(60, p.Num("hn", 120)), tn = Catalog.CommercialThickness(Math.Max(8, t * 0.6));
                if (ln > 15)
                    foreach (int sg in new[] { 1, -1 })
                        AddGusset(db, tr, connId, T, c + fy * (sg * col.D / 2), fy * sg, -up, ln, hn, tn);
            }
            return checks;
        }

        // ================================================================ CHAPA DE EXTREMIDADE

        /// <summary>
        /// Chapa na ponta da viga. A face interna fica na ponta atual da viga (ou na ponta encurtada);
        /// a chapa avança 't' para fora. Parafusos atravessam a chapa e a peça oposta ('pega').
        /// end = 1 → ponta P1; 2 → ponta P2. Retorna a normal externa da chapa (para cumeeira).
        /// </summary>
        public static List<CheckItem> EndPlate(Database db, Transaction tr, MemberGeo beam, int end, ConnParams p, string connId,
                                               MemberGeo column, bool ridgeSecond = false, bool addBolts = true, string type = ConnectionDefs.EndPlate)
        {
            p["_ponta"] = end.ToString();
            var checks = ConnectionDefs.Get(type).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null || beam.Profile == null) return checks;
            double t = p.Num("t"), lat = p.Num("lat"), g = p.Num("g"), pf = p.Num("pf");
            double D = beam.D, tf = beam.Profile.Shape == ShapeKind.I || beam.Profile.Shape == ShapeKind.U ? beam.Profile.Tf : beam.Profile.T;
            bool vertical = p["modo"].StartsWith("Vert");
            string vr = type == ConnectionDefs.Ridge ? "" : (p["var"] ?? "");
            bool talasCx = vr.StartsWith("Talas");
            bool angleCx = vr.StartsWith("Cantoneira"), finCx = vr.StartsWith("Chapa simples") || talasCx, weldCx = vr.StartsWith("Soldada");
            bool flush = vr.StartsWith("Chapa de topo faceada") || vr.StartsWith("Chapa de topo na alma"), seatCx = vr.StartsWith("Assento");
            const double gap = 10;                                  // folga ponta da viga × apoio (ligações flexíveis)
            double tTrim = angleCx || finCx || seatCx ? gap : weldCx ? 0 : t;

            Point3d E = end == 1 ? beam.P1 : beam.P2;
            Point3d other = end == 1 ? beam.P2 : beam.P1;
            Vector3d outDir = (E - other).GetNormal();
            Vector3d up = Vector3d.ZAxis;
            Vector3d n = outDir;
            if (vertical)
            {
                var h = outDir - up * outDir.DotProduct(up);
                if (h.Length > 1e-6) n = h.GetNormal();
            }

            // com pilar: leva a ponta da viga até a face do pilar menos a espessura da chapa
            double pega = p.Num("pega");
            if (column != null && column.Profile != null)
            {
                Point3d axisPt = column.P1 + column.Z * (E - column.P1).DotProduct(column.Z);
                Vector3d toBeam = (E - axisPt); toBeam -= column.Z * toBeam.DotProduct(column.Z);
                if (toBeam.Length < 1e-6) toBeam = -n;
                toBeam = toBeam.GetNormal();
                bool flange = Math.Abs(toBeam.DotProduct(column.Y)) >= Math.Abs(toBeam.DotProduct(column.X));
                Vector3d faceDir = flange ? column.Y * Math.Sign(toBeam.DotProduct(column.Y)) : column.X * Math.Sign(toBeam.DotProduct(column.X));
                double half = flange ? column.D / 2 : (column.Profile.Shape == ShapeKind.I ? column.Profile.Tw : column.Profile.T) / 2;
                pega = flange ? (column.Profile.Shape == ShapeKind.I ? column.Profile.Tf : column.Profile.T) : (column.Profile.Shape == ShapeKind.I ? column.Profile.Tw : column.Profile.T);
                Point3d faceCenter = axisPt + column.Y * column.YMid + faceDir * half;   // considera o alinhamento do pilar
                n = -faceDir;  // normal externa da chapa aponta para o pilar
                // interseção do eixo da viga com o plano (face + t)
                Point3d planePt = faceCenter + faceDir * tTrim;
                double denom = outDir.DotProduct(faceDir);
                if (Math.Abs(denom) > 1e-6)
                {
                    double s = (planePt - E).DotProduct(faceDir) / denom;
                    Point3d newE = E + outDir * s;
                    var br = (BlockReference)tr.GetObject(beam.Id, OpenMode.ForWrite);
                    if (end == 1) MemberFactory.Rebuild(db, tr, br, beam.Data, newP1: newE);
                    else MemberFactory.Rebuild(db, tr, br, beam.Data, newP2: newE);
                    E = newE;
                    if (end == 1) beam.P1 = newE; else beam.P2 = newE;
                }
            }
            else if (p.Bool("encurtar"))
            {
                double s = tTrim / Math.Max(0.2, outDir.DotProduct(n));
                Point3d newE = E - outDir * s;
                var br = (BlockReference)tr.GetObject(beam.Id, OpenMode.ForWrite);
                if (end == 1) MemberFactory.Rebuild(db, tr, br, beam.Data, newP1: newE);
                else MemberFactory.Rebuild(db, tr, br, beam.Data, newP2: newE);
                E = newE;
                if (end == 1) beam.P1 = newE; else beam.P2 = newE;
            }

            // cumeeira com chapa vertical: a ponta da viga inclinada sai no esquadro do eixo e a parte de baixo da seção entrava na
            // chapa (visto no ZWCAD com sólidos: até 41.809 mm³ por chapa no galpão padrão). Corta a ponta no plano da chapa.
            if (type == ConnectionDefs.Ridge && column == null && vertical && beam.Profile.Shape != ShapeKind.COMP && Math.Abs(outDir.DotProduct(n)) < 0.9995)
            {
                string errCorte = CutEndByPlane(db, tr, beam, end, E, n, 0);
                if (errCorte != null) checks.Add(new CheckItem(CheckLevel.Atencao, "Ponta da viga não cortada no plano da chapa: " + errCorte));
            }

            // eixos da chapa
            Vector3d Yp = vertical ? up : beam.Y;
            if (!vertical) Yp = (Yp - n * Yp.DotProduct(n)).GetNormal();
            Vector3d Xp = Yp.CrossProduct(n).GetNormal();
            Matrix3d frame = PartFactory.FrameOf(E, Xp, Yp);    // Z = Xp × Yp = n

            // topo e base da viga no plano da chapa
            double V(double ySection)
            {
                Point3d q = E + beam.Y * ySection;
                double den = beam.Z.DotProduct(n);
                if (Math.Abs(den) > 1e-6) q = q + beam.Z * ((E - q).DotProduct(n) / den);
                return (q - E).DotProduct(Yp);
            }
            double vTop = V(beam.YTop), vBot = V(beam.YBottom);
            double scale = Math.Abs(vTop - vBot) / Math.Max(D, 1);
            double tfv = tf * scale;
            double width = beam.Bf + 2 * lat;
            double v0 = vBot - p.Num("inf"), v1 = vTop + p.Num("sup");

            if (flush) { v0 = vBot - 10; v1 = vTop + 10; }        // faceada: só a altura da viga + folga para a solda
            var rows = new List<double>();
            if (p.Bool("extsup") && !flush) rows.Add(vTop + pf);
            int nint = p.Int("nint", 1);
            if (flush && nint < 2) nint = 2;                       // faceada: uma linha junto a cada mesa
            double iTop = vTop - tfv - pf, iBot = vBot + tfv + pf;
            if (nint == 1) rows.Add(iTop);
            else for (int i = 0; i < nint; i++) rows.Add(iTop + (iBot - iTop) * i / (nint - 1));
            if (p.Bool("extinf") && !flush) rows.Add(vBot - pf);
            var pos = new List<P2>();
            foreach (var v in rows) { pos.Add(new P2(-g / 2, v)); pos.Add(new P2(g / 2, v)); }

            string T = type;
            double twb = beam.Profile.Shape == ShapeKind.I || beam.Profile.Shape == ShapeKind.U ? beam.Profile.Tw : beam.Profile.T;

            // mísula (reforço triangular na alma junto à chapa) — comum às variantes
            string mis = p["misula"] ?? "";
            if (mis.StartsWith("Inferior") || mis.StartsWith("Superior") || mis.StartsWith("Ambas"))
            {
                double mL = Math.Max(150, p.Num("misL", 300)), mH = Math.Max(80, p.Num("misH", 150));
                Vector3d inward = -outDir;
                foreach (int sgv in mis.StartsWith("Ambas") ? new[] { -1, 1 } : mis.StartsWith("Inferior") ? new[] { -1 } : new[] { 1 })
                {
                    double vEdge = sgv < 0 ? vBot : vTop;
                    var tri = new List<P2> { new P2(0, 0), new P2(mL, 0), new P2(0, sgv * mH) };
                    if (sgv > 0) tri.Reverse();
                    double tm = Catalog.CommercialThickness(Math.Max(twb, 8));
                    var mp = PlatePart(connId, T, tm, mL, mH, 0);
                    mp.AreaMm2 = mL * mH / 2; mp.WeightKg = mp.AreaMm2 * tm * Rho; mp.Spec = "Mísula (alma) " + mp.Spec;
                    Vector3d xi = (inward - Yp * inward.DotProduct(Yp)).GetNormal();
                    PartFactory.Create(db, tr, mp, PartFactory.Plate(tri, tm, null, -tm / 2), PartFactory.FrameOf(E + Yp * vEdge, xi, Yp));
                    // mesa da mísula ao longo da hipotenusa
                    Point3d pa = E + Yp * (vEdge + sgv * mH), pb = E + xi * mL + Yp * vEdge;
                    double lenH = pa.DistanceTo(pb), tfm = Math.Max(tf, 8);
                    Vector3d hx = (pb - pa).GetNormal();
                    var fp = PlatePart(connId, T, tfm, beam.Bf, lenH, 0); fp.Spec = "Mesa da mísula " + fp.Spec;
                    PartFactory.Create(db, tr, fp, PartFactory.Box(0, -beam.Bf / 2, sgv < 0 ? -tfm : 0, lenH, beam.Bf, tfm), PartFactory.FrameOf(pa, hx, Xp));
                }
                if (mis.StartsWith("Inferior") || mis.StartsWith("Ambas")) { v0 = Math.Min(v0, vBot - mH - 20); }
                if (mis.StartsWith("Superior") || mis.StartsWith("Ambas")) { v1 = Math.Max(v1, vTop + mH + 20); }
            }

            // talas de mesa (ligação rígida toda parafusada em obra): uma chapa sobre cada mesa, soldada no apoio na oficina
            if (talasCx)
            {
                double tTala = Catalog.CommercialThickness(Math.Max(tf, 8)), eTala = Nbr8800.MinEdge(b.D) + 3, sTala = Math.Max(3 * b.D, 60);
                double LTala = gap + 2 * eTala + sTala;
                Vector3d inwT = -outDir;
                Point3d faceT = E + outDir * gap;                    // ponto do eixo da viga na face do apoio
                foreach (int sgT in new[] { 1, -1 })
                {
                    double yFaceT = sgT > 0 ? beam.YTop : beam.YBottom;
                    Point3d oT = faceT + beam.Y * yFaceT - beam.X * (beam.Bf / 2);
                    bool zUp = inwT.CrossProduct(beam.X).DotProduct(beam.Y) * sgT > 0;      // a caixa cresce para fora da mesa
                    var tp = PlatePart(connId, T, tTala, beam.Bf, LTala, HolesArea(4, b.Hole));
                    tp.Spec = "Tala de mesa " + tp.Spec;
                    PartFactory.Create(db, tr, tp, PartFactory.Box(0, 0, zUp ? 0 : -tTala, LTala, beam.Bf, tTala), PartFactory.FrameOf(oT, inwT, beam.X));
                    foreach (double xsT in new[] { gap + eTala, gap + eTala + sTala })
                        foreach (int sxT in new[] { 1, -1 })
                        {
                            Point3d hT = faceT + inwT * xsT + beam.X * (sxT * g / 2) + beam.Y * yFaceT;
                            AddBolt(db, tr, connId, T, b, tTala + tf, hT - beam.Y * (sgT * tf), beam.Y * sgT, beam.X);
                        }
                }
                checks.Add(new CheckItem(CheckLevel.Ok, $"Talas de mesa: 2 CH {N(tTala)} × {N(beam.Bf)} × {N(LTala)}, 4 parafusos {b.Name} em cada; tala × apoio com solda de penetração total (oficina)", "NBR 8800 6.2"));
            }

            if (seatCx)
            {
                // cantoneira de assento sob a mesa inferior + cantoneira de topo sobre a mesa superior (NBR 8800 / manual CBCA)
                var aSeat = Catalog.Find("L 4\" x 3/8\"") ?? Catalog.AllProfiles.FirstOrDefault(q => q.Shape == ShapeKind.L && q.Bf >= 100) ?? Catalog.AllProfiles.FirstOrDefault(q => q.Shape == ShapeKind.L);
                var aTop = Catalog.Find("L 3\" x 1/4\"") ?? Catalog.AllProfiles.FirstOrDefault(q => q.Shape == ShapeKind.L && q.Bf >= 75) ?? aSeat;
                double Ls = aSeat?.Bf ?? 102, ts = aSeat?.T ?? 9.5, Lt = aTop?.Bf ?? 76, tt = aTop?.T ?? 6.35;
                double wA = Math.Max(beam.Bf, g + 2 * (Nbr8800.MinEdge(b.D) + 3));
                double gf = Math.Min(g, beam.Bf - 2 * Math.Max(Nbr8800.MinEdge(b.D), 25));
                if (gf < 3 * b.D) gf = 0;                           // mesa estreita: um parafuso no eixo
                Point3d faceP = E + n * tTrim;
                var F = PartFactory.FrameOf(faceP, Xp, Yp);         // Z = n (para dentro do apoio)
                string hostS = beam.Handle + (column != null ? "," + column.Handle : "");
                void AngleL(string nm, Profile ap, double L, double ta, bool below)
                {
                    double vEdge = below ? vBot : vTop;
                    double yv0 = below ? vEdge - L : vEdge, yh0 = below ? vEdge - ta : vEdge;
                    var pv = PlatePart(connId, T, ta, wA, L, HolesArea(2, b.Hole));
                    pv.Spec = $"{nm} {(ap?.Name ?? "")} — aba no apoio, " + pv.Spec;
                    var ph = PlatePart(connId, T, ta, wA, L, HolesArea(gf > 0 ? 2 : 1, b.Hole));
                    ph.Spec = $"{nm} {(ap?.Name ?? "")} — aba na mesa, " + ph.Spec;
                    if (below && !ridgeSecond) Main(pv, p, hostS, checks);
                    PartFactory.Create(db, tr, pv, PartFactory.Box(-wA / 2, yv0, -ta, wA, L, ta), F);
                    PartFactory.Create(db, tr, ph, PartFactory.Box(-wA / 2, yh0, -L, wA, ta, L - ta), F);
                    // parafusos: 2 na aba do apoio (atravessam a mesa/alma do pilar), 2 (ou 1) na mesa da viga
                    double yb = below ? vEdge - L * 0.55 : vEdge + L * 0.55;
                    foreach (int sg in new[] { -1, 1 })
                        AddBolt(db, tr, connId, T, b, ta + pega, faceP + n * pega + Xp * (sg * g / 2) + Yp * yb, -n, Xp);
                    double zb = -Math.Max(tTrim + Nbr8800.MinEdge(b.D) + 5, L * 0.6);
                    foreach (double xb in gf > 0 ? new[] { -gf / 2, gf / 2 } : new[] { 0.0 })
                    {
                        Point3d ob = below ? faceP + n * zb + Xp * xb + Yp * (vBot + tfv) : faceP + n * zb + Xp * xb + Yp * (vTop + ta);
                        AddBolt(db, tr, connId, T, b, ta + tf, ob, -Yp, Xp);
                    }
                }
                AngleL("Cantoneira de assento", aSeat, Ls, ts, true);
                AngleL("Cantoneira de topo", aTop, Lt, tt, false);
                checks.Add(new CheckItem(CheckLevel.Ok, $"Assento {aSeat?.Name} + cantoneira de topo {aTop?.Name}: ligação flexível, folga de {gap:0} mm entre a viga e o apoio. Verificar a aba do assento à flexão (manual CBCA)."));
                return checks;
            }

            if (angleCx || finCx || weldCx)
            {
                // linhas de furos entre as mesas (as das variantes flexíveis)
                var inner = new List<double>();
                double iT = vTop - tfv - pf, iB = vBot + tfv + pf;
                int ni = Math.Max(2, p.Int("nint", 2));
                for (int i = 0; i < ni; i++) inner.Add(iT + (iB - iT) * i / (ni - 1));
                double e0 = Nbr8800.MinEdge(b.D) + 3;
                double vA1 = inner.Max() + e0, vA0 = inner.Min() - e0, hA = vA1 - vA0;
                Point3d faceP = E + n * tTrim;                     // face do apoio
                if (weldCx)
                {
                    bool bbW = type == ConnectionDefs.BeamBeam, cjp = !bbW && (p["soldaMesa"] ?? "").StartsWith("Penetr");
                    string onde = p.Bool("campo") ? "de campo" : "de oficina";
                    string wtxt = bbW
                        ? $"alma com filete {N(p.Num("soldaAlma"))} mm dos dois lados; mesas recortadas ({p["recorte"]}: {N(p.Num("recC"))} × {N(p.Num("recH"))} mm, R {N(p.Num("recR"))})"
                        : cjp ? $"mesas com penetração total, entalhe de acesso {N(p.Num("entL"))} × {N(p.Num("entH"))} mm R {N(p.Num("entR"))}; alma com filete {N(p.Num("soldaAlma"))} mm dos dois lados"
                              : $"mesas e alma com filete (alma {N(p.Num("soldaAlma"))} mm) dos dois lados";
                    var wpd = Part(PartKind.Chapa, connId, T, $"Solda {onde} viga × apoio — {wtxt} — {beam.Profile.Name}", "Solda (sem chapa)");
                    wpd.WeightKg = 0;
                    if (!ridgeSecond) Main(wpd, p, beam.Handle + (column != null ? "," + column.Handle : ""), checks);
                    PartFactory.Create(db, tr, wpd, PartFactory.Plate(PartFactory.Rect(-beam.Bf / 2, vBot, beam.Bf / 2, vTop), 1, null, -1), frame);
                    checks.Add(new CheckItem(CheckLevel.Ok, $"Ligação soldada ({onde}): {wtxt}.", "NBR 8800 6.2 / AWS D1.1"));
                    checks.Add(new CheckItem(CheckLevel.Atencao, "Entalhes e recortes entram no detalhe e na lista; o sólido 3D da viga não é cortado."));
                    return checks;
                }
                var ang = Catalog.Find("L 3\" x 1/4\"") ?? Catalog.AllProfiles.FirstOrDefault(q => q.Shape == ShapeKind.L && q.Bf >= 75);
                double leg = angleCx ? (ang?.Bf ?? 76) : 0, ta = angleCx ? (ang?.T ?? 6.35) : t;
                double gWeb = angleCx ? leg * 0.55 : 50;          // furo na aba da alma, a partir da face do apoio
                bool firstPart = true;
                foreach (int sg in angleCx ? new[] { 1, -1 } : new[] { 1 })
                {
                    // aba na alma da viga (cantoneira) ou a própria aleta
                    double lw = angleCx ? leg : gWeb + e0;
                    var wpl = PlatePart(connId, T, ta, lw, hA, angleCx ? 0 : HolesArea(inner.Count, b.Hole));
                    wpl.Spec = (angleCx ? $"Cantoneira {(ang?.Name ?? "L 76x6,3")} — aba na alma, " : "Aleta (chapa simples) ") + wpl.Spec;
                    if (firstPart && !ridgeSecond) Main(wpl, p, beam.Handle + (column != null ? "," + column.Handle : ""), checks);
                    firstPart = false;
                    Vector3d xw = -n, yw = Yp;
                    double zw = xw.CrossProduct(yw).DotProduct(Xp * sg) > 0 ? 0 : -ta;
                    PartFactory.Create(db, tr, wpl, PartFactory.Plate(PartFactory.Rect(0, vA0, lw, vA1), ta, null, zw), PartFactory.FrameOf(faceP + Xp * (sg * twb / 2), xw, yw));
                    if (angleCx)
                    {
                        // aba no apoio
                        var spl = PlatePart(connId, T, ta, leg, hA, HolesArea(inner.Count, b.Hole));
                        spl.Spec = $"Cantoneira {(ang?.Name ?? "L 76x6,3")} — aba no apoio, " + spl.Spec;
                        Vector3d xs = Xp * sg, ys = Yp;
                        double zs = xs.CrossProduct(ys).DotProduct(n) > 0 ? -ta : 0;
                        PartFactory.Create(db, tr, spl, PartFactory.Plate(PartFactory.Rect(0, vA0, leg, vA1), ta, null, zs), PartFactory.FrameOf(faceP + Xp * (sg * twb / 2), xs, ys));
                        foreach (var v in inner)
                            AddBolt(db, tr, connId, T, b, ta + pega, faceP + n * pega + Xp * (sg * (twb / 2 + leg * 0.55)) + Yp * v, -n, Xp);
                    }
                }
                // parafusos na alma da viga (atravessam as duas abas, ou aleta + alma)
                foreach (var v in inner)
                {
                    double grip = angleCx ? 2 * ta + twb : ta + twb;
                    Point3d o = faceP - n * gWeb + Xp * (twb / 2 + ta) + Yp * v;
                    AddBolt(db, tr, connId, T, b, grip, o, -Xp, n);
                }
                checks.Add(new CheckItem(CheckLevel.Ok, (angleCx ? "Cantoneira dupla" : "Chapa simples (aleta)") + $": {inner.Count} parafuso(s) na alma, folga de {gap:0} mm entre a viga e o apoio (ligação flexível)."));
                return checks;
            }

            var pd = PlatePart(connId, T, t, width, v1 - v0, HolesArea(pos.Count, b.Hole));
            pd.Spec = "Chapa de extremidade " + pd.Spec;
            if (!ridgeSecond) Main(pd, p, beam.Handle + (column != null ? "," + column.Handle : ""), checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(-width / 2, v0, width / 2, v1), t,
                pos.Select(q => Tuple.Create(q, b.Hole)).ToList()), frame);

            if (addBolts)
            {
                // cabeça do lado de fora (atrás da peça oposta), eixo apontando para a viga
                double grip = t + pega;
                foreach (var q in pos)
                {
                    Point3d o = E + n * (t + pega) + Xp * q.X + Yp * q.Y;
                    AddBolt(db, tr, connId, T, b, grip, o, -n, Xp);
                }
            }

            // enrijecedores do pilar na altura das mesas da viga
            if (column != null && p.Bool("enrij") && column.Profile != null && column.Profile.Shape == ShapeKind.I)
            {
                var sp = ConnectionDefs.DefaultsStiffener(column.Profile);
                foreach (var v in new[] { vTop - tfv / 2, vBot + tfv / 2 })
                {
                    Point3d at = E + Yp * v;
                    double z = (at - column.P1).DotProduct(column.Z);
                    if (z > 0 && z < column.Length) Stiffener(db, tr, column, z, sp, connId, T);
                }
            }
            return checks;
        }

        /// <summary>Emenda de cumeeira: chapa em cada viga e parafusos atravessando as duas.</summary>
        public static List<CheckItem> Ridge(Database db, Transaction tr, MemberGeo a, int endA, MemberGeo b, int endB, ConnParams p, string connId)
        {
            var pa = p.Clone(); pa.Set("pega", p.Num("t")); pa.Set("encurtar", p.Bool("encurtar"));
            pa["_hostB"] = b.Handle; pa["_pontaA"] = endA.ToString(); pa["_pontaB"] = endB.ToString();
            var checks = EndPlate(db, tr, a, endA, pa, connId, null, false, true, ConnectionDefs.Ridge);
            EndPlate(db, tr, b, endB, pa, connId, null, true, false, ConnectionDefs.Ridge);
            return checks;
        }

        // ================================================================ SUPORTE DE TERÇA

        /// <summary>
        /// Suporte na interseção terça × viga. sides: -1 = a terça termina aqui, +1 = começa aqui,
        /// 0 = passa por cima (contínua), 2 = duas terças (uma termina, outra começa). purlin2 = a segunda terça, quando chega em ângulo.
        /// </summary>
        public static List<CheckItem> PurlinCleat(Database db, Transaction tr, MemberGeo purlin, MemberGeo support, ConnParams p, string connId, int sides = 99, MemberGeo purlin2 = null)
        {
            var checks = ConnectionDefs.Get(ConnectionDefs.PurlinCleat).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null || purlin.Profile == null) return checks;
            const string T = ConnectionDefs.PurlinCleat;
            // 2.18: duas terças em ângulo (apoios em leque) recebem a chapa dobrada na divisa ou duas chapas; até 2° fica como sempre
            if (purlin2 != null && purlin2.Profile != null && purlin2.Handle != purlin.Handle && PurlinAngle(purlin, purlin2) > CleatAngleMin)
                return PurlinCleatAngled(db, tr, purlin, purlin2, support, p, connId, checks, b);
            p["_hostB"] = ""; p["_angulo"] = "";

            // ponto da terça mais próximo do eixo do apoio
            double zc = ClosestParam(purlin.P1, purlin.Z, support.P1, support.Z);
            double Lp = purlin.Length;
            if (sides == 99) sides = zc < Lp * 0.15 ? 1 : zc > Lp * 0.85 ? -1 : 0;
            p["_lados"] = sides.ToString();

            double tc = p.Num("t"), h = p.Num("h"), e = p.Num("e"), yh = p.Num("yfuro"), s = p.Num("s");
            int nb = p.Int("n", 2);
            double e0 = Math.Max(e, 25);
            // padrão HN: cantoneira parafusada também no banzo (2 parafusos, um de cada lado do enrijecedor central)
            bool bolted = ConnectionDefs.CleatBolted(p);
            var bB = bolted ? (Catalog.FindBolt(p["parafB"]) ?? b) : null;
            bool supChan = TrussKit.IsChannel(support.Profile);
            double supW = support.Profile == null ? 150 : supChan ? support.Profile.D : support.Profile.Bf;      // largura do apoio na direção da terça
            double ub = 0, eB = 0;
            if (bolted)
            {
                eB = Math.Max(Nbr8800.MinEdge(bB.D), 20);
                ub = Math.Max(1.5 * bB.D + tc / 2 + 6, Math.Min(supW / 2 - eB, 40));
                if (ub > supW / 2 - eB + 0.5) checks.Add(new CheckItem(CheckLevel.Atencao, $"Apoio estreito ({N(supW)} mm) para 2 parafusos {bB.Name} na aba: borda menor que a mínima. Use parafuso menor ou a cantoneira soldada."));
            }
            // 2.17: o suporte inteiro pode ser deslocado ao longo da terça; zc passa a ser o centro do suporte, zEixo o eixo do apoio
            double zEixo = zc, desl = p.Num("desl", 0);
            p["_recuo"] = "";
            zc += desl;
            var zs = new List<double>(); double zmin = 0, zmax = 0;
            void Arranjo()
            {
                zs.Clear();
                void Side(int sg) { for (int k = 0; k < nb; k++) zs.Add(zc + sg * (e0 + k * s)); }
                if (sides == 1) Side(1);
                else if (sides == -1) Side(-1);
                else if (sides == 2) { Side(1); Side(-1); }
                else for (int k = 0; k < nb; k++) zs.Add(zc + (k - (nb - 1) / 2.0) * s);
                zmin = zs.Min() - e; zmax = zs.Max() + e;
                if (sides == 1) zmin = Math.Min(zmin, zc - e0);
                if (sides == -1) zmax = Math.Max(zmax, zc + e0);
                if (bolted) { zmin = Math.Min(zmin, zc - ub - eB); zmax = Math.Max(zmax, zc + ub + eB); }
            }
            Arranjo();
            // com deslocamento 0 e a terça terminando no apoio, o suporte recua para não passar da ponta da terça;
            // na cantoneira parafusada no banzo, só até onde os dois parafusos da aba continuam com borda no apoio
            if (Math.Abs(desl) < 0.01 && (sides == 1 || sides == -1))
            {
                double rec = zmin < -0.5 ? -zmin : zmax > Lp + 0.5 ? Lp - zmax : 0;
                if (bolted) { double folgaAp = Math.Max(0, supW / 2 - eB - ub); rec = Math.Max(-folgaAp, Math.Min(folgaAp, rec)); }
                if (Math.Abs(rec) > 0.5) { zc += rec; Arranjo(); p["_recuo"] = rec.ToString("0.#", CultureInfo.InvariantCulture); }
                if (zmin < -0.5 || zmax > Lp + 0.5)
                    checks.Add(new CheckItem(CheckLevel.Atencao, $"O suporte passa {N(Math.Max(-zmin, zmax - Lp))} mm da ponta da terça: o apoio não tem largura para recuar mais com os 2 parafusos na aba."));
            }
            // suporte de duas terças sem deslocamento: a chapa cobre as duas pontas, não é aviso (visto no ZWCAD: saía em todo apoio do meio)
            else if ((zmin < -0.5 || zmax > Lp + 0.5) && !(sides == 2 && Math.Abs(desl) < 0.01))
                checks.Add(new CheckItem(CheckLevel.Atencao, (Math.Abs(desl) < 0.01 ? "O suporte passa " : "Com esse deslocamento o suporte passa ") + $"{N(Math.Max(-zmin, zmax - Lp))} mm da ponta da terça."));
            if (bolted && Math.Abs(zc - zEixo) + ub + eB > supW / 2 + 0.5)
                checks.Add(new CheckItem(CheckLevel.Atencao, $"Com esse deslocamento os parafusos da aba ficam com borda menor que a mínima no apoio ({N(supW)} mm de largura)."));
            else if (!bolted && Math.Abs(zc - zEixo) > supW / 2 + 0.5)
                checks.Add(new CheckItem(CheckLevel.Atencao, $"Com esse deslocamento o centro do suporte sai de cima do apoio ({N(supW)} mm de largura)."));
            double w = zmax - zmin;

            double xWeb = -purlin.Bf / 2;               // face externa da alma (U, Ue)
            double tw = purlin.Profile.Shape == ShapeKind.I ? purlin.Profile.Tw : purlin.Profile.T;
            if (purlin.Profile.Shape == ShapeKind.I) xWeb = -tw / 2;
            Point3d origin = purlin.At(xWeb, purlin.YBottom, zmin);
            // u = ao longo da terça, v = "cima" da terça, normal = -X (chapa do lado de fora da alma)
            Matrix3d frame = PlateFrame(origin, purlin.Z, purlin.Y, -purlin.X);
            var holes = zs.Select(z => Tuple.Create(new P2(z - zmin, yh), b.Hole)).ToList();
            var pd = PlatePart(connId, T, tc, w, h, HolesArea(zs.Count, b.Hole));
            pd.Spec = "Suporte de terça " + pd.Spec;
            Main(pd, p, purlin.Handle + "," + support.Handle, checks);
            // 2.20.12: terça no prumo sobre banzo inclinado: o canto de baixo da espessura entrava no apoio (visto no ZWCAD com sólidos:
            // 0,8 mm, 116 mm³ em cada suporte das treliças). Sobe a borda de baixo só o preciso para o canto encostar.
            double liftB = 0;
            {
                Vector3d nUp = Math.Abs(support.Y.Z) >= Math.Abs(support.X.Z) ? support.Y : support.X;
                if (nUp.Z < 0) nUp = -nUp;
                // face de cima do apoio, no lugar do suporte (a terça pode estar um pouco abaixo dela)
                double desce = 0;
                if (support.Profile != null)
                {
                    double topOff = SectionOffsets(support).Max(o => o.DotProduct(nUp));
                    Point3d topPt = support.P1 + support.Z * (origin - support.P1).DotProduct(support.Z) + nUp * topOff;
                    foreach (double u in new[] { 0.0, w }) foreach (double sz in new[] { 0.0, tc })
                        desce = Math.Max(desce, (topPt - (origin + purlin.Z * u - purlin.X * sz)).DotProduct(nUp));
                    // a aba deitada da cantoneira (ou da chapa dobrada) sai da mesma borda de baixo, para fora da alma
                    string vrA = p["var"] ?? "";
                    if (vrA.StartsWith("Cantoneira") || vrA.StartsWith("Chapa dobrada") || bolted)
                    {
                        double abaA = bolted ? Math.Max(30, p.Num("aba", 75)) : Math.Max(30, p.Num("aba", 50));
                        foreach (double u in new[] { 0.0, w }) foreach (double sz in new[] { 0.0, abaA })
                            desce = Math.Max(desce, (topPt - (origin + purlin.Z * u - purlin.X * sz)).DotProduct(nUp));
                    }
                }
                double vUp = purlin.Y.DotProduct(nUp);
                if (desce > 0.05 && vUp > 0.2 && desce / vUp < 10) liftB = desce / vUp;
            }
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, liftB, w, h), tc, holes), frame);
            Point3d originA = origin + purlin.Y * liftB;              // aba e enrijecedor sobem junto com a borda de baixo

            double grip = tc + tw;
            foreach (var z in zs)
                AddBolt(db, tr, connId, T, b, grip, purlin.At(xWeb - tc, purlin.YBottom + yh, z), purlin.X, purlin.Z);

            // variantes: aba deitada (cantoneira / chapa dobrada) soldada no apoio; nervura atrás da chapa
            string vr = p["var"] ?? "";
            Vector3d ox = purlin.Z, oy = purlin.Y, oz = -purlin.X;      // x ao longo da terça, y para cima, z para fora da alma
            if (vr.StartsWith("Cantoneira") || vr.StartsWith("Chapa dobrada"))
            {
                double aba = Math.Max(30, p.Num("aba", 50));
                var lp = PlatePart(connId, T, tc, w, aba, 0);
                lp.Spec = (vr.StartsWith("Cantoneira") ? "Aba da cantoneira de terça " : "Aba da chapa dobrada ") + lp.Spec;
                PartFactory.Create(db, tr, lp, PartFactory.Box(0, 0, 0, w, tc, aba), PartFactory.FrameOf(originA, ox, oy));
                if (vr.StartsWith("Cantoneira")) pd.Spec = pd.Spec.Replace("Suporte de terça", "Suporte de terça (cantoneira)");
            }
            if (bolted)
            {
                double aba = Math.Max(30, p.Num("aba", 75));
                double tSup = support.Profile == null ? 6 : support.Profile.Family == "Chapa de topo" ? support.Profile.D : supChan ? ChordInfo.Web(support.Profile) : support.Profile.Shape == ShapeKind.I ? support.Profile.Tf : support.Profile.T;
                double zo = tc + Math.Max(eB, (aba - tc) / 2);
                foreach (int sg in new[] { -1, 1 })
                    AddBolt(db, tr, connId, T, bB, tc + Math.Max(tSup, 1), originA + ox * (zc - zmin + sg * ub) + oy * tc + oz * zo, -oy, ox);
                // enrijecedor no meio, entre as duas abas
                double sw = Math.Max(30, aba - tc - 5), sh = Math.Max(40, h - tc - 10), ts = tc;
                var tri = new List<P2> { new P2(0, 0), new P2(sw, 0), new P2(sw, Math.Min(15, sh / 3)), new P2(Math.Min(15, sw / 3), sh), new P2(0, sh) };
                var sp = PlatePart(connId, T, ts, sw, sh, 0);
                sp.AreaMm2 = sw * sh * 0.6; sp.WeightKg = sp.AreaMm2 * ts * Rho; sp.Spec = "Enrijecedor do suporte " + sp.Spec;
                PartFactory.Create(db, tr, sp, PartFactory.Plate(tri, ts, null, -ts / 2), PartFactory.FrameOf(originA + ox * (zc - zmin) + oz * tc + oy * tc, oz, oy));
                pd.Spec = pd.Spec.Replace("(cantoneira)", "(cantoneira parafusada)");
            }
            if (vr.Contains("nervura"))
            {
                double nw = Math.Max(40, h * 0.5), nh = h * 0.85, tn = tc;
                var tri = new List<P2> { new P2(0, 0), new P2(nw, 0), new P2(Math.Min(15, nw / 3), nh), new P2(0, nh) };
                var np = PlatePart(connId, T, tn, nw, nh, 0);
                np.AreaMm2 = nw * nh * 0.55; np.WeightKg = np.AreaMm2 * tn * Rho; np.Spec = "Nervura do suporte " + np.Spec;
                Point3d no = origin + ox * (w / 2) + oz * tc;
                PartFactory.Create(db, tr, np, PartFactory.Plate(tri, tn, null, -tn / 2), PartFactory.FrameOf(no, oz, oy));
            }
            return checks;
        }

        /// <summary>Parâmetro (ao longo de a) do ponto da reta a mais próximo da reta b.</summary>
        public static double ClosestParam(Point3d pa, Vector3d da, Point3d pb, Vector3d db)
        {
            Vector3d w0 = pa - pb;
            double a = da.DotProduct(da), bb = da.DotProduct(db), c = db.DotProduct(db), d = da.DotProduct(w0), e = db.DotProduct(w0);
            double den = a * c - bb * bb;
            if (Math.Abs(den) < 1e-9) return 0;
            return (bb * e - c * d) / den;
        }

        // ================================================================ ENRIJECEDORES

        public static List<CheckItem> Stiffener(Database db, Transaction tr, MemberGeo m, double z, ConnParams p, string connId, string type = ConnectionDefs.Stiffener)
        {
            var checks = ConnectionDefs.Get(ConnectionDefs.Stiffener).Check(p);
            if (m.Profile == null || m.Profile.Shape != ShapeKind.I) return checks;
            double t = p.Num("t"), c = p.Num("c");
            double tw = m.Profile.Tw, tf = m.Profile.Tf, bf = m.Bf;
            double yb = m.YBottom + tf, yt = m.YTop - tf;
            bool both = !p["lados"].StartsWith("S");
            bool first = true;
            foreach (int sg in both ? new[] { 1, -1 } : new[] { 1 })
            {
                double x0 = sg * tw / 2, x1 = sg * (bf / 2 - 1);
                var outline = new List<P2>
                {
                    new P2(x0, yb + c), new P2(x0 + sg * c, yb), new P2(x1, yb),
                    new P2(x1, yt), new P2(x0 + sg * c, yt), new P2(x0, yt - c)
                };
                if (sg < 0) outline.Reverse();
                var frame = PartFactory.FrameOf(m.At(0, 0, z - t / 2), m.X, m.Y);
                double bs = Math.Abs(x1 - x0), hs = yt - yb;
                var pd = PlatePart(connId, type, t, bs, hs, 0);
                pd.AreaMm2 = bs * hs - c * c;
                pd.WeightKg = pd.AreaMm2 * t * Rho;
                pd.Spec = "Enrijecedor " + pd.Spec;
                if (first && type == ConnectionDefs.Stiffener) { Main(pd, p, m.Handle, checks); p["_z"] = z.ToString("0.#", CultureInfo.InvariantCulture); pd.Params = p.Serialize(); }
                first = false;
                PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t), frame);
            }
            return checks;
        }

        // ================================================================ ESTICADOR

        public static void Turnbuckle(Database db, Transaction tr, MemberGeo rod, string connId)
        {
            if (rod.Profile == null) return;
            double d = rod.Profile.D, len = Math.Max(150, 10 * d);
            Point3d mid = rod.P1 + rod.Z * (rod.Length / 2);
            var pd = Part(PartKind.Esticador, connId, ConnectionDefs.Turnbuckle, $"Esticador para {rod.Profile.Name}", $"Esticador {rod.Profile.Name}", "Aço forjado");
            pd.Length = len;
            pd.WeightKg = Math.PI * Math.Pow(d * 0.9, 2) * len * Rho * 0.5;
            pd.Hosts = rod.Handle;
            pd.Params = new ConnParams().Serialize();
            var s = PartFactory.Cylinder(d * 0.95, len, new Point3d(0, 0, -len / 2));
            var frame = PartFactory.FrameOf(mid, rod.X, rod.Y);
            PartFactory.Create(db, tr, pd, s, frame);
        }

        // ================================================================ CONTRAVENTO × APOIO

        /// <summary>
        /// Chapa perpendicular à barra redonda, soldada na face do pilar/viga, com furo; a barra passa, recebe arruela e
        /// porca(s) e é cortada no comprimento certo. end = 0 (P1) ou 1 (P2).
        /// </summary>
        public static List<CheckItem> RodPlate(Database db, Transaction tr, MemberGeo rod, int end, MemberGeo sup, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.RodPlate;
            var checks = ConnectionDefs.Get(T).Check(p);
            int nCheckIni = checks.Count;
            if (rod.Profile == null || sup.Profile == null) return checks;
            p["_ponta"] = end.ToString();
            double d = rod.D, t = p.Num("t"), b = p.Num("b"), hole = d + p.Num("folga");
            // 2.19: cantoneira de esticamento no lugar da chapa (a aba furada faz o papel da chapa)
            Profile cant = ConnectionDefs.RodAngle(p) ? Catalog.Find(p["cant"]) : null;
            if (ConnectionDefs.RodAngle(p) && (cant == null || cant.Shape != ShapeKind.L)) return checks;
            if (cant != null) { t = cant.T; b = cant.Bf; }
            bool twoSides = p["porcas"].StartsWith("Porca dos dois");
            Vector3d dirOut = end == 0 ? -rod.Z : rod.Z;
            Point3d E = end == 0 ? rod.P1 : rod.P2;

            // centro da seção do apoio mais próximo da ponta
            double zs = Math.Max(0, Math.Min(sup.Length, sup.Param(E)));
            Point3d C = sup.At(0, sup.YMid, zs);
            Vector3d w = E - C;
            Vector3d u = w - sup.Z * w.DotProduct(sup.Z);
            if (u.Length < 1) { Vector3d back = -dirOut; u = back - sup.Z * back.DotProduct(sup.Z); }
            if (u.Length < 1e-6) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra paralela ao apoio: não há onde soldar a chapa.")); return checks; }
            u = u.GetNormal();
            // a ponta pode cair dentro da seção do apoio (contravento de cobertura no plano da viga): a direção "centro → ponta"
            // fica quase perpendicular à barra e a ponta nova ia parar a centenas de metros. Nesse caso vale a face por onde a barra chega.
            if (Math.Abs(dirOut.DotProduct(u)) < 0.15)
            {
                Vector3d back = -dirOut, ub = back - sup.Z * back.DotProduct(sup.Z);
                if (ub.Length > 0.15) u = ub.GetNormal();
            }
            double bh = b / 2, bIn = bh;                           // bIn: do furo até a borda do lado do apoio (2.20.10: só ele cresce)
            // lado de fora (furo → borda livre): na chapa fica b/2; na cantoneira a aba é do perfil, então o furo anda e sobra b − bIn
            double Fora() => cant != null ? b - bIn : bh;
            double eMinCant = Nbr8800.MinEdge(d);
            Point3d F = Point3d.Origin, H = Point3d.Origin; Vector3d e1 = Vector3d.XAxis, e2 = Vector3d.YAxis;
            bool quaseFace = false;
            // posiciona a chapa encostada na face (uf = direção do centro para a face, hf = distância do eixo até ela)
            bool Place(Vector3d uf, double hf)
            {
                F = C + uf * hf;                                      // ponto na face do apoio
                // direção, no plano da chapa, que aponta para a face do apoio
                Vector3d v1 = -uf - dirOut * (-uf).DotProduct(dirOut);
                quaseFace = v1.Length < 0.2;
                if (quaseFace) v1 = sup.Z - dirOut * sup.Z.DotProduct(dirOut);
                e1 = v1.GetNormal();
                e2 = dirOut.CrossProduct(e1).GetNormal();
                double den = dirOut.DotProduct(uf);
                if (Math.Abs(den) < 0.05) return false;
                double sPar = (F - E - e1 * bIn).DotProduct(uf) / den;
                // 2.20.8: com a barra inclinada a chapa fica inclinada e o canto da espessura entrava (t/2)·|cos| no apoio
                // (visto no ZWCAD com sólidos: 4,3 mm na alma com chapa de 12,5; as duas chapas dos lados da alma se cruzavam).
                // Recua meia espessura ao longo da barra: o canto só encosta na face.
                sPar += t / 2 * Math.Sign(den);
                H = E + dirOut * sPar;                                // centro do furo (meio da espessura)
                return true;
            }
            // folga (mm) entre a face do apoio e o que passa da chapa para o lado dele: porca(s) e ponta da barra
            double FolgaPorcas(Vector3d uf)
            {
                double nH = 0.9 * d, den = dirOut.DotProduct(uf), lat = Math.Sqrt(Math.Max(0, 1 - den * den));
                bool dois = p["porcas"].StartsWith("Porca dos dois");
                Point3d fimPorca = H + dirOut * (t / 2 + 3 + (dois ? 1 : 2) * nH);
                Point3d ponta = H + dirOut * (t / 2 + 3 + 2 * nH + p.Num("sobra"));
                return Math.Min((fimPorca - F).DotProduct(uf) - 0.85 * d * lat, (ponta - F).DotProduct(uf) - d / 2 * lat);
            }
            double hx = sup.Bf / 2 * Math.Abs(u.DotProduct(sup.X)) + sup.D / 2 * Math.Abs(u.DotProduct(sup.Y));
            // 2.20.5: perfil I visto pelo lado da alma (barra chegando a menos de ~25° da normal da alma): a chapa vai até a alma,
            // entre as mesas, em vez de parar no plano das pontas das mesas, solta (decisão do dono em 18/12/2026, visto no ZWCAD).
            // Só se a chapa (ou a cantoneira) couber entre as mesas; senão fica na ponta das mesas, com aviso.
            var sp = sup.Profile;
            if (sp.Shape == ShapeKind.I && sp.Tw > 0 && sp.Tf > 0 && Math.Abs(u.DotProduct(sup.X)) > 0.9)
            {
                Vector3d uw = u.DotProduct(sup.X) > 0 ? sup.X : -sup.X;
                double livre = sp.D / 2 - sp.Tf, ocupa = 0;
                bool cabe = false, folgaOk = false;
                // 2.20.8: na alma, a contraporca (e a ponta da barra) do lado do apoio podem tocar a alma. Com chapa, o lado cresce
                // de 10 em 10 mm até sobrar 2 mm, enquanto couber entre as mesas (decisão do dono em 18/12/2026: "Aumentar o lado
                // só o preciso"). A cantoneira tem a aba do perfil: não cresce, só avisa.
                // 2.20.10: cresce só do furo para o lado da alma; o lado de fora fica com b/2. Com a chapa toda maior, as pontas
                // de fora das chapas das duas diagonais que chegam juntas (X de painéis vizinhos) se cruzavam (visto no ZWCAD;
                // decisão do dono em 18/12/2026: "Afastar as chapas").
                (bool cabe, bool folgaOk, double ocupa) Ajusta()
                {
                    bool cb = false, fk = false; double ocp = 0;
                    for (int k = 0; k < 30; k++)
                    {
                        if (!Place(uw, sp.Tw / 2)) break;
                        double w2 = cant != null ? Math.Max(40, p.Num("compCant", 100)) / 2 : bh;
                        double nExt = Math.Max(t / 2, Math.Max(cant != null ? cant.D : 0, (p["var"] ?? "").Contains("nervura") ? bh : 0));
                        double oc = 0;
                        foreach (int a1 in new[] { -1, 1 }) foreach (int a2 in new[] { -1, 1 }) foreach (int a3 in new[] { -1, 1 })
                            oc = Math.Max(oc, Math.Abs((H + e1 * (a1 > 0 ? bIn : -Fora()) + e2 * (a2 * w2) + dirOut * (a3 * nExt) - C).DotProduct(sup.Y)));
                        if (oc > livre + 0.5) { if (k > 0) { bIn -= cant != null ? 2.5 : 10; Place(uw, sp.Tw / 2); } break; }
                        cb = true; ocp = oc;
                        fk = FolgaPorcas(uw) >= 2 && (H + dirOut * (t / 2 + 3 + 1.8 * d + p.Num("sobra")) - F).DotProduct(uw) >= 5;
                        if (fk) break;
                        // 2.20.11: na cantoneira (aba do perfil) o furo se afasta da aba soldada de 2,5 em 2,5 mm, até a borda livre
                        // mínima da NBR 8800 (decisão do dono em 18/12/2026: "Corrigir a cantoneira"; visto no ZWCAD: contraporca 197 mm³ na alma)
                        if (cant != null && b - (bIn + 2.5) < eMinCant - 0.01) break;
                        bIn += cant != null ? 2.5 : 10;
                    }
                    return (cb, fk, ocp);
                }
                (cabe, folgaOk, ocupa) = Ajusta();
                // 2.20.11: se nem com o furo na borda mínima a contraporca sai da alma, passa para a próxima cantoneira de abas iguais
                // da mesma família (laminada ou dobrada), aba maior e espessura igual ou maior, que caiba entre as mesas
                // (decisão do dono em 18/12/2026: "Corrigir a cantoneira").
                if (cant != null && cabe && !folgaOk)
                {
                    var velha = cant; double tV = t, bV = b;
                    bool dobr = velha.Name.Contains("dobrada");
                    foreach (var cand in Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.L && x.Bf > velha.Bf + 0.5 && Math.Abs(x.Bf - x.D) < 0.5
                                 && x.T >= velha.T - 0.01 && x.Name.Contains("dobrada") == dobr).OrderBy(x => x.Bf).ThenBy(x => x.T))
                    {
                        cant = cand; t = cand.T; b = cand.Bf; bh = b / 2; bIn = bh;
                        var r2 = Ajusta();
                        if (r2.cabe && r2.folgaOk)
                        {
                            (cabe, folgaOk, ocupa) = r2;
                            p["cant"] = cand.Name;
                            checks.RemoveRange(0, nCheckIni);
                            checks.InsertRange(0, ConnectionDefs.Get(T).Check(p));
                            checks.Add(new CheckItem(CheckLevel.Ok, $"Cantoneira trocada de {velha.Name} para {cand.Name}: com a aba menor a contraporca tocava a alma mesmo com o furo na borda mínima."));
                            break;
                        }
                        cant = velha; t = tV; b = bV; bh = b / 2; bIn = bh;
                    }
                    if (cant == velha) (cabe, folgaOk, ocupa) = Ajusta();
                }
                if (!cabe) bIn = bh;
                if (cabe)
                {
                    checks.Add(new CheckItem(CheckLevel.Ok, $"{(cant != null ? "Cantoneira" : "Chapa")} soldada na alma do apoio, entre as mesas (vão livre de {N(2 * livre)} mm; confira o raio de laminação)."));
                    if (cant != null && bIn > bh + 0.5)
                        checks.RemoveAll(k => k.Text.StartsWith("Furo × borda da chapa"));   // a verificação inicial supõe o furo no meio da aba
                    if (cant != null && bIn > bh + 0.5)
                        checks.Add(folgaOk ? new CheckItem(CheckLevel.Ok, $"Furo da cantoneira afastado da aba soldada: {N(bIn)} mm dela e {N(b - bIn)} mm da borda livre (mín. {N(eMinCant)} mm), para a contraporca não tocar a alma.")
                                           : new CheckItem(CheckLevel.Atencao, $"Furo da cantoneira afastado até {N(bIn)} mm da aba soldada (borda livre no mínimo de {N(eMinCant)} mm), mas a contraporca ainda toca a alma: use cantoneira de aba maior."));
                    else if (bIn > bh + 0.5)
                        checks.Add(folgaOk ? new CheckItem(CheckLevel.Ok, $"Chapa alongada do lado da alma: {N(bh + bIn)} mm (furo a {N(bIn)} mm da borda soldada; o lado de fora continua com {N(bh)} mm), para a contraporca não tocar a alma.")
                                           : new CheckItem(CheckLevel.Atencao, $"Chapa alongada do lado da alma até {N(bh + bIn)} mm (o máximo entre as mesas), mas a contraporca ainda toca a alma."));
                    goto colocada;
                }
                if (Place(uw, sp.Tw / 2))
                {
                    double w2 = cant != null ? Math.Max(40, p.Num("compCant", 100)) / 2 : bh;
                    double nExt = Math.Max(t / 2, Math.Max(cant != null ? cant.D : 0, (p["var"] ?? "").Contains("nervura") ? bh : 0));
                    foreach (int a1 in new[] { -1, 1 }) foreach (int a2 in new[] { -1, 1 }) foreach (int a3 in new[] { -1, 1 })
                        ocupa = Math.Max(ocupa, Math.Abs((H + e1 * (a1 * bh) + e2 * (a2 * w2) + dirOut * (a3 * nExt) - C).DotProduct(sup.Y)));
                    checks.Add(new CheckItem(CheckLevel.Atencao, $"{(cant != null ? "A cantoneira" : "A chapa")} não cabe entre as mesas do apoio (ocupa {N(2 * ocupa)} mm, há {N(2 * livre)} mm): ficou no plano das pontas das mesas, sem encostar na alma. Diminua o lado ou use outra solução."));
                }
            }
            if (!Place(u, hx)) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra paralela à face do apoio.")); return checks; }
            colocada:
            if (quaseFace) checks.Add(new CheckItem(CheckLevel.Atencao, "Barra quase perpendicular à face: prefira cantoneira de apoio."));

            double nutH = 0.9 * d, wash = 3;
            double beyond = t / 2 + wash + nutH * 2 + p.Num("sobra");
            Point3d newEnd = H + dirOut * beyond;
            if ((newEnd - F).DotProduct(u) < 5)
                checks.Add(new CheckItem(CheckLevel.Atencao, "A ponta da barra encosta no apoio: aumente o lado da chapa."));
            if (rod.Length - (E - newEnd).Length < 300)
                checks.Add(new CheckItem(CheckLevel.Erro, "Barra ficaria curta demais."));

            // chapa
            Point3d origin = H - dirOut * (t / 2) - e1 * bh - e2 * bh;
            if (cant != null)
            {
                double lc = Math.Max(40, p.Num("compCant", 100)), legH = cant.D; bool inv = p.Bool("invCant");
                Point3d oc = H - dirOut * (t / 2) - e1 * Fora() - e2 * (lc / 2);
                var pc = PlatePart(connId, T, t, b + legH - t, lc, HolesArea(1, hole));
                pc.Spec = $"Cantoneira de esticamento {cant.Name} x {N(lc)}";
                pc.WeightKg = cant.KgM * lc / 1000.0; pc.Length = lc;
                Main(pc, p, rod.Handle + "," + sup.Handle, checks);
                // aba furada (perpendicular à barra) + aba soldada no canto do lado do apoio; normal: para o lado de onde a barra chega
                var sol = PartFactory.Plate(PartFactory.Rect(0, 0, b, lc), t, new[] { Tuple.Create(new P2(Fora(), lc / 2), hole) });
                PartFactory.Unite(sol, PartFactory.Box(b - t, 0, inv ? 0 : t - legH, t, lc, legH));
                PartFactory.Create(db, tr, pc, sol, PartFactory.FrameOf(oc, e1, e2));
                checks.Add(new CheckItem(CheckLevel.Ok, $"Cantoneira de esticamento {cant.Name}, {N(lc)} mm, aba soldada {(inv ? "do lado da porca (invertida)" : "do lado em que a barra chega")}."));
            }
            else
            {
            var pd = PlatePart(connId, T, t, b, bh + bIn, HolesArea(1, hole));
            pd.Spec = "Chapa de contravento " + pd.Spec;
            Main(pd, p, rod.Handle + "," + sup.Handle, checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, bh + bIn, b), t, new[] { Tuple.Create(new P2(bh, bh), hole) }), PartFactory.FrameOf(origin, e1, e2));
            }

            // arruela + porcas
            var frame0 = PartFactory.FrameOf(Point3d.Origin, e1, e2);
            void Cyl(PartKind k, string spec, double r, double h, Point3d at, double kg)
            {
                var c = Part(k, connId, T, spec, spec, "ASTM A563");
                c.WeightKg = kg; c.Length = h;
                var fr = PartFactory.FrameOf(at, e1, e2);
                PartFactory.Create(db, tr, c, PartFactory.Cylinder(r, h, Point3d.Origin), fr);
            }
            string dn = rod.Profile.Name.Replace("BR", "").Trim();
            double kgNut = 0.6 * Math.PI * d * d * nutH * Rho;
            Point3d a0 = H + dirOut * (t / 2);
            Cyl(PartKind.Parafuso, $"Arruela {dn}", d * 1.1, wash, a0, Math.PI * d * d * 0.9 * wash * Rho);
            Cyl(PartKind.Parafuso, $"Porca sextavada {dn}", d * 0.85, nutH, a0 + dirOut * wash, kgNut);
            if (twoSides) Cyl(PartKind.Parafuso, $"Porca sextavada {dn}", d * 0.85, nutH, H - dirOut * (t / 2 + nutH), kgNut);
            else Cyl(PartKind.Parafuso, $"Contraporca {dn}", d * 0.85, nutH, a0 + dirOut * (wash + nutH), kgNut);

            // variante: nervuras atrás da chapa (nas bordas, longe da barra)
            if ((p["var"] ?? "").Contains("nervura"))
            {
                double tn = Catalog.CommercialThickness(Math.Max(6.3, t * 0.75));
                var tri = new List<P2> { new P2(-bh, 0), new P2(bh * 0.4, 0), new P2(-bh, bh) };
                foreach (int sg in new[] { 1, -1 })
                {
                    var np = PlatePart(connId, T, tn, bh * 1.4, bh, 0);
                    np.AreaMm2 = bh * 1.4 * bh / 2; np.WeightKg = np.AreaMm2 * tn * Rho; np.Spec = "Nervura da chapa de contravento " + np.Spec;
                    PartFactory.Create(db, tr, np, PartFactory.Plate(tri, tn, null, -tn / 2), PartFactory.FrameOf(H - dirOut * (t / 2) + e2 * (sg * (bh - tn)), e1, -dirOut));
                }
            }

            // corta/estende a barra
            var br = (BlockReference)tr.GetObject(rod.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, rod.Data, end == 0 ? newEnd : (Point3d?)null, end == 1 ? newEnd : (Point3d?)null);
            if (end == 0) rod.P1 = newEnd; else rod.P2 = newEnd;
            return checks;
        }

        // ================================================================ CHAPA GUSSET (cantoneira, U, barra chata × estrutura)

        /// <summary>
        /// Chapa gusset no plano da barra: nasce soldada na face do apoio e recebe a ponta da barra com n parafusos na linha
        /// do eixo (ou com a barra soldada). A ponta da barra é recuada para deixar a folga até o apoio.
        /// Forma da chapa: trapézio — lado de dentro perpendicular à barra, lados paralelos a ela, lado de fora sobre a face do apoio.
        /// </summary>
        public static List<CheckItem> Gusset(Database db, Transaction tr, MemberGeo bar, int end, MemberGeo sup, ConnParams p, string connId,
                                             string type = ConnectionDefs.Gusset, bool main = true)
        {
            string T = type;
            var checks = ConnectionDefs.Get(ConnectionDefs.Gusset).Check(p);
            if (bar.Profile == null || sup.Profile == null) return checks;
            p["_ponta"] = end.ToString();
            bool welded = (p["var"] ?? "").Contains("soldada");
            var b = Catalog.FindBolt(p["paraf"]);
            if (!welded && b == null) return checks;
            double t = p.Num("t"), larg = Math.Max(40, p.Num("larg")), folga = Math.Max(5, p.Num("folga", 20));
            int n = welded ? 0 : Math.Max(1, p.Int("n", 2));
            double s = p.Num("s"), e = p.Num("e"), lw = p.Num("lsolda", 60);
            double tb = bar.Profile.T > 0 ? bar.Profile.T : bar.Profile.Tw;
            if (tb <= 0) tb = 4.75;

            Vector3d dirOut = end == 0 ? -bar.Z : bar.Z;              // do meio da barra para a ponta (para o apoio)
            Point3d E = end == 0 ? bar.P1 : bar.P2;
            // face do apoio voltada para a barra
            double zs = Math.Max(0, Math.Min(sup.Length, sup.Param(E)));
            Point3d C = sup.At(0, sup.YMid, zs);
            Point3d inside = E - dirOut * Math.Min(300, bar.Length / 2);
            Vector3d wv = inside - C;
            Vector3d u = wv - sup.Z * wv.DotProduct(sup.Z);
            if (u.Length < 1e-6) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra alinhada com o eixo do apoio: não há face para soldar a chapa.") { Block = true }); return checks; }
            u = u.GetNormal();
            // usa a face (mesa ou alma) que mais olha para a barra
            bool byY = Math.Abs(u.DotProduct(sup.Y)) >= Math.Abs(u.DotProduct(sup.X));
            Vector3d nf = byY ? sup.Y * Math.Sign(u.DotProduct(sup.Y)) : sup.X * Math.Sign(u.DotProduct(sup.X));
            double half = byY ? sup.D / 2 : Math.Max(sup.Profile.Tw, sup.Profile.T) / 2;
            if (!byY && sup.Profile.Shape != ShapeKind.I) half = sup.Bf / 2;
            Point3d F = C + nf * half;                                 // ponto na face
            double den = dirOut.DotProduct(nf);
            if (den > -0.15) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra quase paralela à face do apoio: use outro tipo de ligação.") { Block = true }); return checks; }

            // eixos da chapa: x = para o apoio (eixo da barra), y = no plano da chapa, perpendicular à barra
            Vector3d e1 = nf - dirOut * nf.DotProduct(dirOut);
            if (e1.Length < 0.05) { e1 = sup.Z - dirOut * sup.Z.DotProduct(dirOut); }
            e1 = e1.GetNormal();
            Vector3d e2 = dirOut.CrossProduct(e1).GetNormal();         // normal da chapa
            // 2.3: quando a ligação traz o lado da aba (contravento em X), a chapa encosta na face de fora da aba
            double plateOff = tb / 2;
            if (!string.IsNullOrEmpty(p["_abaN"]))
            {
                var c3 = p["_abaN"].Split(';').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var nAba = new Vector3d(c3[0], c3[1], c3[2]); nAba = nAba - dirOut * nAba.DotProduct(dirOut);
                if (nAba.Length > 0.5) { e2 = nAba.GetNormal(); e1 = e2.CrossProduct(dirOut).GetNormal(); plateOff = p.Num("_abaOff", tb / 2); }
            }
            // onde a chapa começa e onde o parafuso começa, ao longo da normal (a chapa ocupa de plateZ a plateZ + t)
            double plateZ = plateOff, boltZ = plateOff - tb;
            // cantoneira: a chapa encosta na face de fora da aba que está no plano dela; a meia espessura do eixo ela ficava
            // longe da aba e cortava a aba deitada (visto no ZWCAD em 18/12/2026)
            if (string.IsNullOrEmpty(p["_abaN"]) && LegFace(bar, e2, out double faceAba, out int ladoAba))
            {
                if (ladoAba > 0) { plateZ = faceAba; boltZ = faceAba - tb; }
                else { plateZ = faceAba - t; boltZ = faceAba - t; }
            }

            // ponta da barra: recuada "folga" da face, medida ao longo da barra
            double sHit = (F - E).DotProduct(nf) / den;                // distância de E até a face, ao longo da barra
            Point3d hit = E + dirOut * sHit;
            // a chapa tem largura: o canto mais avançado da barra não pode passar da face
            double skew = Math.Abs(e1.DotProduct(nf)) / Math.Max(0.15, -den);
            Point3d newEnd = hit - dirOut * (folga + skew * larg / 2);
            double grip = welded ? lw : 2 * e + (n - 1) * s;           // trecho da barra sobre a chapa
            if (bar.Length - (E - newEnd).Length < grip + 200) { checks.Add(new CheckItem(CheckLevel.Erro, "Barra ficaria curta demais para a chapa.")); return checks; }

            // chapa (coordenadas locais: origem no canto de dentro, x ao longo da barra, y transversal)
            Point3d A1 = newEnd - dirOut * grip - e1 * (larg / 2);
            double Lam(Point3d a) => (F - a).DotProduct(nf) / den;      // de um ponto até a face, ao longo da barra
            double l1 = Lam(A1), l2 = Lam(A1 + e1 * larg);
            var outline = new List<P2> { new P2(0, 0), new P2(l1, 0), new P2(l2, larg), new P2(0, larg) };
            var holes = new List<Tuple<P2, double>>();
            for (int i = 0; i < n; i++) holes.Add(Tuple.Create(new P2(e + i * s, larg / 2), b.Hole));
            double area = (l1 + l2) / 2 * larg;
            var pd = PlatePart(connId, T, t, larg, Math.Max(l1, l2), HolesArea(n, b?.Hole ?? 0));
            pd.AreaMm2 = area - HolesArea(n, b?.Hole ?? 0); pd.WeightKg = pd.AreaMm2 * t * Rho;
            pd.Spec = "Chapa gusset " + pd.Spec;
            if (main) Main(pd, p, bar.Handle + "," + sup.Handle, checks);
            // a chapa encosta na aba da barra: meio-plano deslocado de tb/2 + t/2 do eixo
            Point3d origin = A1 + e2 * plateZ;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, holes.Count > 0 ? holes : null), PartFactory.FrameOf(origin, dirOut, e1));   // Z = dirOut × e1 = e2
            for (int i = 0; i < n; i++)
            {
                Point3d h = A1 + dirOut * (e + i * s) + e1 * (larg / 2);
                AddBolt(db, tr, connId, T, b, t + tb, h + e2 * boltZ, e2, dirOut);
            }
            double weld = Math.Sqrt((l2 - l1) * (l2 - l1) + larg * larg);
            checks.Add(new CheckItem(CheckLevel.Ok, $"Solda gusset × apoio: {N(weld)} mm de cada lado, filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
            if (welded) checks.Add(new CheckItem(CheckLevel.Ok, $"Barra × gusset: filete {Nbr8800.MinFillet(Math.Min(t, tb)):0} mm, {N(lw)} mm de cada lado da aba (solda de campo)", "NBR 8800 Tab. 10"));

            // corta/estende a barra até a ponta nova
            var br = (BlockReference)tr.GetObject(bar.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, bar.Data, end == 0 ? newEnd : (Point3d?)null, end == 1 ? newEnd : (Point3d?)null);
            if (end == 0) bar.P1 = newEnd; else bar.P2 = newEnd;
            return checks;
        }

        /// <summary>Gusset nas duas pontas da barra, no apoio mais próximo de cada uma. Devolve quantas criou.</summary>
        public static int GussetAuto(Database db, Transaction tr, MemberGeo bar, ConnParams p, List<CheckItem> last = null)
        {
            int n = 0;
            for (int end = 0; end < 2; end++)
            {
                var sup = NearestSupport(db, tr, end == 0 ? bar.P1 : bar.P2, bar.Handle, 600);
                if (sup == null) continue;
                var c = Gusset(db, tr, bar, end, sup, p.Clone(), NewId());
                if (last != null) { last.Clear(); last.AddRange(c); }
                if (!c.Any(x => x.Level == CheckLevel.Erro && (x.Text.StartsWith("Barra ") || x.Text.StartsWith("Tabela")))) n++;
            }
            return n;
        }

        /// <summary>Peça mais próxima (pilar/viga, não barra redonda) de um ponto, até a distância dada.</summary>
        public static MemberGeo NearestSupport(Database db, Transaction tr, Point3d pt, string exceptHandle, double maxDist = 600, Func<MemberGeo, bool> filter = null)
        {
            MemberGeo best = null; double bd = maxDist;
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null || !DwgStore.IsMember(br, tr)) continue;
                var g = MemberGeo.Read(tr, id);
                if (g == null || g.Handle == exceptHandle || g.Profile == null) continue;
                if (g.Profile.Shape == ShapeKind.BR || g.Profile.Shape == ShapeKind.FB) continue;
                if (filter != null && !filter(g)) continue;
                double z = Math.Max(0, Math.Min(g.Length, g.Param(pt)));
                Point3d c = g.At(0, g.YMid, z);
                double dist = c.DistanceTo(pt) - Math.Max(g.D, g.Bf) / 2;
                if (dist < bd) { bd = dist; best = g; }
            }
            return best;
        }

        /// <summary>Chapas de contravento nas duas pontas de uma barra redonda (quando há apoio perto).</summary>
        public static int RodPlatesAuto(Database db, Transaction tr, MemberGeo rod, ConnParams p = null, Func<MemberGeo, bool> filter = null)
        {
            int n = 0;
            for (int end = 0; end < 2; end++)
            {
                var pt = end == 0 ? rod.P1 : rod.P2;
                var sup = NearestSupport(db, tr, pt, rod.Handle, 600, filter);
                if (sup == null) continue;
                var prm = p?.Clone() ?? ConnectionDefs.DefaultsRodPlate(rod.Profile);
                RodPlate(db, tr, rod, end, sup, prm, NewId());
                n++;
            }
            return n;
        }

        // ================================================================ SUPORTE DE LONGARINA

        /// <summary>
        /// Longarina Ue com abertura para baixo (alma horizontal por cima) encostada no pilar: chapa soldada na face do
        /// pilar, por cima da alma da longarina, com parafusos verticais.
        /// </summary>
        public static List<CheckItem> GirtCleat(Database db, Transaction tr, MemberGeo girt, MemberGeo col, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.GirtCleat;
            var checks = ConnectionDefs.Get(T).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null || girt.Profile == null || col.Profile == null) return checks;
            double zc = ClosestParam(girt.P1, girt.Z, col.P1, col.Z);
            zc = Math.Max(0, Math.Min(girt.Length, zc));
            Point3d axis = girt.At(0, girt.YMid, zc);
            // centro do pilar na mesma cota
            double zCol = Math.Max(0, Math.Min(col.Length, col.Param(axis)));
            Point3d cc = col.At(0, col.YMid, zCol);
            Vector3d w = axis - cc; w = w - girt.Z * w.DotProduct(girt.Z); w = new Vector3d(w.X, w.Y, 0);
            if (w.Length < 1) { checks.Add(new CheckItem(CheckLevel.Erro, "Longarina passando pelo eixo do pilar.")); return checks; }
            w = w.GetNormal();
            double colHalf = col.Bf / 2 * Math.Abs(w.DotProduct(col.X)) + col.D / 2 * Math.Abs(w.DotProduct(col.Y));
            // topo da alma: direção "para cima" da seção girada = -X da seção (abas para baixo)
            Vector3d up = -girt.X;
            if (up.Z < 0) up = -up;
            double tw = girt.Profile.Shape == ShapeKind.U ? girt.Profile.Tw : girt.Profile.T;
            Point3d webTop = axis + up * (girt.Bf / 2);
            double t = p.Num("t"), wl = p.Num("w"), s = p.Int("n", 2) == 2 ? p.Num("s") : 0;
            double depthW = girt.D;                                 // largura da longarina na direção w
            double faceW = (cc - axis).DotProduct(w) + colHalf;     // face do pilar, medida a partir do eixo da longarina (negativa)
            double far = depthW / 2 - 5;
            double len = far - faceW;
            if (len < 30) { checks.Add(new CheckItem(CheckLevel.Atencao, "Longarina afastada do pilar ou sobreposta: confira a posição.")); return checks; }
            var pd = PlatePart(connId, T, t, wl, len, HolesArea(p.Int("n", 2), b.Hole));
            pd.Spec = "Suporte de longarina " + pd.Spec;
            Main(pd, p, girt.Handle + "," + col.Handle, checks);
            Point3d origin = webTop + w * faceW - girt.Z * (wl / 2);
            var holes = new List<Tuple<P2, double>>();
            var zs = p.Int("n", 2) == 2 ? new[] { -s / 2, s / 2 } : new[] { 0.0 };
            bool zFirst = girt.Z.CrossProduct(w).DotProduct(up) > 0;   // escolhe a ordem dos eixos para a chapa crescer para cima
            foreach (var z in zs) holes.Add(zFirst ? Tuple.Create(new P2(wl / 2 + z, -faceW), b.Hole) : Tuple.Create(new P2(-faceW, wl / 2 + z), b.Hole));
            var outline = zFirst ? PartFactory.Rect(0, 0, wl, len) : PartFactory.Rect(0, 0, len, wl);
            var fr = zFirst ? PartFactory.FrameOf(origin, girt.Z, w) : PartFactory.FrameOf(origin, w, girt.Z);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, holes), fr);
            foreach (var z in zs)
                AddBolt(db, tr, connId, T, b, t + tw, webTop + girt.Z * z + up * t, -up, girt.Z);

            // variantes: aba vertical soldada na face do pilar (cantoneira) e nervura
            string vr = p["var"] ?? "";
            if (vr.StartsWith("Cantoneira"))
            {
                double aba = Math.Max(50, Math.Min(100, girt.D * 0.5));
                Point3d vo = webTop + w * faceW - girt.Z * (wl / 2);
                var vf = PartFactory.FrameOf(vo, girt.Z, up);
                Vector3d vz = girt.Z.CrossProduct(up);
                var vp = PlatePart(connId, T, t, wl, aba, 0);
                vp.Spec = "Aba da cantoneira de longarina " + vp.Spec;
                PartFactory.Create(db, tr, vp, PartFactory.Plate(PartFactory.Rect(0, 0, wl, aba + t), t, null, vz.DotProduct(w) > 0 ? 0 : -t), vf);
                if (vr.Contains("nervura"))
                {
                    double nb = Math.Min(len * 0.7, 80), nh = aba;
                    var tri = new List<P2> { new P2(0, t), new P2(nb, t), new P2(Math.Min(12, nb / 4), t + nh), new P2(0, t + nh) };
                    var np = PlatePart(connId, T, t, nb, nh, 0);
                    np.AreaMm2 = nb * nh * 0.55; np.WeightKg = np.AreaMm2 * t * Rho; np.Spec = "Nervura do suporte " + np.Spec;
                    PartFactory.Create(db, tr, np, PartFactory.Plate(tri, t, null, -t / 2), PartFactory.FrameOf(webTop + w * (faceW + t), w, up));
                }
            }
            return checks;
        }

        // ================================================================ MÃO-FRANCESA (banzo inferior × terça)

        /// <summary>Plano e medidas da ligação da mão-francesa; usado ao montar a ligação e, antes disso, para saber por onde a barra vai passar.</summary>
        internal class KneeFrame
        {
            public bool Ok;
            public Point3d C, O, Wb; public double zCB, chordW, vScale, den; public Vector3d nW, uDir, vDir;
            readonly MemberGeo chord; readonly double e, u0, vb, sb; readonly int nb;

            public KneeFrame(MemberGeo chord, MemberGeo pu0, ConnParams p, double boltD)
            {
                this.chord = chord; e = p.Num("e"); u0 = p.Num("u0"); vb = p.Num("vb");
                nb = Math.Max(1, Math.Min(2, p.Int("nparaf", 2))); sb = Math.Max(40, Math.Ceiling(3 * boltD / 5) * 5);   // espaçamento entre os 2 parafusos (≥ 3d)
                bool chordChan = TrussKit.IsChannel(chord.Profile);
                // estação do banzo sob a terça e face de baixo do banzo
                double zr = Math.Max(0, Math.Min(chord.Length, ClosestParam(chord.P1, chord.Z, pu0.P1, pu0.Z)));
                C = chord.At(0, chord.YMid, zr);
                zCB = chordChan ? C.Z - TrussKit.ChordDepthInPlane(chord.Profile) / 2 : chord.At(0, chord.YBottom, zr).Z;
                chordW = chordChan ? chord.Profile.D : chord.Profile.Bf;   // largura do banzo na direção da terça
                // plano da face de trás da alma da terça
                nW = (-pu0.X).GetNormal();
                Wb = pu0.At(WebX(pu0), pu0.YMid, pu0.Param(C));
                den = chord.Z.DotProduct(nW);
                if (Math.Abs(den) < 0.3) return;
                uDir = new Vector3d(pu0.Z.X, pu0.Z.Y, 0);
                uDir = (uDir - nW * uDir.DotProduct(nW)).GetNormal();
                vDir = uDir.CrossProduct(nW).GetNormal();
                if (vDir.Z < 0) vDir = -vDir;
                O = OnPlane(new Point3d(C.X, C.Y, zCB));                // centro da borda de cima da chapa (sob o banzo)
                vScale = Math.Max(0.3, vDir.Z);                         // queda vertical → distância no plano
                Ok = true;
            }

            static double WebX(MemberGeo pu)
            {
                double tw = pu.Profile.Shape == ShapeKind.I || pu.Profile.Shape == ShapeKind.U ? pu.Profile.Tw : pu.Profile.T;
                return TrussKit.IsChannel(pu.Profile) ? -pu.Bf / 2 : -tw / 2;
            }

            public Point3d OnPlane(Point3d q) => q + chord.Z * (-(q - Wb).DotProduct(nW) / den);
            public int Side(Point3d top) => (top - O).DotProduct(uDir) >= 0 ? 1 : -1;

            /// <summary>Furos de baixo e de cima, direção e pontas finais da cantoneira. Devolve false se ela ficaria curta demais.</summary>
            public bool Rod(MemberGeo pu, double bfB, Point3d top, int sg, out Point3d Hb, out Point3d Ht, out Vector3d d, out Point3d A, out Point3d B)
            {
                Ht = pu.At(WebX(pu), pu.YMid, Math.Max(40, Math.Min(pu.Length - 40, pu.Param(top))));
                // a cantoneira sobe ao lado do banzo: o 1º furo fica além da borda do banzo (meia aba + 10 mm de folga),
                // senão a barra atravessaria o banzo no caminho até a terça
                double u0e = Math.Max(u0, chordW / 2 + bfB / 2 + 10);
                Hb = O + uDir * (sg * u0e) - vDir * (vb / vScale);      // furo de cima na chapa (mais perto do banzo)
                d = Ht - Hb; A = Hb; B = Ht;
                if (d.Length < 150 + (nb - 1) * 2 * sb) return false;
                d = d.GetNormal();
                // com 2 parafusos, o segundo fica abaixo, ao longo da barra (a chapa desce para recebê-lo)
                A = Hb - d * ((nb - 1) * sb + e) + nW * (bfB / 2); B = Ht + d * e + nW * (bfB / 2);
                return true;
            }
        }

        /// <summary>
        /// Mão-francesa (banzo inferior/viga × terça), padrão HN v0.6:
        /// as cantoneiras ficam com a aba encostada na face de trás da alma da terça e, embaixo, numa chapa
        /// TRANSVERSAL soldada sob o banzo (uma chapa só para os dois lados) — ou numa cantoneira com nervura
        /// soldada sob o banzo (mesmo princípio do apoio de terça). As cantoneiras são reposicionadas e giradas
        /// para que a aba fique plana no plano da alma da terça; 1 parafuso em cada ponta.
        /// pairs: (cantoneira, terça) — 1 ou 2 (um de cada lado do banzo).
        /// </summary>
        public static List<CheckItem> KneeBrace(Database db, Transaction tr, MemberGeo chord, List<Tuple<MemberGeo, MemberGeo>> pairs, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.KneeBrace;
            var first = pairs.FirstOrDefault(x => x.Item1?.Profile != null && x.Item2?.Profile != null);
            if (first != null) ConnectionDefs.PutHost(p, first.Item1.Profile);
            var checks = ConnectionDefs.Get(T).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null || chord?.Profile == null || first == null) return checks;
            var pu0 = first.Item2;
            bool chordChan = TrussKit.IsChannel(chord.Profile);
            double t = p.Num("t"), e = p.Num("e"), u0 = p.Num("u0"), vb = p.Num("vb"), ep = p.Num("ep");
            string tipo = p["tipo"];

            var fr = new KneeFrame(chord, pu0, p, b.D);
            if (!fr.Ok) { checks.Add(new CheckItem(CheckLevel.Erro, "A terça não cruza o banzo (paralelos?): mão-francesa não montada.")); return checks; }
            Point3d C = fr.C, O = fr.O, Wb = fr.Wb; double zCB = fr.zCB, chordW = fr.chordW, vScale = fr.vScale, den = fr.den;
            Vector3d nW = fr.nW, uDir = fr.uDir, vDir = fr.vDir;
            Point3d OnPlane(Point3d q) => fr.OnPlane(q);

            double tA = 4; int nSides = 0; var sidesUsed = new List<int>();
            int nb = Math.Max(1, Math.Min(2, p.Int("nparaf", 2)));
            double sb = Math.Max(40, Math.Ceiling(3 * b.D / 5) * 5);          // espaçamento entre os 2 parafusos (≥ 3d)
            var holePts = new List<P2>();
            foreach (var pr in pairs)
            {
                var br = pr.Item1; var pu = pr.Item2;
                if (br?.Profile == null || pu?.Profile == null) continue;
                tA = br.Profile.T > 0 ? br.Profile.T : 4;
                double bfB = br.Profile.Bf;
                // ponta de cima = a mais alta; lado = para onde ela vai ao longo da terça
                Point3d top0 = br.P1.Z >= br.P2.Z ? br.P1 : br.P2;
                int sg = fr.Side(top0);
                if (sidesUsed.Contains(sg)) sg = -sg;
                sidesUsed.Add(sg);
                double twq = pu.Profile.Shape == ShapeKind.I || pu.Profile.Shape == ShapeKind.U ? pu.Profile.Tw : pu.Profile.T;
                if (!fr.Rod(pu, bfB, top0, sg, out Point3d Hb, out Point3d Ht, out Vector3d d, out Point3d A, out Point3d B))
                { checks.Add(new CheckItem(CheckLevel.Erro, "Mão-francesa curta demais (terça muito perto do banzo): use agulha/escora ou 1 parafuso por ponta.")); continue; }
                double ang = Math.Asin(Math.Min(1, Math.Abs(d.DotProduct(vDir)))) * 180 / Math.PI;
                if (ang < 30) checks.Add(new CheckItem(CheckLevel.Atencao, $"Mão-francesa deitada ({ang:0}°): pouca rigidez. Use a terça mais próxima ou aproxime da treliça (ideal 35° a 55°)."));
                else if (ang > 65) checks.Add(new CheckItem(CheckLevel.Atencao, $"Mão-francesa em pé ({ang:0}°): trava pouco o banzo. Afaste o ponto na terça (ideal 35° a 55°)."));
                // aba plana encostada no plano da alma: X da seção = nW (a outra aba sai para fora da terça)
                var brRef = (BlockReference)tr.GetObject(br.Id, OpenMode.ForWrite);
                br.Data.RotationDeg = TrussKit.RotationFor(A, B, nW);
                br.Data.Justify = Justify.Centro;
                MemberFactory.Rebuild(db, tr, brRef, br.Data, A, B);
                br.P1 = A; br.P2 = B;
                // parafusos: cantoneira + chapa (embaixo) e cantoneira + alma da terça (em cima)
                for (int k = 0; k < nb; k++)
                {
                    Point3d hb = Hb - d * (k * sb), ht = Ht - d * (k * sb);
                    AddBolt(db, tr, connId, T, b, tA + t, hb + nW * tA, -nW, d);
                    AddBolt(db, tr, connId, T, b, tA + twq, ht + nW * tA, -nW, d);
                    holePts.Add(new P2((hb - O).DotProduct(uDir), (hb - O).DotProduct(vDir)));
                }
                nSides++;
            }
            if (nSides == 0) return checks;

            // chapa embaixo do banzo, no plano da alma da terça, do lado oposto às cantoneiras — envolve todos os furos
            double edge = Math.Max(ep, Nbr8800.MinEdge(b.D));
            double hP = -holePts.Min(q => q.Y) + edge;
            bool oneSide = sidesUsed.Count == 1;
            double uMax = holePts.Max(q => q.X) + edge, uMin = holePts.Min(q => q.X) - edge;
            if (oneSide && sidesUsed[0] > 0) uMin = Math.Min(uMin, -Math.Min(uMax, chordW / 2));
            if (oneSide && sidesUsed[0] < 0) uMax = Math.Max(uMax, Math.Min(-uMin, chordW / 2));
            if (!oneSide) { double wm = Math.Max(uMax, -uMin); uMax = wm; uMin = -wm; }
            double wTop = Math.Max(chordW / 2, Math.Max(uMax, -uMin));
            var holes = holePts.Select(q => Tuple.Create(q, b.Hole)).ToList();
            Vector3d zPl = uDir.CrossProduct(vDir);
            double z0 = zPl.DotProduct(-nW) > 0 ? 0 : -t;               // a chapa cresce para o lado da terça (atrás da aba)
            var frame = PartFactory.FrameOf(O, uDir, vDir);
            bool cleat = tipo.StartsWith("Cantoneira");
            List<P2> outline;
            if (cleat) outline = PartFactory.Rect(uMin, -hP, uMax, 0);
            else outline = new List<P2>
            {
                new P2(oneSide && sidesUsed[0] > 0 ? uMin : -wTop, 0), new P2(oneSide && sidesUsed[0] < 0 ? uMax : wTop, 0),
                new P2(uMax, -Math.Min(hP * 0.45, -holePts.Max(q => q.Y) - edge * 0.5)), new P2(uMax, -hP), new P2(uMin, -hP), new P2(uMin, -Math.Min(hP * 0.45, -holePts.Max(q => q.Y) - edge * 0.5))
            };
            // 2.20.12: com o banzo inclinado em relação à chapa, o canto de cima da espessura entrava no banzo (visto no ZWCAD com
            // sólidos: até 4,7 mm, 2.075 mm³ nos galpões em arco). Desce a borda de cima só o preciso para o canto mais alto encostar.
            {
                // direção da seção do banzo que aponta para cima (o U do banzo pode estar deitado)
                Vector3d nUp = Math.Abs(chord.Y.Z) >= Math.Abs(chord.X.Z) ? chord.Y : chord.X;
                if (nUp.Z < 0) nUp = -nUp;
                // face de baixo do banzo, no lugar da chapa
                double botOff = SectionOffsets(chord).Min(o => o.DotProduct(nUp));
                Point3d botPt = chord.P1 + chord.Z * (O - chord.P1).DotProduct(chord.Z) + nUp * botOff;
                double sobe = 0;
                foreach (var q in outline.Where(q => Math.Abs(q.Y) < 1e-6))
                    foreach (double sz in new[] { z0, z0 + t })
                        sobe = Math.Max(sobe, (O + uDir * q.X + zPl * sz - botPt).DotProduct(nUp));
                double vUp = vDir.DotProduct(nUp);
                if (sobe > 0.05 && vUp > 0.2)
                {
                    double desce = sobe / vUp;
                    outline = outline.Select(q => Math.Abs(q.Y) < 1e-6 ? new P2(q.X, -desce) : q).ToList();
                }
            }
            double w = outline.Max(q => q.X) - outline.Min(q => q.X);
            var pd = PlatePart(connId, T, t, w, hP, HolesArea(holes.Count, b.Hole));
            pd.Spec = (cleat ? "Cantoneira de apoio da mão-francesa " : "Chapa da mão-francesa ") + pd.Spec;
            var hostList = new List<string> { chord.Handle };
            foreach (var pr in pairs) if (pr.Item1 != null && pr.Item2 != null) { hostList.Add(pr.Item1.Handle); hostList.Add(pr.Item2.Handle); }
            p["_tipoUsado"] = cleat ? "cantoneira" : "chapa";
            Main(pd, p, string.Join(",", hostList), checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, t, holes, z0), frame);

            if (cleat)
            {
                // aba horizontal (soldada sob o banzo) + nervura triangular, do lado oposto às cantoneiras
                double leg = Math.Max(50, Math.Min(90, hP * 0.8));
                Vector3d back = -nW;
                var hl = Part(PartKind.Chapa, connId, T, $"Aba da cantoneira CH {N(t)} x {N(leg)} x {N(uMax - uMin)}", $"CH {N(t)}");
                hl.Thickness = t; hl.AreaMm2 = leg * (uMax - uMin); hl.WeightKg = hl.AreaMm2 * t * Rho;
                Point3d hOrigin = O + uDir * uMin - Vector3d.ZAxis * t;
                PartFactory.Create(db, tr, hl, PartFactory.Box(0, 0, 0, uMax - uMin, leg, t), PartFactory.FrameOf(hOrigin, uDir, new Vector3d(back.X, back.Y, 0).GetNormal()));
                var nv = Part(PartKind.Chapa, connId, T, $"Nervura CH {N(t)} x {N(leg - 5)} x {N(hP - 5)}", $"CH {N(t)}");
                nv.Thickness = t; nv.AreaMm2 = (leg - 5) * (hP - 5) / 2; nv.WeightKg = nv.AreaMm2 * t * Rho;
                var tri = new List<P2> { new P2(0, 0), new P2(leg - 5, 0), new P2(12, -(hP - 5)), new P2(0, -(hP - 5)) };
                Vector3d bh = new Vector3d(back.X, back.Y, 0).GetNormal();
                PartFactory.Create(db, tr, nv, PartFactory.Plate(tri, t, null, -t / 2), PartFactory.FrameOf(O + back * t - Vector3d.ZAxis * t, bh, Vector3d.ZAxis));
            }
            checks.Add(new CheckItem(CheckLevel.Ok, $"Cantoneiras passam por fora do banzo (1º furo a {N(holePts.Max(q => Math.Abs(q.X)))} mm do eixo; banzo com {N(chordW)} mm de largura)"));
            checks.Add(new CheckItem(CheckLevel.Ok, (cleat ? "Cantoneira com nervura" : "Chapa transversal") + $" soldada sob o banzo: filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
            return checks;
        }

        /// <summary>Compatibilidade com desenhos da v0.5 (hosts = cantoneira, banzo): acha a terça e refaz no padrão novo.</summary>
        public static List<CheckItem> KneeBraceEnds(Database db, Transaction tr, MemberGeo brace, MemberGeo chord, ConnParams p, string connId)
        {
            Point3d top = brace.P1.Z >= brace.P2.Z ? brace.P1 : brace.P2;
            var pu = NearestSupport(db, tr, top, brace.Handle, 300, g => !g.IsVertical && g.Handle != chord.Handle);
            if (pu == null) return ConnectionDefs.Get(ConnectionDefs.KneeBrace).Check(p);
            return KneeBrace(db, tr, chord, new List<Tuple<MemberGeo, MemberGeo>> { Tuple.Create(brace, pu) }, p, connId);
        }

        // ================================================================ CORRENTE NA ALMA DA TERÇA

        /// <summary>Barra redonda atravessando a alma da terça: arruela + porca (dos dois lados, se pedido); a barra é ajustada.</summary>
        public static List<CheckItem> RodThroughWeb(Database db, Transaction tr, MemberGeo rod, int end, MemberGeo purlin, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.RodWeb;
            if (purlin.Profile != null)
            {
                double twp = purlin.Profile.Shape == ShapeKind.I || purlin.Profile.Shape == ShapeKind.U ? purlin.Profile.Tw : purlin.Profile.T;
                p.Set("_tws", twp); p.Set("_dw", purlin.D);
            }
            var checks = ConnectionDefs.Get(T).Check(p);
            if (rod.Profile == null || purlin.Profile == null) return checks;
            p["_ponta"] = end.ToString();
            if ((p["var"] ?? "").StartsWith("Barra com chapa"))
            {
                var bt = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
                int before = PartsOf(db, tr, connId).Count;
                if (EndTab(db, tr, connId, T, rod, end, purlin, bt, checks))
                {
                    var first = PartsOf(db, tr, connId).Skip(before).FirstOrDefault();
                    if (!first.IsNull)
                    {
                        var fb = (BlockReference)tr.GetObject(first, OpenMode.ForWrite);
                        var fpd = DwgStore.ReadPart(fb, tr);
                        if (fpd != null) { Main(fpd, p, rod.Handle + "," + purlin.Handle, checks); DwgStore.WritePart(fb, tr, fpd); }
                    }
                }
                return checks;
            }
            double d = rod.D, tw = p.Num("_tws", 2);
            Vector3d dirOut = end == 0 ? -rod.Z : rod.Z;
            Point3d E = end == 0 ? rod.P1 : rod.P2;
            // plano médio da alma (U/Ue: alma em x = -bf/2 + tw/2; I: x = 0)
            double xw = purlin.Profile.Shape == ShapeKind.I ? 0 : -purlin.Bf / 2 + tw / 2;
            Point3d W0 = purlin.At(xw, purlin.YMid, Math.Max(0, Math.Min(purlin.Length, purlin.Param(E))));
            Vector3d nW = purlin.X;
            double den = dirOut.DotProduct(nW);
            if (Math.Abs(den) < 0.2) { checks.Add(new CheckItem(CheckLevel.Atencao, "Corrente quase paralela à alma da terça.")); return checks; }
            double sPar = (W0 - E).DotProduct(nW) / den;
            Point3d H = E + dirOut * sPar;                               // furo no meio da alma
            double nutH = 0.9 * d, wash = 3;
            Point3d newEnd = H + dirOut * (tw / 2 + wash + nutH + p.Num("sobra"));
            var main = Part(PartKind.Parafuso, connId, T, $"Arruela {rod.Profile.Name.Replace("BR", "").Trim()}", "Arruelas de corrente", "ASTM A563");
            main.WeightKg = Math.PI * d * d * 0.9 * wash * Rho;
            Main(main, p, rod.Handle + "," + purlin.Handle, checks);
            void Cyl(PartData c, double r, double h, Point3d at)
            {
                PartFactory.Create(db, tr, c, PartFactory.Cylinder(r, h, Point3d.Origin), PartFactory.FrameOf(at, Perp(dirOut), dirOut.CrossProduct(Perp(dirOut))));
            }
            Point3d a0 = H + dirOut * (tw / 2);
            Cyl(main, d * 1.1, wash, a0);
            string dn = rod.Profile.Name.Replace("BR", "").Trim();
            double kgNut = 0.6 * Math.PI * d * d * nutH * Rho;
            var nut = Part(PartKind.Parafuso, connId, T, $"Porca sextavada {dn}", $"Porca sextavada {dn}", "ASTM A563"); nut.WeightKg = kgNut;
            Cyl(nut, d * 0.85, nutH, a0 + dirOut * wash);
            if (p.Bool("porca2"))
            {
                var w2 = Part(PartKind.Parafuso, connId, T, $"Arruela {dn}", "Arruelas de corrente", "ASTM A563"); w2.WeightKg = main.WeightKg;
                Cyl(w2, d * 1.1, wash, H - dirOut * (tw / 2 + wash));
                var n2 = Part(PartKind.Parafuso, connId, T, $"Porca sextavada {dn}", $"Porca sextavada {dn}", "ASTM A563"); n2.WeightKg = kgNut;
                Cyl(n2, d * 0.85, nutH, H - dirOut * (tw / 2 + wash + nutH));
            }
            var br = (BlockReference)tr.GetObject(rod.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, rod.Data, end == 0 ? newEnd : (Point3d?)null, end == 1 ? newEnd : (Point3d?)null);
            if (end == 0) rod.P1 = newEnd; else rod.P2 = newEnd;
            return checks;
        }

        /// <summary>
        /// Chapa soldada na ponta de uma barra (corrente, agulha), encostada na alma do apoio do lado da barra e
        /// parafusada nela (2 parafusos na altura). A barra é cortada para terminar na chapa.
        /// </summary>
        static bool EndTab(Database db, Transaction tr, string connId, string T, MemberGeo bar, int end, MemberGeo sup, BoltSpec b, List<CheckItem> checks)
        {
            if (b == null || sup?.Profile == null || bar?.Profile == null) return false;
            Vector3d dirOut = end == 0 ? -bar.Z : bar.Z;
            Point3d E = end == 0 ? bar.P1 : bar.P2;
            double tws = sup.Profile.Shape == ShapeKind.I || sup.Profile.Shape == ShapeKind.U ? sup.Profile.Tw : sup.Profile.T;
            double xw = sup.Profile.Shape == ShapeKind.I ? 0 : -sup.Bf / 2 + tws / 2;
            Point3d W0 = sup.At(xw, sup.YMid, Math.Max(0, Math.Min(sup.Length, sup.Param(E))));
            Vector3d nW = sup.X;
            if (nW.DotProduct(dirOut) < 0) nW = -nW;                      // nW aponta da barra para a alma
            double den = dirOut.DotProduct(nW);
            if (den < 0.2) { checks.Add(new CheckItem(CheckLevel.Atencao, "Barra quase paralela à alma: chapa de ponta não montada.")); return false; }
            double tP = Catalog.CommercialThickness(Math.Max(6.3, bar.Profile.T > 0 ? bar.Profile.T : 6.3));
            Point3d face = W0 - nW * (tws / 2);                          // face da alma do lado da barra
            double sPar = (face - nW * tP - E).DotProduct(nW) / den;
            Point3d newEnd = E + dirOut * sPar;
            double e = Nbr8800.MinEdge(b.D) + 3, gap = Math.Max(3 * b.D, 50);
            double hP = Math.Min(sup.D - 10, gap + 2 * e), wP = Math.Max(60, Math.Max(bar.D, bar.Bf) + 2 * 15);
            Vector3d up = sup.Y, along = up.CrossProduct(nW).GetNormal();
            Point3d c = face + (newEnd - face - nW * (newEnd - face).DotProduct(nW));   // projeção da ponta na face
            var pd = PlatePart(connId, T, tP, wP, hP, HolesArea(2, b.Hole));
            pd.Spec = "Chapa de ponta " + pd.Spec;
            var frame = PartFactory.FrameOf(c - along * (wP / 2) - up * (hP / 2), along, up);
            double z0 = along.CrossProduct(up).DotProduct(-nW) > 0 ? 0 : -tP;
            var holes = new List<Tuple<P2, double>> { Tuple.Create(new P2(wP / 2, hP / 2 - gap / 2), b.Hole), Tuple.Create(new P2(wP / 2, hP / 2 + gap / 2), b.Hole) };
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, wP, hP), tP, holes, z0), frame);
            foreach (int sg in new[] { -1, 1 })
                AddBolt(db, tr, connId, T, b, tP + tws, c + up * (sg * gap / 2) - nW * tP, nW, along);
            var br = (BlockReference)tr.GetObject(bar.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, bar.Data, end == 0 ? newEnd : (Point3d?)null, end == 1 ? newEnd : (Point3d?)null);
            if (end == 0) bar.P1 = newEnd; else bar.P2 = newEnd;
            return true;
        }

        static Vector3d Perp(Vector3d v)
        {
            var a = Math.Abs(v.Z) < 0.9 ? Vector3d.ZAxis : Vector3d.XAxis;
            return a.CrossProduct(v).GetNormal();
        }

        /// <summary>Ligações de corrente nas duas pontas de uma barra redonda (terças/vigas próximas).</summary>
        public static int RodWebAuto(Database db, Transaction tr, MemberGeo rod, ConnParams p = null)
        {
            int n = 0;
            for (int end = 0; end < 2; end++)
            {
                var pt = end == 0 ? rod.P1 : rod.P2;
                var sup = NearestSupport(db, tr, pt, rod.Handle, 250, g => !g.IsVertical);
                if (sup == null) continue;
                RodThroughWeb(db, tr, rod, end, sup, (p ?? ConnectionDefs.DefaultsRodWeb(rod.Profile)).Clone(), NewId());
                n++;
            }
            return n;
        }

        // ================================================================ AGULHA / ESCORA

        /// <summary>Agulha parafusada nas almas: 1 parafuso em cada ponta, na alma da peça de apoio mais próxima.</summary>
        public static List<CheckItem> StrutEnds(Database db, Transaction tr, MemberGeo strut, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Strut;
            var checks = ConnectionDefs.Get(T).Check(p);
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null || strut.Profile == null) return checks;
            double e = p.Num("e"), t = strut.Profile.T > 0 ? strut.Profile.T : 4;
            bool tab = (p["var"] ?? "").StartsWith("Chapa soldada");
            bool gus = (p["var"] ?? "").StartsWith("Chapa gusset");
            for (int end = 0; end < 2; end++)
            {
                if (gus)
                {
                    // chapa gusset soldada no apoio, agulha com 2 parafusos
                    Point3d Eg = end == 0 ? strut.P1 : strut.P2;
                    var supG = NearestSupport(db, tr, Eg, strut.Handle, 300);
                    if (supG == null) continue;
                    var gp = ConnectionDefs.DefaultsGusset(strut.Profile);
                    gp["paraf"] = p["paraf"]; gp.Set("e", p.Num("e"));
                    checks.AddRange(Gusset(db, tr, strut, end, supG, gp, connId, T, false));
                    continue;
                }
                if (tab)
                {
                    Point3d Et = end == 0 ? strut.P1 : strut.P2;
                    var supT = NearestSupport(db, tr, Et, strut.Handle, 300);
                    if (supT != null) EndTab(db, tr, connId, T, strut, end, supT, b, checks);
                    continue;
                }
                Point3d E = end == 0 ? strut.P1 : strut.P2;
                Vector3d inward = end == 0 ? strut.Z : -strut.Z;
                var sup = NearestSupport(db, tr, E, strut.Handle, 300);
                if (sup == null) continue;
                double tws = sup.Profile.Shape == ShapeKind.I || sup.Profile.Shape == ShapeKind.U ? sup.Profile.Tw : sup.Profile.T;
                Point3d hole = E + inward * e;
                Vector3d ax = sup.X;
                AddBolt(db, tr, connId, T, b, t + tws, hole - ax * (t / 2 + tws), ax, strut.Z);
            }
            // a peça principal (com parâmetros) é o primeiro parafuso: grava os parâmetros nele
            foreach (var id in PartsOf(db, tr, connId).Take(1))
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                var pd = DwgStore.ReadPart(br, tr);
                if (pd == null) continue;
                Main(pd, p, strut.Handle, checks);
                DwgStore.WritePart(br, tr, pd);
            }
            return checks;
        }

        // ================================================================ PISO DE MEZANINO

        /// <summary>
        /// Piso do mezanino (steel deck, painel wall, chapa xadrez): placa retangular com a face de baixo em "origin"
        /// (canto), crescendo para +X, +Y e para cima. Entra na lista em m² e kg.
        /// </summary>
        public static void FloorPanel(Database db, Transaction tr, string name, Point3d origin, double lenX, double lenY, double t, double kgm2, bool steelPlate, string connId)
        {
            if (t <= 0 || lenX <= 0 || lenY <= 0) return;
            var pd = Part(steelPlate ? PartKind.Chapa : PartKind.Telha, connId, "PISO_MEZANINO", "Piso — " + name, "Piso " + name, steelPlate ? PlateMat : "Piso");
            pd.AreaMm2 = lenX * lenY; pd.Thickness = t;
            pd.WeightKg = pd.AreaMm2 * 1e-6 * kgm2;
            PartFactory.Create(db, tr, pd, PartFactory.Box(0, 0, 0, lenX, lenY, t), PartFactory.FrameOf(origin, Vector3d.XAxis, Vector3d.YAxis));
        }

        // ================================================================ TELHAS DE FECHAMENTO

        /// <summary>Faixa de telha de fechamento (parede): origem no canto de baixo, "along" horizontal, "up" vertical.</summary>
        public static void WallPanel(Database db, Transaction tr, RoofSheet sheet, Point3d origin, Vector3d along, Vector3d outward, double lenAlong, double height, string connId)
        {
            var frame = PartFactory.FrameOf(origin, along, Vector3d.ZAxis);
            // z local = along × Z; a telha cresce para fora
            Vector3d zl = along.CrossProduct(Vector3d.ZAxis);
            double h = Math.Max(sheet.Height, 1);
            double z0 = zl.DotProduct(outward) >= 0 ? 0 : -h;
            var pd = Part(PartKind.Telha, connId, "TELHA_FECHAMENTO", $"Telha {sheet.Name}", $"Telha fechamento {sheet.Name}", sheet.Type);
            pd.AreaMm2 = lenAlong * height;
            pd.WeightKg = pd.AreaMm2 * 1e-6 * sheet.KgM2;
            pd.Thickness = sheet.Thickness;
            pd.Params = new ConnParams().Serialize();
            PartFactory.Create(db, tr, pd, PartFactory.Box(0, 0, z0, lenAlong, height, h), frame);
        }

        // ================================================================ TELHAS

        /// <summary>Faixa de telha sobre um plano de cobertura (quatro cantos no plano, sentido anti-horário visto de cima).</summary>
        public static void RoofPanel(Database db, Transaction tr, RoofSheet sheet, Point3d origin, Vector3d along, Vector3d upSlope, double lenAlong, double lenSlope, string connId)
        {
            Vector3d normal = along.CrossProduct(upSlope).GetNormal();
            if (normal.Z < 0) { along = -along; origin = origin - along * lenAlong; normal = -normal; }
            var frame = PartFactory.FrameOf(origin, along, upSlope);
            double h = Math.Max(sheet.Height, 1);
            var pd = Part(PartKind.Telha, connId, "TELHA", $"Telha {sheet.Name}", $"Telha {sheet.Name}", sheet.Type);
            pd.AreaMm2 = lenAlong * lenSlope;
            pd.WeightKg = pd.AreaMm2 * 1e-6 * sheet.KgM2;
            pd.Thickness = sheet.Thickness;
            pd.Params = new ConnParams().Serialize();
            PartFactory.Create(db, tr, pd, PartFactory.Box(0, 0, 0, lenAlong, lenSlope, h), frame);
        }

        /// <summary>Telha em arco: uma peça só, com o contorno dos segmentos do banzo (face de baixo = "under"), ao longo de "along".</summary>
        public static void ArcRoofPanel(Database db, Transaction tr, RoofSheet sheet, List<P2> under, Func<double, double, Point3d> at, Vector3d along, double lenAlong, RoofArc arc, string connId)
        {
            double h = Math.Max(sheet.Height, 1), dev = 0;
            for (int i = 0; i + 1 < under.Count; i++) dev += at(under[i].X, under[i].Y).DistanceTo(at(under[i + 1].X, under[i + 1].Y));
            var outline = new List<P2>(under); outline.AddRange(under.Offset(h).AsEnumerable().Reverse());
            // plano do contorno: X = direção do vão, Y = vertical; a espessura da "chapa" é o comprimento do telhado
            Vector3d span = (at(1, 0) - at(0, 0)).GetNormal();
            var frame = PartFactory.FrameOf(at(0, 0), span, Vector3d.ZAxis);
            double z0 = Vector3d.ZAxis.TransformBy(frame).DotProduct(along) > 0 ? 0 : -lenAlong;
            var pd = Part(PartKind.Telha, connId, "TELHA", $"Telha {sheet.Name}", $"Telha {sheet.Name} em arco R {arc.R / 1000:0.0} m", sheet.Type);
            pd.AreaMm2 = lenAlong * dev;
            pd.WeightKg = pd.AreaMm2 * 1e-6 * sheet.KgM2;
            pd.Thickness = sheet.Thickness;
            pd.Params = new ConnParams().Serialize();
            PartFactory.Create(db, tr, pd, PartFactory.Plate(outline, lenAlong, null, z0), frame);
        }

        // ================================================================ GESTÃO

        /// <summary>Peças de todas as ligações numa passada só. Para comandos que tratam muitas ligações: PartsOf varre o desenho inteiro a cada chamada.</summary>
        public static Dictionary<string, List<ObjectId>> PartsByConn(Database db, Transaction tr)
        {
            var r = new Dictionary<string, List<ObjectId>>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                var pd = br == null ? null : DwgStore.ReadPart(br, tr);
                if (pd == null || string.IsNullOrEmpty(pd.ConnId)) continue;
                if (!r.TryGetValue(pd.ConnId, out var l)) r[pd.ConnId] = l = new List<ObjectId>();
                l.Add(id);
            }
            return r;
        }

        public static List<ObjectId> PartsOf(Database db, Transaction tr, string connId)
        {
            var list = new List<ObjectId>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null) continue;
                var pd = DwgStore.ReadPart(br, tr);
                if (pd != null && pd.ConnId == connId) list.Add(id);
            }
            return list;
        }

        public static int Erase(Database db, Transaction tr, string connId)
        {
            int n = 0;
            foreach (var id in PartsOf(db, tr, connId))
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                ObjectId def = br.BlockTableRecord;
                br.Erase(); n++;
                var btr = (BlockTableRecord)tr.GetObject(def, OpenMode.ForRead);
                if (btr.IsAnonymous && btr.GetBlockReferenceIds(true, false).Count == 0) { btr.UpgradeOpen(); btr.Erase(); }
            }
            return n;
        }

        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 12);
    }
}
