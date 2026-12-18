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
    /// Gera a cobertura do assistente HN_COBERTURA: apoios (pilar metálico, pilar de concreto, console, viga de concreto),
    /// treliças (banzo U com abas para dentro, L dupla, presilhas), chapas de apoio/insert com chumbadores (furo oblongo
    /// nos apoios móveis), terças com suportes, correntes, mãos-francesas, contraventos e telhas.
    /// Treliças em planos X = cte (uma a cada "esp"), vão ao longo de Y.
    /// </summary>
    public class CoverBuilder
    {
        readonly Database db;
        readonly Transaction tr;
        readonly ConnParams p;
        public readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        public readonly List<string> Problems = new List<string>();
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // geometria
        List<double> spans, supportsY;
        double yStart, yEnd, zb, h0, s, dbs, dbi, dt;
        bool lateral, cantilever, twoWaters, flat, rising;
        int n;
        double esp;

        public CoverBuilder(Database db, Transaction tr, ConnParams p) { this.db = db; this.tr = tr; this.p = p; }

        void Note(string m) { if (!Problems.Contains(m)) Problems.Add(m); }
        void Inc(string k, int v = 1) => Count[k] = (Count.TryGetValue(k, out int c) ? c : 0) + v;
        /// <summary>Referencial de inserção: origem no apoio A da 1ª treliça; EY = direção do vão; EX = direção em que as treliças se repetem.</summary>
        public Point3d Origin = Point3d.Origin;
        public Vector3d EX = Vector3d.XAxis, EY = Vector3d.YAxis;
        public bool AtWorld => Origin.DistanceTo(Point3d.Origin) < 1e-6 && EY.DotProduct(Vector3d.YAxis) > 0.999999;
        /// <summary>Define o ponto de inserção e a direção do vão (projetada no plano XY).</summary>
        public void Place(Point3d origin, Vector3d spanDir)
        {
            var d = new Vector3d(spanDir.X, spanDir.Y, 0);
            if (d.Length < 1e-6) d = Vector3d.YAxis;
            EY = d.GetNormal(); EX = EY.CrossProduct(Vector3d.ZAxis).GetNormal(); Origin = origin;
        }
        Point3d P(double x, double y, double z) => Origin + EX * x + EY * y + Vector3d.ZAxis * z;
        double LY(Point3d q) => (q - Origin).DotProduct(EY);
        bool only, drawSup;
        string steel;
        CoverLayout lay;
        bool Grouping => p.Bool("agrupar");

        MemberGeo AddData(MemberData m, Point3d a, Point3d b)
        {
            if (a.DistanceTo(b) < 10) return null;
            if (!Grouping) m.Group = "";
            if (steel != null && (m.Role == Roles.BanzoSup || m.Role == Roles.BanzoInf || m.Role == Roles.Diagonal || m.Role == Roles.Montante)) m.Material = steel;
            if (string.IsNullOrEmpty(m.Material)) m.Material = ShedMaterials.For(m.Profile);
            string label = string.IsNullOrEmpty(m.Note) ? m.Role : m.Note;
            try { var id = MemberFactory.Create(db, tr, m, a, b); Inc(label); return MemberGeo.Read(tr, id); }
            catch (System.Exception ex) { Problems.Add($"{label} {m.Profile}: {ex.Message}"); return null; }
        }

        MemberGeo Add(string prof, Point3d a, Point3d b, string role, string label, double rot = 0, Justify j = Justify.Centro, string group = null)
        {
            var m = new MemberData { Kind = Roles.KindFor(role), Profile = prof, Role = role, Note = label, RotationDeg = rot, Justify = j,
                Group = Grouping ? (group ?? $"{label} L{Math.Round(a.DistanceTo(b) / 10) * 10:0}") : "" };
            return AddData(m, a, b);
        }

        // ------------------------------------------------------------------ geometria

        void Setup()
        {
            lay = new CoverLayout(p);                 // mesma geometria da pré-visualização (uma fonte só)
            spans = lay.Spans; supportsY = lay.SupportsY;
            cantilever = lay.Cantilever; lateral = lay.Lateral; twoWaters = lay.TwoWaters; flat = lay.Flat;
            rising = !cantilever;
            s = lay.S; h0 = lay.H0; n = lay.N; esp = lay.Esp; dbs = lay.Dbs; dbi = lay.Dbi;
            dt = Catalog.Find(p["terca"])?.D ?? 150;
            yStart = lay.YStart; yEnd = lay.YEnd; zb = lay.Zb;
            only = CoverDef.OnlyTrusses(p) || n < 2;
            drawSup = p["apGerar"] != "0";
            steel = CoverDef.Steel(p);
            foreach (var w in lay.Warnings) Note(w);
            if (cantilever && p.Num("incl") / 100.0 - s > 1e-6 && !flat) Problems.Add($"Marquise: inclinação reduzida para {s * 100:0.#}% (altura mínima de 30 cm na ponta).");
        }

        double SupportHalf() => lay.SupportHalf;

        double SteelPlateT => CoverDef.SteelPlateT(p);

        ConnParams Var(ConnParams cp, string key)
        {
            if (!string.IsNullOrEmpty(p[key])) cp["var"] = p[key];
            return cp;
        }

        double TopZ(double y) => lay.TopZ(y);
        double BotZ(double y) => lay.BotZ(y);
        /// <summary>Cota onde a terça senta: face de cima do banzo superior (no arco, medida na normal da barra).</summary>
        double SeatZ(double y) { double m = lay.Arc == null ? 0 : lay.TopSlope(y); return TopZ(y) + dbs / 2 * Math.Sqrt(1 + m * m); }
        double RidgeY => lay.RidgeY;
        List<double> Nodes() => lay.Nodes();

        // ------------------------------------------------------------------ construção

        public ProjectData UpdateProject(ProjectData proj)
        {
            Setup();
            if (!p.Bool("eixos")) return proj;
            if (!AtWorld || n < 2) { Problems.Add("Eixos e níveis do projeto não foram alterados (cobertura inserida fora da origem ou uma treliça só)."); return proj; }
            proj.Grid = new AxisGrid
            {
                SpacingX = $"{n - 1}x{esp.ToString(Inv)}",
                SpacingY = cantilever ? spans.Sum().ToString(Inv) : string.Join(" ", spans.Select(v => v.ToString(Inv))),
                FirstLabelX = "1", FirstLabelY = "A"
            };
            proj.Grid.Rebuild();
            double top = Enumerable.Range(0, 50).Select(i => TopZ(yStart + (yEnd - yStart) * i / 49)).Max() + dbs / 2;
            proj.Levels = new List<Level>
            {
                new Level { Name = "Base", Elevation = 0 },
                new Level { Name = "Topo do apoio", Elevation = Math.Round(p.Num("zApoio")) },
                new Level { Name = "Cobertura (máx.)", Elevation = Math.Round(top) }
            };
            return proj;
        }

        public void Build()
        {
            Setup();
            if (spans.Count == 0) { Problems.Add("Sem vão."); return; }
            DwgStore.EnsureStandardLayers(db, tr);
            var nodes = Nodes();
            var tops = new List<ChordRun>();
            var bottoms = new List<ChordRun>();

            for (int i = 0; i < n; i++)
            {
                double x = i * esp;
                // ---- apoios
                foreach (var ys in supportsY) Support(x, ys, ys == supportsY.Last() && ys != supportsY.First(), i);
                // ---- treliça
                var kit = new TrussKit(db, tr, EX, AddData) { Folga = p.Num("folga", 5), Presilhas = p.Bool("presilhas"), TiesForced = ShedDef.TiesForced(p), Group = Grouping ? "TR1" : "", FolgaNo = p.Num("folgaNo", TrussNode.FolgaPadrao), Camber = Math.Max(0, p.Num("contraflecha")), BarLength = p["emenda"] == "0" ? 0 : p.Num("barra", 6000) };
                var cBot = kit.ChordPath(p["bi"], lay.BotPath(), RidgeY, (y, z) => P(x, y, z), false, Roles.BanzoInf, "Banzos inferiores");
                var cTop = kit.ChordPath(p["bs"], lay.TopPath(), RidgeY, (y, z) => P(x, y, z), true, Roles.BanzoSup, "Banzos superiores");
                tops.Add(cTop);
                bottoms.Add(cBot);
                if (cBot.Ok && cTop.Ok)
                {
                    // num nó de quina do arco, cada diagonal usa a barra do lado do seu painel
                    ChordInfo TopAt(double y, double toward = double.NaN) => cTop.At(y, lay.Arc != null ? toward : double.NaN);
                    ChordInfo BotAt(double y, double toward = double.NaN) => cBot.At(y, toward);
                    bool postOn = p["postBanzo"] != "0";          // padrão ligado (desenhos antigos não têm o campo)
                    foreach (var y in nodes)
                    {
                        bool first = y == nodes.First(), last = y == nodes.Last();
                        if ((first || last) && postOn &&
                            kit.EndPost(p["bs"], P(x, y, BotZ(y)), BotAt(y), P(x, y, TopZ(y)), TopAt(y), first ? EY : -EY, Roles.Montante, "Fechamentos de extremidade da treliça") != null) continue;
                        // em cima de um apoio (fora das pontas): montante com o perfil dos banzos, se pedido
                        bool onSup = p.Bool("postApoio") && !lateral && supportsY.Any(sy => Math.Abs(sy - y) < 1);
                        kit.Web(onSup ? p["bs"] : CoverDef.Mont(p), P(x, y, BotZ(y)), BotAt(y), P(x, y, TopZ(y)), TopAt(y), Roles.Montante, onSup ? "Montantes sobre os apoios" : "Montantes");
                    }
                    for (int k = 0; k + 1 < nodes.Count; k++)
                    {
                        double ya = nodes[k], yb2 = nodes[k + 1];
                        bool fromTopA = DiagonalFromTopA(ya, yb2, k);
                        // nó soldado direto: a diagonal é deslocada no banzo para não tocar no montante (ou no fechamento)
                        bool endA = postOn && k == 0, endB = postOn && k + 2 == nodes.Count;
                        double wm0 = TrussKit.WidthInPlane(Catalog.Find(CoverDef.Mont(p))) / 2, wp = TrussKit.WidthInPlane(Catalog.Find(p["bs"]));
                        double MontHalf(double yy) => p.Bool("postApoio") && !lateral && supportsY.Any(sy => Math.Abs(sy - yy) < 1) ? wp / 2 : wm0;
                        ChordInfo chA = fromTopA ? TopAt(ya, yb2) : BotAt(ya, yb2), chB = fromTopA ? BotAt(yb2, ya) : TopAt(yb2, ya);
                        Point3d na = fromTopA ? P(x, ya, TopZ(ya)) : P(x, ya, BotZ(ya)), nb = fromTopA ? P(x, yb2, BotZ(yb2)) : P(x, yb2, TopZ(yb2));
                        kit.DiagonalNodes(p["diag"], ref na, chA, endA ? wp : MontHalf(nodes[k]), ref nb, chB, endB ? wp : MontHalf(nodes[k + 1]));
                        kit.Web(p["diag"], na, chA, nb, chB, Roles.Diagonal, "Diagonais");
                    }
                }
                if (cBot.Ok && cTop.Ok)
                {
                    // emendas de fábrica dos banzos, desencontradas (inferior conta as barras pela outra ponta)
                    // (no arco, as barras já são cortadas em todos os nós: nada a emendar)
                    foreach (var c in cBot.All) kit.SpliceChord(c, nodes.Select(y => P(x, y, BotZ(y))), true);
                    foreach (var c in cTop.All) kit.SpliceChord(c, nodes.Select(y => P(x, y, TopZ(y))), false);
                    if (kit.SpliceCount > 0) Inc("Emendas de banzo (talas)", kit.SpliceCount);
                }
                foreach (var w in kit.Warnings.Distinct()) if (!Problems.Contains(w)) Problems.Add(w);
                if (kit.TieCount > 0) Inc("Presilhas", kit.TieCount);
                if (kit.Eccentricity > 1) Note($"Nó soldado direto: a diagonal fica deslocada até {kit.Eccentricity:0} mm do eixo do montante (excentricidade). Considere esse momento na verificação do banzo.");
                if (cantilever && cBot.Ok && cTop.Ok) Fixed(x, cTop.At(yStart), cBot.At(yStart));
            }

            if (only)
            {
                if (!cantilever && p["fixo"].StartsWith("Um fixo") && supportsY.Count > 1)
                    Problems.Add("Apoio A fixo; demais apoios com furos oblongos na direção do vão (indicados na especificação das chapas).");
                return;
            }
            // ---- terças
            var waters = new List<Tuple<double, double>>();
            if (twoWaters) { waters.Add(Tuple.Create(yStart, RidgeY)); waters.Add(Tuple.Create(yEnd, RidgeY)); }
            else waters.Add(Tuple.Create(yStart, yEnd));
            var purl = new Dictionary<string, MemberGeo>();
            var lines = new List<List<double>>();
            for (int w = 0; w < waters.Count; w++)
            {
                double ya = waters[w].Item1, yb = waters[w].Item2;
                double sign = yb > ya ? 1 : -1;
                double a0 = ya + sign * 150, a1 = yb - sign * 150;
                List<double> ys;
                if (lay.Arc != null) ys = lay.Arc.Purlins(a0, a1, Math.Max(500, p.Num("smax")));
                else
                {
                    double horiz = Math.Max(500, p.Num("smax")) * Math.Cos(Math.Atan(s));
                    int m = Math.Max(1, (int)Math.Ceiling(Math.Abs(a1 - a0) / horiz));
                    ys = Enumerable.Range(0, m + 1).Select(k => a0 + (a1 - a0) * k / m).ToList();
                }
                lines.Add(ys);
                for (int j = 0; j < ys.Count; j++)
                    for (int i = 0; i + 1 < n; i++)
                    {
                        // giro: a terça acompanha a água (sobe no sentido de y crescente → ângulo positivo)
                        double y = ys[j], z = SeatZ(y), rot = Math.Atan(lay.TopSlope(y)) * 180 / Math.PI;
                        var g = Add(p["terca"], P(i * esp, y, z), P((i + 1) * esp, y, z), Roles.Terca, "Terças", rot, Justify.Base, "Terças");
                        if (g != null) purl[$"{w}|{j}|{i}"] = g;
                    }
            }
            if (p.Bool("lCleat"))
                for (int w = 0; w < waters.Count; w++)
                    for (int j = 0; j < lines[w].Count; j++)
                        for (int i = 0; i < n; i++)
                        {
                            var sup = tops[i].At(lines[w][j])?.Geo;
                            if (sup == null) continue;
                            purl.TryGetValue($"{w}|{j}|{i}", out var next); purl.TryGetValue($"{w}|{j}|{i - 1}", out var prev);
                            var pg = next ?? prev;
                            if (pg == null) continue;
                            int sides = next != null && prev != null ? 2 : next != null ? 1 : -1;
                            Connections.PurlinCleat(db, tr, pg, sup, Var(ConnectionDefs.DefaultsCleat(pg.Profile), "varTerca"), Connections.NewId(), sides);
                            Inc("Suportes de terça");
                        }

            // ---- correntes
            int corr = p["corr"] == "Nenhuma" ? 0 : p["corr"].StartsWith("1") ? 1 : p["corr"].StartsWith("2") ? 2 : esp < 3500 ? 0 : esp <= 6500 ? 1 : 2;
            if (corr > 0)
                for (int i = 0; i + 1 < n; i++)
                    for (int k = 1; k <= corr; k++)
                    {
                        double x0c = i * esp + esp * k / (corr + 1);
                        for (int w = 0; w < waters.Count; w++)
                            for (int j = 0; j + 1 < lines[w].Count; j++)
                            {
                                purl.TryGetValue($"{w}|{j}|{i}", out var pa); purl.TryGetValue($"{w}|{j + 1}|{i}", out var pb);
                                if (pa == null || pb == null) continue;
                                double x = x0c + SagRods.Offset(j);       // desencontradas: cada corrente com seu furo na terça
                                Point3d A = pa.At(0, pa.YMid, x - i * esp), B = pb.At(0, pb.YMid, x - i * esp);
                                var cg = Add(p["barraCorr"], A, B, Roles.Corrente, "Correntes", 0, Justify.Centro, "Correntes");
                                if (cg != null && cg.Profile?.Shape == ShapeKind.BR)
                                {
                                    var cp = Var(ConnectionDefs.DefaultsRodWeb(cg.Profile), "varCorr");
                                    Connections.RodThroughWeb(db, tr, cg, 0, pa, cp.Clone(), Connections.NewId());
                                    Connections.RodThroughWeb(db, tr, cg, 1, pb, cp.Clone(), Connections.NewId());
                                }
                            }
                    }

            // eixos dos contraventos da cobertura: lançados no fim, mas as mãos-francesas do arco desviam deles
            var roofBraces = new List<Tuple<Point3d, Point3d>>();
            if (p.Bool("cvCob"))
                for (int w = 0; w < waters.Count; w++)
                {
                    var ys = lines[w];
                    if (ys.Count < 2) continue;
                    double sp = Math.Abs(ys[1] - ys[0]);
                    int k = Math.Max(1, (int)Math.Round(esp / Math.Max(sp, 1)));
                    var idx = new List<int>();
                    for (int j = 0; j < ys.Count; j += k) idx.Add(j);
                    if (idx.Last() != ys.Count - 1) idx.Add(ys.Count - 1);
                    foreach (int i in ShedDef.BracedBays(p["cvVaos"], p["cvLista"], p.Int("cvN", 3), n - 1))
                        for (int q = 0; q + 1 < idx.Count; q++)
                        {
                            double ya = ys[idx[q]], yb = ys[idx[q + 1]], x0 = i * esp, x1 = (i + 1) * esp;
                            ShedLayout.ShiftBraceNodes(ref ya, ref yb, ShedLayout.BraceNodeShift(p, true));     // 2.20.12: chapa fora da terça e do suporte
                            roofBraces.Add(Tuple.Create(P(x0, ya, TopZ(ya)), P(x1, yb, TopZ(yb))));
                            roofBraces.Add(Tuple.Create(P(x1, ya, TopZ(ya)), P(x0, yb, TopZ(yb))));
                        }
                }

            // ---- mãos-francesas (banzo inferior × terça)
            ConnParams KneeParams(Profile knee)
            {
                var kp = ConnectionDefs.DefaultsKneeBrace(knee);
                if (!string.IsNullOrEmpty(p["tipoMaof"])) kp["tipo"] = p["tipoMaof"];
                return kp;
            }
            if (p["maof"] != "Nenhuma")
            {
                int step = p["maof"].StartsWith("Todas") ? 1 : 2;
                var esbelta = new KneeSlender(p["perfilMaof"]);   // treliça alta: mão-francesa mais em pé até caber em L/r ≤ 200
                for (int w = 0; w < waters.Count; w++)
                    for (int j = 1; j + 1 < lines[w].Count; j += step)
                        for (int i = 0; i < n; i++)
                        {
                            var chord = bottoms[i].At(lines[w][j])?.Geo;
                            if (chord == null) continue;
                            var pairs = new List<Tuple<MemberGeo, MemberGeo>>();
                            foreach (int sg in new[] { -1, 1 })
                            {
                                int bay = sg > 0 ? i : i - 1;
                                if (!purl.TryGetValue($"{w}|{j}|{bay}", out var pg) || pg == null) continue;
                                double zbBottom = BotZ(lines[w][j]) - dbi / 2, rise = TopZ(lines[w][j]) - zbBottom;
                                double a = Math.Max(300, Math.Min(rise, esp / 2 - 200));
                                int ii = i, ww = w, jj = j;
                                Tuple<Point3d, Point3d> Axis(double reach)
                                {
                                    double zp = pg.Param(P(ii * esp + sg * reach, lines[ww][jj], 0));
                                    Point3d t = pg.At(-pg.Bf / 2 - 15, pg.YMid, zp);
                                    return Tuple.Create(P(ii * esp, LY(t), zbBottom - 45), t);
                                }
                                a = esbelta.Reach(a, rise, TrussKit.KneeLength(Axis, p["perfilMaof"], chord, pg, KneeParams(Catalog.Find(p["perfilMaof"]))));
                                if (lay.Arc != null) a = TrussKit.KneeReach(a, rise, Axis, roofBraces, p["perfilMaof"], p["barraCv"], Problems, chord, pg, KneeParams(Catalog.Find(p["perfilMaof"])));
                                Point3d bot = Axis(a).Item1, top = Axis(a).Item2;
                                var mf = Add(p["perfilMaof"], bot, top, Roles.MaoFrancesa, "Mãos-francesas");
                                if (mf != null) pairs.Add(Tuple.Create(mf, pg));
                            }
                            if (pairs.Count > 0)
                            {
                                Connections.KneeBrace(db, tr, chord, pairs, KneeParams(pairs[0].Item1.Profile), Connections.NewId());
                                Inc("Ligações das mãos-francesas");
                            }
                        }
                { string aviso = esbelta.Warning(); if (aviso != null) Note(aviso); }
            }

            // ---- contraventos da cobertura
            bool rod = Catalog.Find(p["barraCv"])?.Shape == ShapeKind.BR;
            foreach (var pr in roofBraces)
            {
                var g = Add(p["barraCv"], pr.Item1, pr.Item2, Roles.Contravento, "Contraventos de cobertura", 0, Justify.Centro, "Contraventos de cobertura");
                if (g == null || !rod) continue;
                Connections.RodPlatesAuto(db, tr, g, null, x => Math.Abs(x.Z.DotProduct(EX)) < 0.3 && !x.IsVertical);
                Connections.Turnbuckle(db, tr, g, Connections.NewId());
            }

            // ---- telhas
            var sheet = p["telha"] == "Não desenhar" ? null : Catalog.FindRoof(p["telha"]);
            if (sheet != null && lay.Arc != null)
            {
                Connections.ArcRoofPanel(db, tr, sheet, RoofArcTop(), (y, z) => P(0, y, z), EX, (n - 1) * esp, lay.Arc, Connections.NewId());
                Inc("Telha em arco");
            }
            else if (sheet != null)
                foreach (var wt in waters)
                {
                    double ya = wt.Item1 + (wt.Item1 < wt.Item2 ? -150 : 150), yb = wt.Item2;
                    double za = TopZ(ya) + dbs / 2 + dt, zz = TopZ(yb) + dbs / 2 + dt;
                    var up = (P(0, yb, zz) - P(0, ya, za));
                    double lenS = up.Length;
                    Connections.RoofPanel(db, tr, sheet, P(0, ya, za), EX, up.GetNormal(), (n - 1) * esp, lenS, Connections.NewId());
                    Inc("Águas de telhado");
                }
            if (!cantilever && p["fixo"].StartsWith("Um fixo") && supportsY.Count > 1)
                Problems.Add("Apoio A fixo; demais apoios com furos oblongos na direção do vão (indicados na especificação das chapas).");
        }

        /// <summary>Face de cima das terças, de beiral a beiral (150 mm além das pontas), em segmentos como o banzo.</summary>
        List<P2> RoofArcTop()
        {
            var ys = new List<double> { yStart - 150 }; ys.AddRange(lay.Arc.Y.Skip(1).Take(lay.Arc.Y.Count - 2)); ys.Add(yEnd + 150);
            return ys.Select(y => new P2(y, TopZ(y))).ToList().Offset(dbs / 2 + dt);
        }

        bool DiagonalFromTopA(double ya, double yb, int k) => lay.DiagonalFromTopA(ya, yb, k);

        // ------------------------------------------------------------------ apoios

        void Support(double x, double ys, bool movable, int trussIndex)
        {
            string a = p["apoio"];
            bool mov = movable && p["fixo"].StartsWith("Um fixo") && !cantilever;
            double zA = p.Num("zApoio"), t = p.Num("tApoio");
            var anchor = Catalog.FindAnchor(p["chumb"]);
            int face = ys <= (yStart + yEnd) / 2 ? 1 : -1;     // lado da treliça em relação ao apoio
            bool interior = ys > supportsY.First() + 1 && ys < supportsY.Last() - 1;
            bool side = lateral && !interior && !cantilever;   // treliça chega pela lateral do apoio
            bool cont = p["engTipo"].StartsWith("Chapa cont");
            double topCol = lateral ? zb + h0 + 150 : zA;
            double x0 = -300, x1 = (n - 1) * esp + 300;

            if (CoverDef.SteelCol(p))
            {
                var cpf = Catalog.Find(p["pilar"]);
                double cD = cpf?.D ?? 200, cBf = cpf?.Bf ?? 150, cTf = cpf != null && cpf.Tf > 0 ? cpf.Tf : (cpf?.T ?? 10);
                MemberGeo c = null;
                if (drawSup)
                {
                    c = Add(p["pilar"], P(x, ys, 0), P(x, ys, topCol), Roles.Pilar, "Pilares", 0, Justify.Centro, "Pilares");
                    if (c == null) return;
                    // alma do pilar no plano da treliça (mesas viradas para o vão), também com o vão fora do eixo Y
                    var bp = SupportDef.ToBasePlate(p, c.Profile);
                    Connections.BasePlate(db, tr, c, bp, Connections.NewId()); Inc("Placas de base");
                }
                if (cantilever) return;                               // chapas do engaste: Fixed()
                if (!side)
                {
                    if (c != null)
                    {
                        var cp = Var(ConnectionDefs.DefaultsCapPlate(c.Profile), "varCap");
                        cp.Set("t", t);
                        Connections.CapPlate(db, tr, c, cp, Connections.NewId()); Inc("Chapas de apoio da treliça");
                    }
                    else SteelSeat(x, ys, 2 * lay.BearingHalf, cTf, mov);
                }
                else if (cont) ContinuousEndPlate(x, ys + face * (cD / 2), face, BotZ(ys + face * (cD / 2)) - dbi / 2, TopZ(ys + face * (cD / 2)) + dbs / 2, false, mov, null, cTf);
                else TwoSidePlates(x, ys + face * (cD / 2), face, Math.Min(cBf, 200), t, false, mov, null, cTf);
                return;
            }
            if (CoverDef.SteelBeam(p))
            {
                var vb = Catalog.Find(p["vigaMet"]);
                if (vb == null) { if (trussIndex == 0) Problems.Add($"Viga metálica de apoio: perfil {p["vigaMet"]} não encontrado."); return; }
                double tf = vb.Tf > 0 ? vb.Tf : vb.T, tw = vb.Tw > 0 ? vb.Tw : vb.T;
                if (trussIndex == 0 && drawSup)
                    Add(p["vigaMet"], P(x0, ys, zA - vb.D / 2), P(x1, ys, zA - vb.D / 2), Roles.Viga, "Vigas de apoio", 0, Justify.Centro, "Vigas de apoio");
                if (cantilever) return;
                if (!side) { SteelSeat(x, ys, vb.Bf, tf, mov, tw); return; }
                // pela lateral: chapa de topo da treliça parafusada na ALMA da viga, limitada à alma livre
                ContinuousEndPlate(x, ys + face * (tw / 2), face, BotZ(ys + face * (tw / 2)) - dbi / 2, TopZ(ys + face * (tw / 2)) + dbs / 2, false, mov, null, tw,
                    zA - vb.D + tf + 15, zA - tf - 15, "parafusada na alma da viga");
                return;
            }
            if (CoverDef.ConcBeam(p))
            {
                double b = p.Num("vigaB"), h = p.Num("vigaH");
                if (trussIndex == 0 && drawSup) Concrete(P(x0, ys - b / 2, zA - h), x1 - x0, b, h, "Viga de concreto");
                if (cantilever) return;
                if (!side) { lay.InsertSize(out double bx, out double by); InsertPlate(x, ys, zA, bx, by, t, anchor, mov, b); }
                else
                    // pela lateral: insert na face da viga, só na altura da viga (30 mm de borda em cima e embaixo)
                    ContinuousEndPlate(x, ys + face * b / 2, face, BotZ(ys + face * b / 2) - dbi / 2, TopZ(ys + face * b / 2) + dbs / 2, true, mov, anchor, 0,
                        zA - h + 30, zA - 30, "insert na face da viga");
                return;
            }
            // pilar de concreto ou console
            double cb = p.Num("concB"), ch = p.Num("concH");
            if (a.StartsWith("Console") && !interior)
            {
                double proj = p.Num("consProj"), alt = p.Num("consAlt");
                double yc = ys - face * (proj / 2 + ch / 2);        // pilar atrás do console
                if (drawSup)
                {
                    Concrete(P(x - cb / 2, yc - ch / 2, 0), cb, ch, zA + 1000, "Pilar de concreto");
                    double y0 = face > 0 ? yc + ch / 2 : yc - ch / 2 - proj;
                    Concrete(P(x - cb / 2, y0, zA - alt), cb, proj, alt, "Console de concreto");
                }
                if (cantilever) return;
                if (lateral && cont) ContinuousEndPlate(x, yc + face * ch / 2, face, BotZ(yc + face * ch / 2) - dbi / 2, TopZ(yc + face * ch / 2) + dbs / 2, true, mov, anchor, 0);
                else if (lateral) TwoSidePlates(x, yc + face * ch / 2, face, cb - 40, t, true, mov, anchor, 0);
                else { lay.InsertSize(out double bx, out double by); InsertPlate(x, ys, zA, bx, by, t, anchor, mov, proj); }
                return;
            }
            if (drawSup) Concrete(P(x - cb / 2, ys - ch / 2, 0), cb, ch, lateral ? topCol : zA, "Pilar de concreto");
            if (cantilever) return;
            if (side && cont) ContinuousEndPlate(x, ys + face * ch / 2, face, BotZ(ys + face * ch / 2) - dbi / 2, TopZ(ys + face * ch / 2) + dbs / 2, true, mov, anchor, 0);
            else if (side) TwoSidePlates(x, ys + face * ch / 2, face, cb - 40, t, true, mov, anchor, 0);
            else { lay.InsertSize(out double bx, out double by); InsertPlate(x, ys, zA, bx, by, t, anchor, mov, ch); }
        }

        void Concrete(Point3d corner, double dx, double dy, double dz, string label)
        {
            var pd = new PartData { Kind = PartKind.Bloco, ConnId = Connections.NewId(), ConnType = "CONCRETO", Spec = $"{label} {dx:0}×{dy:0}×{dz:0}", Group = label, Material = "Concreto (existente/projeto de concreto)" };
            pd.VolumeM3 = dx * dy * dz * 1e-9;
            PartFactory.Create(db, tr, pd, PartFactory.Box(0, 0, 0, dx, dy, dz), PartFactory.FrameOf(corner, EX, EY));
            Inc(label);
        }

        string AnchorKind => ConnectionDefs.AnchorKind(p["chTipo"]);
        double ChordWeb(string key) { var q = Catalog.Find(p[key]); return q == null ? 5 : q.Tw > 0 ? q.Tw : q.T; }
        double ChordWidth(string key) { var q = Catalog.Find(p[key]); return q == null ? 150 : (q.Shape == ShapeKind.U || q.Shape == ShapeKind.UD || q.Shape == ShapeKind.UE) ? q.D : q.Bf; }

        /// <summary>Furo oblongo (apoio móvel) ou redondo, em coordenadas da chapa; "alongY" = oblongo na direção Y da chapa.</summary>
        static string SlotText(double hole, bool movable) => movable ? $" — furos oblongos {hole:0}x{hole + 30:0} na direção do vão (apoio móvel)" : "";

        /// <summary>
        /// Chapa de apoio sobre o concreto. Três soluções ("insTipo"):
        ///  · 2 chumbadores passantes no eixo do banzo (atravessam a alma do U, porca por dentro);
        ///  · 4 chumbadores passantes nos cantos, por fora do banzo (a treliça é soldada na chapa);
        ///  · insert: 4 chumbadores soldados por baixo, sem nada acima da chapa (treliça soldada em obra).
        /// A ponta embutida segue "chTipo": dobra de 90°, gancho de 180° ou reta.
        /// </summary>
        void InsertPlate(double x, double ys, double zTop, double bx, double by, double t, AnchorSpec a, bool movable, double concDepthY)
        {
            string id = Connections.NewId();
            const string T = "APOIO_TRELICA";
            string mode = p["insTipo"] ?? "";
            bool insert = mode.StartsWith("Insert"), four = mode.Contains("4 nos cantos") || insert;
            // desenhos antigos (sem "insTipo"): 4 nos cantos, como era
            if (string.IsNullOrEmpty(mode)) four = true;
            double hole = a != null ? a.D + 1.5 : 20, edge = Math.Max(35, 1.5 * hole);
            double bw = ChordWidth("bi");
            double ey = Math.Max(40, by / 2 - edge), ex = Math.Max(40, bx / 2 - edge);
            if (four && !insert)
            {
                double need = bw / 2 + Math.Max(30, 1.7 * hole);          // porca livre da aba do banzo
                if (bx / 2 - edge < need - 0.5)
                {
                    Note($"Chapa de apoio de {bx:0} mm estreita para 4 chumbadores por fora do banzo de {bw:0} mm (precisa de {2 * (need + edge):0} mm): usados 2 no eixo do banzo.");
                    four = false;
                }
                else ex = Math.Max(need, ex);
            }
            var pts = new List<P2>();
            bool sideAnch = false;
            if (four) foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) pts.Add(new P2(sx * ex, sy * ey));
            else foreach (var sy in new[] { -1, 1 }) pts.Add(new P2(0, sy * ey));
            if (!four)
            {
                // sem comprimento para 2 chumbadores no eixo (o de dentro bateria no fechamento da treliça):
                // passam para os dois lados do banzo, na linha do apoio
                var post = Catalog.Find(p["bs"]);
                double pw = p["postBanzo"] != "0" && post != null ? post.Bf : 30;
                if (ey < pw + hole / 2 + 12)
                {
                    double exs = bw / 2 + Math.Max(30, 1.7 * hole);
                    if (p.Num("insB") <= 0) bx = Math.Max(bx, 2 * (exs + edge));
                    if (bx / 2 - exs < 1.25 * hole) Note($"Chapa de apoio de {bx:0} mm estreita para os chumbadores ao lado do banzo: use pelo menos {2 * (exs + edge):0} mm.");
                    pts.Clear(); pts.Add(new P2(-exs, 0)); pts.Add(new P2(exs, 0));
                    sideAnch = true;
                    Note($"Chapa de apoio com só {by:0} mm no sentido do vão: os 2 chumbadores ficam um de cada lado do banzo, na linha do apoio (chapa {bx:0} x {by:0}).");
                }
            }
            var holes = insert ? null : pts.Select(q => Tuple.Create(new P2(bx / 2 + q.X, by / 2 + q.Y), hole)).ToList();
            var pd = new PartData
            {
                Kind = PartKind.Chapa, ConnId = id, ConnType = T, Material = "ASTM A36", Thickness = t,
                Spec = (insert ? "Insert de apoio CH " : "Chapa de apoio CH ") + $"{t:0.##} x {bx:0} x {by:0}" +
                       (insert ? " — chumbadores soldados por baixo; treliça soldada em obra" : SlotText(hole, movable)),
                Group = $"CH {t:0.##}", AreaMm2 = bx * by
            };
            pd.WeightKg = bx * by * t * 7.85e-6;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, bx, by), t, holes), PartFactory.FrameOf(P(x - bx / 2, ys - by / 2, zTop), EX, EY));
            if (a != null)
            {
                string kind = AnchorKind;
                double L = Math.Max(a.MinEmbed, 300);
                // acima do concreto: insert = nada; nos cantos = chapa + porca; no eixo = chapa + alma do banzo + porca
                double proj = insert ? 0 : t + (four || sideAnch ? 0 : ChordWeb("bi")) + a.D + 12;
                foreach (var q in pts)
                {
                    // dobra virada para o miolo do concreto
                    Vector3d hook = Math.Abs(q.X) > 1 ? EX * -Math.Sign(q.X) : EY * -Math.Sign(q.Y);
                    Connections.InsertAnchor(db, tr, id, T, a, L, kind, P(x + q.X, ys + q.Y, zTop), -Vector3d.ZAxis, hook, proj);
                }
                Inc("Chumbadores dos apoios", pts.Count);
            }
            Inc(insert ? "Inserts de apoio" : movable ? "Chapas de apoio móveis (furo oblongo)" : "Chapas de apoio fixas");
            if (p.Bool("insNerv")) BearingStiffeners(x, ys, zTop + t, bx, t, id);
        }

        /// <summary>
        /// Treliça sentada sobre aço (mesa da viga metálica ou topo de pilar existente): calço soldado na mesa e
        /// 2 parafusos no eixo do banzo, atravessando alma do banzo + calço + mesa (porca por dentro do U).
        /// </summary>
        void SteelSeat(double x, double ys, double by, double tfBelow, bool movable, double webBelow = 0)
        {
            string id = Connections.NewId();
            const string T = "APOIO_TRELICA";
            double t = p.Num("tApoio"), zA = p.Num("zApoio"), bw = ChordWidth("bi"), bx = bw + 40;
            var bolt = Catalog.FindBolt(p["engParaf"]) ?? Catalog.Bolts.FirstOrDefault();
            double hole = bolt?.Hole ?? 17.5;
            // parafusos livres da alma da viga (um de cada lado) e a pelo menos 1,5 d da borda da mesa
            double off = Math.Max(webBelow / 2 + 25, Math.Min(by / 2 - Math.Max(25, 1.5 * hole), 60));
            if (off > by / 2 - 1.25 * hole) Problems.Add($"Mesa de {by:0} mm estreita para 2 parafusos {bolt?.Name} da treliça: confira a distância à borda.");
            var holes = new[] { -1, 1 }.Select(sg => Tuple.Create(new P2(bx / 2, by / 2 + sg * off), hole)).ToList();
            var pd = new PartData
            {
                Kind = PartKind.Chapa, ConnId = id, ConnType = T, Material = "ASTM A36", Thickness = t,
                Spec = $"Calço de apoio CH {t:0.##} x {bx:0} x {by:0} (soldado na mesa)" + SlotText(hole, movable),
                Group = $"CH {t:0.##}", AreaMm2 = bx * by
            };
            pd.WeightKg = bx * by * t * 7.85e-6;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, bx, by), t, holes), PartFactory.FrameOf(P(x - bx / 2, ys - by / 2, zA), EX, EY));
            if (bolt != null)
                foreach (int sg in new[] { -1, 1 })
                    Connections.AddBolt(db, tr, id, T, bolt, tfBelow + t + ChordWeb("bi"), P(x, ys + sg * off, zA - tfBelow), Vector3d.ZAxis, EX);
            Inc(movable ? "Apoios móveis sobre aço (furo oblongo)" : "Apoios fixos sobre aço");
            Inc("Parafusos dos apoios", 2);
        }

        /// <summary>Duas nervuras sobre a chapa de apoio, por fora das abas do banzo inferior (perpendiculares ao vão).</summary>
        void BearingStiffeners(double x, double ys, double z, double bx, double t, string id)
        {
            var bi = Catalog.Find(p["bi"]);
            if (bi == null) return;
            double bw = ChordWidth("bi");
            double h = Math.Max(40, TrussKit.ChordDepthInPlane(bi) - 10), len = (bx - bw) / 2 - 5;
            if (len < 25) { Problems.Add("Nervuras de apoio: chapa sem sobra ao lado do banzo; não desenhadas."); return; }
            double tn = Catalog.CommercialThickness(Math.Max(6.3, t * 0.5));
            foreach (int sg in new[] { -1, 1 })
            {
                var pd = new PartData { Kind = PartKind.Chapa, ConnId = id, ConnType = "APOIO_TRELICA", Material = "ASTM A36", Thickness = tn,
                    Spec = $"Nervura de apoio CH {tn:0.##} x {h:0} x {len:0}", Group = $"CH {tn:0.##}", AreaMm2 = h * len };
                pd.WeightKg = h * len * tn * 7.85e-6;
                // plano perpendicular ao vão, na linha do apoio, encostada na face de fora da aba do banzo
                Point3d o = P(x + sg * (bw / 2) + (sg > 0 ? 0 : -len), ys, z);
                PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, len, h), tn, null, -tn / 2), PartFactory.FrameOf(o, EX, Vector3d.ZAxis));
            }
            Inc("Nervuras de apoio", 2);
        }

        /// <summary>
        /// Colunas de furos da chapa do montante, medidas a partir do eixo da treliça.
        /// Aço: duas colunas POR DENTRO do U do fechamento (o parafuso atravessa alma do U + chapa + apoio, porca por
        /// dentro); com 4 colunas, mais duas por fora do banzo se a chapa tiver largura. Concreto (insert): colunas
        /// junto das bordas, porque o chumbador é soldado atrás e nada aparece do lado da treliça.
        /// </summary>
        double[] EndColumns(double w, double e, bool concrete, double hole)
        {
            int cols = p.Int("engCol", 2);
            if (concrete)
                return cols == 4 ? new[] { -(w / 2 - e), -(w / 2 - e) / 3, (w / 2 - e) / 3, w / 2 - e } : new[] { -(w / 2 - e), w / 2 - e };
            double bw = ChordWidth("bs"), tw = ChordWeb("bs");
            double gi = Math.Max(30, Math.Min(w / 2 - e, bw / 2 - tw - Math.Max(28, 1.6 * hole)));     // chave por dentro do U
            if (cols != 4) return new[] { -gi, gi };
            double go = bw / 2 + Math.Max(30, 1.7 * hole);
            if (go > w / 2 - e + 0.5)
            {
                string msg = $"Chapa do montante de {w:0} mm estreita para 4 colunas de parafusos (precisa de {2 * (go + e):0} mm): usadas 2 colunas por dentro do U.";
                if (!Problems.Contains(msg)) Problems.Add(msg);
                return new[] { -gi, gi };
            }
            return new[] { -go, -gi, gi, go };
        }

        /// <summary>
        /// Chapa contínua única na ponta da treliça (pelo montante): uma chapa vertical do banzo inferior ao superior
        /// (mais a sobra), soldada na ponta da treliça e parafusada no apoio metálico, ou insert no concreto com
        /// chumbadores soldados atrás. clipLo/clipHi limitam a chapa à altura útil do apoio (viga).
        /// </summary>
        void ContinuousEndPlate(double x, double faceY, int face, double zBot, double zTop, bool concrete, bool movable, AnchorSpec a,
            double steelGrip, double clipLo = double.NaN, double clipHi = double.NaN, string how = null)
        {
            double t = p.Num("engT"), w = Math.Max(120, p.Num("engW")), ext = Math.Max(30, p.Num("engExt")), e = Math.Max(25, p.Num("engE"));
            double z0 = zBot - ext, z1 = zTop + ext;
            if (!double.IsNaN(clipLo)) z0 = Math.Max(z0, clipLo);
            if (!double.IsNaN(clipHi)) z1 = Math.Min(z1, clipHi);
            double h = z1 - z0;
            if (h < 2 * e + 60) { Problems.Add("Chapa do montante: altura útil do apoio insuficiente para a furação."); return; }
            CoverDef.EndBolts(p, h, out int rows, out double pitch);
            var bolt = Catalog.FindBolt(p["engParaf"]) ?? Catalog.Bolts.FirstOrDefault();
            double hole = concrete ? (a != null ? a.D + 1.5 : 20) : (bolt?.Hole ?? 17.5);
            var xs = EndColumns(w, e, concrete, hole);
            var pts = new List<P2>();
            for (int i = 0; i < rows; i++) foreach (var xx in xs) pts.Add(new P2(w / 2 + xx, e + i * pitch));
            string id = Connections.NewId();
            const string T = "APOIO_MONTANTE";
            var pd = new PartData
            {
                Kind = PartKind.Chapa, ConnId = id, ConnType = T, Material = "ASTM A36", Thickness = t,
                Spec = $"Chapa contínua do montante CH {t:0.##} x {w:0} x {h:0}" +
                       (concrete ? $" ({how ?? "insert"}: chumbadores soldados atrás; treliça soldada em obra)" : $" ({how ?? "parafusada no pilar"})" + (movable ? " — furos oblongos verticais" : "")),
                Group = $"CH {t:0.##}", AreaMm2 = w * h - (concrete ? 0 : pts.Count * Math.PI * hole * hole / 4)
            };
            pd.WeightKg = pd.AreaMm2 * t * 7.85e-6;
            pd.Params = p.Serialize();
            // plano da face do apoio; a chapa cresce para o lado da treliça (face = +1 → +EY)
            var frame = PartFactory.FrameOf(P(x - w / 2, faceY, z0), EX, Vector3d.ZAxis);   // z local = EX × Z = -EY
            double zz = face > 0 ? -t : 0;
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, w, h), t, concrete ? null : pts.Select(q => Tuple.Create(q, hole)).ToList(), zz), frame);
            Inc("Chapas contínuas no montante");
            // nervuras horizontais na altura dos banzos (só as que caem dentro da chapa), por fora das abas do banzo
            if (p.Bool("engNerv"))
            {
                double bw = ChordWidth("bs"), ln = (w - bw) / 2 - 3, proj = 80, tn = Catalog.CommercialThickness(Math.Max(8, t * 0.6));
                if (ln >= 25)
                    foreach (double zc in new[] { zBot, zTop })
                    {
                        if (zc < z0 + 10 || zc > z1 - 10) continue;
                        foreach (int sg in new[] { -1, 1 })
                        {
                            var nv = new PartData { Kind = PartKind.Chapa, ConnId = id, ConnType = T, Material = "ASTM A36", Thickness = tn,
                                Spec = $"Nervura CH {tn:0.##} x {proj:0} x {ln:0}", Group = $"CH {tn:0.##}", AreaMm2 = ln * proj };
                            nv.WeightKg = ln * proj * tn * 7.85e-6;
                            PartFactory.Create(db, tr, nv, PartFactory.Box(0, 0, -tn / 2, ln, proj, tn),
                                PartFactory.FrameOf(P(x + sg * (bw / 2) + (sg > 0 ? 0 : -ln), faceY + face * t, zc), EX, EY * face));
                        }
                    }
            }
            EndFasteners(id, T, pts.Select(q => P(x - w / 2 + q.X, faceY, z0 + q.Y)), face, t, concrete, a, bolt, steelGrip);
            Inc(concrete ? "Chumbadores da chapa contínua" : "Parafusos da chapa contínua", pts.Count);
        }

        /// <summary>
        /// Fixação de uma chapa vertical na face do apoio. Concreto: chumbador de insert (soldado atrás, com dobra ou
        /// gancho, nada do lado da treliça). Aço: parafuso atravessando alma do fechamento em U + chapa + apoio.
        /// "at" = pontos no plano da face do apoio; face = lado da treliça (+1 → +EY).
        /// </summary>
        void EndFasteners(string id, string type, IEnumerable<Point3d> at, int face, double t, bool concrete, AnchorSpec a, BoltSpec bolt, double steelGrip)
        {
            Vector3d outw = EY * face;                 // do apoio para a treliça
            var list = at.ToList();
            double zMid = list.Count > 0 ? (list.Min(q => q.Z) + list.Max(q => q.Z)) / 2 : 0;
            foreach (var q in list)
            {
                // dobra virada para o miolo do concreto: linhas de cima dobram para baixo, as de baixo para cima
                Vector3d hookDir = q.Z >= zMid ? -Vector3d.ZAxis : Vector3d.ZAxis;
                if (concrete)
                {
                    if (a == null) continue;
                    // embutimento limitado à espessura do concreto atrás da chapa (40 mm de cobrimento no fundo)
                    double depth = CoverDef.ConcBeam(p) ? p.Num("vigaB") : p.Num("concH");
                    double emb = Math.Max(a.MinEmbed, 250);
                    if (depth > 0 && emb > depth - 40)
                    {
                        emb = Math.Max(80, depth - 40);
                        Note($"Chumbadores do insert lateral encurtados para {emb:0} mm (concreto com {depth:0} mm atrás da chapa): confira a ancoragem — dobra/gancho obrigatório.");
                    }
                    Connections.InsertAnchor(db, tr, id, type, a, emb, AnchorKind, q, -outw, hookDir);
                }
                else if (bolt != null)
                {
                    double twPost = p["postBanzo"] != "0" ? ChordWeb("bs") : 0;
                    // cabeça do lado do apoio, porca por dentro do U da treliça
                    Connections.AddBolt(db, tr, id, type, bolt, steelGrip + t + twPost, q - outw * steelGrip, outw, Vector3d.ZAxis);
                }
            }
        }

        /// <summary>
        /// "Duas chapas": uma chapa na altura de cada banzo (superior e inferior), na face do apoio.
        /// </summary>
        void TwoSidePlates(double x, double faceY, int face, double w, double t, bool concrete, bool movable, AnchorSpec a, double steelGrip)
        {
            double yT = faceY + face * t;
            SidePlate(x, faceY, face, TopZ(yT), dbs, w, t, concrete, movable, a, steelGrip, "superior");
            SidePlate(x, faceY, face, BotZ(yT), dbi, w, t, concrete, movable, a, steelGrip, "inferior");
        }

        /// <summary>Chapa vertical na face do apoio, centrada num banzo, com 2 linhas de parafusos ou chumbadores (acima e abaixo do banzo).</summary>
        void SidePlate(double x, double faceY, int face, double zc, double chordDepth, double w, double t, bool concrete, bool movable, AnchorSpec a, double steelGrip, string which)
        {
            w = Math.Max(120, w);
            string id = Connections.NewId();
            const string T = "APOIO_LATERAL";
            var bolt = Catalog.FindBolt(p["engParaf"]) ?? Catalog.Bolts.FirstOrDefault();
            double hole = concrete ? (a != null ? a.D + 1.5 : 20) : (bolt?.Hole ?? 17.5);
            double e = Math.Max(30, 1.5 * hole);
            // linhas livres das abas do banzo: uma acima e uma abaixo
            double rz = chordDepth / 2 + Math.Max(30, 1.7 * hole), h = 2 * (rz + e);
            var xs = EndColumns(w, Math.Max(e, 35), concrete, hole);
            var pts = new List<P2>();
            foreach (var xx in xs) foreach (var sz in new[] { -1, 1 }) pts.Add(new P2(w / 2 + xx, h / 2 + sz * rz));
            var pd = new PartData
            {
                Kind = PartKind.Chapa, ConnId = id, ConnType = T, Material = "ASTM A36", Thickness = t,
                Spec = $"Chapa lateral do banzo {which} CH {t:0.##} x {w:0} x {h:0}" + (concrete ? " (insert: chumbadores soldados atrás; treliça soldada em obra)" : " (parafusada no apoio)") + (movable && !concrete ? " — furos oblongos verticais" : ""),
                Group = $"CH {t:0.##}", AreaMm2 = w * h
            };
            pd.WeightKg = w * h * t * 7.85e-6;
            var frame = PartFactory.FrameOf(P(x - w / 2, faceY, zc - h / 2), EX, Vector3d.ZAxis);   // z local = -EY
            PartFactory.Create(db, tr, pd, PartFactory.Plate(PartFactory.Rect(0, 0, w, h), t, concrete ? null : pts.Select(q => Tuple.Create(q, hole)).ToList(), face > 0 ? -t : 0), frame);
            EndFasteners(id, T, pts.Select(q => P(x - w / 2 + q.X, faceY, zc - h / 2 + q.Y)), face, t, concrete, a, bolt, steelGrip);
            Inc(concrete ? "Chapas laterais (insert)" : "Chapas laterais parafusadas");
        }

        /// <summary>Engaste da marquise: chapas no apoio na altura dos dois banzos, ou chapa contínua.</summary>
        void Fixed(double x, ChordInfo top, ChordInfo bot)
        {
            bool steel = CoverDef.AnySteel(p);
            var a = Catalog.FindAnchor(p["chumb"]);
            double grip = 0, w = p.Num("concB") - 40;
            double face = SupportHalf() - (steel ? SteelPlateT : 0);
            if (CoverDef.SteelCol(p)) { var c = Catalog.Find(p["pilar"]); grip = c != null && c.Tf > 0 ? c.Tf : (c?.T ?? 10); w = Math.Min(c?.Bf ?? 150, 200); }
            else if (CoverDef.SteelBeam(p)) { var v = Catalog.Find(p["vigaMet"]); grip = v != null && v.Tw > 0 ? v.Tw : 8; w = Math.Max(120, p.Num("engW")); }
            else if (CoverDef.ConcBeam(p)) w = Math.Max(120, p.Num("engW"));
            if (p["engTipo"].StartsWith("Chapa cont"))
            {
                ContinuousEndPlate(x, face, 1, zb - dbi / 2, TopZ(yStart) + dbs / 2, !steel, false, a, grip);
                Inc("Engastes (chapa contínua)");
                return;
            }
            TwoSidePlates(x, face, 1, w, Math.Max(p.Num("tApoio"), 16), !steel, false, a, grip);
            Inc("Engastes (banzo superior + inferior)");
        }
    }
}
