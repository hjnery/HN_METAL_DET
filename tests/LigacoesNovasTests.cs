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
    /// <summary>Ligações da 2.2: emendas, consolo, tubo com chapa e inserto — peças criadas, posição e verificações.</summary>
    public class LigacoesNovasTests
    {
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, Point3d a, Point3d b) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = k == MemberKind.Pilar ? Roles.Pilar : Roles.Viga, Material = "ASTM A572 Gr.50", Justify = k == MemberKind.Pilar ? Justify.Centro : Justify.Topo }, a, b);

        static string Perfil(ShapeKind s, double dMin) { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == s && p.D >= dMin).Name; }

        class Caixa { public PartData D; public double[] Lo, Hi; public double Dx => Hi[0] - Lo[0]; public double Dy => Hi[1] - Lo[1]; public double Dz => Hi[2] - Lo[2];
            public bool Tem(Point3d p, double tol = 0.6) => p.X > Lo[0] - tol && p.X < Hi[0] + tol && p.Y > Lo[1] - tol && p.Y < Hi[1] + tol && p.Z > Lo[2] - tol && p.Z < Hi[2] + tol; }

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
        static int Parafusos(List<Caixa> l) => l.Count(c => c.D.Kind == PartKind.Parafuso);
        static void SemErro(List<CheckItem> r) => Assert.DoesNotContain(r, c => c.Level == CheckLevel.Erro);

        /// <summary>Duas peças do mesmo perfil ao longo de X, na cota 3000, com a folga dada entre as pontas (junta em x = 3000 + folga/2).</summary>
        static Database Duas(string perfil, double folga, out ObjectId a, out ObjectId b, double desvioY = 0)
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = Peca(db, tr, MemberKind.Viga, perfil, new Point3d(0, 0, 3000), new Point3d(3000, 0, 3000));
                b = Peca(db, tr, MemberKind.Viga, perfil, new Point3d(3000 + folga, desvioY, 3000), new Point3d(6000, desvioY, 3000));
                tr.Commit();
            }
            return db;
        }

        [Fact]
        public void Emenda_com_talas_em_perfil_I_cria_talas_de_mesa_e_de_alma_no_lugar()
        {
            var db = Duas("W310x38,7", 5, out var ia, out var ib);
            string id = Connections.NewId();
            MemberGeo a; ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsSplice(a.Profile);
                SemErro(Connections.Splice(db, tr, a, 2, b, p, id));
                tr.Commit();
            }
            var l = Pecas(db, id);
            var mesas = Chapas(l, "Tala de mesa"); var almas = Chapas(l, "Tala de alma");
            Assert.Equal(2, mesas.Count); Assert.Equal(2, almas.Count);
            int nm = p.Int("nm"), nl = p.Int("nl"), nc = p.Int("nc");
            Assert.Equal(2 * (nm * 2 * 2) + nl * nc * 2, Parafusos(l));
            double tm = p.Num("tm"), ta = p.Num("ta"), lm = ConnectionDefs.SpliceLen(5, nm, p.Num("sm"), p.Num("e"));
            Point3d centro = new Point3d(3002.5, 0, 3000) + a.Y * a.YMid;
            // tala de cima: encostada por fora da mesa, centrada na junta, com a largura da mesa
            var cima = mesas.Single(c => c.Tem(centro + a.Y * (a.D / 2 + tm / 2)));
            Assert.Equal(lm, cima.Dx, 1); Assert.Equal(a.Bf, cima.Dy, 1); Assert.Equal(tm, cima.Dz, 1);
            Assert.Single(mesas.Where(c => c.Tem(centro - a.Y * (a.D / 2 + tm / 2))));
            // talas de alma: uma de cada lado, encostadas na alma
            double tw = a.Profile.Tw;
            Assert.Single(almas.Where(c => c.Tem(centro + a.X * (tw / 2 + ta / 2))));
            Assert.Single(almas.Where(c => c.Tem(centro - a.X * (tw / 2 + ta / 2))));
            Assert.All(almas, c => { Assert.Equal(ta, c.Dy, 1); Assert.Equal(p.Num("ha"), c.Dz, 1); });
            Assert.Contains(l, c => c.D.Params.Length > 3 && c.D.Hosts.Split(',').Length == 2);      // peça principal com os dois hospedeiros
        }

        [Fact]
        public void Emenda_recusa_pecas_desalinhadas_ou_de_perfis_diferentes()
        {
            var db = Duas("W310x38,7", 5, out var ia, out var ib, desvioY: 40);
            string id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                var r = Connections.Splice(db, tr, a, 2, b, ConnectionDefs.DefaultsSplice(a.Profile), id);
                Assert.Contains(r, c => c.Level == CheckLevel.Erro && c.Text.Contains("desencontrados"));
                tr.Commit();
            }
            Assert.Empty(Pecas(db, id));
        }

        [Fact]
        public void Emenda_em_perfil_U_poe_a_tala_de_alma_so_no_lado_plano()
        {
            string u = Perfil(ShapeKind.U, 150);
            var db = Duas(u, 5, out var ia, out var ib);
            string id = Connections.NewId();
            MemberGeo a; ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsSplice(a.Profile);
                Assert.Equal("U", p["_forma"]);
                Connections.Splice(db, tr, a, 2, b, p, id);
                tr.Commit();
            }
            var almas = Chapas(Pecas(db, id), "Tala de alma");
            var unica = Assert.Single(almas);
            Point3d centro = new Point3d(3002.5, 0, 3000) + a.Y * a.YMid;
            Assert.True(unica.Tem(centro + a.X * (-a.Bf / 2 - p.Num("ta") / 2)), "a tala tem de ficar por fora da alma (lado plano)");
        }

        [Theory]
        [InlineData(0, 2)]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        public void Emenda_de_cantoneira_cria_as_talas_por_dentro_das_abas(int var, int chapas)
        {
            string perfil = Perfil(ShapeKind.L, 75);
            var db = Duas(perfil, 5, out var ia, out var ib);
            string id = Connections.NewId();
            MemberGeo a; ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsSpliceL(a.Profile); p["var"] = ConnectionDefs.SpliceLVars[var];
                var r = Connections.SpliceL(db, tr, a, 2, b, p, id);
                Assert.DoesNotContain(r, c => c.Text.StartsWith("Emenda não criada"));
                tr.Commit();
            }
            var l = Pecas(db, id);
            Assert.Equal(chapas, l.Count(c => c.D.Kind == PartKind.Chapa));
            Assert.Equal(chapas * 2 * p.Int("n"), Parafusos(l));
            // a tala da aba vertical encosta na face interna da aba
            double tl = a.Profile.T, t = p.Num("t");
            Point3d canto = new Point3d(3002.5, 0, 3000) + a.Y * a.YMid + a.X * (-a.Bf / 2 + tl) + a.Y * (-a.D / 2 + tl);
            Assert.Contains(l, c => c.D.Kind == PartKind.Chapa && c.Tem(canto + a.X * (t / 2) + a.Y * ((a.D - tl) / 2)));
        }

        [Fact]
        public void Emenda_de_tubo_quadrado_abre_espaco_para_os_dois_flanges()
        {
            string tubo = Perfil(ShapeKind.TR, 100);
            var db = Duas(tubo, 0, out var ia, out var ib);
            string id = Connections.NewId(); ConnParams p; MemberGeo a, b;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                a = MemberGeo.Read(tr, ia); b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsSpliceTube(a.Profile); p.Set("encurtar", true);
                SemErro(Connections.SpliceTube(db, tr, a, 2, b, p, id));
                tr.Commit();
            }
            double t = p.Num("t");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a2 = MemberGeo.Read(tr, ia); var b2 = MemberGeo.Read(tr, ib);
                Assert.Equal(3000 - t, a2.P2.X, 1); Assert.Equal(3000 + t, b2.P1.X, 1);
            }
            var l = Pecas(db, id);
            var fl = Chapas(l, "Flange"); Assert.Equal(2, fl.Count); Assert.Equal(4, Parafusos(l));
            double lado = a.Bf + 2 * (p.Num("a") + p.Num("e"));
            Assert.All(fl, c => { Assert.Equal(t, c.Dx, 1); Assert.Equal(lado, c.Dy, 1); });
            Assert.Equal(3000 - t, fl.Min(c => c.Lo[0]), 1); Assert.Equal(3000 + t, fl.Max(c => c.Hi[0]), 1);
        }

        [Fact]
        public void Emenda_de_tubo_circular_com_nervuras()
        {
            string tubo = Perfil(ShapeKind.TC, 100);
            var db = Duas(tubo, 0, out var ia, out var ib);
            string id = Connections.NewId(); ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                p = ConnectionDefs.DefaultsSpliceTube(a.Profile); p.Set("n", 6); p["nerv"] = ConnectionDefs.TubeRibVars[1];
                SemErro(Connections.SpliceTube(db, tr, a, 2, b, p, id));
                tr.Commit();
            }
            var l = Pecas(db, id);
            Assert.Equal(2, Chapas(l, "Flange").Count); Assert.Equal(6, Parafusos(l));
            Assert.Equal(12, Chapas(l, "Nervura").Count);
        }

        /// <summary>Pilar W200 em pé na origem e uma viga chegando nele pela direção dada, na cota 3000.</summary>
        static Database PilarViga(Vector3d dir, double afastamento, out ObjectId col, out ObjectId viga, string perfilViga = "W250x25,3")
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                col = Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                viga = Peca(db, tr, MemberKind.Viga, perfilViga, Point3d.Origin + dir * afastamento + Vector3d.ZAxis * 3000, Point3d.Origin + dir * 5000 + Vector3d.ZAxis * 3000);
                tr.Commit();
            }
            return db;
        }

        [Theory]
        [InlineData(1, 0)]     // chegando por X
        [InlineData(0, 1)]     // chegando por Y
        public void Consolo_fica_sob_a_viga_e_encostado_no_pilar(double dx, double dy)
        {
            var dir = new Vector3d(dx, dy, 0);
            var db = PilarViga(dir, 0, out var ic, out var iv);
            string id = Connections.NewId(); ConnParams p; MemberGeo col;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv); col = MemberGeo.Read(tr, ic);
                p = ConnectionDefs.DefaultsBracket(v.Profile);
                var r = Connections.Bracket(db, tr, v, 1, col, p, id);
                Assert.DoesNotContain(r, c => c.Text.Contains("não criado"));
                tr.Commit();
            }
            var l = Pecas(db, id);
            var assento = Assert.Single(Chapas(l, "Assento")); Assert.Single(Chapas(l, "Nervura")); Assert.Equal(2, Parafusos(l));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv);
                // face do pilar nessa direção: metade da altura (pela mesa) ou metade da alma
                bool alma = Math.Abs(dir.DotProduct(col.X)) > 0.7;
                double meia = alma ? col.Profile.Tw / 2 : col.D / 2;
                double ponta = (v.P1 - Point3d.Origin).DotProduct(dir);
                Assert.Equal(meia + p.Num("folga"), ponta, 1);                       // viga recuada até a folga
                double baixo = 3000 + v.YBottom;                                       // face de baixo da viga
                Assert.Equal(baixo, assento.Hi[2], 1); Assert.Equal(baixo - p.Num("t"), assento.Lo[2], 1);
                double ini = dx > 0 ? assento.Lo[0] : assento.Lo[1], fim = dx > 0 ? assento.Hi[0] : assento.Hi[1];
                Assert.Equal(meia, ini, 1); Assert.Equal(meia + p.Num("L"), fim, 1);
            }
        }

        [Theory]
        [InlineData(0, 2, 2400)]
        [InlineData(1, 3, 2400)]
        [InlineData(0, 2, 500)]      // tubo inclinado a 45°
        public void Tubo_com_chapa_cria_chapa_de_ponta_e_gusset_ate_o_pilar(int var, int chapas, double zIni)
        {
            Apoio.Catalogo();
            string tubo = Perfil(ShapeKind.TR, 80);
            var db = new Database(); ObjectId ic, it;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ic = Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                it = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = tubo, Role = Roles.Viga, Material = "ASTM A36", Justify = Justify.Centro },
                                          new Point3d(2500, 0, zIni), new Point3d(600, 0, 2400));
                tr.Commit();
            }
            string id = Connections.NewId(); ConnParams p; MemberGeo col;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var t = MemberGeo.Read(tr, it); col = MemberGeo.Read(tr, ic);
                p = ConnectionDefs.DefaultsTubePlate(t.Profile); p["var"] = ConnectionDefs.TubePlateVars[var];
                var r = Connections.TubePlate(db, tr, t, 2, col, p, id);
                Assert.DoesNotContain(r, c => c.Text.Contains("não criado")); SemErro(r);
                tr.Commit();
            }
            var l = Pecas(db, id);
            Assert.Equal(chapas, l.Count(c => c.D.Kind == PartKind.Chapa));
            Assert.Equal(p.Int("nl") * p.Int("nc"), Parafusos(l));
            var g = Assert.Single(Chapas(l, "Gusset"));
            // a gusset encosta na face do pilar voltada para o tubo (x positivo) e fica no plano XZ (espessura em Y)
            bool alma = Math.Abs(col.X.X) > 0.7;
            double meia = alma ? col.Profile.Tw / 2 : col.D / 2;
            Assert.Equal(p.Num("tg"), g.Dy, 1);
            var cp = Assert.Single(Chapas(l, "Chapa de ponta"));
            Assert.Equal(p.Num("tp"), cp.Dy, 1);
            Assert.Equal(cp.Hi[1], g.Lo[1], 1);                                        // gusset encostada na chapa de ponta
            if (zIni == 2400)                                                          // tubo horizontal: caixas exatas
            {
                Assert.Equal(meia, g.Lo[0], 1);
                Assert.Equal(meia + p.Num("dist"), cp.Lo[0], 1);                       // ponta da chapa à distância pedida da face
            }
            else
            {
                Assert.True(g.Lo[0] <= meia + 1, "a gusset tem de chegar à face do pilar");
                Assert.True(cp.Lo[0] > meia + p.Num("dist") * 0.7, "o canto da chapa entra no pilar");   // inclinado: o canto da chapa não entra no pilar
            }
        }

        [Fact]
        public void Inserto_com_chapa_simples_recua_a_viga_e_cria_barras_atras_da_chapa()
        {
            Apoio.Catalogo();
            var db = new Database(); ObjectId iv;
            using (var tr = db.TransactionManager.StartTransaction())
            { iv = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), new Point3d(5000, 0, 3000)); tr.Commit(); }
            string id = Connections.NewId(); ConnParams p; List<CheckItem> r;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv);
                p = ConnectionDefs.DefaultsInsert(v.Profile);
                r = Connections.Insert(db, tr, v, 2, p, id);
                tr.Commit();
            }
            SemErro(r);
            Assert.Contains(r, c => c.Level == CheckLevel.Atencao && c.Text.Contains("ancoragem no concreto"));
            using (var tr = db.TransactionManager.StartTransaction()) Assert.Equal(5000 - p.Num("folga"), MemberGeo.Read(tr, iv).P2.X, 1);
            var l = Pecas(db, id);
            var ins = Assert.Single(Chapas(l, "Inserto"));
            Assert.Equal(5000, ins.Lo[0], 1); Assert.Equal(5000 + p.Num("ti"), ins.Hi[0], 1);
            Assert.Equal(p.Num("wi"), ins.Dy, 1); Assert.Equal(p.Num("hi"), ins.Dz, 1);
            var barras = l.Where(c => c.D.Kind == PartKind.Chumbador).ToList();
            Assert.Equal(p.Int("nx") * p.Int("ny"), barras.Count);
            Assert.All(barras, b => { Assert.True(b.Lo[0] > 5000 + p.Num("ti") - 1); Assert.Equal(5000 + p.Num("ti") + p.Num("la"), b.Hi[0], 0); });
            var cs = Assert.Single(Chapas(l, "Chapa simples"));
            Assert.Equal(5000 - p.Num("ws"), cs.Lo[0], 1); Assert.Equal(5000, cs.Hi[0], 1);
            Assert.Equal(p.Int("nl"), Parafusos(l));
        }

        [Fact]
        public void Inserto_com_consolo_e_cobrimento_insuficiente()
        {
            Apoio.Catalogo();
            var db = new Database(); ObjectId iv;
            using (var tr = db.TransactionManager.StartTransaction())
            { iv = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), new Point3d(5000, 0, 3000)); tr.Commit(); }
            string id = Connections.NewId(); List<CheckItem> r;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, iv);
                var p = ConnectionDefs.DefaultsInsert(v.Profile);
                p["apoio"] = ConnectionDefs.InsertSupports[1]; p.Set("dy", 250); p.Set("esp", 200);
                r = Connections.Insert(db, tr, v, 2, p, id);
                tr.Commit();
            }
            Assert.Contains(r, c => c.Level == CheckLevel.Erro && c.Text.Contains("não cabe na peça de concreto"));
            var l = Pecas(db, id);
            Assert.Single(Chapas(l, "Assento")); Assert.NotEmpty(Chapas(l, "Nervura")); Assert.Empty(Chapas(l, "Chapa simples"));
            var a = Chapas(l, "Assento")[0];
            Assert.Equal(5000, a.Hi[0], 1);                                            // assento sai da face do inserto para o lado da viga
        }

        [Fact]
        public void Todas_as_ligacoes_novas_tem_definicao_titulo_e_valores_iniciais_sem_erro()
        {
            Apoio.Catalogo();
            var w = Catalog.Find("W310x38,7");
            var casos = new Dictionary<string, ConnParams>
            {
                [ConnectionDefs.Splice] = ConnectionDefs.DefaultsSplice(w),
                [ConnectionDefs.SpliceL] = ConnectionDefs.DefaultsSpliceL(Catalog.Find(Perfil(ShapeKind.L, 75))),
                [ConnectionDefs.SpliceTube] = ConnectionDefs.DefaultsSpliceTube(Catalog.Find(Perfil(ShapeKind.TR, 100))),
                [ConnectionDefs.Bracket] = ConnectionDefs.DefaultsBracket(w),
                [ConnectionDefs.TubePlate] = ConnectionDefs.DefaultsTubePlate(Catalog.Find(Perfil(ShapeKind.TR, 100))),
                [ConnectionDefs.Insert] = ConnectionDefs.DefaultsInsert(w),
            };
            foreach (var kv in casos)
            {
                var def = ConnectionDefs.Get(kv.Key);
                Assert.NotNull(def); Assert.False(string.IsNullOrEmpty(ConnectionDefs.TitleOf(kv.Key)));
                var r = def.Check(kv.Value);
                Assert.True(r.All(c => c.Level != CheckLevel.Erro), kv.Key + ": " + string.Join(" | ", r.Where(c => c.Level == CheckLevel.Erro).Select(c => c.Text)));
                foreach (var f in def.Fields.Where(f => f.Kind != FieldKind.Bool)) Assert.True(kv.Value.Values.ContainsKey(f.Key), kv.Key + " sem valor inicial para " + f.Key);
            }
        }

        [Fact]
        public void Cortar_a_peca_num_ponto_deixa_duas_pecas_com_a_folga_e_a_emenda_entra_nelas()
        {
            Apoio.Catalogo();
            var db = new Database(); ObjectId ia, ib;
            using (var tr = db.TransactionManager.StartTransaction())
            { ia = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000)); tr.Commit(); }
            string id = Connections.NewId();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, ia);
                Assert.True(Connections.SplitMember(db, tr, a, new Point3d(50, 0, 3000), 5).IsNull);       // perto demais da ponta
                ib = Connections.SplitMember(db, tr, a, new Point3d(2000, 300, 3100), 5);                    // ponto fora do eixo: vale a projeção
                Assert.False(ib.IsNull);
                a = MemberGeo.Read(tr, ia); var b = MemberGeo.Read(tr, ib);
                Assert.Equal(1997.5, a.P2.X, 1); Assert.Equal(2002.5, b.P1.X, 1); Assert.Equal(6000, b.P2.X, 1);
                Assert.Equal(a.Profile.Name, b.Profile.Name); Assert.NotEqual(a.Data.Id, b.Data.Id);
                var p = Connections.SpliceDefaults(a.Profile);
                SemErro(Connections.SpliceAny(db, tr, Connections.SpliceTypeFor(a.Profile), a, 2, b, p, id));
                tr.Commit();
            }
            Assert.Equal(4, Pecas(db, id).Count(c => c.D.Kind == PartKind.Chapa));
        }

        [Fact]
        public void Editar_refaz_a_ligacao_com_os_valores_novos_sem_sobrar_peca_antiga()
        {
            var db = PilarViga(new Vector3d(1, 0, 0), 0, out var ic, out var iv);
            string id = Connections.NewId(), id2 = Connections.NewId(); ConnParams p;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                p = ConnectionDefs.DefaultsBracket(MemberGeo.Read(tr, iv).Profile);
                Connections.Bracket(db, tr, MemberGeo.Read(tr, iv), 1, MemberGeo.Read(tr, ic), p, id);
                tr.Commit();
            }
            double x1;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                x1 = MemberGeo.Read(tr, iv).P1.X;
                var q = p.Clone(); q.Set("nn", 2); q.Set("L", p.Num("L") + 40);
                var r = Connections.RebuildNew(db, tr, ConnectionDefs.Bracket, id, MemberGeo.Read(tr, iv), MemberGeo.Read(tr, ic), q, id2);
                Assert.NotNull(r);
                Assert.Null(Connections.RebuildNew(db, tr, ConnectionDefs.Gusset, id2, MemberGeo.Read(tr, iv), MemberGeo.Read(tr, ic), q, "x"));   // tipo antigo: não é daqui
                tr.Commit();
            }
            Assert.Empty(Pecas(db, id));
            var l = Pecas(db, id2);
            Assert.Equal(2, Chapas(l, "Nervura").Count);
            Assert.Equal(p.Num("L") + 40, Chapas(l, "Assento")[0].Dx, 1);
            using (var tr = db.TransactionManager.StartTransaction()) Assert.Equal(x1, MemberGeo.Read(tr, iv).P1.X, 1);   // a viga não recua de novo
        }

        [Fact]
        public void Ligacoes_novas_tem_croqui_e_entram_na_galeria()
        {
            foreach (var t in new[] { ConnectionDefs.Splice, ConnectionDefs.SpliceL, ConnectionDefs.SpliceTube, ConnectionDefs.Bracket, ConnectionDefs.TubePlate, ConnectionDefs.Insert })
                Assert.True(ConnSketch.For(t, "").Count > 5, "sem croqui: " + t);
            Assert.Equal(3, ConnSketch.Variants(ConnectionDefs.SpliceL).Count);
            Assert.Equal(2, ConnSketch.Variants(ConnectionDefs.TubePlate).Count);
            foreach (var c in new[] { "HN_EMENDA", "HN_CONSOLO", "HN_TUBOCHAPA", "HN_INSERTO" }) Assert.Contains(ConnSketch.Families, f => f[3] == c);
            Assert.Equal("emenda", ProjectTree.IconOfConn(ConnectionDefs.SpliceTube));
            Assert.Equal("inserto", ProjectTree.IconOfConn(ConnectionDefs.Insert));
        }
    }
}
