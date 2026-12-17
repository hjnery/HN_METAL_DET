using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Core;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Cad
{
    /// <summary>2.7: espelhar peças, furos avulsos, chapa por contorno e viga soldada de alma variável.</summary>
    public static partial class Connections
    {
        /// <summary>
        /// Espelha a peça em relação ao plano vertical que passa por <paramref name="a"/> e <paramref name="b"/>.
        /// A peça espelhada é a mesma peça de fabricação com as pontas trocadas; os furos avulsos acompanham.
        /// </summary>
        public static ObjectId MirrorMember(Database db, Transaction tr, MemberGeo g, Point3d a, Point3d b, bool copy)
        {
            Vector3d n = (b - a).CrossProduct(Vector3d.ZAxis);
            if (n.Length < 1e-6) throw new InvalidOperationException("Os dois pontos da linha de espelho precisam ser diferentes em planta.");
            n = n.GetNormal();
            Point3d R(Point3d p) => p - n * (2 * (p - a).DotProduct(n));
            Vector3d Rv(Vector3d v) => v - n * (2 * v.DotProduct(n));
            Point3d p1 = R(g.P2), p2 = R(g.P1);
            Vector3d z = (p2 - p1).GetNormal(), wantY = Rv(g.Y);
            Vector3d up0 = Vector3d.YAxis.TransformBy(MemberFactory.Frame(p1, p2, 0));
            double ang = Math.Atan2(up0.CrossProduct(wantY).DotProduct(z), up0.DotProduct(wantY)) * 180 / Math.PI;
            var data = copy ? g.Data.CloneWithNewId() : g.Data;
            data.RotationDeg = Math.Abs(ang) < 1e-7 ? 0 : Math.Round(ang, 6);
            data.Holes = MemberHoles.Reverse(data.Holes, g.Length);
            data.Cuts = MemberCuts.Reverse(data.Cuts, g.Length);
            data.EndCuts = EndCuts.Mirror(data.EndCuts, g.Length);
            if (copy) return MemberFactory.Create(db, tr, data, p1, p2);
            var br = (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, data, newP1: p1, newP2: p2);
            return g.Id;
        }

        /// <summary>Grava recortes e entalhes na peça e refaz o sólido. Devolve os recusados (com o motivo).</summary>
        public static List<string> SetCuts(Database db, Transaction tr, MemberGeo g, IEnumerable<MemberCut> novos, bool substituir)
        {
            var erros = new List<string>();
            var aceitos = substituir ? new List<MemberCut>() : MemberCuts.Parse(g.Data.Cuts);
            var furos = MemberHoles.Parse(g.Data.Holes);
            foreach (var c in novos)
            {
                string e = MemberCuts.Validate(g.Profile, g.Length, c, aceitos, furos);
                if (e == null) aceitos.Add(c); else erros.Add($"{MemberCuts.SideName(c.Side)}, x = {c.X.ToString("0", Br)} mm: {e}");
            }
            g.Data.Cuts = MemberCuts.Serialize(aceitos);
            var br = (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, g.Data);
            return erros;
        }

        /// <summary>Recorte de ponta: em cima, embaixo ou nos dois lados da ponta pedida (1 ou 2).</summary>
        public static List<string> Cope(Database db, Transaction tr, MemberGeo g, int end, ConnParams p)
        {
            string lados = p["lados"] ?? "";
            double comp = p.Num("comp"), alt = p.Num("altura"), raio = Math.Max(0, p.Num("raio"));
            var novos = new List<MemberCut>();
            foreach (char side in (lados.StartsWith("Em cima") ? "C" : "") + (lados.EndsWith("mbaixo") ? "B" : ""))
                novos.Add(new MemberCut { Side = side, X = end == 1 ? 0 : g.Length - comp, Len = comp, Depth = alt, R = raio });
            return SetCuts(db, tr, g, novos, false);
        }

        /// <summary>Entalhe: a posição é contada da ponta pedida (1 ou 2) até o começo do entalhe.</summary>
        public static List<string> Notch(Database db, Transaction tr, MemberGeo g, int end, ConnParams p)
        {
            double pos = p.Num("pos"), comp = p.Num("comp");
            var c = new MemberCut { Side = (p["lado"] ?? "").StartsWith("Emb") ? 'B' : 'C', X = end == 1 ? pos : g.Length - pos - comp, Len = comp, Depth = p.Num("prof"), R = Math.Max(0, p.Num("raio")) };
            return SetCuts(db, tr, g, new[] { c }, false);
        }

        /// <summary>Grava a furação na peça e refaz o sólido. Devolve os furos recusados (com o motivo).</summary>
        public static List<string> SetHoles(Database db, Transaction tr, MemberGeo g, IEnumerable<MemberHole> novos, bool substituir)
        {
            var erros = new List<string>(); var ok = new List<MemberHole>();
            foreach (var h in novos)
            {
                string e = MemberHoles.Validate(g.Profile, g.Length, h);
                if (e == null) ok.Add(h); else erros.Add($"x = {h.X.ToString("0", Br)} mm: {e}");
            }
            g.Data.Holes = substituir ? MemberHoles.Serialize(ok) : MemberHoles.Merge(g.Data.Holes, ok);
            var br = (BlockReference)tr.GetObject(g.Id, OpenMode.ForWrite);
            MemberFactory.Rebuild(db, tr, br, g.Data);
            return erros;
        }

        static void SavePlane(ConnParams p, Pl pl) { p["_o"] = V3s(pl.O.GetAsVector()); p["_x"] = V3s(pl.X); p["_y"] = V3s(pl.Y); }
        static bool LoadPlane(ConnParams p, out Point3d o, out Vector3d x, out Vector3d y)
        {
            o = Point3d.Origin; x = Vector3d.XAxis; y = Vector3d.YAxis;
            if (!V3p(p["_o"], out double ox, out double oy, out double oz) || !V3p(p["_x"], out double xx, out double xy, out double xz) || !V3p(p["_y"], out double yx, out double yy, out double yz)) return false;
            o = new Point3d(ox, oy, oz); x = new Vector3d(xx, xy, xz); y = new Vector3d(yx, yy, yz);
            return true;
        }

        /// <summary>Chapa com o contorno dado (pontos no plano o/x/y). Guarda contorno e posição para poder editar a espessura.</summary>
        public static List<CheckItem> ContourPlate(Database db, Transaction tr, Point3d o, Vector3d x, Vector3d y, IList<P2> pts, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.ContourPlate;
            var pl = new Pl(o, x, y, x.CrossProduct(y));
            SavePlane(p, pl); p["_pts"] = ConnectionDefs.PtsText(pts);
            var checks = ConnectionDefs.Get(T).Check(p);
            double t = p.Num("t");
            if (t <= 0 || pts.Count < 3) return checks;
            double w = pts.Max(q => q.X) - pts.Min(q => q.X), h = pts.Max(q => q.Y) - pts.Min(q => q.Y);
            var pd = PlatePart(connId, T, t, w, h, 0);
            pd.AreaMm2 = ConnectionDefs.PtsArea(pts); pd.WeightKg = pd.AreaMm2 * t * Rho;
            pd.Spec += " (contorno)";
            Main(pd, p, "", checks);
            PartFactory.Create(db, tr, pd, PartFactory.Plate(pts.ToList(), t, null), pl.Frame);
            return checks;
        }

        /// <summary>
        /// Viga soldada de alma variável: mesa superior reta de <paramref name="a"/> a <paramref name="b"/> (face de cima na linha),
        /// alma trapezoidal e mesa inferior inclinada. <paramref name="up"/> é o lado de cima da seção.
        /// </summary>
        public static List<CheckItem> TaperBeam(Database db, Transaction tr, Point3d a, Point3d b, Vector3d up, ConnParams p, string connId)
        {
            const string T = ConnectionDefs.TaperBeam;
            double L = a.DistanceTo(b);
            p.Set("_L", Math.Round(L, 1));
            Vector3d u = (b - a).GetNormal();
            up = up - u * up.DotProduct(u);
            if (L < 100 || up.Length < 1e-6) return new List<CheckItem> { new CheckItem(CheckLevel.Erro, "Viga não criada: os dois pontos estão muito perto, ou a viga está na vertical sem um plano de trabalho que diga o lado de cima.") };
            up = up.GetNormal();
            var frame = new Pl(a, u, up, u.CrossProduct(up));
            SavePlane(p, frame);
            var checks = ConnectionDefs.Get(T).Check(p);
            if (checks.Any(c => c.Level == CheckLevel.Erro)) return checks;
            double h1 = p.Num("h1"), h2 = p.Num("h2"), bf = p.Num("bf"), tf = p.Num("tf"), tw = p.Num("tw");
            Vector3d side = u.CrossProduct(up).GetNormal();

            // mesa superior: de cima para baixo
            var top = PlatePart(connId, T, tf, bf, L, 0);
            top.Spec = "Mesa superior " + top.Spec;
            Main(top, p, "", checks);
            PutPlate(db, tr, top, new Pl(a, u, side, -up), RectPts(a, u, 0, L, side, -bf / 2, bf / 2), tf);

            // mesa inferior: inclinada, espessura para dentro da viga
            Point3d b0 = a - up * h1, b1 = b - up * h2;
            Vector3d ub = (b1 - b0).GetNormal(), dentro = (up - ub * up.DotProduct(ub)).GetNormal();
            double Lb = b0.DistanceTo(b1), tfv = tf / Math.Max(0.2, dentro.DotProduct(up));   // espessura da mesa inferior medida na vertical da seção
            var bot = PlatePart(connId, T, tf, bf, Lb, 0);
            bot.Spec = "Mesa inferior " + bot.Spec;
            PutPlate(db, tr, bot, new Pl(b0, ub, side, dentro), RectPts(b0, ub, 0, Lb, side, -bf / 2, bf / 2), tf);

            // alma: trapézio entre as mesas, centrada
            var cs = new List<Point3d> { a - up * tf, b - up * tf, b - up * (h2 - tfv), a - up * (h1 - tfv) };
            var st = ConnectionDefs.TaperOpenings(p, L);
            double da = p.Num("da");
            var hs = st.Select(s => a + u * s - up * (ConnectionDefs.TaperHeight(p, L, s) / 2)).ToList();
            var web = PolyPart(connId, T, tw, frame, cs, hs.Count, da, "Alma");
            if (hs.Count > 0) web.Spec += $" ({hs.Count} aberturas Ø{N(da)})";
            PutPlate(db, tr, web, frame, cs, tw, hs, da, -tw / 2);
            return checks;
        }

        /// <summary>Refaz, na edição, a chapa por contorno ou a viga de alma variável na posição gravada. Null se a posição se perdeu.</summary>
        public static List<CheckItem> RebuildFree27(Database db, Transaction tr, string type, string oldId, ConnParams p, string newId)
        {
            if (!LoadPlane(p, out var o, out var x, out var y)) return null;
            if (type == ConnectionDefs.ContourPlate)
            {
                var pts = ConnectionDefs.PtsParse(p["_pts"]);
                if (pts.Count < 3) return null;
                Erase(db, tr, oldId);
                return ContourPlate(db, tr, o, x, y, pts, p, newId);
            }
            if (type == ConnectionDefs.TaperBeam)
            {
                double L = p.Num("_L");
                if (L < 100) return null;
                Erase(db, tr, oldId);
                return TaperBeam(db, tr, o, o + x.GetNormal() * L, y, p, newId);
            }
            return null;
        }
    }
}
