using System;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>L-02 / D-06: o nó tem solda definida e detalhe próprio; a contraflecha vai para o desenho.</summary>
    public class NoDetalheTests
    {
        [Fact]
        public void Solda_minima_do_no_da_TRELICA_130()
        {
            Apoio.Catalogo();
            var w = TrussWeld.For(Catalog.Find("U 150x50x3"), Catalog.Find("L 2\" x 1/4\""), Math.PI / 2, 5);
            Assert.Equal(3, w.Leg);                  // menor espessura da junta = 3 mm (aba do banzo) -> filete mínimo 3 mm
            Assert.Equal(42, w.Along);               // 50 (aba) - 3 (alma) - 5 (folga)
            Assert.Equal(51, w.Across);              // largura da aba da cantoneira de 2"
        }

        [Fact]
        public void Detalhe_do_no_tipico_em_cima_e_embaixo_com_solda_e_excentricidade()
        {
            var vs = VistaTrelicaTests.Vistas(out _).Where(v => v.Title.Contains("NÓ TÍPICO")).ToList();
            Assert.Equal(2, vs.Count);
            Assert.Contains(vs, v => v.Title.Contains("SUPERIOR")); Assert.Contains(vs, v => v.Title.Contains("INFERIOR"));
            foreach (var v in vs)
            {
                Assert.True(v.Welds.Count >= 2, "um símbolo de solda para o montante e um para a diagonal");
                Assert.All(v.Welds, w => Assert.Equal(3, w[2]));
                Assert.Contains(v.Marks, m => m.Item3.StartsWith("e = "));
                double e = v.Dims.Where(d => d[5] < 0.5).Select(d => Math.Abs(d[2] - d[0])).DefaultIfEmpty(0).Max();
                Assert.InRange(e, 50, 80);           // excentricidade cotada
                Assert.Equal(5, v.Scale);
            }
        }

        [Fact]
        public void Vista_frontal_traz_a_nota_de_solda()
        {
            var v = VistaTrelicaTests.Vistas(out _).First(x => x.Title.EndsWith("VISTA FRONTAL") && !x.Title.Contains("DETALHE"));
            Assert.Contains(v.Marks, m => m.Item3.Contains("FILETE 3 mm"));
            Assert.DoesNotContain(v.Marks, m => m.Item3.Contains("CONTRAFLECHA"));     // sem contraflecha, sem nota
        }

        [Fact]
        public void Contraflecha_e_gravada_nos_banzos_e_vai_para_o_desenho()
        {
            var p = Apoio.Trelica130(); p.Set("contraflecha", 35);
            var s = Apoio.Gerar(p, out _);
            Assert.All(s.Members.Where(m => Roles.Of(m.Data) == Roles.BanzoSup || Roles.Of(m.Data) == Roles.BanzoInf), m => Assert.Equal(35, m.Data.Camber));
            Assert.All(s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal), m => Assert.Equal(0, m.Data.Camber));
            var pick = s.Members.First(m => Roles.Of(m.Data) == Roles.Diagonal);
            var v = SheetPlanner.TrussViews(s, pick.Handle, out _).First(x => x.Title.EndsWith("VISTA FRONTAL") && !x.Title.Contains("DETALHE"));
            Assert.Contains(v.Marks, m => m.Item3.Contains("CONTRAFLECHA: 35 mm"));
        }

        [Fact]
        public void Contraflecha_sobrevive_a_gravacao_no_desenho()
        {
            var m = new MemberData { Profile = "U 150x50x3", Camber = 35 };
            Assert.Equal(35, MemberData.FromDict(m.ToDict()).Camber);
        }
    }
}
