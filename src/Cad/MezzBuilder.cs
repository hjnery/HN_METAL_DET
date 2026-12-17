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
    /// Gera o mezanino a partir do assistente: pilares, vigas principais nas linhas de pilares, vigas secundárias com o
    /// topo no mesmo nível, piso, contraventamento vertical opcional e as ligações (placa de base, viga × pilar,
    /// viga × viga). Tudo vira peça comum do HN METAL DET.
    /// </summary>
    public class MezzBuilder
    {
        readonly Database db;
        readonly Transaction tr;
        readonly ConnParams p;
        readonly MezzLayout L;
        readonly Vector3d O;                 // deslocamento do canto (0,0) do mezanino no desenho
        public readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        public readonly List<string> Problems = new List<string>();
        int connErrors, connWarnings;

        public MezzBuilder(Database db, Transaction tr, ConnParams p, Point3d origin)
        {
            this.db = db; this.tr = tr; this.p = p; O = origin - Point3d.Origin;
            L = new MezzLayout(p);
        }

        void Inc(string k, int n = 1) => Count[k] = (Count.TryGetValue(k, out int v) ? v : 0) + n;
        bool Grouping => p.Bool("agrupar");
        Point3d P(double x, double y, double z) => new Point3d(x, y, z) + O;
        void Track(List<CheckItem> checks)
        {
            if (checks == null) return;
            connErrors += checks.Count(c => c.Level == CheckLevel.Erro);
            connWarnings += checks.Count(c => c.Level == CheckLevel.Atencao);
        }

        MemberGeo Add(MemberKind k, string role, string prof, Point3d a, Point3d b, double rot, Justify j, string label)
        {
            if (a.DistanceTo(b) < 10) return null;
            var m = new MemberData { Kind = k, Profile = prof, Material = ShedMaterials.For(prof), RotationDeg = rot, Justify = j, Note = label, Role = role };
            if (Grouping) m.Group = $"{label} L{Math.Round(a.DistanceTo(b) / 10) * 10:0}";
            try
            {
                var id = MemberFactory.Create(db, tr, m, a, b);
                Inc(label);
                return MemberGeo.Read(tr, id);
            }
            catch (System.Exception ex) { Problems.Add($"{label} {prof}: {ex.Message}"); return null; }
        }

        MemberGeo Reread(MemberGeo g) { try { return g == null ? null : MemberGeo.Read(tr, g.Id); } catch { return g; } }

        public ProjectData UpdateProject(ProjectData proj)
        {
            if (p.Bool("eixos"))
            {
                string Sp(List<double> v) => string.Join(" ", v.Zip(v.Skip(1), (a, b) => (b - a).ToString("0.###", CultureInfo.InvariantCulture)));
                proj.Grid = new AxisGrid { SpacingX = Sp(L.Xs), SpacingY = Sp(L.Ys), FirstLabelX = "1", FirstLabelY = "A", OriginX = O.X, OriginY = O.Y };
                proj.Grid.Rebuild();
            }
            if (proj.Levels == null) proj.Levels = new List<Level>();
            double z = Math.Round(L.H + O.Z);
            if (!proj.Levels.Any(l => Math.Abs(l.Elevation - z) < 1)) proj.Levels.Add(new Level { Name = "Mezanino", Elevation = z });
            if (!proj.Levels.Any(l => Math.Abs(l.Elevation - Math.Round(O.Z)) < 1)) proj.Levels.Add(new Level { Name = "Base", Elevation = Math.Round(O.Z) });
            return proj;
        }

        public void Build()
        {
            if (!L.Valid) { Problems.Add("Geometria inválida."); return; }
            DwgStore.EnsureStandardLayers(db, tr);
            Profile vp = Catalog.Find(p["vigaP"]), vs = Catalog.Find(p["vigaS"]), cp = Catalog.Find(p["pilar"]);
            if (vp == null || vs == null || cp == null) { Problems.Add("Perfil não encontrado no catálogo."); return; }
            bool over = (p["topo"] ?? "").StartsWith("Viga principal passando");
            bool ax = L.MainAlongX;
            double H = L.H;
            // ponto pela coordenada ao longo das principais (u) e transversal (w)
            Point3d Q(double u, double w, double z) => ax ? P(u, w, z) : P(w, u, z);
            var us = ax ? L.Xs : L.Ys;            // linhas de pilares ao longo das principais
            var ws = ax ? L.Ys : L.Xs;            // linhas das principais

            // ------------------------------------------------ pilares (+ placa de base e chapa de topo)
            var capP = Var(ConnectionDefs.DefaultsCapPlate(cp), "varCap");
            double tCap = over && p.Bool("lTopo") ? capP.Num("t") : 0;
            double colTop = over ? H - vp.D - tCap : H;
            var cols = new Dictionary<string, MemberGeo>();
            foreach (double u in us)
                foreach (double w in ws)
                {
                    // alma do pilar na direção das vigas principais
                    var c = Add(MemberKind.Pilar, Roles.Pilar, p["pilar"], Q(u, w, 0), Q(u, w, colTop), ax ? 90 : 0, Justify.Centro, "Pilares do mezanino");
                    if (c == null) continue;
                    cols[Key(u, w)] = c;
                    if (p.Bool("lBase"))
                    {
                        Settings.LastAnchor = p["chumb"];
                        Track(Connections.BasePlate(db, tr, c, SupportDef.ToBasePlate(p, c.Profile), Connections.NewId()));
                        Inc("Placas de base");
                    }
                    if (over && p.Bool("lTopo"))
                    {
                        var q = capP.Clone(); q.Set("pega", vp.Tf > 0 ? vp.Tf : 8);
                        Track(Connections.CapPlate(db, tr, c, q, Connections.NewId()));
                        Inc("Chapas de topo dos pilares");
                    }
                }

            // ------------------------------------------------ vigas principais
            var mains = new Dictionary<double, List<MemberGeo>>();       // por linha w: peças em ordem
            double pmax = Math.Max(3000, p.Num("pecaMax", 12000));
            foreach (double w in ws)
            {
                var list = new List<MemberGeo>();
                if (over)
                {
                    // contínua sobre os pilares, dividida em peças até o comprimento de transporte (emenda sobre pilar)
                    int i0 = 0;
                    while (i0 < us.Count - 1)
                    {
                        int i1 = i0 + 1;
                        while (i1 + 1 < us.Count && us[i1 + 1] - us[i0] <= pmax + 1) i1++;
                        var g = Add(MemberKind.Viga, Roles.Viga, p["vigaP"], Q(us[i0], w, H), Q(us[i1], w, H), 0, Justify.Topo, "Vigas principais");
                        if (g != null) list.Add(g);
                        i0 = i1;
                    }
                    if (list.Count > 1 && !Problems.Any(x => x.StartsWith("Viga principal dividida")))
                        Problems.Add("Viga principal dividida em peças (comprimento de transporte): detalhe a emenda sobre o pilar (talas ou chapas de topo).");
                }
                else
                    for (int i = 0; i + 1 < us.Count; i++)
                    {
                        var g = Add(MemberKind.Viga, Roles.Viga, p["vigaP"], Q(us[i], w, H), Q(us[i + 1], w, H), 0, Justify.Topo, "Vigas principais");
                        if (g == null) continue;
                        if (p.Bool("lTopo"))
                            foreach (int end in new[] { 1, 2 })
                            {
                                double u = end == 1 ? us[i] : us[i + 1];
                                if (!cols.TryGetValue(Key(u, w), out var c)) continue;
                                var kp = ConnectionDefs.DefaultsEndPlate(g.Profile, c.Profile, false, true);
                                Track(Connections.EndPlate(db, tr, g, end, kp, Connections.NewId(), c));
                                Inc("Ligações viga principal × pilar");
                                g = Reread(g);
                            }
                        list.Add(g);
                    }
                mains[w] = list;
            }
            MemberGeo MainAt(double w, double u)
            {
                if (!mains.TryGetValue(w, out var l)) return null;
                foreach (var g in l)
                {
                    double a = ax ? g.P1.X - O.X : g.P1.Y - O.Y, b = ax ? g.P2.X - O.X : g.P2.Y - O.Y;
                    if (u >= Math.Min(a, b) - 60 && u <= Math.Max(a, b) + 60) return g;
                }
                return l.FirstOrDefault();
            }

            // ------------------------------------------------ vigas secundárias (topo no nível das principais)
            for (int j = 0; j + 1 < ws.Count; j++)
                foreach (double u in L.SecPos)
                {
                    var g = Add(MemberKind.Viga, Roles.Viga, p["vigaS"], Q(u, ws[j], H), Q(u, ws[j + 1], H), 0, Justify.Topo, "Vigas secundárias");
                    if (g == null || !p.Bool("lSec")) continue;
                    foreach (int end in new[] { 1, 2 })
                    {
                        double w = end == 1 ? ws[j] : ws[j + 1];
                        bool atCol = us.Any(q => Math.Abs(q - u) < 1);
                        MemberGeo sup; string type;
                        if (!over && atCol && cols.TryGetValue(Key(u, w), out var c)) { sup = c; type = ConnectionDefs.EndPlate; }       // pilar passante: a secundária chega no pilar
                        else { sup = MainAt(w, u); type = ConnectionDefs.BeamBeam; }
                        if (sup == null) continue;
                        try
                        {
                            if (type == ConnectionDefs.BeamBeam)
                            {
                                var bp = ConnectionDefs.DefaultsBeamBeam(g.Profile, sup.Profile);
                                if (!string.IsNullOrEmpty(p["varSec"])) bp["var"] = p["varSec"];
                                Track(Connections.EndPlate(db, tr, g, end, bp, Connections.NewId(), sup, false, true, ConnectionDefs.BeamBeam));
                                Inc("Ligações viga secundária × principal");
                            }
                            else
                            {
                                var kp = ConnectionDefs.DefaultsEndPlate(g.Profile, sup.Profile, false, true);
                                kp["var"] = ConnectionDefs.EndVars[2];           // chapa simples (flexível) na alma do pilar
                                Track(Connections.EndPlate(db, tr, g, end, kp, Connections.NewId(), sup));
                                Inc("Ligações viga secundária × pilar");
                            }
                        }
                        catch (System.Exception ex) { Problems.Add("Ligação da viga secundária: " + ex.Message); }
                        g = Reread(g);
                    }
                }

            // ------------------------------------------------ piso
            MezzDef.Floor(p["piso"], out double tf, out double kgm2, out bool steel);
            if (tf > 0)
            {
                double bal = Math.Max(0, p.Num("balanco", 50));
                string nm = (p["piso"] ?? "").Split('(')[0].Trim();
                Connections.FloorPanel(db, tr, nm, P(-bal, -bal, H), L.Comp + 2 * bal, L.Larg + 2 * bal, tf, kgm2, steel, Connections.NewId());
                Inc("Pisos");
            }

            // ------------------------------------------------ contraventamento vertical (vãos de borda)
            if (p.Bool("cv"))
            {
                string onde = p["cvOnde"] ?? "";
                bool facesX = !onde.Contains("ao longo de Y"), facesY = !onde.Contains("ao longo de X");
                double z0 = 250, z1 = colTop - 250;
                if (facesX)        // faces y = 0 e y = Larg: primeiro vão em X
                    foreach (double y in new[] { L.Ys.First(), L.Ys.Last() })
                    {
                        Brace(P(L.Xs[0], y, z0), P(L.Xs[1], y, z1)); Brace(P(L.Xs[1], y, z0), P(L.Xs[0], y, z1));
                    }
                if (facesY)
                    foreach (double x in new[] { L.Xs.First(), L.Xs.Last() })
                    {
                        Brace(P(x, L.Ys[0], z0), P(x, L.Ys[1], z1)); Brace(P(x, L.Ys[1], z0), P(x, L.Ys[0], z1));
                    }
            }
            else Problems.Add("Sem contraventamento vertical: garanta a estabilidade (ligações de momento ou travamento na estrutura existente).");

            // ------------------------------------------------ acessos: guarda-corpo nas bordas e escada (macros da 2.12)
            bool querGc = p.Bool("acGc"), querEsc = p.Bool("acEscada");
            if (querGc || querEsc)
            {
                double zPiso = H + Math.Max(0, tf);
                var poly = new List<Point3d> { P(0, 0, zPiso), P(L.Comp, 0, zPiso), P(L.Comp, L.Larg, zPiso), P(0, L.Larg, zPiso) };   // frente, direita, fundo, esquerda
                double[] lado = { L.Comp, L.Larg, L.Comp, L.Larg };
                var ab = new List<Tuple<int, double, double>>();
                string[] chave = { "acFrente", "acDir", "acFundo", "acEsq" };
                for (int i = 0; i < 4; i++) if (!p.Bool(chave[i])) ab.Add(Tuple.Create(i, 0.0, lado[i]));
                if (querEsc)
                {
                    try
                    {
                        string face = p["acFace"] ?? "";
                        int i = face.StartsWith("Frente") ? 0 : face.StartsWith("Direita") ? 1 : face.StartsWith("Fundo") ? 2 : 3;
                        double bal = tf > 0 ? Math.Max(0, p.Num("balanco", 50)) : 0;
                        var q = ConnectionDefs.DefaultsStair(zPiso);
                        var c = new ConnectionDefs.StairCalc(q);
                        var u = Catalog.Find(q["long"]);
                        double wt = q.Num("larg") + 2 * (u?.Bf ?? 0), vaoGc = wt - (u?.Bf ?? 0);
                        double pos = Math.Max(wt / 2, Math.Min(lado[i] - wt / 2, p.Num("acPos", lado[i] / 2)));
                        // chegada na borda do piso, de frente; o pé fica para fora, no nível da base dos pilares
                        Point3d chegada = i == 0 ? P(pos, -bal, 0) : i == 1 ? P(L.Comp + bal, pos, 0) : i == 2 ? P(pos, L.Larg + bal, 0) : P(-bal, pos, 0);
                        Vector3d sobe = i == 0 ? Vector3d.YAxis : i == 1 ? -Vector3d.XAxis : i == 2 ? -Vector3d.YAxis : Vector3d.XAxis;
                        if (!c.Ok || u == null) Problems.Add("Escada: desnível fora do possível ou perfil da longarina fora das bibliotecas. Use HN_ESCADA.");
                        else
                        {
                            var ck = Connections.Stair(db, tr, chegada - sobe * (c.N * c.G), sobe, q, Connections.NewId());
                            Inc("Escada");
                            foreach (var k in ck.Where(k => k.Level != CheckLevel.Ok)) Problems.Add("Escada: " + k.Text);
                            double a0 = i == 0 || i == 1 ? pos : lado[i] - pos;      // os lados 2 e 3 correm ao contrário
                            ab.Add(Tuple.Create(i, a0 - vaoGc / 2, a0 + vaoGc / 2));
                        }
                    }
                    catch (System.Exception ex) { Problems.Add("Escada: " + ex.Message); }
                }
                if (querGc)
                {
                    try
                    {
                        var cams = Connections.PathsAround(poly, ab);
                        if (cams.Count > 0)
                        {
                            var ck = Connections.Rail(db, tr, cams, ConnectionDefs.DefaultsRail(), Connections.NewId());
                            Inc("Guarda-corpo");
                            foreach (var k in ck.Where(k => k.Level == CheckLevel.Erro)) Problems.Add("Guarda-corpo: " + k.Text);
                        }
                    }
                    catch (System.Exception ex) { Problems.Add("Guarda-corpo: " + ex.Message); }
                }
            }
            if (!querGc && !querEsc) Problems.Add("Guarda-corpo e escada não são gerados: marque em Acessos ou use HN_GUARDACORPO e HN_ESCADA.");
            else if (!querEsc) Problems.Add("Escada não é gerada: marque em Acessos ou use HN_ESCADA.");
            else if (!querGc) Problems.Add("Guarda-corpo das bordas não é gerado: marque em Acessos ou use HN_GUARDACORPO.");
            if (connErrors > 0 || connWarnings > 0)
                Problems.Add($"Ligações geradas com {connErrors} erro(s) e {connWarnings} ponto(s) de atenção — veja HN_VERIFICAR.");
        }

        static string Key(double u, double w) => Math.Round(u) + "|" + Math.Round(w);

        ConnParams Var(ConnParams cp, string key)
        {
            if (!string.IsNullOrEmpty(p[key])) cp["var"] = p[key];
            return cp;
        }

        void Brace(Point3d a, Point3d b)
        {
            var g = Add(MemberKind.Barra, Roles.Contravento, p["barraCv"], a, b, 0, Justify.Centro, "Contraventos do mezanino");
            if (g == null) return;
            bool rod = Catalog.Find(p["barraCv"])?.Shape == ShapeKind.BR;
            if (!rod) return;
            try
            {
                int k = Connections.RodPlatesAuto(db, tr, g, ConnectionDefs.DefaultsRodPlate(g.Profile), m => Math.Abs(m.Z.Z) > 0.95);
                for (int i = 0; i < k; i++) Inc("Chapas de contravento");
                if (p.Bool("estic")) { Connections.Turnbuckle(db, tr, Reread(g), Connections.NewId()); Inc("Esticadores"); }
            }
            catch (System.Exception ex) { Problems.Add("Contravento: " + ex.Message); }
        }
    }
}
