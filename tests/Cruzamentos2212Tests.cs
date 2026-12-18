using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>2.20.12: cruzamentos de peças achados na regressão no ZWCAD (HN_TESTE_REGRESSAO, 18/12/2026).</summary>
    public class Cruzamentos2212Tests
    {
        [Fact]
        public void Vigas_da_cumeeira_saem_cortadas_no_plano_vertical_da_chapa()
        {
            Apoio.Catalogo();
            var s = Apoio.Rodar((db, tr) => new ShedBuilder(db, tr, ShedDef.Defaults()).Build());
            var vigas = s.Members.Where(m => m.Data.Kind == MemberKind.Viga && (m.Data.Profile ?? "").StartsWith("W310x32")).ToList();
            Assert.Equal(18, vigas.Count);
            Assert.All(vigas, m => Assert.Contains(EndCuts.Parse(m.Data.EndCuts), c => c.Kind == 'P' && Math.Abs(c.Nz) < 0.9995));
        }
    }
}
