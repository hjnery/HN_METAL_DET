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
    /// Gera o galpão completo a partir dos parâmetros do assistente: eixos e níveis, pórticos
    /// (alma cheia ou treliça), terças, frechal, correntes, mãos-francesas, longarinas,
    /// contraventamentos com esticadores, telhas e as ligações padrão.
    /// Tudo vira peça comum do HN METAL DET: depois se edita, copia e apaga livremente.
    /// </summary>
    public class ShedBuilder
    {
        /// <summary>Quanto o eixo do frechal sai para fora do eixo do pilar, sobre treliça: meia aba inclinada + 10 mm de folga de montagem.</summary>
        public static double FrechalOffset(double bf, double rotDeg) => Math.Ceiling(bf / 2 * Math.Cos(rotDeg * Math.PI / 180) + 10);

        readonly Database db;
        readonly Transaction tr;
        readonly ConnParams p;
        readonly ShedLayout L;
        public readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        public readonly List<string> Problems = new List<string>();
        int connErrors, connWarnings;

        public ShedBuilder(Database db, Transaction tr, ConnParams p)
        {
            this.db = db; this.tr = tr; this.p = p;
            L = new ShedLayout(p);
        }

        void Inc(string k, int n = 1) => Count[k] = (Count.TryGetValue(k, out int v) ? v : 0) + n;

        bool Grouping => p.Bool("agrupar");

        MemberGeo Add(MemberKind k, string prof, Point3d a, Point3d b, double rot, Justify j, string label, string group = null)
        {
            if (a.DistanceTo(b) < 10) return null;
            var m = new MemberData { Kind = k, Profile = prof, Material = MaterialFor(prof), RotationDeg = rot, Justify = j, Note = label };
            m.Role = Roles.Of(m);
            if (Grouping) m.Group = group ?? $"{label} L{Math.Round(a.DistanceTo(b) / 10) * 10:0}";
            return AddData(m, a, b);
        }

        /// <summary>Aplica a variante de ligação escolhida no assistente (campo vazio = padrão).</summary>
        ConnParams Var(ConnParams cp, string key)
        {
            if (!string.IsNullOrEmpty(p[key])) cp["var"] = p[key];
            return cp;
        }

        /// <summary>Parâmetros da mão-francesa: padrão + solução escolhida no assistente.</summary>
        ConnParams KneeParams(Profile angle)
        {
            var kp = ConnectionDefs.DefaultsKneeBrace(angle);
            if (!string.IsNullOrEmpty(p["tipoMaof"])) kp["tipo"] = p["tipoMaof"];
            return kp;
        }

        /// <summary>Lança a peça já montada (usado pelo kit de treliças).</summary>
        MemberGeo AddData(MemberData m, Point3d a, Point3d b)
        {
            if (a.DistanceTo(b) < 10) return null;
            string label = string.IsNullOrEmpty(m.Note) ? m.Role : m.Note;
            if (!Grouping) m.Group = "";
            { string st = CoverDef.Steel(p); if (st != null && !p["tipo"].StartsWith("Alma") && (m.Role == Roles.BanzoSup || m.Role == Roles.BanzoInf || m.Role == Roles.Diagonal || m.Role == Roles.Montante)) m.Material = st; }
            if (string.IsNullOrEmpty(m.Material)) m.Material = MaterialFor(m.Profile);
            string prof = m.Profile;
            try
            {
                var id = MemberFactory.Create(db, tr, m, a, b);
                Inc(label);
                return MemberGeo.Read(tr, id);
            }
            catch (System.Exception ex) { Problems.Add($"{label} {prof}: {ex.Message}"); return null; }
        }

        static string MaterialFor(string prof) => ShedMaterials.For(prof);

        TrussKit Kit(Vector3d normal, string group)
        {
            var k = new TrussKit(db, tr, normal, AddData)
            {
                Folga = p.Num("folga", 5), Presilhas = p.Bool("presilhas"), TiesForced = ShedDef.TiesForced(p), Group = Grouping ? group : "",
                FolgaNo = p.Num("folgaNo", TrussNode.FolgaPadrao), Camber = Math.Max(0, p.Num("contraflecha")), BarLength = p["emenda"] == "0" ? 0 : p.Num("barra", 0)
            };
            return k;
        }

        void KitDone(TrussKit k)
        {
            foreach (var w in k.Warnings.Distinct()) if (!Problems.Contains(w)) Problems.Add(w);
            if (k.TieCount > 0) Inc("Presilhas", k.TieCount);
            string ecc = $"Nó soldado direto: a diagonal fica deslocada até {k.Eccentricity:0} mm do eixo do montante (excentricidade). Considere esse momento na verificação do banzo.";
            if (k.Eccentricity > 1 && !Problems.Contains(ecc)) Problems.Add(ecc);
        }

        void Track(List<CheckItem> checks)
        {
            connErrors += checks.Count(c => c.Level == CheckLevel.Erro);
            connWarnings += checks.Count(c => c.Level == CheckLevel.Atencao);
        }

        static Point3d P(double x, double y, double z) => new Point3d(x, y, z);

        public ProjectData UpdateProject(ProjectData proj)
        {
            if (!p.Bool("eixos")) return proj;
            proj.Grid = new AxisGrid
            {
                SpacingX = $"{L.N}x{L.Lb.ToString(CultureInfo.InvariantCulture)}",
                SpacingY = L.W.ToString(CultureInfo.InvariantCulture),
                FirstLabelX = "1", FirstLabelY = "A"
            };
            proj.Grid.Rebuild();
            proj.Levels = new List<Level>
            {
                new Level { Name = "Base", Elevation = 0 },
                new Level { Name = "Topo dos pilares", Elevation = Math.Round(L.H) },
                new Level { Name = "Cumeeira", Elevation = Math.Round(L.RidgeZ) }
            };
            return proj;
        }

        public void Build()
        {
            if (!L.Valid) { Problems.Add("Geometria inválida."); return; }
            DwgStore.EnsureStandardLayers(db, tr);
            var cols = new List<MemberGeo[]>();       // por pórtico: [pilar y=0, pilar y=W]
            var frameTops = new List<Func<double, MemberGeo>>();     // por pórtico: a viga ou a barra do banzo superior em y
            var bottoms = new List<ChordRun>();      // banzo inferior por pórtico (treliça)
            var caps = new Dictionary<string, MemberGeo>();   // 2.20.12: "pórtico|lado" → chapa de topo como apoio virtual do suporte do frechal
            if (L.LatticeColumn && !L.Truss && p.Bool("lKnee"))
                Problems.Add("Ligação viga × pilar treliçado não é gerada automaticamente: detalhe a chapa nos banzos (HN_LIGVIGAPILAR).");

            // ------------------------------------------------ pórticos
            for (int i = 0; i <= L.N; i++)
            {
                double x = i * L.Lb;
                MemberGeo c0, c1, env0 = null, env1 = null;
                if (L.LatticeColumn)
                {
                    var kc = Kit(Vector3d.XAxis, "PT1");
                    var a0 = kc.LatticeColumn(P(x, 0, 0), L.ColumnTop(0), Vector3d.YAxis, p.Num("ptLarg"), p["ptBanzo"], p["ptDiag"], ShedDef.LatticeMont(p), p.Num("ptPasso"), "Pilares treliçados");
                    var a1 = kc.LatticeColumn(P(x, L.W, 0), L.ColumnTop(1), -Vector3d.YAxis, p.Num("ptLarg"), p["ptBanzo"], p["ptDiag"], ShedDef.LatticeMont(p), p.Num("ptPasso"), "Pilares treliçados");
                    KitDone(kc);
                    c0 = a0[0]?.Geo; c1 = a1[0]?.Geo;
                    if (a0[0] != null && a0[1] != null) env0 = TrussKit.Envelope(a0[0], a0[1]);
                    if (a1[0] != null && a1[1] != null) env1 = TrussKit.Envelope(a1[0], a1[1]);
                }
                else
                {
                    c0 = Add(MemberKind.Pilar, p["pilar"], P(x, 0, 0), P(x, 0, L.ColumnTop(0)), 0, Justify.Centro, "Pilares");
                    c1 = Add(MemberKind.Pilar, p["pilar"], P(x, L.W, 0), P(x, L.W, L.ColumnTop(1)), 0, Justify.Centro, "Pilares");
                    env0 = c0; env1 = c1;
                }
                cols.Add(new[] { c0, c1 });

                if (!L.Truss)
                {
                    double y1 = L.DC / 2 + L.TKnee;
                    if (L.TwoWaters)
                    {
                        double y2 = L.W / 2 - L.TRidge;
                        var rl = Add(MemberKind.Viga, p["viga"], P(x, y1, L.RoofZ(y1)), P(x, y2, L.RoofZ(y2)), 0, Justify.Topo, "Vigas de cobertura");
                        var rr = Add(MemberKind.Viga, p["viga"], P(x, L.W - y1, L.RoofZ(L.W - y1)), P(x, L.W - y2, L.RoofZ(L.W - y2)), 0, Justify.Topo, "Vigas de cobertura");
                        frameTops.Add(y => y > L.W / 2 ? rr : rl);
                        EaveStub(x, 0); EaveStub(x, 1);
                        if (p.Bool("lKnee") && !L.LatticeColumn)
                        {
                            if (rl != null && c0 != null) Knee(rl, c0);
                            if (rr != null && c1 != null) Knee(rr, c1);
                        }
                        if (p.Bool("lRidge") && rl != null && rr != null)
                        {
                            var rp = ConnectionDefs.DefaultsEndPlate(rl.Profile, null, true, true);
                            rp.Set("encurtar", false);
                            Track(Connections.Ridge(db, tr, rl, 2, rr, 2, rp, Connections.NewId()));
                            Inc("Emendas de cumeeira");
                        }
                    }
                    else
                    {
                        double y2 = L.W - L.DC / 2 - L.TKnee;
                        var rl = Add(MemberKind.Viga, p["viga"], P(x, y1, L.RoofZ(y1)), P(x, y2, L.RoofZ(y2)), 0, Justify.Topo, "Vigas de cobertura");
                        frameTops.Add(y => rl);
                        EaveStub(x, 0); EaveStub(x, 1);
                        if (p.Bool("lKnee") && rl != null && !L.LatticeColumn)
                        {
                            if (c0 != null) Knee(rl, c0, 1);
                            if (c1 != null) Knee(rl, c1, 2);
                        }
                    }
                }
                else
                {
                    BuildTruss(x, out var top, out var bot);
                    frameTops.Add(y => top.At(y)?.Geo); bottoms.Add(bot);
                    if (p.Bool("lCap"))
                        foreach (var c in new[] { env0, env1 })
                            if (c != null)
                            {
                                var cp = Var(ConnectionDefs.DefaultsCapPlate(c.Profile), "varCap");
                                cp.Set("pega", Catalog.Find(p["bi"])?.T > 0 ? Catalog.Find(p["bi"]).T : 6);
                                Track(Connections.CapPlate(db, tr, c, cp, Connections.NewId()));
                                Inc("Chapas de apoio da treliça");
                                {
                                    // largura da chapa ao longo do frechal (eixo X global): B vai em col.X, L em col.Y
                                    Vector3d cx = new Vector3d(c.X.X, c.X.Y, 0).GetNormal(), cy = new Vector3d(c.Y.X, c.Y.Y, 0).GetNormal();
                                    bool bAoLongo = Math.Abs(cx.X) >= Math.Abs(cy.X);
                                    double larg = bAoLongo ? cp.Num("B") : cp.Num("L"), comp = bAoLongo ? cp.Num("L") : cp.Num("B");
                                    Point3d topo = c.Top + c.Y * c.YMid + Vector3d.ZAxis * cp.Num("t");
                                    caps[$"{i}|{(c == env0 ? 0 : 1)}"] = Connections.CapSupport(topo, bAoLongo ? cy : cx, larg, comp, cp.Num("t"), c.Handle);
                                }
                            }
                }

                if (p.Bool("lBase"))
                    foreach (var c in new[] { env0, env1 })
                        if (c != null)
                        {
                            Settings.LastAnchor = p["chumb"];
                            var bp = SupportDef.ToBasePlate(p, c.Profile);
                            Track(Connections.BasePlate(db, tr, c, bp, Connections.NewId()));
                            Inc("Placas de base");
                        }
            }

            // ------------------------------------------------ frechal
            // Sobre treliça o frechal acompanha a inclinação da cobertura, como uma terça, e recebe o mesmo suporte das
            // terças (decisão do dono em 18/12/2026, T-29). Sobre viga de alma cheia fica como sempre foi.
            // Sobre treliça ele fica no topo do pilar, por fora da ponta da treliça: afastado do eixo o bastante para a aba
            // inclinada não entrar no banzo inferior nem no montante de ponta, que nascem no eixo (decisão do dono em
            // 18/12/2026, depois do teste no ZWCAD: entrava 30 mm). A folga de 10 mm é só de montagem.
            if (p.Bool("frechalOn"))
            {
                var frech = new Dictionary<string, MemberGeo>();   // chave: lado|vão
                double bfFr = Catalog.Find(p["frechal"])?.Bf ?? 60;
                for (int i = 0; i < L.N; i++)
                    foreach (var side in new[] { 0, 1 })
                    {
                        double y = side == 0 ? 0 : L.W;
                        double z = L.Truss ? L.H + L.TCap : L.H + (L.TwoWaters || side == 0 ? 0 : L.S * L.W);
                        double rot = L.Truss ? Math.Atan(L.Slope(y)) * 180 / Math.PI : 0;
                        if (L.Truss)
                        {
                            y += (side == 0 ? -1 : 1) * FrechalOffset(bfFr, rot);
                            z += bfFr / 2 * Math.Abs(Math.Sin(rot * Math.PI / 180));      // o canto de baixo da aba inclinada encosta na chapa de topo, sem entrar
                        }
                        var g = Add(MemberKind.Viga, p["frechal"], P(i * L.Lb, y, z), P((i + 1) * L.Lb, y, z), rot, L.Truss ? Justify.Base : Justify.Topo, "Frechais");
                        if (g != null) frech[$"{side}|{i}"] = g;
                    }
                if (L.Truss && p.Bool("lCleat"))
                    foreach (var side in new[] { 0, 1 })
                        for (int i = 0; i <= L.N; i++)
                        {
                            // 2.20.12: o frechal fica sobre a chapa de topo do pilar, fora da ponta da treliça; o suporte é soldado
                            // nela (antes usava o banzo e entrava na chapa de topo: até 52.070 mm³ no ZWCAD)
                            caps.TryGetValue($"{i}|{side}", out var cap);
                            var sup = cap ?? (i < frameTops.Count ? frameTops[i](side == 0 ? 0 : L.W) : null);
                            if (sup == null) continue;
                            frech.TryGetValue($"{side}|{i}", out var next);
                            frech.TryGetValue($"{side}|{i - 1}", out var prev);
                            var pg = next ?? prev;
                            if (pg == null) continue;
                            int sides = next != null && prev != null ? 2 : next != null ? 1 : -1;
                            var cp = Var(ConnectionDefs.DefaultsCleat(pg.Profile), "varTerca");
                            if (cap != null) Connections.PutCapSupport(cp, cap.P1 + cap.Z * (cap.Length / 2) + cap.Y * (cap.D / 2), cap.Z, cap.Bf, cap.Length, cap.D);
                            Track(Connections.PurlinCleat(db, tr, pg, sup, cp, Connections.NewId(), sides));
                            Inc("Suportes de frechal");
                        }
            }

            // ------------------------------------------------ terças (uma por vão, apoiadas na linha da cobertura)
            var purl = new Dictionary<string, MemberGeo>();   // chave: água|linha|vão
            void Purlins(List<double> ys, string water)
            {
                for (int j = 0; j < ys.Count; j++)
                    for (int i = 0; i < L.N; i++)
                    {
                        double y = ys[j], z = L.RoofZ(y), rot = Math.Atan(L.Slope(y)) * 180 / Math.PI;
                        double xa = i == 0 ? -L.Gable : i * L.Lb, xb = i == L.N - 1 ? L.N * L.Lb + L.Gable : (i + 1) * L.Lb;
                        var g = Add(MemberKind.Viga, p["terca"], P(xa, y, z), P(xb, y, z), rot, Justify.Base, "Terças");
                        if (g != null) purl[$"{water}|{j}|{i}"] = g;
                    }
            }
            Purlins(L.PurlinYLeft, "E");
            if (L.TwoWaters) Purlins(L.PurlinYRight, "D");

            // ------------------------------------------------ suportes de terça
            if (p.Bool("lCleat"))
            {
                void Cleats(List<double> ys, string water)
                {
                    for (int j = 0; j < ys.Count; j++)
                        for (int i = 0; i <= L.N; i++)
                        {
                            var sup = i < frameTops.Count ? frameTops[i](ys[j]) : null;
                            if (sup == null) continue;
                            purl.TryGetValue($"{water}|{j}|{i}", out var next);
                            purl.TryGetValue($"{water}|{j}|{i - 1}", out var prev);
                            var pg = next ?? prev;
                            if (pg == null) continue;
                            int sides = next != null && prev != null ? 2 : next != null ? 1 : -1;
                            var cp = Var(ConnectionDefs.DefaultsCleat(pg.Profile), "varTerca");
                            Track(Connections.PurlinCleat(db, tr, pg, sup, cp, Connections.NewId(), sides));
                            Inc("Suportes de terça");
                        }
                }
                Cleats(L.PurlinYLeft, "E");
                if (L.TwoWaters) Cleats(L.PurlinYRight, "D");
            }

            // ------------------------------------------------ correntes
            int lines = ShedDef.SagRodLines(p);
            if (lines > 0)
            {
                double dT = L.DT;
                Point3d Center(double x, double y)
                {
                    L.Normal(y, out double ny, out double nz);
                    return P(x, y + ny * dT / 2, L.RoofZ(y) + nz * dT / 2);
                }
                for (int i = 0; i < L.N; i++)
                    for (int k = 1; k <= lines; k++)
                    {
                        double x = i * L.Lb + L.Lb * k / (lines + 1);
                        foreach (var ys in new[] { L.PurlinYLeft, L.PurlinYRight })
                            for (int j = 0; j + 1 < ys.Count; j++)
                            {
                                var cg = Add(MemberKind.Barra, p["barraCorr"], Center(x + SagRods.Offset(j), ys[j]), Center(x + SagRods.Offset(j), ys[j + 1]), 0, Justify.Centro, "Correntes");
                                if (cg != null && p.Bool("lCorr") && Catalog.Find(p["barraCorr"])?.Shape == ShapeKind.BR)
                                {
                                    string w = ReferenceEquals(ys, L.PurlinYLeft) ? "E" : "D";
                                    purl.TryGetValue($"{w}|{j}|{i}", out var pa); purl.TryGetValue($"{w}|{j + 1}|{i}", out var pb);
                                    var cp = Var(ConnectionDefs.DefaultsRodWeb(cg.Profile), "varCorr");
                                    if (pa != null) { Track(Connections.RodThroughWeb(db, tr, cg, 0, pa, cp.Clone(), Connections.NewId())); Inc("Ligações de corrente (arruela + porca)"); }
                                    if (pb != null) { Track(Connections.RodThroughWeb(db, tr, cg, 1, pb, cp.Clone(), Connections.NewId())); Inc("Ligações de corrente (arruela + porca)"); }
                                }
                            }
                        if (L.TwoWaters && p.Bool("tirante") && L.PurlinYLeft.Count > 0)
                            Add(MemberKind.Barra, p["barraCorr"], Center(x + SagRods.Offset(L.PurlinYLeft.Count - 1), L.PurlinYLeft.Last()), Center(x + SagRods.Offset(L.PurlinYLeft.Count - 1), L.PurlinYRight.Last()), 0, Justify.Centro, "Tirantes de cumeeira");
                    }
            }

            // ------------------------------------------------ mãos-francesas
            if (!L.Truss && p["maof"] != "Nenhuma")
            {
                int step = p["maof"].StartsWith("Todas") ? 1 : 2;
                double cosA = Math.Cos(L.Alpha), a = Math.Max(L.DR, 200);
                foreach (var ys in new[] { L.PurlinYLeft, L.PurlinYRight })
                {
                    string water = ReferenceEquals(ys, L.PurlinYLeft) ? "E" : "D";
                    for (int j = 1; j + 1 < ys.Count; j += step)   // pula a terça do beiral e a da cumeeira
                        for (int i = 0; i <= L.N; i++)
                        {
                            if (!L.OverFrame(ys[j]) || ys[j] < L.DC || ys[j] > L.W - L.DC) continue;   // terças do balanço não recebem mão-francesa
                            double x = i * L.Lb, y = ys[j];
                            L.Normal(y, out double ny, out double nz);
                            var bottom = P(x, y, L.RoofZ(y) - L.DR / cosA);
                            var pairs = new List<Tuple<MemberGeo, MemberGeo>>();
                            foreach (int sg in new[] { -1, 1 })
                            {
                                double xb = x + sg * a;
                                if (xb < 0 || xb > L.N * L.Lb) continue;
                                var top = P(xb, y + ny * L.DT * 0.3, L.RoofZ(y) + nz * L.DT * 0.3);
                                var mf = Add(MemberKind.Barra, p["perfilMaof"], bottom, top, 0, Justify.Centro, "Mãos-francesas");
                                int bay = sg > 0 ? i : i - 1;
                                if (mf != null && purl.TryGetValue($"{water}|{j}|{bay}", out var pg) && pg != null) pairs.Add(Tuple.Create(mf, pg));
                            }
                            if (pairs.Count > 0 && p.Bool("lKneeB"))
                            {
                                var rafter = Connections.NearestSupport(db, tr, bottom, pairs[0].Item1.Handle, 400, g => !g.IsVertical && Roles.Of(g.Data) == Roles.Viga);
                                if (rafter != null) { Track(Connections.KneeBrace(db, tr, rafter, pairs, KneeParams(pairs[0].Item1.Profile), Connections.NewId())); Inc("Ligações das mãos-francesas"); }
                            }
                        }
                }
            }

            // ------------------------------------------------ mãos-francesas no banzo inferior (treliças)
            if (L.Truss && p["maof"] != "Nenhuma")
            {
                int step = p["maof"].StartsWith("Todas") ? 1 : 2;
                var esbelta = new KneeSlender(p["perfilMaof"]);   // treliça alta: mão-francesa mais em pé até caber em L/r ≤ 200
                var tp = Catalog.Find(p["terca"]);
                var roofBraces = RoofBraces();
                foreach (var water in new[] { "E", "D" })
                {
                    var ys = water == "E" ? L.PurlinYLeft : L.PurlinYRight;
                    for (int j = 1; j + 1 < ys.Count; j += step)
                        for (int i = 0; i <= L.N && i < bottoms.Count; i++)
                        {
                            var chord = bottoms[i].At(ys[j])?.Geo;
                            if (chord == null || ys[j] < 100 || ys[j] > L.W - 100) continue;   // terças do balanço do beiral: sem banzo inferior embaixo
                            var pairs = new List<Tuple<MemberGeo, MemberGeo>>();
                            foreach (int sg in new[] { -1, 1 })
                            {
                                int bay = sg > 0 ? i : i - 1;
                                if (!purl.TryGetValue($"{water}|{j}|{bay}", out var pg) || pg == null) continue;
                                double zbBottom = L.BotZ(ys[j]) - L.DBI / 2, rise = L.RoofZ(ys[j]) - zbBottom;
                                double a = Math.Max(300, Math.Min(rise, L.Lb / 2 - 200));
                                int ii = i, jj = j;
                                Tuple<Point3d, Point3d> Axis(double reach)
                                {
                                    double zp = pg.Param(P(ii * L.Lb + sg * reach, ys[jj], L.RoofZ(ys[jj])));
                                    Point3d t = pg.At(-(tp?.Bf ?? 60) / 2 - 15, pg.YMid, zp);
                                    return Tuple.Create(P(ii * L.Lb, t.Y, zbBottom - 45), t);
                                }
                                a = esbelta.Reach(a, rise, TrussKit.KneeLength(Axis, p["perfilMaof"], chord, pg, p.Bool("lKneeB") ? KneeParams(Catalog.Find(p["perfilMaof"])) : null));
                                if (L.Arc != null) a = TrussKit.KneeReach(a, rise, Axis, roofBraces, p["perfilMaof"], p["barraCv"], Problems,
                                        chord, pg, p.Bool("lKneeB") ? KneeParams(Catalog.Find(p["perfilMaof"])) : null);
                                Point3d bot = Axis(a).Item1, top = Axis(a).Item2;
                                var mf = Add(MemberKind.Barra, p["perfilMaof"], bot, top, 0, Justify.Centro, "Mãos-francesas");
                                if (mf != null) pairs.Add(Tuple.Create(mf, pg));
                            }
                            if (pairs.Count > 0 && p.Bool("lKneeB"))
                            {
                                Track(Connections.KneeBrace(db, tr, chord, pairs, KneeParams(pairs[0].Item1.Profile), Connections.NewId()));
                                Inc("Ligações das mãos-francesas");
                            }
                        }
                }
                { string aviso = esbelta.Warning(); if (aviso != null) Problems.Add(aviso); }
            }

            // ------------------------------------------------ fechamento (longarinas, pilares de oitão, telhas)
            bool lat = p.Bool("fechLat"), front = p.Bool("fechFrente"), back = p.Bool("fechFundo");
            if (lat || front || back)
            {
                double smax = Math.Max(500, p.Num("smaxLong"));
                var gp = Catalog.Find(p["perfilLong"]);
                double dG = gp?.D ?? 150;
                bool band = p["fechAltura"].StartsWith("Faixa");
                double zFrom = band ? Math.Max(0, p.Num("fechDe")) : 0;
                var wall = p["telhaFech"] == "Não desenhar" ? null : Catalog.FindRoof(p["telhaFech"]);
                double Top(double colTop) => band && p.Num("fechAte") > 0 ? Math.Min(p.Num("fechAte"), colTop) : colTop;
                List<double> Levels(double z0, double z1)
                {
                    var r = new List<double>();
                    double a = Math.Max(z0 + 150, 300), b2 = z1 - 250;
                    if (b2 - a < 100) return r;
                    int m = Math.Max(1, (int)Math.Ceiling((b2 - a) / smax));
                    for (int k = 0; k <= m; k++) r.Add(a + (b2 - a) * k / m);
                    return r;
                }
                double Down(Point3d a, Point3d b) => TrussKit.IsChannel(gp) ? TrussKit.RotationFor(a, b, -Vector3d.ZAxis) : 0;

                // laterais
                if (lat)
                    foreach (var side in new[] { 0, 1 })
                    {
                        double colTop = L.ColumnTop(side), zTo = Top(colTop);
                        double y = side == 0 ? -(L.DC / 2 + dG / 2) : L.W + L.DC / 2 + dG / 2;
                        foreach (var z in Levels(zFrom, zTo))
                            for (int i = 0; i < L.N; i++)
                            {
                                Point3d a = P(i * L.Lb, y, z), b2 = P((i + 1) * L.Lb, y, z);
                                var g = Add(MemberKind.Viga, p["perfilLong"], a, b2, Down(a, b2), Justify.Centro, "Longarinas", Grouping ? "Longarinas laterais" : null);
                                if (g != null && p.Bool("lGirt"))
                                {
                                    var colA = i < cols.Count ? cols[i][side] : null;
                                    if (colA != null) { Track(Connections.GirtCleat(db, tr, g, colA, Var(ConnectionDefs.DefaultsGirtCleat(g.Profile), "varLong"), Connections.NewId())); Inc("Suportes de longarina"); }
                                    if (i == L.N - 1 && i + 1 < cols.Count && cols[i + 1][side] != null)
                                    { Track(Connections.GirtCleat(db, tr, g, cols[i + 1][side], Var(ConnectionDefs.DefaultsGirtCleat(g.Profile), "varLong"), Connections.NewId())); Inc("Suportes de longarina"); }
                                }
                            }
                        if (wall != null && zTo - zFrom > 300)
                        {
                            double yOut = side == 0 ? -(L.DC / 2 + dG) : L.W + L.DC / 2 + dG;
                            Connections.WallPanel(db, tr, wall, P(0, yOut, zFrom), Vector3d.XAxis, side == 0 ? -Vector3d.YAxis : Vector3d.YAxis, L.N * L.Lb, zTo - zFrom, Connections.NewId());
                            Inc("Telhas de fechamento lateral");
                        }
                    }

                // frente (eixo 1) e fundo (último eixo): pilares de oitão + longarinas
                foreach (var end in new[] { 0, 1 })
                {
                    if ((end == 0 && !front) || (end == 1 && !back)) continue;
                    double x = end == 0 ? 0 : L.N * L.Lb;
                    double sgn = end == 0 ? -1 : 1;
                    var supports = new List<Tuple<double, MemberGeo>>();          // (y, pilar) ordenados
                    var fi = end == 0 ? 0 : L.N;
                    if (fi < cols.Count) { supports.Add(Tuple.Create(0.0, cols[fi][0])); supports.Add(Tuple.Create(L.W, cols[fi][1])); }
                    var op = Catalog.Find(p["perfilOitao"]);
                    double dO = op?.D ?? 150;
                    if (p.Bool("oitao") && op != null)
                    {
                        int k = Math.Max(1, (int)Math.Ceiling(L.W / Math.Max(1000, p.Num("espOitao"))));
                        for (int q = 1; q < k; q++)
                        {
                            double y = L.W * q / k;
                            double zTopO = L.ArcBottom ? L.BotZ(y) - L.DBI / 2 - L.TCap : L.Truss ? L.H : L.RoofZ(y) - L.DR - 20;
                            var g = Add(MemberKind.Pilar, p["perfilOitao"], P(x, y, 0), P(x, y, zTopO), 90, Justify.Centro, "Pilares de oitão", Grouping ? $"Pilares de oitão L{Math.Round(zTopO / 10) * 10:0}" : null);
                            if (g != null) supports.Add(Tuple.Create(y, g));
                        }
                    }
                    supports = supports.OrderBy(t => t.Item1).ToList();
                    double colBf = Catalog.Find(L.LatticeColumn ? p["ptBanzo"] : p["pilar"])?.Bf ?? 150;
                    double xg = x + sgn * (Math.Max(colBf / 2, dO / 2) + dG / 2);
                    double eave = Math.Min(L.ColumnTop(0), L.ColumnTop(1));
                    double zTo = Top(eave);
                    foreach (var z in Levels(zFrom, zTo))
                        for (int q = 0; q + 1 < supports.Count; q++)
                        {
                            double ya = supports[q].Item1, yb = supports[q + 1].Item1;
                            Point3d a = P(xg, ya, z), b2 = P(xg, yb, z);
                            var g = Add(MemberKind.Viga, p["perfilLong"], a, b2, Down(a, b2), Justify.Centro, "Longarinas", Grouping ? "Longarinas de oitão" : null);
                            if (g != null && p.Bool("lGirt"))
                            {
                                if (supports[q].Item2 != null) { Track(Connections.GirtCleat(db, tr, g, supports[q].Item2, Var(ConnectionDefs.DefaultsGirtCleat(g.Profile), "varLong"), Connections.NewId())); Inc("Suportes de longarina"); }
                                if (q + 2 == supports.Count && supports[q + 1].Item2 != null)
                                { Track(Connections.GirtCleat(db, tr, g, supports[q + 1].Item2, Var(ConnectionDefs.DefaultsGirtCleat(g.Profile), "varLong"), Connections.NewId())); Inc("Suportes de longarina"); }
                            }
                        }
                    if (wall != null && zTo - zFrom > 300)
                    {
                        double xOut = x + sgn * (Math.Max(colBf / 2, dO / 2) + dG);
                        Connections.WallPanel(db, tr, wall, P(xOut, 0, zFrom), Vector3d.YAxis, Vector3d.XAxis * sgn, L.W, zTo - zFrom, Connections.NewId());
                        Inc(end == 0 ? "Telhas de fechamento frontal" : "Telhas de fechamento de fundo");
                    }
                }
                if (band && zFrom > 0) Problems.Add($"Fechamento a partir de {zFrom / 1000:0.00} m: abaixo disso, alvenaria/outro sistema (não modelado).");
                if (wall != null && (front || back)) Problems.Add("Telhas do oitão desenhadas até o beiral; o triângulo da empena deve ser completado à mão (ou use a cumeeira).");
            }

            // ------------------------------------------------ contraventamentos
            var bays = ShedDef.BracedBays(p["cvVaos"], p["cvLista"], p.Int("cvN", 3), L.N);
            foreach (var b in RoofBraces()) Brace(b.Item1, b.Item2, "Contraventos de cobertura", Rafter);
            if (p.Bool("cvLat"))
                foreach (var side in new[] { 0, 1 })
                {
                    double y = side == 0 ? 0 : L.W, z0 = 300, z1 = L.ColumnTop(side) - 300;
                    int np = Math.Max(1, (int)Math.Round((z1 - z0) / L.Lb));
                    foreach (int i in bays)
                        for (int q = 0; q < np; q++)
                        {
                            double za = z0 + (z1 - z0) * q / np, zb = z0 + (z1 - z0) * (q + 1) / np;
                            Brace(P(i * L.Lb, y, za), P((i + 1) * L.Lb, y, zb), "Contraventos laterais", Column);
                            Brace(P((i + 1) * L.Lb, y, za), P(i * L.Lb, y, zb), "Contraventos laterais", Column);
                        }
                }

            // ------------------------------------------------ telhas
            var sheet = p["telha"] == "Não desenhar" ? null : Catalog.FindRoof(p["telha"]);
            if (sheet != null && L.Arc != null)
            {
                double over = Math.Max(L.DC / 2 + 150, L.Eave + 50);
                var under = L.TopPath(-over, L.W + over).Offset(L.DBS / 2 + L.DT);
                Connections.ArcRoofPanel(db, tr, sheet, under, (y, z) => P(-L.Gable, y, z), Vector3d.XAxis, L.N * L.Lb + 2 * L.Gable, L.Arc, Connections.NewId());
                Inc("Telha em arco");
            }
            else if (sheet != null)
            {
                double len = L.N * L.Lb + 2 * L.Gable, x0r = -L.Gable, eave = -Math.Max(L.DC / 2 + 150, L.Eave + 50), cosA = Math.Cos(L.Alpha), sinA = Math.Sin(L.Alpha);
                double ridgeY = L.TwoWaters ? L.RidgeY : Math.Max(L.W + L.DC / 2 + 150, L.W + L.Eave + 50);
                L.Normal(0, out double ny, out double nz);
                var o = P(x0r, eave + ny * L.DT, L.RoofZ(0) - L.S * (0 - eave) + nz * L.DT);
                Connections.RoofPanel(db, tr, sheet, o, Vector3d.XAxis, new Vector3d(0, cosA, sinA), len, (ridgeY - eave) / cosA, Connections.NewId());
                Inc("Águas de telhado");
                if (L.TwoWaters)
                {
                    double eaveR = L.W + Math.Max(L.DC / 2 + 150, L.Eave + 50);
                    L.Normal(L.W, out ny, out nz);
                    var o2 = P(x0r, eaveR + ny * L.DT, L.RoofZ(L.W) - L.S * (eaveR - L.W) + nz * L.DT);
                    Connections.RoofPanel(db, tr, sheet, o2, Vector3d.XAxis, new Vector3d(0, -cosA, sinA), len, (eaveR - ridgeY) / cosA, Connections.NewId());
                    Inc("Águas de telhado");
                }
            }

            if (connErrors > 0 || connWarnings > 0)
                Problems.Add($"Ligações geradas com {connErrors} erro(s) e {connWarnings} ponto(s) de atenção nas verificações NBR 8800 — veja HN_VERIFICAR.");
        }

        bool eaveNoted;

        /// <summary>Alma cheia: toco da viga em balanço no beiral, da mesa externa do pilar até a ponta (soldado no pilar).</summary>
        void EaveStub(double x, int side)
        {
            if (L.Eave < 300) return;
            double ya = side == 0 ? -L.DC / 2 : L.W + L.DC / 2, yb = side == 0 ? -L.Eave : L.W + L.Eave;
            if (Math.Abs(yb - ya) < 150) return;
            Add(MemberKind.Viga, p["viga"], P(x, ya, L.RoofZ(ya)), P(x, yb, L.RoofZ(yb)), 0, Justify.Topo, "Balanços de beiral");
            if (!eaveNoted) { eaveNoted = true; Problems.Add("Beiral: o toco da viga em balanço é soldado na mesa do pilar (penetração total nas mesas + filete na alma) — detalhe e verifique essa ligação."); }
        }

        void Knee(MemberGeo rafter, MemberGeo column, int end = 1)
        {
            var kp = Var(ConnectionDefs.DefaultsEndPlate(rafter.Profile, column.Profile, false, true), "varKnee");
            if (!string.IsNullOrEmpty(p["misula"])) kp["misula"] = p["misula"];
            kp.Set("encurtar", false);
            Track(Connections.EndPlate(db, tr, rafter, end, kp, Connections.NewId(), column));
            Inc("Ligações viga × pilar");
        }

        /// <summary>Eixos dos contraventos de cobertura, nos vãos contraventados (vazio se não há contravento).</summary>
        List<Tuple<Point3d, Point3d>> RoofBraces()
        {
            var r = new List<Tuple<Point3d, Point3d>>();
            if (!p.Bool("cvCob")) return r;
            var bays = ShedDef.BracedBays(p["cvVaos"], p["cvLista"], p.Int("cvN", 3), L.N);
            double drop = L.Truss ? L.DBS / 2 : Math.Min(L.DR / 2, 100);
            double desvio = ShedLayout.BraceNodeShift(p, p.Bool("chapaCv"));
            foreach (var ysAll in new[] { L.PurlinYLeft, L.PurlinYRight })
            {
                var ys = ysAll.Where(L.OverFrame).ToList();          // o contravento fica entre os pórticos, não no balanço
                if (ys.Count < 2) continue;
                double slopeSpacing = (L.Arc != null ? L.Arc.Length(Math.Min(ys[0], ys[1]), Math.Max(ys[0], ys[1])) : Math.Abs(ys[1] - ys[0]) / Math.Cos(L.Alpha));
                int k = Math.Max(1, (int)Math.Round(L.Lb / Math.Max(slopeSpacing, 1)));
                var idx = new List<int>();
                for (int j = 0; j < ys.Count; j += k) idx.Add(j);
                if (idx.Last() != ys.Count - 1) idx.Add(ys.Count - 1);
                foreach (int i in bays)
                    for (int q = 0; q + 1 < idx.Count; q++)
                    {
                        double ya = ys[idx[q]], yb = ys[idx[q + 1]], x0 = i * L.Lb, x1 = (i + 1) * L.Lb;
                        ShedLayout.ShiftBraceNodes(ref ya, ref yb, desvio);     // 2.20.12: chapa fora do suporte de terça
                        r.Add(Tuple.Create(P(x0, ya, L.RoofZ(ya) - drop), P(x1, yb, L.RoofZ(yb) - drop)));
                        r.Add(Tuple.Create(P(x1, ya, L.RoofZ(ya) - drop), P(x0, yb, L.RoofZ(yb) - drop)));
                    }
            }
            return r;
        }

        void Brace(Point3d a, Point3d b, string label, Func<MemberGeo, bool> support = null)
        {
            var g = Add(MemberKind.Barra, p["barraCv"], a, b, 0, Justify.Centro, label);
            bool rod = Catalog.Find(p["barraCv"])?.Shape == ShapeKind.BR;
            if (g != null && rod && p.Bool("chapaCv"))
            {
                var rpp = Var(ConnectionDefs.DefaultsRodPlate(g.Profile), "varCv");
                int k = Connections.RodPlatesAuto(db, tr, g, rpp, support);
                for (int i = 0; i < k; i++) Inc("Chapas de contravento");
            }
            if (g != null && p.Bool("estic") && rod)
            {
                Connections.Turnbuckle(db, tr, g, Connections.NewId());
                Inc("Esticadores");
            }
        }

        static bool Column(MemberGeo g) => Math.Abs(g.Z.Z) > 0.95;
        static bool Rafter(MemberGeo g) => Math.Abs(g.Z.X) < 0.3 && Math.Abs(g.Z.Z) < 0.95;   // viga/banzo do pórtico (no plano YZ)

        int trussCount;

        void BuildTruss(double x, out ChordRun top, out ChordRun bottom)
        {
            var nodes = L.TrussNodes();
            double yMid = L.W / 2;
            var kit = Kit(Vector3d.XAxis, "TR1");
            trussCount++;
            // com beiral lateral, o banzo superior avança em balanço além do pilar
            double over = L.Eave >= 300 ? L.Eave : 0;
            var cBot = bottom = kit.ChordPath(p["bi"], L.BotPath(), yMid, (y, z) => P(x, y, z), false, Roles.BanzoInf, "Banzos inferiores");
            var cTop = top = kit.ChordPath(p["bs"], L.TopPath(-over, L.W + over), yMid, (y, z) => P(x, y, z), true, Roles.BanzoSup, "Banzos superiores");
            if (!cBot.Ok || !cTop.Ok) { KitDone(kit); return; }
            // num nó de quina do arco, cada diagonal usa a barra do lado do seu painel
            ChordInfo TopAt(double y, double toward = double.NaN) => cTop.At(y, L.Arc != null ? toward : double.NaN);
            ChordInfo BotAt(double y, double toward = double.NaN) => cBot.At(y, toward);
            Point3d Bot(double y) => P(x, y, L.BotZ(y));
            Point3d Top(double y) => P(x, y, L.TopChordZ(y));
            int n = nodes.Count - 1;
            string type = p["trel"];
            for (int k = 0; k <= n; k++)
            {
                double y = nodes[k];
                // extremidades: fechamento com o mesmo perfil dos banzos (padrão); demais nós: montante comum
                if ((k == 0 || k == n) && p.Bool("postBanzo"))
                {
                    var post = kit.EndPost(p["bs"], Bot(y), BotAt(y), Top(y), TopAt(y), k == 0 ? Vector3d.YAxis : -Vector3d.YAxis, Roles.Montante, "Fechamentos de extremidade da treliça");
                    if (post != null) continue;
                }
                kit.Web(ShedDef.Mont(p), Bot(y), BotAt(y), Top(y), TopAt(y), Roles.Montante, "Montantes");
            }
            for (int k = 0; k < n; k++)
            {
                bool leftHalf = !L.TwoWaters || nodes[k + 1] <= L.W / 2 + 1;
                double ya = nodes[k], yb = nodes[k + 1];
                bool fromTopA;
                if (type.StartsWith("Pratt")) fromTopA = leftHalf;          // diagonais descem para o centro do vão
                else if (type.StartsWith("Howe")) fromTopA = !leftHalf;
                else if (type.StartsWith("Sentido")) fromTopA = type.EndsWith("início");
                else fromTopA = k % 2 == 1;
                // nó soldado direto: a diagonal é deslocada no banzo para não tocar no montante (ou no fechamento)
                bool endA = p.Bool("postBanzo") && k == 0, endB = p.Bool("postBanzo") && k == n - 1;
                double wm = TrussKit.WidthInPlane(Catalog.Find(ShedDef.Mont(p))) / 2, wp = TrussKit.WidthInPlane(Catalog.Find(p["bs"]));
                ChordInfo chA = fromTopA ? TopAt(ya, yb) : BotAt(ya, yb), chB = fromTopA ? BotAt(yb, ya) : TopAt(yb, ya);
                Point3d na = fromTopA ? Top(ya) : Bot(ya), nb = fromTopA ? Bot(yb) : Top(yb);
                kit.DiagonalNodes(p["diag"], ref na, chA, endA ? wp : wm, ref nb, chB, endB ? wp : wm);
                kit.Web(p["diag"], na, chA, nb, chB, Roles.Diagonal, "Diagonais");
            }
            // emendas de fábrica dos banzos, desencontradas (no arco as barras já são cortadas em todos os nós)
            foreach (var c in cBot.All) kit.SpliceChord(c, nodes.Select(Bot), true);
            foreach (var c in cTop.All) kit.SpliceChord(c, nodes.Select(Top), false);
            if (kit.SpliceCount > 0) Inc("Emendas de banzo (talas)", kit.SpliceCount);
            KitDone(kit);
        }
    }
}
