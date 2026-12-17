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
    /// <summary>Macros da 2.13: contravento de uma barra (tirante e escora), beiral e telhas calandradas.</summary>
    public class Macros213Tests
    {
        static void SemErro(List<CheckItem> r) => Assert.True(!r.Any(c => c.Level == CheckLevel.Erro), string.Join(" | ", r.Where(c => c.Level == CheckLevel.Erro).Select(c => c.Text)));
        static double Len(MemberSnap m) => Math.Sqrt(Math.Pow(m.X2 - m.X1, 2) + Math.Pow(m.Y2 - m.Y1, 2) + Math.Pow(m.Z2 - m.Z1, 2));
        static double LenH(MemberSnap m) => Math.Sqrt(Math.Pow(m.X2 - m.X1, 2) + Math.Pow(m.Y2 - m.Y1, 2));
        static string PerfilI() => Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 200).Name;

        // ---------------------------------------------------------------- contravento

        [Fact]
        public void Tirante_e_uma_barra_redonda_com_esticador()
        {
            Apoio.Catalogo();
            var db = new Database(); var av = new List<CheckItem>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Connections.BraceBar(db, tr, new Point3d(0, 0, 0), new Point3d(6000, 0, 5000), "BR 5/8\"", false, true, null, av);
                Assert.False(id.IsNull);
                tr.Commit();
            }
            var s = ModelReader.Snapshot(db);
            var m = Assert.Single(s.Members);
            Assert.Equal("Contraventos", m.Data.Note);
            Assert.Equal(Roles.Contravento, Roles.Of(m.Data));
            Assert.Contains(s.Parts, p => p.Data.Kind == PartKind.Esticador);
            Assert.Empty(av);
        }

        [Fact]
        public void Escora_entra_como_peca_comprimida_e_avisa_esbeltez_acima_de_200()
        {
            Apoio.Catalogo();
            var fino = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TC).OrderBy(x => x.D).First();
            var grosso = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TC).OrderByDescending(x => x.D).First();
            var db = new Database(); var av = new List<CheckItem>(); var av2 = new List<CheckItem>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Connections.BraceBar(db, tr, new Point3d(0, 0, 0), new Point3d(6000, 0, 0), fino.Name, true, false, null, av);
                Connections.BraceBar(db, tr, new Point3d(0, 1000, 0), new Point3d(1000, 1000, 0), grosso.Name, true, false, null, av2);
                tr.Commit();
            }
            var s = ModelReader.Snapshot(db);
            Assert.Equal(2, s.Members.Count);
            Assert.All(s.Members, m => Assert.Equal(Roles.Agulha, m.Data.Role));
            Assert.Empty(s.Parts);
            var a = Assert.Single(av);
            Assert.Equal(CheckLevel.Atencao, a.Level);
            Assert.Contains("L/r", a.Text);
            Assert.Empty(av2);
            Assert.True(Connections.StrutSlenderness(fino, 6000) > 200);
        }

        // ---------------------------------------------------------------- beiral

        static ModelSnapshot Beiral(Action<ConnParams> ajuste, out List<CheckItem> r)
        {
            Apoio.Catalogo();
            var db = new Database();
            var p = ConnectionDefs.DefaultsEave(); ajuste?.Invoke(p);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var geos = new List<MemberGeo>();
                foreach (double x in new[] { 0.0, 5000, 10000 })
                {
                    var m = new MemberData { Kind = MemberKind.Viga, Profile = PerfilI(), Material = "ASTM A572 Gr.50", Justify = Justify.Centro, Note = "Vigas" };
                    geos.Add(MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, new Point3d(x, 0, 6000), new Point3d(x, 10000, 7000))));
                }
                r = Connections.Eave(db, tr, geos, new Point3d(5000, -500, 6000), p);
                tr.Commit();
            }
            return ModelReader.Snapshot(db);
        }

        [Fact]
        public void Beiral_prolonga_as_vigas_com_o_balanco_na_horizontal_e_poe_tercas_e_testeira()
        {
            var s = Beiral(p => { p.Set("nTer", 2); p.Set("testeira", true); }, out var r);
            SemErro(r);
            var vigas = s.Members.Where(m => m.Data.Note == "Vigas").ToList();
            Assert.Equal(3, vigas.Count);
            foreach (var v in vigas)
            {
                double yBaixo = Math.Min(v.Y1, v.Y2), zBaixo = Math.Min(v.Z1, v.Z2);
                Assert.Equal(-1000, yBaixo, 0);
                Assert.Equal(5900, zBaixo, 0);                       // 10 % de inclinação: desce 100 mm em 1000
                Assert.Equal(10000, Math.Max(v.Y1, v.Y2), 0);        // a outra ponta não se mexe
            }
            var tercas = s.Members.Where(m => m.Data.Role == Roles.Terca).ToList();
            Assert.Equal(4, tercas.Count);                           // 2 linhas × 2 vãos
            Assert.All(tercas, t => Assert.InRange(Math.Min(t.Y1, t.Y2), -1000, 0));
            // primeira linha a 100 mm da ponta (na horizontal), a segunda 450 mm adiante
            var ys = tercas.Select(t => Math.Round((t.Y1 + t.Y2) / 2)).Distinct().OrderBy(y => y).ToList();
            Assert.Equal(2, ys.Count);
            Assert.InRange(ys[0], -915, -895);                       // medida na face de cima da viga inclinada
            Assert.InRange(ys[1] - ys[0], 445, 455);
            var test = s.Members.Where(m => m.Data.Note == "Testeira do beiral").ToList();
            Assert.Equal(2, test.Count);
            Assert.All(test, t => { Assert.Equal(5000, Len(t), 0); Assert.Equal(-1000, t.Y1, 0); });
        }

        [Fact]
        public void Beiral_em_toco_cria_peca_separada_e_nao_mexe_na_viga()
        {
            var s = Beiral(p => { p["estrutura"] = ConnectionDefs.EaveTypes[1]; p.Set("nTer", 0); }, out var r);
            SemErro(r);
            var vigas = s.Members.Where(m => m.Data.Note == "Vigas").ToList();
            Assert.All(vigas, v => Assert.Equal(0, Math.Min(v.Y1, v.Y2), 0));
            var tocos = s.Members.Where(m => m.Data.Note == "Beiral").ToList();
            Assert.Equal(3, tocos.Count);
            Assert.All(tocos, t => { Assert.Equal(1000, LenH(t), 0); Assert.Equal(PerfilI(), t.Data.Profile); });
            Assert.Equal(6, s.Members.Count);
            Assert.Contains(r, c => c.Level == CheckLevel.Atencao && c.Text.Contains("toco"));
        }

        [Fact]
        public void Beiral_com_mao_francesa_a_45_graus_ate_o_prumo_da_ponta_antiga()
        {
            var s = Beiral(p => { p["estrutura"] = ConnectionDefs.EaveTypes[2]; p.Set("nTer", 0); }, out var r);
            SemErro(r);
            var mf = s.Members.Where(m => m.Data.Role == Roles.MaoFrancesa).ToList();
            Assert.Equal(3, mf.Count);
            foreach (var m in mf)
            {
                Assert.Equal(LenH(m), Math.Abs(m.Z2 - m.Z1), 0);                  // 45°
                Assert.Equal(0, Math.Max(m.Y1, m.Y2), 0);                          // pé no prumo da ponta antiga
                Assert.InRange(Math.Min(m.Y1, m.Y2), -760, -740);                  // pega a viga a 750 mm
            }
        }

        [Fact]
        public void Janela_do_beiral_confere_as_medidas()
        {
            Apoio.Catalogo();
            var d = ConnectionDefs.Get(ConnectionDefs.Eave);
            Assert.NotNull(d);
            var p = ConnectionDefs.DefaultsEave();
            Assert.DoesNotContain(d.Check(p), c => c.Level == CheckLevel.Erro);
            p.Set("terPonta", 1200);
            Assert.Contains(d.Check(p), c => c.Level == CheckLevel.Erro);
            p = ConnectionDefs.DefaultsEave(); p.Set("balanco", 3000);
            Assert.DoesNotContain(d.Check(p), c => c.Level != CheckLevel.Ok);    // sem aviso de balanço grande (decisão do dono)
        }

        // ---------------------------------------------------------------- telhas calandradas

        const double Raio = 15000;

        static List<MemberGeo> TercasEmArco(Database db, Transaction tr, int n = 7, double meio = 20)
        {
            var prof = PurlinDef.Defaults()["perfil"];
            var l = new List<MemberGeo>();
            for (int i = 0; i < n; i++)
            {
                double a = (-meio + 2 * meio * i / (n - 1)) * Math.PI / 180;
                double y = Raio * Math.Sin(a), z = Raio * Math.Cos(a) - Raio + 8000;
                var m = new MemberData { Kind = MemberKind.Viga, Profile = prof, Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca, Note = "Terças" };
                l.Add(MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, new Point3d(0, y, z), new Point3d(6000, y, z))));
            }
            return l;
        }

        [Fact]
        public void Contas_das_pecas_de_telha_respeitam_o_maximo_e_o_transpasse()
        {
            Assert.Equal(1, ConnectionDefs.CurvedPieces(10000, 12000, 200, out double e1));
            Assert.Equal(10000, e1, 6);
            Assert.Equal(3, ConnectionDefs.CurvedPieces(25000, 12000, 200, out double e3));
            Assert.Equal((25000 + 2 * 200) / 3.0, e3, 6);
            Assert.True(e3 <= 12000);
            // as peças, descontados os transpasses, cobrem o desenvolvido
            Assert.Equal(25000, 3 * e3 - 2 * 200, 6);
        }

        [Fact]
        public void Arco_das_tercas_devolve_o_raio()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var f = Connections.FitPurlins(TercasEmArco(db, tr));
                Assert.Null(f.Erro);
                Assert.Equal(7, f.N);
                Assert.Equal(Raio, f.R, 0);
                Assert.True(f.Desvio < 0.5);
                Assert.Equal(Raio * 40 * Math.PI / 180, f.Arco, 0);
            }
        }

        [Fact]
        public void Tercas_num_plano_nao_viram_telha_calandrada()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var l = new List<MemberGeo>();
                for (int i = 0; i < 5; i++)
                {
                    var m = new MemberData { Kind = MemberKind.Viga, Profile = PurlinDef.Defaults()["perfil"], Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca };
                    l.Add(MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, new Point3d(0, 1500 * i, 6000 + 150 * i), new Point3d(6000, 1500 * i, 6000 + 150 * i))));
                }
                Assert.NotNull(Connections.FitPurlins(l).Erro);
                Assert.Contains(Connections.CurvedSheets(db, tr, l, ConnectionDefs.DefaultsCurvedSheets()), c => c.Level == CheckLevel.Erro);
                Assert.NotNull(Connections.FitPurlins(l.Take(2).ToList()).Erro);
            }
        }

        [Theory]
        [InlineData(12000, 1)]
        [InlineData(6000, 2)]
        public void Telhas_calandradas_saem_em_pecas_com_o_raio_na_descricao(double max, int pecas)
        {
            Apoio.Catalogo();
            var db = new Database(); List<CheckItem> r;
            var p = ConnectionDefs.DefaultsCurvedSheets(); p.Set("compMax", max); p.Set("lateral", 150);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                r = Connections.CurvedSheets(db, tr, TercasEmArco(db, tr), p);
                tr.Commit();
            }
            SemErro(r);
            var s = ModelReader.Snapshot(db);
            var telhas = s.Parts.Where(q => q.Data.Kind == PartKind.Telha).ToList();
            Assert.Equal(pecas, telhas.Count);
            double dev = Raio * 40 * Math.PI / 180 + 200;                         // arco + avanço de 100 em cada ponta
            double cada = (dev + (pecas - 1) * 200) / pecas;
            var sheet = Catalog.FindRoof(p["telha"]);
            foreach (var t in telhas)
            {
                Assert.Contains("calandrada R 15,00 m", t.Data.Group);
                Assert.InRange(t.Data.AreaMm2, 6300 * cada * 0.999, 6300 * cada * 1.001);
                Assert.Equal(t.Data.AreaMm2 * 1e-6 * sheet.KgM2, t.Data.WeightKg, 3);
                Assert.True(Draw2D.PartBox(t, out V3 lo, out V3 hi));
                Assert.Equal(-150, lo.X, 0); Assert.Equal(6150, hi.X, 0);         // largura = terças + avanço lateral
                Assert.True(lo.Z > 7000 && hi.Z < 8000 + 600);                    // em cima das terças
            }
            // juntas cobrem o arco inteiro, de um avanço ao outro
            double yMin = telhas.Min(t => { Draw2D.PartBox(t, out V3 lo, out V3 hi); return lo.Y; }), yMax = telhas.Max(t => { Draw2D.PartBox(t, out V3 lo, out V3 hi); return hi.Y; });
            Assert.InRange(yMax, Raio * Math.Sin(20 * Math.PI / 180) + 60, Raio * Math.Sin(20 * Math.PI / 180) + 130);
            Assert.InRange(yMin, -Raio * Math.Sin(20 * Math.PI / 180) - 130, -Raio * Math.Sin(20 * Math.PI / 180) - 60);
            Assert.Contains(r, c => c.Text.Contains("15,00 m"));
        }

        [Fact]
        public void Janela_das_telhas_avisa_raio_menor_que_o_minimo_informado()
        {
            Apoio.Catalogo();
            var d = ConnectionDefs.Get(ConnectionDefs.CurvedSheets);
            var p = ConnectionDefs.DefaultsCurvedSheets();
            p.Set("_R", 15000); p.Set("_arco", 10472); p.Set("_n", 7);
            var r = d.Check(p);
            Assert.DoesNotContain(r, c => c.Level != CheckLevel.Ok);
            Assert.Contains(r, c => c.Text.Contains("15,00 m"));
            Assert.Contains(r, c => c.Text.Contains("não informado"));
            var t = Catalog.FindRoof(p["telha"]); double antes = t.MinRadius;
            try { t.MinRadius = 20000; Assert.Contains(d.Check(p), c => c.Level == CheckLevel.Atencao && c.Text.Contains("mínimo")); }
            finally { t.MinRadius = antes; }
        }
    }
}
