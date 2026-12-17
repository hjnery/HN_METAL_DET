using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>Usinagem avulsa da 2.14: furo oblongo, recorte de ponta e entalhe.</summary>
    public class Usinagem214Tests
    {
        static Profile Viga() { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 300 && x.D <= 420); }
        static ObjectId Peca(Database db, Transaction tr, string perfil, Point3d a, Point3d b) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, a, b);

        // ---------------------------------------------------------------- furo oblongo

        [Fact]
        public void Furo_oblongo_grava_le_e_continua_lendo_o_furo_antigo()
        {
            var hs = MemberHoles.Parse("A:500:0:18|S:900:30:18:45:T|A:1500:-20:22:50:L");
            Assert.Equal(3, hs.Count);
            Assert.False(hs.Single(h => h.X == 500).Oblong);
            var t = hs.Single(h => h.X == 900); Assert.True(t.Oblong && t.T && t.L == 45);
            var l = hs.Single(h => h.X == 1500); Assert.True(l.Oblong && !l.T);
            Assert.Equal(25, l.HalfAlong); Assert.Equal(11, l.HalfAcross);
            Assert.Equal(9, t.HalfAlong); Assert.Equal(22.5, t.HalfAcross);
            Assert.Equal("A:500:0:18|A:1500:-20:22:50:L|S:900:30:18:45:T", MemberHoles.Serialize(hs));
            Assert.Equal("A:500:0:18", MemberHoles.Serialize(MemberHoles.Parse("A:500:0:18")));         // redondo grava igual a antes
            Assert.Contains("oblongo transversal", t.SizeText(CultureInfo.GetCultureInfo("pt-BR")));
        }

        [Fact]
        public void Furo_oblongo_e_validado_pelo_tamanho_do_rasgo_e_sai_no_solido_e_no_NC1()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                var novos = MemberHoles.Series('A', 500, 0, 18, 2, 200, 45, false);
                novos.AddRange(MemberHoles.Series('S', 1500, 0, 18, 1, 0, 40, true));
                novos.Add(new MemberHole { Face = 'A', X = 15, Y = 0, D = 18, L = 45 });                                // o rasgo passa da ponta
                novos.Add(new MemberHole { Face = 'S', X = 3000, Y = prof.Bf / 2 - 15, D = 18, L = 45, T = true });     // o rasgo passa da borda da mesa
                novos.Add(new MemberHole { Face = 'A', X = 4000, Y = 0, D = 18, L = 10 });                              // comprimento menor que o diâmetro
                var erros = Connections.SetHoles(db, tr, MemberGeo.Read(tr, id), novos, false);
                Assert.Equal(3, erros.Count);
                var g = MemberGeo.Read(tr, id);
                Assert.Equal(3, MemberHoles.Parse(g.Data.Holes).Count);
                Assert.All(MemberHoles.Parse(g.Data.Holes), h => Assert.True(h.Oblong));
                // o mesmo furo na ponta cabe se for redondo ou transversal
                Assert.Null(MemberHoles.Validate(prof, 6000, new MemberHole { Face = 'A', X = 15, Y = 0, D = 18, L = 45, T = true }));
                string nc = Nc1.Build("Obra", "1", "V1", prof, "A572", 1, 6000, g.Data.Holes);
                var linhas = nc.Split('\n').Where(x => x.StartsWith("  v") || x.StartsWith("  o")).ToList();
                Assert.Equal(3, linhas.Count);
                Assert.All(linhas, x => Assert.Contains("l", x.Substring(3)));
                // ao longo: começa meio alongamento antes do centro e alonga 27 em x; transversal: alonga 22 em y
                Assert.Contains(linhas, x => x.Contains("486.50") && x.Contains("27.00"));
                Assert.Contains(linhas, x => x.StartsWith("  o") && x.Contains("1500.00") && x.Contains("22.00"));
                tr.Commit();
            }
            var m = ModelReader.Snapshot(db).Members.Single();
            Assert.Equal(m.Data.Holes, MemberData.FromDict(m.Data.ToDict()).Holes);
            var linha = Erection.Holes(new[] { m.Data }).First();
            Assert.Contains("oblongo", linha.Size);
        }

        // ---------------------------------------------------------------- recorte e entalhe

        [Fact]
        public void Medidas_do_recorte_saem_da_viga_de_apoio_com_10_mm_de_folga()
        {
            var apoio = Viga();
            var p = ConnectionDefs.DefaultsCope(apoio);
            double comp = apoio.Bf / 2 - apoio.Tw / 2 + 10, alt = apoio.Tf + 10;
            Assert.Equal(Math.Ceiling(comp / 5 - 1e-9) * 5, p.Num("comp"));
            Assert.Equal(Math.Ceiling(alt / 5 - 1e-9) * 5, p.Num("altura"));
            Assert.True(p.Num("comp") >= comp && p.Num("comp") < comp + 5);
            Assert.Equal(apoio.Name, p["_apoio"]);
            var sem = ConnectionDefs.DefaultsCope();
            Assert.Equal(100, sem.Num("comp")); Assert.Equal(40, sem.Num("altura")); Assert.Equal("", sem["_apoio"] ?? "");
            // a janela avisa que o raio de laminação não entrou na conta
            p.Set("_D", 400); p.Set("_L", 6000);
            Assert.Contains(ConnectionDefs.Get(ConnectionDefs.Cope).Check(p), c => c.Level == CheckLevel.Atencao && c.Text.Contains("raio de laminação"));
            Assert.DoesNotContain(ConnectionDefs.Get(ConnectionDefs.Cope).Check(p), c => c.Level == CheckLevel.Erro);
        }

        [Fact]
        public void Recorte_de_ponta_grava_na_peca_muda_a_marca_e_entra_no_NC1()
        {
            var prof = Viga(); var db = new Database(); ObjectId id, id2;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                id2 = Peca(db, tr, prof.Name, new Point3d(0, 2000, 3000), new Point3d(6000, 2000, 3000));
                var p = ConnectionDefs.DefaultsCope(); p["lados"] = ConnectionDefs.CopeSides[2]; p.Set("comp", 120); p.Set("altura", 45);
                Assert.Empty(Connections.Cope(db, tr, MemberGeo.Read(tr, id), 2, p));
                var cs = MemberCuts.Parse(MemberGeo.Read(tr, id).Data.Cuts);
                Assert.Equal(2, cs.Count);
                Assert.All(cs, c => { Assert.Equal(5880, c.X, 1); Assert.True(c.AtEnd2(6000)); Assert.False(c.AtEnd1); Assert.Equal(10, c.Radius(6000)); });
                // de novo no mesmo lugar: recusado (cai em cima do que já existe)
                Assert.Equal(2, Connections.Cope(db, tr, MemberGeo.Read(tr, id), 2, p).Count);
                tr.Commit();
            }
            var ms = ModelReader.Snapshot(db).Members;
            var rec = ms.Single(m => m.Data.Cuts.Length > 0); var lisa = ms.Single(m => m.Data.Cuts.Length == 0);
            Assert.NotEqual(Marks.Key(rec.Data), Marks.Key(lisa.Data));
            Assert.DoesNotContain("recortes", lisa.Data.ToDict().Keys);          // peça sem recorte grava os mesmos dados de antes
            Assert.Equal(rec.Data.Cuts, MemberData.FromDict(rec.Data.ToDict()).Cuts);
            Assert.Equal(rec.Data.Cuts, rec.Data.CloneWithNewId().Cuts);
            string nc = Nc1.Build("Obra", "1", "V1", prof, "A572", 1, 6000, null, rec.Data.Cuts);
            // um contorno da alma e o que sobra de cada mesa
            Assert.Equal(3, nc.Split('\n').Count(l => l.StartsWith("AK")));
            Assert.Contains(nc.Split('\n'), l => l.StartsWith("  v"));
            Assert.Contains(nc.Split('\n'), l => l.StartsWith("  o"));
            Assert.Contains(nc.Split('\n'), l => l.StartsWith("  u"));
            Assert.Contains("5880.00", nc);
            Assert.DoesNotContain("AK", Nc1.Build("Obra", "1", "V1", prof, "A572", 1, 6000));
            // contorno lateral: 4 cantos da peça + 2 por recorte de ponta
            var lado = MemberCuts.SideOutline(prof, 6000, MemberCuts.Parse(rec.Data.Cuts));
            Assert.Equal(8, lado.Count);
            Assert.Contains(lado, q => Math.Abs(q[0] - 5880) < 0.1 && Math.Abs(q[1] - (prof.D - 45)) < 0.1 && q[2] == 10);
        }

        [Fact]
        public void Entalhe_conta_a_posicao_da_ponta_clicada_e_respeita_furos_e_outros_recortes()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                Connections.SetHoles(db, tr, MemberGeo.Read(tr, id), new[] { new MemberHole { Face = 'S', X = 3000, Y = 30, D = 18 }, new MemberHole { Face = 'A', X = 4000, Y = 0, D = 18 } }, true);
                var p = ConnectionDefs.DefaultsNotch(1000);                                       // 150 × 50
                Assert.Empty(Connections.Notch(db, tr, MemberGeo.Read(tr, id), 2, p));            // da ponta 2: começa em 6000 − 1000 − 150
                var c = MemberCuts.Parse(MemberGeo.Read(tr, id).Data.Cuts).Single();
                Assert.Equal(4850, c.X, 1); Assert.Equal('C', c.Side); Assert.False(c.AtEnd1 || c.AtEnd2(6000));
                p.Set("pos", 2950);
                Assert.Single(Connections.Notch(db, tr, MemberGeo.Read(tr, id), 1, p));           // em cima do furo da mesa superior
                p["lado"] = ConnectionDefs.NotchSides[1];
                Assert.Empty(Connections.Notch(db, tr, MemberGeo.Read(tr, id), 1, p));            // embaixo, o furo da mesa de cima não atrapalha
                p.Set("pos", 3950); p.Set("prof", prof.D / 2 + 5);
                Assert.Single(Connections.Notch(db, tr, MemberGeo.Read(tr, id), 1, p));           // pega o furo da alma
                p.Set("pos", 4800); p["lado"] = ConnectionDefs.NotchSides[1]; p.Set("prof", prof.D - 40);
                var e = Connections.Notch(db, tr, MemberGeo.Read(tr, id), 1, p);                  // junto com o de cima corta a altura inteira
                Assert.Contains("altura inteira", Assert.Single(e));
                Assert.Equal(2, MemberCuts.Parse(MemberGeo.Read(tr, id).Data.Cuts).Count);
                tr.Commit();
            }
            Assert.NotNull(MemberCuts.Validate(Catalog.AllProfiles.First(x => x.Shape == ShapeKind.TC), 3000, new MemberCut { X = 0, Len = 100, Depth = 10 }));
            Assert.NotNull(MemberCuts.Validate(prof, 3000, new MemberCut { X = 2950, Len = 100, Depth = 10 }));     // passa da ponta
            Assert.NotNull(MemberCuts.Validate(prof, 3000, new MemberCut { X = 0, Len = 100, Depth = prof.D }));    // altura inteira
        }

        [Fact]
        public void Inverter_quebrar_e_unir_levam_os_recortes_junto()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 0), new Point3d(6000, 0, 0));
                Connections.SetCuts(db, tr, MemberGeo.Read(tr, id), new[] {
                    new MemberCut { Side = 'C', X = 0, Len = 100, Depth = 40, R = 10 },
                    new MemberCut { Side = 'B', X = 2900, Len = 300, Depth = 50, R = 10 } }, true);
                Connections.FlipMember(db, tr, MemberGeo.Read(tr, id));
                var cs = MemberCuts.Parse(MemberGeo.Read(tr, id).Data.Cuts);
                Assert.Contains(cs, c => c.Side == 'C' && Math.Abs(c.X - 5900) < 0.1);            // o recorte de ponta foi para a outra ponta
                Assert.Contains(cs, c => c.Side == 'B' && Math.Abs(c.X - 2800) < 0.1);
                // quebra no meio do entalhe: cada metade fica com a sua parte, agora como recorte de ponta
                var nova = Connections.SplitMember(db, tr, MemberGeo.Read(tr, id), new Point3d(3000, 0, 0), 10);
                var a = MemberGeo.Read(tr, id); var b = MemberGeo.Read(tr, nova);
                var ca = MemberCuts.Parse(a.Data.Cuts); var cb = MemberCuts.Parse(b.Data.Cuts);
                Assert.Equal(3, ca.Count + cb.Count);
                Assert.Equal(1, ca.Count(c => c.Side == 'B' && c.AtEnd2(a.Length)) + cb.Count(c => c.Side == 'B' && c.AtEnd2(b.Length)));
                Assert.Equal(1, ca.Count(c => c.Side == 'B' && c.AtEnd1) + cb.Count(c => c.Side == 'B' && c.AtEnd1));
                Assert.Equal(290, ca.Concat(cb).Where(c => c.Side == 'B').Sum(c => c.Len), 0);    // 300 menos a folga de 10 da quebra
                tr.Commit();
            }
            Assert.Equal("B:100:200:30:5", MemberCuts.Reverse("B:700:200:30:5", 1000));
            Assert.Equal("C:0:150:30:5", MemberCuts.Clip("C:400:300:30:5", 550, 1000));
            Assert.Equal("", MemberCuts.Clip("C:400:300:30:5", 800, 1000));
            Assert.Equal("C:1400:300:30:5", MemberCuts.Serialize(MemberCuts.Shift("C:400:300:30:5", 1000, true)));
            Assert.Equal("C:300:300:30:5", MemberCuts.Serialize(MemberCuts.Shift("C:400:300:30:5", 1000, false)));
        }

        [Fact]
        public void Raio_do_canto_nao_passa_do_que_cabe()
        {
            Assert.Equal(0, new MemberCut { X = 0, Len = 3000, Depth = 40, R = 10 }.Radius(3000));          // sem canto de dentro
            Assert.Equal(10, new MemberCut { X = 0, Len = 100, Depth = 40, R = 10 }.Radius(3000));
            Assert.Equal(8, new MemberCut { X = 0, Len = 100, Depth = 8, R = 10 }.Radius(3000));            // limitado pela profundidade
            Assert.Equal(15, new MemberCut { X = 500, Len = 30, Depth = 40, R = 20 }.Radius(3000));         // dois cantos: meio comprimento cada
        }

        [Fact]
        public void Recorte_aparece_como_contorno_na_vista_de_frente_da_prancha()
        {
            var s0 = Apoio.Gerar(Apoio.Trelica130(), out _);
            int Conta(ModelSnapshot s) => SheetPlanner.Plan(s, "A1").Pages.SelectMany(pg => pg.Views).Where(v => v.Prims != null).Sum(v => v.Prims.Count);
            int antes = Conta(s0);
            var banzo = s0.Members.Where(m => Math.Abs(m.Z1 - m.Z2) < 1).OrderByDescending(m => Math.Abs(m.X2 - m.X1) + Math.Abs(m.Y2 - m.Y1)).First();
            banzo.Data.Cuts = "C:300:120:20:0";
            Assert.True(Conta(s0) > antes, "o entalhe deveria acrescentar um contorno em pelo menos uma vista");
        }

        [Fact]
        public void Vista_interrompida_cota_a_altura_da_peca_e_nao_a_da_linha_de_ruptura()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction()) { Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000)); tr.Commit(); }
            var vs = SheetPlanner.Plan(ModelReader.Snapshot(db), "A1").Pages.SelectMany(pg => pg.Views).Where(v => v.BreakAxis == 0).ToList();
            double Alt(string fim) => vs.Single(v => v.Title.EndsWith(fim)).Dims.Where(d => d[5] > 0.5).Max(d => Math.Abs(d[3] - d[1]));
            Assert.Equal(prof.D, Alt("VISTA FRONTAL"), 1);          // saía com 0,12 da altura a mais de cada lado (384 numa viga de 310)
            Assert.Equal(prof.Bf, Alt("VISTA SUPERIOR"), 1);
        }

        [Fact]
        public void Recorte_e_entalhe_saem_cotados_na_vista_frontal_da_peca()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                Connections.SetCuts(db, tr, MemberGeo.Read(tr, id), MemberCuts.Parse("C:0:90:40:0|B:5700:150:50:0"), true);
                tr.Commit();
            }
            var vf = SheetPlanner.Plan(ModelReader.Snapshot(db), "A1").Pages.SelectMany(pg => pg.Views).Single(v => v.Title.EndsWith("VISTA FRONTAL"));
            var hor = vf.Dims.Where(d => d[5] < 0.5).Select(d => Math.Abs(d[2] - d[0])).ToList();
            var ver = vf.Dims.Where(d => d[5] > 0.5).Select(d => Math.Abs(d[3] - d[1])).ToList();
            Assert.Contains(hor, x => Math.Abs(x - 90) < 1);        // comprimento do recorte
            Assert.Contains(hor, x => Math.Abs(x - 150) < 1);       // comprimento do entalhe
            Assert.Contains(ver, y => Math.Abs(y - 40) < 1);        // altura do recorte
            Assert.Contains(ver, y => Math.Abs(y - 50) < 1);        // profundidade do entalhe
            Assert.Contains(ver, y => Math.Abs(y - prof.D) < 1);    // a altura da peça continua cotada
        }

        [Fact]
        public void Vigas_com_recortes_diferentes_saem_em_desenhos_separados_com_a_marca_e_a_profundidade_certas()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int k = 0;
                // recorte de 40 na ponta 1 e entalhe de 50 perto da outra ponta, no meio da vista interrompida
                foreach (string c in new[] { "C:0:100:40:10|C:4950:150:50:10", "B:0:100:40:10|B:2400:150:50:10|C:0:100:40:10", "" })
                {
                    var id = Peca(db, tr, prof.Name, new Point3d(0, 3000 * k, 3000), new Point3d(6000, 3000 * k++, 3000));
                    if (c.Length > 0) Connections.SetCuts(db, tr, MemberGeo.Read(tr, id), MemberCuts.Parse(c), true);
                }
                tr.Commit();
            }
            var s = ModelReader.Snapshot(db);
            var vs = SheetPlanner.Plan(s, "A1").Pages.SelectMany(pg => pg.Views).Where(v => v.Title.EndsWith("VISTA FRONTAL")).ToList();
            Assert.Equal(3, vs.Count);                              // saía um desenho só, com "3 UNID."
            SheetView Da(string cuts) => vs.Single(v => v.Title == $"VIGA {s.Members.Single(m => (m.Data.Cuts ?? "") == cuts).Data.Mark} — VISTA FRONTAL");
            var vf = Da("C:0:100:40:10|C:4950:150:50:10");
            // linhas de altura de cada lado do desenho: profundidade = trecho de cima
            List<double> Prof(bool esq) => vf.Dims.Where(d => d[5] > 0.5 && (d[4] < 0) == esq && Math.Abs(Math.Max(d[1], d[3]) - prof.D / 2) < 1 && Math.Abs(d[3] - d[1]) < prof.D - 1)
                .Select(d => Math.Round(Math.Abs(d[3] - d[1]))).ToList();
            Assert.Equal(new[] { 40.0, 50.0 }, Prof(true).Concat(Prof(false)).OrderBy(x => x));       // uma de cada, em pontas opostas
            Assert.Single(Prof(true)); Assert.Single(Prof(false));
            // recorte em cima e embaixo + entalhe embaixo, todos na mesma metade: uma linha por recorte
            var v2 = Da("B:0:100:40:10|B:2400:150:50:10|C:0:100:40:10");
            Assert.Equal(3, v2.Dims.Where(d => d[5] > 0.5 && Math.Abs(d[3] - d[1]) < prof.D - 1).Select(d => Math.Round(d[4])).Distinct().Count());
        }

        [Theory]
        [InlineData(6000, 0)]
        [InlineData(-6000, 0)]
        [InlineData(0, 6000)]
        [InlineData(0, -6000)]
        public void Vista_superior_e_frontal_mostram_a_mesma_ponta_do_mesmo_lado(double dx, double dy)
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction()) { Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(dx, dy, 3000)); tr.Commit(); }
            var vs = SheetPlanner.Plan(ModelReader.Snapshot(db), "A1").Pages.SelectMany(pg => pg.Views).ToList();
            vs.Single(v => v.Title.EndsWith("VISTA FRONTAL")).BasisOf(out V3 f, out _);
            vs.Single(v => v.Title.EndsWith("VISTA SUPERIOR")).BasisOf(out V3 t, out _);
            Assert.Equal(1, f.Dot(t), 3);
        }

        [Fact]
        public void Modelo_sem_pilar_nao_gera_a_folha_de_locacao()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction()) { Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000)); tr.Commit(); }
            Assert.DoesNotContain(SheetPlanner.Plan(ModelReader.Snapshot(db), "A1").Pages, pg => pg.Title.StartsWith("LOCAÇÃO"));
        }
    }
}
