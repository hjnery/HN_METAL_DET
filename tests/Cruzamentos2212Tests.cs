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

        [Fact]
        public void Suporte_do_frechal_na_trelica_fica_sobre_a_chapa_de_topo()
        {
            Apoio.Catalogo();
            var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)";
            var s = Apoio.Rodar((db, tr) => new ShedBuilder(db, tr, p).Build());
            var sup = s.Parts.Where(q => q.Data.ConnType == ConnectionDefs.PurlinCleat && (q.Data.Params ?? "").Contains("_apoioTopo")).ToList();
            Assert.NotEmpty(sup);
            // o apoio guardado é a chapa de topo, a mesma cota em todos os pórticos
            var cotas = sup.Select(q => ConnParams.Parse(q.Data.Params)["_apoioTopo"].Split(';')[2]).Distinct().ToList();
            Assert.Single(cotas);
        }

        [Fact]
        public void Primeira_terca_do_alma_cheia_se_afasta_o_preciso_da_chapa_de_extremidade()
        {
            Apoio.Catalogo();
            var p = ShedDef.Defaults();
            var L = new ShedLayout(p);
            // Ue 150x60 + cantoneira parafusada (aba 75): 30 + 75 = 105 na horizontal + 10 → 115 (era 100)
            Assert.Equal(115, ShedLayout.FirstPurlinGap(p, L.Alpha));
            Assert.Equal(L.DC / 2 + L.TKnee + 115, L.PurlinYLeft[0], 3);
            p.Set("lCleat", false);
            Assert.Equal(100, ShedLayout.FirstPurlinGap(p, L.Alpha));
        }

        [Fact]
        public void No_do_contravento_sai_da_linha_da_terca_para_dentro_do_painel()
        {
            Apoio.Catalogo();
            var p = ShedDef.Defaults();
            double s = ShedLayout.BraceNodeShift(p, true);
            Assert.True(s > 0);
            double ya = 1000, yb = 3000;
            ShedLayout.ShiftBraceNodes(ref ya, ref yb, s);
            Assert.Equal(1000 + s, ya, 6); Assert.Equal(3000 - s, yb, 6);
            double yc = 3000, yd = 1000;
            ShedLayout.ShiftBraceNodes(ref yc, ref yd, s);
            Assert.Equal(3000 - s, yc, 6);
            // painel curto: não mexe
            double ye = 1000, yf = 1000 + 2 * s;
            ShedLayout.ShiftBraceNodes(ref ye, ref yf, s);
            Assert.Equal(1000, ye, 6);
            Assert.Equal(0, ShedLayout.BraceNodeShift(p, false));
        }
    }
}
