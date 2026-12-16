using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.3: macro de terças, viga × pilar com talas de mesa e contravento em X de cantoneira.</summary>
    public class Versao23Tests
    {
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, Point3d a, Point3d b, Justify j = Justify.Topo, string role = null) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = role ?? (k == MemberKind.Pilar ? Roles.Pilar : Roles.Viga), Material = "ASTM A572 Gr.50", Justify = j }, a, b);

        class Caixa { public PartData D; public double[] Lo, Hi; public double Dx => Hi[0] - Lo[0]; public double Dy => Hi[1] - Lo[1]; public double Dz => Hi[2] - Lo[2]; }
        static List<Caixa> Pecas(Database db, Func<PartData, bool> f)
        {
            var l = new List<Caixa>();
            foreach (var p in ModelReader.Snapshot(db).Parts.Where(q => f(q.Data)))
            {
                Assert.True(Draw2D.PartBox(p, out V3 lo, out V3 hi));
                l.Add(new Caixa { D = p.Data, Lo = new[] { lo.X, lo.Y, lo.Z }, Hi = new[] { hi.X, hi.Y, hi.Z } });
            }
            return l;
        }
        static string Ue() { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == ShapeKind.UE && p.D >= 150).Name; }

        /// <summary>n vigas inclinadas (10 %) ao longo de Y, afastadas 5 m em X; face de cima sobe de z = 6000.</summary>
        static Database Agua(int n, out List<ObjectId> ids, double incl = 0.10, double compY = 6000)
        {
            Apoio.Catalogo();
            var db = new Database(); ids = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                for (int i = 0; i < n; i++)
                    ids.Add(Peca(db, tr, MemberKind.Viga, "W250x25,3", new Point3d(i * 5000, 0, 6000), new Point3d(i * 5000, compY, 6000 + compY * incl)));
                tr.Commit();
            }
            return db;
        }

        [Fact]
        public void Tercas_uma_por_vao_assentadas_na_face_de_cima_dos_apoios()
        {
            var db = Agua(3, out var ids);
            List<ObjectId> novas; PurlinMacro.Water w; var msgs = new List<CheckItem>(); ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                w = PurlinMacro.Read(ids.Select(i => MemberGeo.Read(tr, i)));
                Assert.Equal(3, w.Sup.Count); Assert.Equal(new[] { 5000.0, 5000 }, w.Spans.ToArray());
                Assert.Equal(10, w.SlopePct, 1);
                Assert.Equal(Math.Sqrt(6000 * 6000 + 600 * 600), w.Length, 0);
                p = PurlinDef.Defaults(w.Length, w.SpansText, w.SlopePct);
                p["perfil"] = Ue(); p["esp"] = "300; 3*; 300"; p.Set("folga", 10); p.Set("balEsq", 200); p.Set("balDir", 0);
                novas = PurlinMacro.Build(db, tr, w, p, msgs);
                tr.Commit();
            }
            Assert.DoesNotContain(msgs, c => c.Level != CheckLevel.Ok);
            Assert.Equal(8, novas.Count);                                    // 4 linhas × 2 vãos
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var gs = novas.Select(i => MemberGeo.Read(tr, i)).ToList();
                double c = 1 / Math.Sqrt(1.01), s = 0.1 / Math.Sqrt(1.01);
                var subida = new Vector3d(0, c, s); var normal = new Vector3d(0, -s, c);
                foreach (var g in gs)
                {
                    Assert.Equal(Roles.Terca, g.Data.Role);
                    Assert.True(Math.Abs(g.Z.X) > 0.999, "terça ao longo de X");
                    Assert.True(g.Y.DotProduct(normal) > 0.9999, "alma perpendicular ao telhado");
                    Assert.True(g.X.DotProduct(subida) > 0.9999, "abas viradas para a cumeeira");
                    // base da terça na face de cima do apoio: z = 6000 + 0,1·y
                    Point3d b = g.At(0, g.YBottom, 0);
                    Assert.Equal(6000 + 0.1 * b.Y, b.Z, 1);
                }
                // 1ª linha a 300 mm do beiral, medidos ao longo da água
                var l1 = gs.Where(g => Math.Abs(g.P1.Y - 300 * c) < 1).ToList();
                Assert.Equal(2, l1.Count);
                var xs = l1.SelectMany(g => new[] { g.P1.X, g.P2.X }).OrderBy(v => v).ToArray();
                Assert.Equal(new[] { -200.0, 4995, 5005, 10000 }, xs.Select(v => Math.Round(v, 1)).ToArray());   // balanço, folga de 10 no apoio do meio
                // última linha a 300 mm da ponta de cima
                Assert.Equal(2, gs.Count(g => Math.Abs(g.P1.Y - (w.Length - 300) * c) < 1));
            }
        }

        [Fact]
        public void Tercas_no_prumo_abrindo_para_o_beiral_e_contadas_da_cumeeira()
        {
            var db = Agua(2, out var ids);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var w = PurlinMacro.Read(ids.Select(i => MemberGeo.Read(tr, i)).Reverse());
                var p = PurlinDef.Defaults(w.Length, w.SpansText, w.SlopePct);
                p["perfil"] = Ue(); p["esp"] = "0; 1000"; p["origem"] = PurlinDef.Origens[1]; p["abertura"] = PurlinDef.Aberturas[1]; p["alma"] = PurlinDef.Almas[1];
                var novas = PurlinMacro.Build(db, tr, w, p, null);
                Assert.Equal(2, novas.Count);
                var gs = novas.Select(i => MemberGeo.Read(tr, i)).OrderByDescending(g => g.P1.Z).ToList();
                Assert.Equal(6600, gs[0].At(0, gs[0].YBottom, 0).Z, 1);      // a primeira fica na ponta de cima
                foreach (var g in gs) { Assert.True(g.Y.Z > 0.9999, "alma no prumo"); Assert.True(g.X.Y < -0.99, "abas viradas para o beiral"); }
                tr.Commit();
            }
        }

        [Fact]
        public void Tercas_apoio_mais_curto_fica_de_fora_e_o_programa_avisa()
        {
            Apoio.Catalogo();
            var db = new Database(); var ids = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ids.Add(Peca(db, tr, MemberKind.Viga, "W250x25,3", new Point3d(0, 0, 3000), new Point3d(0, 6000, 3000)));
                ids.Add(Peca(db, tr, MemberKind.Viga, "W250x25,3", new Point3d(4000, 0, 3000), new Point3d(4000, 6000, 3000)));
                ids.Add(Peca(db, tr, MemberKind.Viga, "W250x25,3", new Point3d(8000, 0, 3000), new Point3d(8000, 3000, 3000)));
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var w = PurlinMacro.Read(ids.Select(i => MemberGeo.Read(tr, i)));
                Assert.Equal(3000, w.Length, 0);
                var p = PurlinDef.Defaults(w.Length, w.SpansText, 0);
                p["perfil"] = Ue(); p["esp"] = "500; 2000; 2500";            // a 3ª linha (5000) só cabe nos dois apoios longos
                var msgs = new List<CheckItem>();
                var novas = PurlinMacro.Build(db, tr, w, p, msgs);
                Assert.Equal(5, novas.Count);
                Assert.Contains(msgs, c => c.Level == CheckLevel.Atencao && c.Text.StartsWith("1 terça(s) não lançada"));
                tr.Commit();
            }
        }

        [Fact]
        public void Tercas_com_suporte_em_cada_apoio()
        {
            var db = Agua(3, out var ids);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var w = PurlinMacro.Read(ids.Select(i => MemberGeo.Read(tr, i)));
                var p = PurlinDef.Defaults(w.Length, w.SpansText, w.SlopePct);
                p["perfil"] = Ue(); p["esp"] = "300; 1*; 300"; p.Set("suportes", true);
                var msgs = new List<CheckItem>();
                PurlinMacro.Build(db, tr, w, p, msgs);
                Assert.DoesNotContain(msgs, c => c.Text.StartsWith("Suporte de terça não criado"));
                tr.Commit();
            }
            var sup = Pecas(db, d => d.ConnType == ConnectionDefs.PurlinCleat && d.Params.Length > 3);
            Assert.Equal(6, sup.Count);                                      // 2 linhas × 3 apoios
        }

        // ------------------------------------------------------------------ talas de mesa

        static Database PilarViga(Vector3d dir, out ObjectId col, out ObjectId viga)
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                col = Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(0, 0, 0), new Point3d(0, 0, 5000), Justify.Centro);
                viga = Peca(db, tr, MemberKind.Viga, "W310x38,7", Point3d.Origin + Vector3d.ZAxis * 3000, Point3d.Origin + dir * 5000 + Vector3d.ZAxis * 3000);
                tr.Commit();
            }
            return db;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Talas_de_mesa_encostam_no_pilar_e_nas_mesas_da_viga(bool pelaMesa)
        {
            Apoio.Catalogo();
            // descobre para onde olha a mesa do pilar e chega com a viga por ela (ou pela alma)
            Vector3d dir; { var d0 = new Database(); using (var tr = d0.TransactionManager.StartTransaction()) { var c0 = MemberGeo.Read(tr, Peca(d0, tr, MemberKind.Pilar, "W250x73", Point3d.Origin, new Point3d(0, 0, 5000), Justify.Centro)); dir = pelaMesa ? c0.Y : c0.X; } }
            var db = PilarViga(dir, out var ic, out var iv);
            string id = Connections.NewId(); ConnParams p; List<CheckItem> r; MemberGeo col, v;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                v = MemberGeo.Read(tr, iv); col = MemberGeo.Read(tr, ic);
                p = ConnectionDefs.DefaultsFlangePlates(v.Profile);
                r = Connections.FlangePlates(db, tr, v, 1, col, p, id);
                tr.Commit();
            }
            Assert.DoesNotContain(r, c => c.Level == CheckLevel.Erro);
            Assert.Contains(r, c => c.Level == CheckLevel.Atencao && c.Text.Contains("não é calculada"));
            double meia = pelaMesa ? col.D / 2 : col.Profile.Tw / 2, folga = p.Num("folga");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                v = MemberGeo.Read(tr, iv);
                Assert.Equal(meia + folga, (v.P1 - Point3d.Origin).DotProduct(dir), 1);
            }
            var l = Pecas(db, d => d.ConnId == id);
            int ax = Math.Abs(dir.X) > 0.5 ? 0 : 1;                          // eixo do mundo ao longo da viga
            double sg = ax == 0 ? dir.X : dir.Y;
            double Perto(Caixa c) => sg > 0 ? c.Lo[ax] : -c.Hi[ax];          // lado da chapa voltado para o pilar
            var sup = Assert.Single(l.Where(c => c.D.Spec.StartsWith("Tala de mesa superior")));
            var inf = Assert.Single(l.Where(c => c.D.Spec.StartsWith("Tala de mesa inferior")));
            double tm = p.Num("tm"), topo = 3000 + v.YTop, baixo = 3000 + v.YBottom, lm = ConnectionDefs.TabLen(folga, p.Int("nm"), p.Num("sm"), p.Num("e"));
            Assert.Equal(topo, sup.Lo[2], 1); Assert.Equal(topo + tm, sup.Hi[2], 1);
            Assert.Equal(baixo, inf.Hi[2], 1); Assert.Equal(baixo - tm, inf.Lo[2], 1);
            foreach (var t in new[] { sup, inf }) { Assert.Equal(meia, Perto(t), 1); Assert.Equal(lm, ax == 0 ? t.Dx : t.Dy, 1); }
            Assert.Equal(p.Num("wsup"), ax == 0 ? sup.Dy : sup.Dx, 1); Assert.Equal(p.Num("winf"), ax == 0 ? inf.Dy : inf.Dx, 1);
            var alma = Assert.Single(l.Where(c => c.D.Spec.StartsWith("Chapa de alma")));
            Assert.Equal(meia, Perto(alma), 1);
            Assert.Equal(p.Num("ta"), ax == 0 ? alma.Dy : alma.Dx, 1);
            Assert.Equal(2 * 2 * p.Int("nm") + p.Int("nl") * p.Int("nc"), l.Count(c => c.D.Kind == PartKind.Parafuso));
            var enr = l.Where(c => c.D.Spec.StartsWith("Enrijecedor")).ToList();
            if (pelaMesa)
            {
                Assert.Equal(4, enr.Count);
                Assert.All(enr, c => { Assert.Equal(p.Num("te"), c.Dz, 1); Assert.True(c.Lo[ax] >= -col.D / 2 - 0.5 && c.Hi[ax] <= col.D / 2 + 0.5, "enrijecedor dentro do pilar"); });
                double tf = v.Profile.Tf;
                Assert.Equal(2, enr.Count(c => Math.Abs((c.Lo[2] + c.Hi[2]) / 2 - (topo - tf / 2)) < 1));
                Assert.Equal(2, enr.Count(c => Math.Abs((c.Lo[2] + c.Hi[2]) / 2 - (baixo + tf / 2)) < 1));
            }
            else { Assert.Empty(enr); Assert.Contains(r, c => c.Text.StartsWith("Enrijecedores não criados")); }
        }

        [Fact]
        public void Talas_de_mesa_recusam_viga_inclinada_e_refazem_na_edicao()
        {
            Apoio.Catalogo();
            var db = new Database(); ObjectId ic, iv;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ic = Peca(db, tr, MemberKind.Pilar, "W250x73", Point3d.Origin, new Point3d(0, 0, 5000), Justify.Centro);
                var c0 = MemberGeo.Read(tr, ic);
                iv = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), Point3d.Origin + c0.Y * 5000 + Vector3d.ZAxis * 4500);
                var r = Connections.FlangePlates(db, tr, MemberGeo.Read(tr, iv), 1, c0, ConnectionDefs.DefaultsFlangePlates(Catalog.Find("W310x38,7")), "x1");
                Assert.Contains(r, c => c.Level == CheckLevel.Erro && c.Text.Contains("inclinada"));
                tr.Commit();
            }
            Assert.Empty(Pecas(db, d => d.ConnId == "x1"));
            var db2 = PilarViga(Vector3d.XAxis, out var c2, out var v2);
            using (var tr = db2.TransactionManager.StartTransaction())
            {
                var p = ConnectionDefs.DefaultsFlangePlates(Catalog.Find("W310x38,7"));
                Connections.FlangePlates(db2, tr, MemberGeo.Read(tr, v2), 1, MemberGeo.Read(tr, c2), p, "a");
                double x1 = MemberGeo.Read(tr, v2).P1.X;
                var q = p.Clone(); q.Set("nm", 4); q.Set("alma", false);
                Assert.NotNull(Connections.RebuildNew(db2, tr, ConnectionDefs.FlangePlates, "a", MemberGeo.Read(tr, v2), MemberGeo.Read(tr, c2), q, "b"));
                Assert.Equal(x1, MemberGeo.Read(tr, v2).P1.X, 1);
                tr.Commit();
            }
            Assert.Empty(Pecas(db2, d => d.ConnId == "a"));
            var l = Pecas(db2, d => d.ConnId == "b");
            Assert.Equal(16, l.Count(c => c.D.Kind == PartKind.Parafuso)); Assert.DoesNotContain(l, c => c.D.Spec.StartsWith("Chapa de alma"));
        }

        // ------------------------------------------------------------------ contravento em X

        [Fact]
        public void Contravento_X_de_cantoneira_corta_uma_diagonal_e_poe_chapa_central_e_gussets()
        {
            Apoio.Catalogo();
            string cant = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 63 && p.T >= 4.7).Name;
            var db = new Database(); Connections.XBraceResult res; ConnParams pc;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(0, 0, 0), new Point3d(0, 0, 4500), Justify.Centro);
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(6000, 0, 0), new Point3d(6000, 0, 4500), Justify.Centro);
                var prof = Catalog.Find(cant);
                pc = ConnectionDefs.DefaultsXPlate(prof);
                var pts = new[] { new Point3d(0, 0, 300), new Point3d(6000, 0, 300), new Point3d(6000, 0, 4200), new Point3d(0, 0, 4200) };
                res = Connections.XBrace(db, tr, cant, "ASTM A36", pts, pc, ConnectionDefs.DefaultsGusset(prof));
                tr.Commit();
            }
            Assert.DoesNotContain(res.Checks, c => c.Level == CheckLevel.Erro);
            Assert.False(res.HalfB.IsNull);
            Assert.Equal(4, res.Gussets);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var w = MemberGeo.Read(tr, res.Whole); var a = MemberGeo.Read(tr, res.HalfA); var b = MemberGeo.Read(tr, res.HalfB);
                var C = new Point3d(3000, 0, 2250);
                // a inteira passa pelo cruzamento; as metades param antes dele, do mesmo tanto, sem encostar na inteira
                Assert.True(Math.Abs((C - w.P1).DotProduct(w.Z)) > 1000 && (C - w.P1).CrossProduct(w.Z).Length < 1);
                double da = Math.Min(a.P1.DistanceTo(C), a.P2.DistanceTo(C)), dbb = Math.Min(b.P1.DistanceTo(C), b.P2.DistanceTo(C));
                Assert.Equal(da, dbb, 0); Assert.True(da > w.D / 2 + pc.Num("folga") - 1, "folga entre as diagonais");
                // as três barras ficam com a aba do mesmo lado do plano (para a chapa encostar nas três)
                Assert.True(a.X.DotProduct(w.X) > 0.99 && b.X.DotProduct(w.X) > 0.99);
                // todas recuaram dos eixos dos pilares (gusset)
                foreach (var g in new[] { w, a, b }) foreach (var pt in new[] { g.P1, g.P2 }) Assert.True(pt.X > 20 && pt.X < 5980, "ponta dentro do painel: " + pt.X);
                var ch = Assert.Single(Pecas(db, d => d.ConnType == ConnectionDefs.XPlate && d.Kind == PartKind.Chapa));
                // chapa no plano XZ, encostada por fora da aba: y de (−bf/2 − t) a −bf/2 (ou o espelho)
                Assert.Equal(pc.Num("t"), ch.Dy, 1);
                double yAba = -w.X.Y * w.Bf / 2;                              // face de fora da aba em pé (x local = −bf/2)
                Assert.True(Math.Abs(ch.Lo[1] - yAba) < 0.6 || Math.Abs(ch.Hi[1] - yAba) < 0.6, "chapa encostada na aba");
                Assert.True(ch.Lo[0] < 3000 && ch.Hi[0] > 3000 && ch.Lo[2] < 2250 && ch.Hi[2] > 2250);
                Assert.Equal(2 + 2 * pc.Int("n"), Pecas(db, d => d.ConnType == ConnectionDefs.XPlate && d.Kind == PartKind.Parafuso).Count);
                Assert.Equal(4, Pecas(db, d => d.ConnType == ConnectionDefs.Gusset && d.Kind == PartKind.Chapa).Count);
                // gussets das pontas no mesmo plano da chapa central, encostadas na aba
                foreach (var g in Pecas(db, d => d.ConnType == ConnectionDefs.Gusset && d.Kind == PartKind.Chapa))
                    Assert.True(Math.Abs(g.Lo[1] - yAba) < 0.6 || Math.Abs(g.Hi[1] - yAba) < 0.6, $"gusset fora da aba: y {g.Lo[1]:0.0}..{g.Hi[1]:0.0}, aba {yAba:0.0}");
                Assert.All(Pecas(db, d => d.ConnType == ConnectionDefs.Gusset && d.Kind == PartKind.Chapa), g => Assert.True(Math.Sign(g.Lo[1] + g.Hi[1] - 2 * yAba) == Math.Sign(ch.Lo[1] + ch.Hi[1] - 2 * yAba)));
            }
        }

        [Fact]
        public void Contravento_X_propoe_cantoneira_que_comporta_o_parafuso_e_conta_as_gussets_criadas()
        {
            Apoio.Catalogo();
            var prof = ConnectionDefs.XBraceProfile();
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.XPlate).Check(ConnectionDefs.DefaultsXPlate(prof)), c => c.Level == CheckLevel.Erro);
            // cantoneira pequena demais: dá erro de borda, mas as 4 gussets são criadas e a mensagem tem de dizer 4
            var fina = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D < 15);
            var db = new Database(); Connections.XBraceResult res;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(0, 0, 0), new Point3d(0, 0, 4500), Justify.Centro);
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(6000, 0, 0), new Point3d(6000, 0, 4500), Justify.Centro);
                var pts = new[] { new Point3d(0, 0, 300), new Point3d(6000, 0, 300), new Point3d(6000, 0, 4200), new Point3d(0, 0, 4200) };
                res = Connections.XBrace(db, tr, fina.Name, "ASTM A36", pts, ConnectionDefs.DefaultsXPlate(fina), ConnectionDefs.DefaultsGusset(fina));
                tr.Commit();
            }
            Assert.Contains(res.Checks, c => c.Level == CheckLevel.Erro);
            Assert.Equal(Pecas(db, d => d.ConnType == ConnectionDefs.Gusset && d.Kind == PartKind.Chapa).Count, res.Gussets);
            Assert.Equal(4, res.Gussets);
        }

        [Fact]
        public void Chapa_central_do_X_e_refeita_ao_editar_com_as_tres_barras()
        {
            Apoio.Catalogo();
            string cant = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 63 && p.T >= 4.7).Name;
            var db = new Database(); var prof = Catalog.Find(cant);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pc = ConnectionDefs.DefaultsXPlate(prof);
                var pts = new[] { new Point3d(0, 0, 300), new Point3d(6000, 0, 300), new Point3d(6000, 0, 4200), new Point3d(0, 0, 4200) };
                var res = Connections.XBrace(db, tr, cant, "ASTM A36", pts, pc, null);
                var antiga = Assert.Single(Pecas(db, d => d.ConnType == ConnectionDefs.XPlate && d.Kind == PartKind.Chapa));
                var p2 = pc.Clone(); p2.Set("n", pc.Int("n") + 1);
                var checks = Connections.RebuildNew(db, tr, ConnectionDefs.XPlate, antiga.D.ConnId, MemberGeo.Read(tr, res.Whole), MemberGeo.Read(tr, res.HalfA), p2, "nova", MemberGeo.Read(tr, res.HalfB));
                Assert.NotNull(checks); Assert.DoesNotContain(checks, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            var chapas = Pecas(db, d => d.ConnType == ConnectionDefs.XPlate && d.Kind == PartKind.Chapa);
            Assert.Equal("nova", Assert.Single(chapas).D.ConnId);
            Assert.Equal(2 + 2 * (ConnectionDefs.DefaultsXPlate(prof).Int("n") + 1), Pecas(db, d => d.ConnType == ConnectionDefs.XPlate && d.Kind == PartKind.Parafuso).Count);
        }

        [Fact]
        public void Contravento_X_recusa_cantos_fora_de_ordem_ou_fora_do_plano()
        {
            Apoio.Catalogo();
            string cant = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 63).Name;
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pc = ConnectionDefs.DefaultsXPlate(Catalog.Find(cant));
                var r1 = Connections.XBrace(db, tr, cant, "", new[] { new Point3d(0, 0, 0), new Point3d(6000, 0, 0), new Point3d(6000, 400, 4000), new Point3d(0, -400, 4000) }, pc, null);
                Assert.Contains(r1.Checks, c => c.Level == CheckLevel.Erro && c.Text.Contains("mesmo plano"));
                tr.Commit();
            }
            Assert.Empty(ModelReader.Snapshot(db).Parts);
        }

        [Fact]
        public void Ligacoes_23_tem_definicao_croqui_e_valores_sem_erro()
        {
            Apoio.Catalogo();
            var pf = ConnectionDefs.DefaultsFlangePlates(Catalog.Find("W310x38,7"));
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.FlangePlates).Check(pf), c => c.Level == CheckLevel.Erro);
            var px = ConnectionDefs.DefaultsXPlate(Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L && p.D >= 63));
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.XPlate).Check(px), c => c.Level != CheckLevel.Ok);
            foreach (var t in new[] { ConnectionDefs.FlangePlates, ConnectionDefs.XPlate })
            { Assert.False(string.IsNullOrEmpty(ConnectionDefs.TitleOf(t))); Assert.True(ConnSketch.For(t, "").Count > 5, "sem croqui: " + t); }
            Assert.Contains(ConnSketch.Families, f => f[3] == "HN_LIGTALASMESA");
            Assert.Contains(ConnSketch.Families, f => f[3] == "HN_CONTRAVENTOX");
        }
    }
}
