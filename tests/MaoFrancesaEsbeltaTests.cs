using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    /// <summary>
    /// Treliça alta: a mão-francesa a 45° passa de L/r 200. O assistente a põe mais em pé (até 2:1) e avisa quando nem assim cabe.
    /// </summary>
    public class MaoFrancesaEsbeltaTests
    {
        static double Lmax => KneeSlender.Limit * SectionGeometry.Props(Catalog.Find("L 2\" x 3/16\"")).rmin;

        [Fact]
        public void Regra_mais_em_pe_so_o_necessario()
        {
            Apoio.Catalogo();
            Func<double, Func<double, double>> comp = rise => a => Math.Sqrt(a * a + rise * rise);
            var k = new KneeSlender("L 2\" x 3/16\"");
            Assert.Equal(1200, k.Reach(1200, 1200, comp(1200)));              // 1,70 m: cabe a 45°, não mexe
            double a = k.Reach(1700, 1700, comp(1700));                         // 2,40 m a 45°: fica mais em pé
            Assert.InRange(a, 850, 1699); Assert.True(comp(1700)(a) <= Lmax); Assert.True(comp(1700)(a + 25) > Lmax);
            Assert.Equal(2100, k.Reach(2100, 2100, comp(2100)));              // nem em pé cabe: fica a 45° e avisa
            Assert.Equal(1, k.Steeper); Assert.Equal(1, k.Failed);
            Assert.Contains("L/r > 200", k.Warning());
            Assert.Null(new KneeSlender("L 2\" x 3/16\"").Warning());
        }

        static ModelSnapshot Galpao(double h0, out ShedBuilder b)
        {
            Apoio.Catalogo(); ShedBuilder sb = null;
            var s = Apoio.Rodar((db, tr) => { var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)"; p.Set("h0", h0); sb = new ShedBuilder(db, tr, p); sb.Build(); });
            b = sb; return s;
        }

        [Fact]
        public void Trelica_de_600_no_apoio_todas_as_maos_francesas_cabem()
        {
            var s = Galpao(600, out var b);
            var mf = s.Members.Where(m => m.Data.Role == Roles.MaoFrancesa).ToList();
            Assert.Equal(96, mf.Count);
            Assert.All(mf, m => Assert.True(m.Data.Length <= Lmax + 1, $"{m.Data.Length:0} mm"));
            Assert.DoesNotContain(b.Problems, x => x.Contains("L/r >"));
        }

        [Fact]
        public void Trelica_padrao_de_1000_avisa_as_que_nao_cabem()
        {
            var s = Galpao(1000, out var b);
            var mf = s.Members.Where(m => m.Data.Role == Roles.MaoFrancesa).ToList();
            Assert.Equal(96, mf.Count);
            int fora = mf.Count(m => m.Data.Length > Lmax + 1);
            Assert.Equal(32, fora);                                             // só as vizinhas da cumeeira (treliça com mais de 2 m)
            Assert.True(b.Problems.Any(x => x.StartsWith("32 mão(s)-francesa(s)") && x.Contains("L 3\" x 3/16\"")), string.Join(" | ", b.Problems));
        }

        [Fact]
        public void Galpao_trelicado_padrao_sai_sem_aviso_e_sem_erro_na_auditoria()
        {
            Apoio.Catalogo(); Database d = null; ShedBuilder sb = null;
            Apoio.Rodar((db, tr) => { d = db; var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)"; Assert.Equal(600, p.Num("h0")); sb = new ShedBuilder(db, tr, p); sb.Build(); });
            Assert.DoesNotContain(sb.Problems, x => x.Contains("L/r >"));
            var erros = AuditRunner.Run(d, out _, out _).Where(i => i.Severity == Severity.Erro).ToList();
            Assert.True(erros.Count == 0, string.Join(" | ", erros.Select(e => e.Title + " :: " + e.Detail)));
        }

        /// <summary>T-29, decisão do dono (18/12/2026): sobre treliça o frechal acompanha a inclinação e recebe o suporte das terças.</summary>
        [Fact]
        public void Frechal_sobre_trelica_acompanha_a_inclinacao_e_recebe_suporte_de_terca()
        {
            var s = Galpao(600, out var b);
            var fr = s.Members.Where(m => m.Data.Role == Roles.Frechal).ToList();
            Assert.NotEmpty(fr);
            double graus = System.Math.Atan(0.10) * 180 / System.Math.PI;
            Assert.All(fr, m => Assert.Equal(graus, System.Math.Abs(m.Data.RotationDeg), 2));
            Assert.Contains(fr, m => m.Data.RotationDeg > 0); Assert.Contains(fr, m => m.Data.RotationDeg < 0);   // um lado sobe, o outro desce
            int porticos = fr.Count / 2 + 1;
            Assert.Equal(2 * porticos, b.Count["Suportes de frechal"]);
            // decisão do dono (18/12/2026, teste no ZWCAD): o frechal fica por fora da ponta da treliça, sem entrar no banzo
            // inferior nem no montante de ponta, que nascem no eixo do pilar (y = 0 e y = largura)
            double larg = s.Members.Where(m => m.Data.Role == Roles.BanzoInf).Max(m => System.Math.Max(m.Y1, m.Y2));
            double meia = 30 * System.Math.Cos(graus * System.Math.PI / 180);
            Assert.All(fr, m => Assert.True(m.Y1 + meia <= -9.5 || m.Y1 - meia >= larg + 9.5, $"frechal em y = {m.Y1}"));
        }

        [Fact]
        public void Frechal_sobre_viga_de_alma_cheia_nao_muda()
        {
            Apoio.Catalogo(); ShedBuilder sb = null;
            var s = Apoio.Rodar((db, tr) => { sb = new ShedBuilder(db, tr, ShedDef.Defaults()); sb.Build(); });
            Assert.All(s.Members.Where(m => m.Data.Role == Roles.Frechal), m => Assert.Equal(0, m.Data.RotationDeg, 3));
            Assert.False(sb.Count.ContainsKey("Suportes de frechal"));
        }
        [Fact]
        public void Sem_telha_escolhida_nao_ha_erro_de_vao_de_telha()
        {
            // visto no ZWCAD: com "Não desenhar" saía "Espaçamento das terças maior que o vão estimado da telha TP 25/1020" (a primeira do catálogo)
            Apoio.Catalogo();
            var p = ShedDef.Defaults(); p["telha"] = "Não desenhar"; p.Set("smax", 1700);
            Assert.DoesNotContain(ShedDef.Check(p), c => c.Text.Contains("vão estimado da telha"));
            var c2 = CoverDef.Defaults(); c2["telha"] = "Não desenhar"; c2.Set("smax", 1700);
            Assert.DoesNotContain(CoverDef.Check(c2), c => c.Text.Contains("vão estimado da telha"));
            // com telha escolhida o erro continua
            p["telha"] = Catalog.RoofSheets.First(r => r.MaxSpan > 0 && r.MaxSpan < 1700).Name;
            Assert.Contains(ShedDef.Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("vão estimado da telha"));
        }
    }
}
