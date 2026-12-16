using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.5: placa de base dupla (uma placa para dois pilares paralelos) e conectores de cisalhamento.</summary>
    public static partial class Connections
    {
        /// <summary>
        /// "Pilar" virtual que envolve dois pilares verticais paralelos, para uma placa de base única centrada no meio
        /// entre os dois (Y do conjunto = do pilar 1 para o pilar 2). Devolve null se não forem um par válido.
        /// </summary>
        public static MemberGeo TwinColumn(MemberGeo g1, MemberGeo g2, out string why)
        {
            why = null;
            if (g1 == null || g2 == null || g1.Profile == null || g2.Profile == null) { why = "Selecione dois pilares."; return null; }
            if (!g1.IsVertical || !g2.IsVertical) { why = "A placa de base dupla é para dois pilares verticais."; return null; }
            Point3d c1 = g1.Bottom + g1.Y * g1.YMid, c2 = g2.Bottom + g2.Y * g2.YMid;
            if (Math.Abs(c1.Z - c2.Z) > 5) { why = $"As bases dos dois pilares estão em níveis diferentes ({Math.Abs(c1.Z - c2.Z):0} mm)."; return null; }
            var u = new Vector3d(c2.X - c1.X, c2.Y - c1.Y, 0);
            double dist = u.Length;
            if (dist < 20) { why = "Os dois pilares estão no mesmo lugar."; return null; }
            if (dist > 3000) { why = $"Os pilares estão a {dist:0} mm um do outro: longe demais para uma placa só."; return null; }
            u = u.GetNormal(); var w = u.CrossProduct(Vector3d.ZAxis).GetNormal();
            double Along(MemberGeo g, Vector3d dir) => Math.Abs(dir.DotProduct(g.X)) * g.Profile.Bf + Math.Abs(dir.DotProduct(g.Y)) * g.Profile.D;
            double depth = dist + (Along(g1, u) + Along(g2, u)) / 2, bf = Math.Max(Along(g1, w), Along(g2, w));
            double tf = g1.Profile.Tf > 0 ? g1.Profile.Tf : g1.Profile.T;
            var prof = new Profile { Family = "Pilar duplo", Name = $"2 × {g1.Profile.Name}", Shape = ShapeKind.I, D = depth, Bf = bf, Tw = 0.1, Tf = Math.Max(tf, 0.1) };
            Point3d bot = new Point3d((c1.X + c2.X) / 2, (c1.Y + c2.Y) / 2, Math.Min(c1.Z, c2.Z));
            return new MemberGeo
            {
                Id = g1.Id, Handle = g1.Handle + "," + g2.Handle, Data = g1.Data, Profile = prof,
                P1 = bot, P2 = new Point3d(bot.X, bot.Y, Math.Max(g1.Top.Z, g2.Top.Z)), Z = Vector3d.ZAxis, Y = u, X = w, YBottom = -depth / 2
            };
        }

        /// <summary>Conectores de cisalhamento na mesa de cima da viga. Uma peça por pino; a primeira guarda os parâmetros.</summary>
        public static List<CheckItem> Studs(Database db, Transaction tr, MemberGeo beam, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.Studs;
            ConnectionDefs.PutHost(p, beam.Profile);
            p.Set("_tf", beam.Profile.Tf > 0 ? beam.Profile.Tf : beam.Profile.T);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (beam.Profile.Shape != ShapeKind.I && beam.Profile.Shape != ShapeKind.U && beam.Profile.Shape != ShapeKind.TR)
            { checks.Insert(0, new CheckItem(CheckLevel.Erro, "Conectores não criados: a viga precisa ter mesa de cima plana (I/H, U ou tubo retangular).")); return checks; }
            if (beam.IsVertical) { checks.Insert(0, new CheckItem(CheckLevel.Erro, "Conectores não criados: a peça é vertical.")); return checks; }
            if (checks.Any(c => c.Level == CheckLevel.Erro && c.Text.StartsWith("Informe"))) return checks;
            double d = p.Num("d"), h = p.Num("h"), g = p.Num("g");
            bool duas = p["filas"] == ConnectionDefs.StudRows[1];
            var xs = ConnectionDefs.StudPositions(beam.Length, p.Num("e0"), p.Num("s"));
            var offs = duas ? new[] { -g / 2, g / 2 } : new[] { 0.0 };
            if (beam.Profile.Shape == ShapeKind.U && !duas) offs = new[] { 0.0 };       // U: no meio da mesa
            Vector3d up = beam.Y; if (up.Z < 0) up = up.Negate();                           // sempre para cima
            double yTop = beam.Y.Z >= 0 ? beam.YTop : beam.YBottom;
            var br = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
            string spec = $"Conector de cisalhamento Ø{d.ToString("0.#", br)} x {h.ToString("0", br)}";
            double kg = (Math.PI * d * d / 4 * (h - 10) + Math.PI * (1.6 * d) * (1.6 * d) / 4 * 10) * Rho;
            bool first = true; int n = 0;
            foreach (double x in xs)
                foreach (double o in offs)
                {
                    var pd = Part(PartKind.Parafuso, connId, T, spec, spec, "ASTM A108");
                    pd.Length = h; pd.WeightKg = kg;
                    if (first) { Main(pd, p, beam.Handle, checks); first = false; }
                    Point3d at = beam.P1 + beam.Z * x + beam.Y * yTop + beam.X * o;
                    var solid = PartFactory.Cylinder(d / 2, Math.Max(h - 10, 1), Point3d.Origin);
                    PartFactory.Unite(solid, PartFactory.Cylinder(0.8 * d, 10, new Point3d(0, 0, Math.Max(h - 10, 1))));
                    Vector3d ax = (beam.Z - up * beam.Z.DotProduct(up)).GetNormal();
                    PartFactory.Create(db, tr, pd, solid, PartFactory.FrameOf(at, ax, up.CrossProduct(ax)));
                    n++;
                }
            checks.Add(new CheckItem(CheckLevel.Ok, $"{n} conector(es) em {xs.Count} posição(ões) ao longo de {beam.Length.ToString("0", br)} mm"));
            return checks;
        }
    }
}
