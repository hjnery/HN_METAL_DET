using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>D-01 / D-02: o desenho de peça trata a treliça como UMA peça, com as vistas na posição certa.</summary>
    public class PecasTests
    {
        [Fact]
        public void Uma_trelica_vira_uma_peca_so()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var set = SheetPlanner.Plan(s, "A1");
            var titulos = set.Pages.SelectMany(pg => pg.Views).Select(v => v.Title).Where(t => t.StartsWith("TRELIÇA")).ToList();
            Assert.NotEmpty(titulos);
            Assert.All(titulos, t => Assert.StartsWith("TRELIÇA TR1", t));
            Assert.DoesNotContain(titulos, t => t.Contains("UNID"));           // é uma treliça só
        }

        [Fact]
        public void Vista_frontal_da_peca_tem_banzos_diagonais_e_montantes()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var set = SheetPlanner.Plan(s, "A1");
            var v = set.Pages.SelectMany(pg => pg.Views).First(x => x.Title.StartsWith("TRELIÇA TR1") && x.Title.Contains("FRONTAL"));
            Assert.Equal(s.Members.Count, v.OnlyMembers.Count);                // 2 banzos + 2 fechamentos + 52 + 54
            // deitada: muito mais larga que alta
            var bb = Draw2D.Bounds(v.Prims);
            Assert.True(bb[2] - bb[0] > 5 * (bb[3] - bb[1]));
        }

        [Fact]
        public void Vista_lateral_da_peca_e_o_corte_transversal()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var set = SheetPlanner.Plan(s, "A1");
            var v = set.Pages.SelectMany(pg => pg.Views).First(x => x.Title.StartsWith("TRELIÇA TR1") && x.Title.Contains("LATERAL"));
            var bb = Draw2D.Bounds(v.Prims);
            Assert.True(bb[3] - bb[1] < 2500, $"altura da vista lateral = {bb[3] - bb[1]:0} mm (a treliça tem 1 300)");
            Assert.True(bb[2] - bb[0] < 800, $"largura da vista lateral = {bb[2] - bb[0]:0} mm");
        }
    }
}
