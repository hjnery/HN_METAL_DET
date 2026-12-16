using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    public class FabricacaoTests
    {
        static CutPiece Pc(string mark, double len, int n, string prof = "W200x26,6") => new CutPiece { Mark = mark, Profile = prof, Material = "A572", Length = len, Count = n };

        [Fact]
        public void Plano_de_corte_encaixa_as_pecas_e_conta_a_perda_da_serra()
        {
            Apoio.Catalogo();
            // 4 × 5000 + 4 × 1000 em barras de 6000 com serra de 5 mm: 5000+5+1000 = 6005 > 6000 → não cabem juntas
            var plan = CutPlan.Build(new[] { Pc("V1", 5000, 4), Pc("V2", 1000, 4) }, _ => 6000, 5, 0);
            var g = Assert.Single(plan);
            Assert.Equal(5, g.Bars.Count);                     // 4 barras com 5000 e 1 com os quatro de 1000
            Assert.Equal(24000, g.CutLength, 3);
            // sem perda de serra, 5000 + 1000 fecham a barra: 4 barras, sobra zero
            g = CutPlan.Build(new[] { Pc("V1", 5000, 4), Pc("V2", 1000, 4) }, _ => 6000, 0, 0).Single();
            Assert.Equal(4, g.Bars.Count); Assert.All(g.Bars, b => Assert.Equal(0, b.Left, 3));
            Assert.Equal(0, g.WastePct, 6);
        }

        [Fact]
        public void Plano_de_corte_nunca_passa_da_barra_e_nao_perde_peca()
        {
            Apoio.Catalogo();
            var rnd = new Random(7);
            var pcs = Enumerable.Range(0, 60).Select(i => Pc("P" + i, 300 + rnd.Next(5600), 1 + rnd.Next(3))).ToList();
            var g = CutPlan.Build(pcs, _ => 6000, 4, 20).Single();
            Assert.Equal(pcs.Sum(p => p.Count), g.Bars.Sum(b => b.Cuts.Count) + g.TooLong.Sum(t => t.Count));
            foreach (var b in g.Bars)
                Assert.True(b.Cuts.Sum(c => c.Length) + 4 * (b.Cuts.Count - 1) + 40 <= 6000 + 1e-6, "barra estourada: " + CutPlan.Pattern(b));
            Assert.All(g.TooLong, t => Assert.True(t.Length > 5960));
            // limite inferior: não dá para usar menos barras do que o comprimento total pede
            Assert.True(g.Bars.Count >= Math.Ceiling(g.CutLength / 5960));
        }

        [Fact]
        public void Peca_maior_que_a_barra_sai_separada_com_aviso_no_csv()
        {
            Apoio.Catalogo();
            var plan = CutPlan.Build(new[] { Pc("V9", 7500, 2), Pc("V1", 2990, 2) }, _ => 6000, 5, 0);
            var g = plan.Single();
            Assert.Equal(2, g.TooLong.Single().Count); Assert.Single(g.Bars);
            string csv = CutPlan.ToCsv(plan, "Obra", 5, 0);
            Assert.Contains("MAIOR QUE A BARRA", csv); Assert.Contains("2 × V1=2990", csv);
            Assert.DoesNotContain("6000.", csv);                                   // vírgula decimal
        }

        [Fact]
        public void Barra_mista_usa_12_m_para_I_e_6_m_para_os_demais()
        {
            Apoio.Catalogo();
            var regra = FabReports.StockRule("Misto");
            Assert.Equal(12000, regra(Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I).Name));
            Assert.Equal(6000, regra(Catalog.AllProfiles.First(p => p.Shape == ShapeKind.L).Name));
            Assert.Equal(6000, FabReports.StockRule("6000")("qualquer"));
        }

        [Fact]
        public void Lista_de_compras_soma_barras_chapas_e_parafusos()
        {
            Apoio.Catalogo();
            var w = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I);
            var plan = CutPlan.Build(new[] { Pc("V1", 5000, 4, w.Name) }, _ => 12000, 5, 0);
            var parts = new List<PartData>
            {
                new PartData { Kind = PartKind.Chapa, Thickness = 12.5, AreaMm2 = 300 * 400, WeightKg = 11.8, Material = "A36" },
                new PartData { Kind = PartKind.Chapa, Thickness = 12.5, AreaMm2 = 300 * 400, WeightKg = 11.8, Material = "A36" },
                new PartData { Kind = PartKind.Parafuso, Group = "A325 3/4\" x 2\"", WeightKg = 0.3 },
                new PartData { Kind = PartKind.Parafuso, Group = "A325 3/4\" x 2\"", WeightKg = 0.3 },
                new PartData { Kind = PartKind.Parafuso, Group = "A325 3/4\" x 2\"", WeightKg = 0.3 },
            };
            var rows = Purchase.Build(plan, parts);
            var barra = rows.Single(r => r.Class == "Perfil");
            Assert.Equal(2, barra.Quantity); Assert.Equal(24 * w.KgM, barra.Kg, 3);
            var ch = rows.Single(r => r.Class == "Chapa");
            Assert.Equal(0.24, ch.Quantity, 6); Assert.Equal(23.6, ch.Kg, 6);
            Assert.Equal(3, rows.Single(r => r.Class == "Parafuso").Quantity);
            Assert.Contains("0,24;m²", Purchase.ToCsv(rows, "Obra"));
        }

        [Fact]
        public void NC1_tem_bloco_ST_com_perfil_comprimento_e_quantidade()
        {
            Apoio.Catalogo();
            var w = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I);
            var linhas = Nc1.Build("Galpão São João", "D-01", "V12", w, "ASTM A572 Gr.50", 3, 5987.5).Split(new[] { "\r\n" }, StringSplitOptions.None);
            Assert.Equal("ST", linhas[0]); Assert.StartsWith("**", linhas[1]); Assert.Equal("EN", linhas[linhas.Length - 2]);
            var d = linhas.Skip(2).Take(24).Select(l => l.Trim()).ToArray();
            Assert.Equal("Galpao Sao Joao", d[0]); Assert.Equal("V12", d[3]); Assert.Equal("3", d[5]); Assert.Equal("I", d[7]);
            Assert.Equal("5987.50", d[8]);
            Assert.Equal(w.D.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), d[9]);
            Assert.Equal(w.Tw.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), d[12]);
            Assert.All(linhas, l => Assert.True(l.All(c => c < 128)));
            Assert.Equal("M", Nc1.Code(ShapeKind.TR)); Assert.Equal("RO", Nc1.Code(ShapeKind.TC)); Assert.Equal("L", Nc1.Code(ShapeKind.L));
        }

        [Fact]
        public void DXF_de_chapa_tem_contorno_fechado_e_furos_com_raio()
        {
            var pl = PlateDxf.Parse("PL|-6|12.5|100,50;400,50;400,250;100,250|150,100,22;350,200,22");
            Assert.NotNull(pl); Assert.Equal(12.5, pl.Thickness);
            Assert.Equal(0, pl.Contour.Min(p => p[0])); Assert.Equal(300, pl.Contour.Max(p => p[0])); Assert.Equal(200, pl.Contour.Max(p => p[1]));
            Assert.Equal(50, pl.Holes[0][0]); Assert.Equal(50, pl.Holes[0][1]);
            string dxf = PlateDxf.Build(pl);
            Assert.Equal(4, dxf.Split(new[] { "VERTEX" }, StringSplitOptions.None).Length - 1);
            Assert.Equal(2, dxf.Split(new[] { "CIRCLE" }, StringSplitOptions.None).Length - 1);
            Assert.Contains("\r\n40\r\n11\r\n", dxf);                                // raio = 22 / 2
            Assert.EndsWith("0\r\nEOF\r\n", dxf);
            Assert.Null(PlateDxf.Parse("CY|10|0,0,0|50")); Assert.Null(PlateDxf.Parse("PL|0|6|0,0;1,0;1,1&PL|0|6|0,0;1,0;1,1"));
        }

        static MemberSnap Ms(string h, string prof, double x1, double y1, double z1, double x2, double y2, double z2) =>
            new MemberSnap { Handle = h, X1 = x1, Y1 = y1, Z1 = z1, X2 = x2, Y2 = y2, Z2 = z2, Data = new MemberData { Profile = prof, Justify = Justify.Centro, Length = 0 } };

        [Fact]
        public void Colisao_acha_cruzamento_e_separa_encontro_de_ponta()
        {
            Apoio.Catalogo();
            string w = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I && p.D >= 200 && p.D <= 260).Name;
            double d = Catalog.Find(w).D;
            var a = Clash.BoxOf(Ms("A", w, 0, 0, 3000, 6000, 0, 3000));          // viga em X
            var b = Clash.BoxOf(Ms("B", w, 3000, -2000, 3000, 3000, 2000, 3000)); // cruza no meio, mesmo nível
            var c = Clash.BoxOf(Ms("C", w, 3000, -2000, 3000 + d + 50, 3000, 2000, 3000 + d + 50));   // passa por cima, com 50 mm de folga
            var e = Clash.BoxOf(Ms("E", w, 0, 0, 0, 0, 0, 3000));                 // pilar terminando na ponta da viga A
            Assert.True(Clash.Depth(a, b) > 50);
            Assert.Equal(0, Clash.Depth(a, c));
            var hits = Clash.Find(new[] { a, b, c, e }, 10);
            var cruz = Assert.Single(hits.Where(h => !h.AtEnd));
            Assert.Equal("A", cruz.A.Handle); Assert.Equal("B", cruz.B.Handle);
            Assert.Contains(hits, h => h.AtEnd && h.A.Handle == "A" && h.B.Handle == "E");
            // tolerância alta: some o cruzamento raso
            Assert.Empty(Clash.Find(new[] { a, c }, 0));
        }

        [Fact]
        public void Colisao_respeita_o_alinhamento_pelo_topo()
        {
            Apoio.Catalogo();
            string w = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I && p.D >= 200 && p.D <= 260).Name;
            double d = Catalog.Find(w).D;
            var topo = Ms("A", w, 0, 0, 3000, 6000, 0, 3000); topo.Data.Justify = Justify.Topo;      // a seção fica abaixo da linha
            var acima = Clash.BoxOf(Ms("B", w, 3000, -2000, 3000 + d / 2 + 5, 3000, 2000, 3000 + d / 2 + 5));   // centro: encosta 5 mm acima da linha
            Assert.Equal(0, Clash.Depth(Clash.BoxOf(topo), acima));
            Assert.True(Clash.Depth(Clash.BoxOf(Ms("A", w, 0, 0, 3000, 6000, 0, 3000)), acima) > 20);
        }

        [Fact]
        public void Parafusos_sobrepostos_sao_agrupados()
        {
            PartSnap B(string h, double x, double y, double z) => new PartSnap { Handle = h, X = x, Y = y, Z = z, Data = new PartData { Kind = PartKind.Parafuso } };
            var g = Clash.OverlappingBolts(new[] { B("1", 0, 0, 0), B("2", 0.4, 0, 0), B("3", 80, 0, 0), B("4", 0, 0.2, 0.3) });
            Assert.Equal(new[] { "1", "2", "4" }, Assert.Single(g).OrderBy(x => x).ToArray());
        }
    }
}
