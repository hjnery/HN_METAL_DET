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
    /// <summary>Ligações da 2.11: consolo em toco, viga em concreto, flange, tubo de ponta amassada e travejamento.</summary>
    public class Ligacoes211Tests
    {
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, Point3d a, Point3d b, Justify? j = null) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = k == MemberKind.Pilar ? Roles.Pilar : Roles.Viga, Material = "ASTM A572 Gr.50", Justify = j ?? (k == MemberKind.Pilar ? Justify.Centro : Justify.Topo) }, a, b);

        static string Perfil(ShapeKind s, double dMin) { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == s && p.D >= dMin).Name; }

        class Caixa { public PartData D; public double[] Lo, Hi; public double Dx => Hi[0] - Lo[0]; public double Dy => Hi[1] - Lo[1]; public double Dz => Hi[2] - Lo[2]; }

        static List<Caixa> Pecas(Database db, string connId)
        {
            var snap = ModelReader.Snapshot(db);
            var l = new List<Caixa>();
            foreach (var p in snap.Parts.Where(q => q.Data.ConnId == connId))
            {
                Assert.True(Draw2D.PartBox(p, out V3 lo, out V3 hi), "peça sem forma gravada: " + p.Data.Spec);
                l.Add(new Caixa { D = p.Data, Lo = new[] { lo.X, lo.Y, lo.Z }, Hi = new[] { hi.X, hi.Y, hi.Z } });
            }
            return l;
        }
        static List<Caixa> Chapas(List<Caixa> l, string nome) => l.Where(c => c.D.Kind == PartKind.Chapa && c.D.Spec.StartsWith(nome)).ToList();
        static int Conta(List<Caixa> l, PartKind k) => l.Count(c => c.D.Kind == k);
        static void SemErro(List<CheckItem> r) => Assert.True(!r.Any(c => c.Level == CheckLevel.Erro), string.Join(" | ", r.Where(c => c.Level == CheckLevel.Erro).Select(c => c.Text)));

        static Database PilarViga(out ObjectId col, out ObjectId viga)
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                col = Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                viga = Peca(db, tr, MemberKind.Viga, "W250x25,3", new Point3d(0, 0, 3000), new Point3d(5000, 0, 3000));
                tr.Commit();
            }
            return db;
        }

        // ---------------------------------------------------------------- consolo em toco

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Consolo_em_toco_fica_sob_a_viga_encostado_no_pilar(bool enrPilar)
        {
            var db = PilarViga(out var ic, out var iv);
            string id = Connections.NewId(); ConnParams p; MemberGeo col; Profile toco; List<CheckItem> r;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv); col = MemberGeo.Read(tr, ic);
                p = ConnectionDefs.DefaultsStubBracket(v.Profile); p.Set("enrPilar", enrPilar);
                toco = Catalog.Find(p["perfilToco"]);
                r = Connections.StubBracket(db, tr, v, 1, col, p, id);
                Assert.True(!r.Any(c => c.Text.Contains("Consolo não criado")), string.Join(" | ", r.Select(c => c.Text))); SemErro(r);
                tr.Commit();
            }
            var l = Pecas(db, id);
            var t = Assert.Single(Chapas(l, "Toco de consolo"));
            Assert.Equal(2, Chapas(l, "Enrijecedor do toco").Count);
            Assert.Equal(2, Conta(l, PartKind.Parafuso));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv);
                bool alma = Math.Abs(col.X.X) > 0.7;                                  // a viga chega por X
                double meia = alma ? col.Profile.Tw / 2 : col.D / 2;
                Assert.Equal(meia + p.Num("folga"), v.P1.X, 1);                        // viga recuada até a folga
                double baixo = 3000 + v.YBottom;
                Assert.Equal(baixo, t.Hi[2], 1); Assert.Equal(baixo - toco.D, t.Lo[2], 1);
                Assert.Equal(meia, t.Lo[0], 1); Assert.Equal(meia + p.Num("L"), t.Hi[0], 1);
                Assert.Equal(toco.Bf, t.Dy, 1);
                Assert.Equal(toco.KgM * p.Num("L") / 1000, t.D.WeightKg, 3);
                // enrijecedores do toco: entre as mesas, depois do último parafuso
                foreach (var e in Chapas(l, "Enrijecedor do toco"))
                {
                    Assert.True(e.Lo[2] > t.Lo[2] + toco.Tf - 1 && e.Hi[2] < t.Hi[2] - toco.Tf + 1);
                    Assert.True(e.Lo[0] > meia + p.Num("xp") && e.Hi[0] <= t.Hi[0] + 0.5);
                }
                var ep = Chapas(l, "Enrijecedor do pilar");
                if (!enrPilar) Assert.Empty(ep);
                else if (alma) { Assert.Empty(ep); Assert.Contains(r, c => c.Text.StartsWith("Enrijecedores no pilar não criados")); }
                else
                {
                    Assert.Equal(4, ep.Count);                                         // dois pares, nas duas mesas do toco
                    foreach (var e in ep) { Assert.True(e.Lo[0] > -col.D / 2 - 1 && e.Hi[0] < col.D / 2 + 1); Assert.True(e.Hi[2] <= baixo + 1 && e.Lo[2] >= baixo - toco.D - 1); }
                }
            }
        }

        [Fact]
        public void Consolo_em_toco_pode_ser_editado()
        {
            var db = PilarViga(out var ic, out var iv);
            string id = Connections.NewId(), id2 = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv); var col = MemberGeo.Read(tr, ic);
                var p = ConnectionDefs.DefaultsStubBracket(v.Profile);
                Connections.StubBracket(db, tr, v, 1, col, p, id);
                double x1 = MemberGeo.Read(tr, iv).P1.X;
                p.Set("L", 320); p["np"] = "4";
                var r = Connections.RebuildNew(db, tr, ConnectionDefs.StubBracket, id, MemberGeo.Read(tr, iv), col, p, id2);
                Assert.NotNull(r);
                Assert.Equal(x1, MemberGeo.Read(tr, iv).P1.X, 2);                      // não recua de novo
                tr.Commit();
            }
            Assert.Empty(Pecas(db, id));
            var l = Pecas(db, id2);
            Assert.Equal(320, Assert.Single(Chapas(l, "Toco de consolo")).Dx, 1);
            Assert.Equal(4, Conta(l, PartKind.Parafuso));
        }

        // ---------------------------------------------------------------- viga apoiada em concreto

        [Theory]
        [InlineData("2", 2)]
        [InlineData("4", 4)]
        public void Viga_em_concreto_cria_chapa_graute_e_chumbadores(string n, int chumb)
        {
            Apoio.Catalogo();
            var db = new Database(); ObjectId iv;
            using (var tr = db.TransactionManager.StartTransaction())
            { iv = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000)); tr.Commit(); }
            string id = Connections.NewId(); ConnParams p; MemberGeo v;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                v = MemberGeo.Read(tr, iv);
                p = ConnectionDefs.DefaultsBeamOnConcrete(v.Profile); p["n"] = n; p.Set("enr", true); p.Set("bloco", true);
                SemErro(Connections.BeamOnConcrete(db, tr, v, 1, p, id));
                tr.Commit();
            }
            var l = Pecas(db, id);
            var ch = Assert.Single(Chapas(l, "Chapa de apoio"));
            double baixo = 3000 + v.YBottom, t = p.Num("t");
            Assert.Equal(baixo, ch.Hi[2], 1); Assert.Equal(baixo - t, ch.Lo[2], 1);
            Assert.Equal(-p.Num("recuo"), ch.Lo[0], 1); Assert.Equal(p.Num("Lc") - p.Num("recuo"), ch.Hi[0], 1);
            Assert.Equal(p.Num("w"), ch.Dy, 1);
            Assert.Equal(chumb, Conta(l, PartKind.Chumbador));
            var g = Assert.Single(l.Where(c => c.D.Kind == PartKind.Graute));
            Assert.Equal(baixo - t, g.Hi[2], 1); Assert.Equal(baixo - t - p.Num("graute"), g.Lo[2], 1);
            var b = Assert.Single(l.Where(c => c.D.Kind == PartKind.Bloco));
            Assert.Equal(g.Lo[2], b.Hi[2], 1);
            Assert.Equal(2, Chapas(l, "Enrijecedor de apoio").Count);
            // chumbadores: passam da mesa de baixo e entram no concreto
            foreach (var c in l.Where(c => c.D.Kind == PartKind.Chumbador))
            { Assert.True(c.Hi[2] > baixo + v.Profile.Tf); Assert.True(c.Lo[2] < g.Lo[2] - 100); double gy = p.Num("gab") / 2; Assert.True((c.Lo[1] <= gy && c.Hi[1] >= gy) || (c.Lo[1] <= -gy && c.Hi[1] >= -gy), "chumbador fora do gabarito"); }
        }

        [Fact]
        public void Viga_em_concreto_cobra_os_minimos_da_placa_de_base()
        {
            Apoio.Catalogo();
            var p = ConnectionDefs.DefaultsBeamOnConcrete(Catalog.Find("W310x38,7"));
            var a = Catalog.FindAnchor(p["chumb"]);
            SemErro(ConnectionDefs.Get(ConnectionDefs.BeamOnConcrete).Check(p));
            p.Set("comp", 150);
            Assert.Contains(ConnectionDefs.Get(ConnectionDefs.BeamOnConcrete).Check(p), c => c.Level == CheckLevel.Erro && c.Text.StartsWith("Embutimento"));
            p.Set("comp", 400); p.Set("bordaConc", 6 * a.D - 5);
            Assert.Contains(ConnectionDefs.Get(ConnectionDefs.BeamOnConcrete).Check(p), c => c.Level == CheckLevel.Atencao && c.Text.Contains("borda do concreto"));
        }

        // ---------------------------------------------------------------- flange

        static Database Tubo(ShapeKind s, out ObjectId id)
        {
            string perfil = Perfil(s, 100);
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                id = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = perfil, Role = Roles.Viga, Material = "ASTM A36", Justify = Justify.Centro }, new Point3d(0, 0, 1000), new Point3d(2000, 0, 1000));
                tr.Commit();
            }
            return db;
        }

        [Theory]
        [InlineData(ShapeKind.TC, false)]
        [InlineData(ShapeKind.TC, true)]
        [InlineData(ShapeKind.TR, true)]
        [InlineData(ShapeKind.I, false)]
        public void Flange_fica_na_ponta_e_a_peca_recua_a_espessura(ShapeKind forma, bool par)
        {
            var db = Tubo(forma, out var it);
            string id = Connections.NewId(); ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = MemberGeo.Read(tr, it);
                p = ConnectionDefs.DefaultsFlange(g.Profile); p.Set("par", par);
                SemErro(Connections.Flange(db, tr, g, 2, p, id));
                Assert.Equal(2000 - p.Num("t"), MemberGeo.Read(tr, it).P2.X, 1);
                tr.Commit();
            }
            var l = Pecas(db, id); double t = p.Num("t");
            var f = Assert.Single(Chapas(l, "Flange"));
            Assert.Equal(2000 - t, f.Lo[0], 1); Assert.Equal(2000, f.Hi[0], 1);
            bool red = p["forma"].StartsWith("Red");
            Assert.Equal(red ? p.Num("de") : p.Num("by"), f.Dz, 2);
            Assert.Equal(par ? p.Int("n") : 0, Conta(l, PartKind.Parafuso));
            if (par) { var c = Assert.Single(Chapas(l, "Contraflange")); Assert.Equal(2000, c.Lo[0], 1); Assert.Equal(2000 + t, c.Hi[0], 1); }
            else Assert.Empty(Chapas(l, "Contraflange"));
            if (red) Assert.Equal((Math.PI * p.Num("de") * p.Num("de") / 4 - p.Int("n") * Math.PI * Math.Pow(Catalog.FindBolt(p["paraf"]).Hole, 2) / 4) * t * 7.85e-6, f.D.WeightKg, 2);
        }

        [Fact]
        public void Flange_vazado_deixa_o_tubo_passar_e_a_edicao_ajusta_a_ponta()
        {
            var db = Tubo(ShapeKind.TC, out var it);
            string id = Connections.NewId(), id2 = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g = MemberGeo.Read(tr, it);
                var p = ConnectionDefs.DefaultsFlange(g.Profile); p["abertura"] = ConnectionDefs.FlangeOpenings[1];
                SemErro(Connections.Flange(db, tr, g, 2, p, id));
                Assert.Equal(2000, MemberGeo.Read(tr, it).P2.X, 1);                     // tubo atravessa o flange
                var f = Assert.Single(Chapas(Pecas(db, id), "Flange"));
                Assert.Equal(2000 - p.Num("t"), f.Lo[0], 1); Assert.Equal(2000, f.Hi[0], 1);
                Assert.Contains("abertura", f.D.Spec);
                // editar para cego: a ponta recua; e a face de fora continua em 2000
                p["abertura"] = ConnectionDefs.FlangeOpenings[0];
                Assert.NotNull(Connections.RebuildNew(db, tr, ConnectionDefs.Flange, id, MemberGeo.Read(tr, it), null, p, id2));
                Assert.Equal(2000 - p.Num("t"), MemberGeo.Read(tr, it).P2.X, 1);
                var f2 = Assert.Single(Chapas(Pecas(db, id2), "Flange"));
                Assert.Equal(2000, f2.Hi[0], 1);
                tr.Commit();
            }
        }

        // ---------------------------------------------------------------- tubo de ponta amassada

        [Fact]
        public void Tubo_de_ponta_amassada_nao_cria_chapa_de_ponta()
        {
            Apoio.Catalogo();
            string tubo = Perfil(ShapeKind.TC, 80);
            var db = new Database(); ObjectId ic, it;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ic = Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                it = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = tubo, Role = Roles.Viga, Material = "ASTM A36", Justify = Justify.Centro }, new Point3d(2500, 0, 500), new Point3d(600, 0, 2400));
                tr.Commit();
            }
            string id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var t = MemberGeo.Read(tr, it); var col = MemberGeo.Read(tr, ic);
                var p = ConnectionDefs.DefaultsTubePlate(t.Profile); p["var"] = ConnectionDefs.TubeFlat; p.Set("nl", 1); p.Set("nc", 2);
                p.Set("wp", Math.Floor(Math.PI * t.D / 2 / 5) * 5);
                var r = Connections.TubePlate(db, tr, t, 2, col, p, id);
                Assert.DoesNotContain(r, c => c.Text.Contains("não criado")); SemErro(r);
                Assert.Contains(r, c => c.Level == CheckLevel.Atencao && c.Text.Contains("NÃO inclui a ponta amassada"));
                tr.Commit();
                var l = Pecas(db, id);
                Assert.Equal(2, Conta(l, PartKind.Chapa));                             // ponta amassada (operação no tubo) + gusset
                var am = Assert.Single(Chapas(l, "Ponta amassada"));
                Assert.Empty(Chapas(l, "Tampa")); Assert.Empty(Chapas(l, "Chapa de ponta"));
                Assert.Single(Chapas(l, "Gusset"));
                Assert.Equal(2, Conta(l, PartKind.Parafuso));
                Assert.Equal(t.Profile.KgM * ConnectionDefs.TubePlateOut(p) / 1000, am.D.WeightKg, 3);
                Assert.Equal(2 * t.Profile.T, am.D.Thickness, 2);
            }
        }

        [Fact]
        public void Ponta_amassada_so_em_tubo_redondo()
        {
            Apoio.Catalogo();
            var p = ConnectionDefs.DefaultsTubePlate(Catalog.Find(Perfil(ShapeKind.TR, 80))); p["var"] = ConnectionDefs.TubeFlat;
            Assert.Contains(ConnectionDefs.Get(ConnectionDefs.TubePlate).Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("só para tubo redondo"));
        }

        // ---------------------------------------------------------------- travejamento

        static Database DoisU(double afast, out ObjectId a, out ObjectId b, double compB = 3000)
        {
            string u = Perfil(ShapeKind.U, 150);
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = Peca(db, tr, MemberKind.Pilar, u, new Point3d(0, 0, 0), new Point3d(0, 0, 3000));
                b = Peca(db, tr, MemberKind.Pilar, u, new Point3d(afast, 0, 0), new Point3d(afast, 0, compB));
                tr.Commit();
            }
            return db;
        }

        [Theory]
        [InlineData(0, 0)]        // passo automático: regra das presilhas da treliça
        [InlineData(0, 500)]      // passo digitado
        [InlineData(1, 0)]        // treliçado simples
        [InlineData(2, 0)]        // treliçado em X
        public void Travejamento_cria_chapas_nas_duas_faces(int var, double passo)
        {
            var db = DoisU(400, out var ia, out var ib);
            string id = Connections.NewId(); ConnParams p; MemberGeo a;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsBatten(a.Profile); p["var"] = ConnectionDefs.BattenVars[var]; p.Set("passo", passo);
                SemErro(Connections.Batten(db, tr, a, b, p, id));
                tr.Commit();
            }
            var l = Pecas(db, id);
            var pontas = Chapas(l, "Chapa de extremidade");
            Assert.Equal(4, pontas.Count);                                             // 2 pontas × 2 faces
            Assert.All(pontas, c => { Assert.Equal(p.Num("_wchapa"), c.Dx, 1); Assert.Equal(p.Num("h"), c.Dz, 1); Assert.Equal(p.Num("t"), c.Dy, 1); });
            Assert.Equal(0, pontas.Min(c => c.Lo[2]), 1); Assert.Equal(3000, pontas.Max(c => c.Hi[2]), 1);
            // as chapas ficam por fora das duas faces do par
            double meia = Math.Max(Math.Abs(pontas[0].Lo[1]), Math.Abs(pontas[0].Hi[1]));
            Assert.All(pontas, c => Assert.Equal(meia, Math.Max(Math.Abs(c.Lo[1]), Math.Abs(c.Hi[1])), 1));
            Assert.Equal(2, pontas.Count(c => c.Lo[1] > -0.5)); Assert.Equal(2, pontas.Count(c => c.Hi[1] < 0.5));
            if (var == 0)
            {
                int ni = p.Int("_n");
                double livre = 3000 - p.Num("h");
                Assert.Equal(passo > 0 ? (int)Math.Ceiling(livre / passo) - 1 : TieRule.Count(a.Profile, livre), ni);
                Assert.True(ni >= 1);
                Assert.Equal(2 * ni, Chapas(l, "Presilha").Count);
                if (passo > 0) Assert.True(p.Num("_passo") <= passo + 0.01);
                Assert.Empty(Chapas(l, "Diagonal"));
            }
            else
            {
                int np = p.Int("_n");
                Assert.True(np >= 2);
                Assert.InRange(p.Num("_ang"), 44, 61);
                Assert.Equal(2 * np * (var == 2 ? 2 : 1), Chapas(l, "Diagonal").Count);
                Assert.Empty(Chapas(l, "Presilha"));
                Assert.All(Chapas(l, "Diagonal"), c => Assert.True(c.Lo[2] > p.Num("h") - 40 && c.Hi[2] < 3000 - p.Num("h") + 40));
            }
        }

        [Fact]
        public void Travejamento_em_uma_face_e_com_perfis_de_comprimento_diferente()
        {
            var db = DoisU(400, out var ia, out var ib, 2000);
            string id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                var p = ConnectionDefs.DefaultsBatten(a.Profile); p["faces"] = ConnectionDefs.BattenFaces[1];
                var r = Connections.Batten(db, tr, a, b, p, id);
                SemErro(r); Assert.Contains(r, c => c.Level == CheckLevel.Atencao && c.Text.Contains("comprimentos diferentes"));
                tr.Commit();
            }
            var l = Pecas(db, id);
            var pontas = Chapas(l, "Chapa de extremidade");
            Assert.Equal(2, pontas.Count);
            Assert.Equal(2000, pontas.Max(c => c.Hi[2]), 1);                           // só o trecho comum
        }

        [Fact]
        public void Janela_do_travejamento_abre_sem_erro_com_dois_perfis_paralelos()
        {
            var db = DoisU(400, out var ia, out var ib, 4000);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                var p = ConnectionDefs.DefaultsBatten(a.Profile);
                Connections.BattenHost(a, b, p);
                SemErro(ConnectionDefs.Get(ConnectionDefs.Batten).Check(p));
            }
        }

        [Fact]
        public void Travejamento_recusa_perfis_nao_paralelos_ou_colados()
        {
            Apoio.Catalogo();
            string u = Perfil(ShapeKind.U, 150);
            var db = new Database(); ObjectId ia, ib;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ia = Peca(db, tr, MemberKind.Pilar, u, new Point3d(0, 0, 0), new Point3d(0, 0, 3000));
                ib = Peca(db, tr, MemberKind.Pilar, u, new Point3d(400, 0, 0), new Point3d(900, 0, 3000));
                tr.Commit();
            }
            string id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia);
                var r = Connections.Batten(db, tr, a, MemberGeo.Read(tr, ib), ConnectionDefs.DefaultsBatten(a.Profile), id);
                Assert.Contains(r, c => c.Level == CheckLevel.Erro && c.Text.Contains("paralelos"));
                tr.Commit();
            }
            Assert.Empty(Pecas(db, id));
        }

        // ---------------------------------------------------------------- registro

        [Theory]
        [InlineData(ConnectionDefs.StubBracket)]
        [InlineData(ConnectionDefs.BeamOnConcrete)]
        [InlineData(ConnectionDefs.Flange)]
        [InlineData(ConnectionDefs.Batten)]
        public void Ligacoes_novas_tem_definicao_titulo_e_croqui(string tipo)
        {
            Apoio.Catalogo();
            var d = ConnectionDefs.Get(tipo);
            Assert.NotNull(d); Assert.Equal(tipo, d.Type); Assert.NotEmpty(d.Fields);
            Assert.Equal(d.Title, ConnectionDefs.TitleOf(tipo));
            Assert.NotEmpty(ConnSketch.For(tipo, ""));
        }

        [Fact]
        public void Ponta_amassada_abre_com_uma_linha_de_parafusos()
        {
            Apoio.Catalogo();
            var tubo = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.TC && x.D > 100);
            var p = ConnectionDefs.DefaultsTubePlate(tubo);
            Assert.Equal(2, p.Int("nl"));                                   // chapa no rasgo: como antes
            ConnectionDefs.VariantDefaults(ConnectionDefs.TubePlate, p);
            Assert.Equal(2, p.Int("nl"));
            p["var"] = ConnectionDefs.TubeFlat;
            ConnectionDefs.VariantDefaults(ConnectionDefs.TubePlate, p);
            Assert.Equal(1, p.Int("nl"));
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.TubePlate).Check(p), k => k.Text.Contains("uma linha só"));
        }
    }
}
