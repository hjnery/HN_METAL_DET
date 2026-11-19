using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>Etapa 3: opções do gerador que vieram da comparação com GALPÃO, BK e TRELICA_130.</summary>
    public class GeradorTests
    {
        static ConnParams UmaAgua()
        {
            Apoio.Catalogo();
            var p = CoverDef.Defaults(); p.Set("ntrel", 1); p["escopo"] = CoverDef.Scopes[1]; p.Set("apGerar", false); p["apoio"] = CoverDef.Supports[0];
            p["vaos"] = "9830"; p["forma"] = "1 água"; p.Set("incl", 5.086); p.Set("h0", 300); p.Set("painel", 655.33);
            p["bs"] = "U 100x50x3,75"; p["bi"] = "U 100x50x3,75"; p["diag"] = "Ue 75x40x15x2,00"; p.Set("montIgual", true);
            return p;
        }
        // +1: o topo da diagonal está do lado do fim do vão; -1: do lado do início
        static int[] Sentidos(ModelSnapshot s) => s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal).OrderBy(m => Math.Min(m.Y1, m.Y2))
            .Select(m => { bool aTop = m.Z1 > m.Z2; double yTop = aTop ? m.Y1 : m.Y2, yBot = aTop ? m.Y2 : m.Y1; return Math.Sign(yTop - yBot); }).ToArray();

        [Fact]
        public void N02_Pratt_inverte_no_meio_e_sentido_unico_nao()
        {
            var p = UmaAgua(); p["trel"] = "Pratt";
            Assert.Equal(2, Sentidos(Apoio.Gerar(p, out _)).Distinct().Count());
            p["trel"] = CoverDef.TrussTypes[3];
            var a = Sentidos(Apoio.Gerar(p, out _)); Assert.Equal(15, a.Length); Assert.All(a, x => Assert.Equal(1, x));
            p["trel"] = CoverDef.TrussTypes[4];
            Assert.All(Sentidos(Apoio.Gerar(p, out _)), x => Assert.Equal(-1, x));
        }

        [Fact]
        public void N01_Montante_sobre_o_apoio_com_o_perfil_do_banzo()
        {
            Apoio.Catalogo();
            var p = CoverDef.Defaults(); p.Set("ntrel", 1); p["escopo"] = CoverDef.Scopes[1]; p.Set("apGerar", false); p["apoio"] = CoverDef.Supports[0];
            p["sistema"] = CoverDef.Systems[1]; p["vaos"] = "14900"; p.Set("balE", 600); p.Set("balD", 600); p["forma"] = "2 águas"; p.Set("incl", 7.92); p.Set("h0", 552); p.Set("painel", 745);
            p["bs"] = "U 125x50x6"; p["bi"] = "U 125x50x6"; p["diag"] = "L 1 1/2\" x 1/8\""; p.Set("montIgual", true); p.Set("emenda", false);
            int U(ModelSnapshot s) => s.Members.Count(m => Roles.Of(m.Data) == Roles.Montante && m.Data.Profile == "U 125x50x6");
            int L2(ModelSnapshot s) => s.Members.Count(m => Roles.Of(m.Data) == Roles.Montante && m.Data.Profile.StartsWith("L "));
            var s0 = Apoio.Gerar(p, out _);
            Assert.Equal(2, U(s0)); Assert.Equal(42, L2(s0));
            p.Set("postApoio", true);
            var s1 = Apoio.Gerar(p, out _);
            Assert.Equal(4, U(s1)); Assert.Equal(38, L2(s1));           // como no relatório do GALPÃO: 4 U e 19 montantes em 2L
        }

        [Fact]
        public void G01_Altura_fora_a_fora_e_recuo_do_no_reproduzem_a_TRELICA_130()
        {
            // referência: 1 300 fora a fora; chapas a 17 700 uma da outra; nós extremos a 100 mm das chapas; 27 painéis de 648,15
            var p = Apoio.Trelica130();
            p.Set("h0", 1300); p.Set("h0Fora", true); p.Set("recuoNo", 100);
            p["vaos"] = (17700 + 200 + 2 * 12.5).ToString(System.Globalization.CultureInfo.InvariantCulture);   // entre eixos dos pilares de 200 + chapas de 12,5
            var s = Apoio.Gerar(p, out _);
            var bs = s.Members.Single(m => Roles.Of(m.Data) == Roles.BanzoSup); var bi = s.Members.Single(m => Roles.Of(m.Data) == Roles.BanzoInf);
            Assert.Equal(1250, bs.Z1 - bi.Z1, 1);                                   // entre eixos
            Assert.Equal(17700, bs.Data.Length, 1); Assert.Equal(17700, bi.Data.Length, 1);   // banzos de chapa a chapa
            var monts = s.Members.Where(m => Roles.Of(m.Data) == Roles.Montante && m.Data.Profile.StartsWith("L ")).Select(m => Math.Round(m.Y1, 1)).Distinct().OrderBy(y => y).ToList();
            Assert.Equal(26, monts.Count);
            Assert.Equal(648.15, monts[1] - monts[0], 1);                           // painel da referência
            double y0 = Math.Min(bs.Y1, bs.Y2);
            Assert.Equal(100 + 648.15, monts[0] - y0, 0);                           // 1º montante a um painel do nó, que está a 100 da chapa
        }

        [Fact]
        public void G02_Aco_escolhido_vai_para_as_pecas_da_trelica()
        {
            var p = Apoio.Trelica130();
            Assert.Contains(Apoio.Gerar(p, out _).Members, m => m.Data.Profile == "U 150x50x3" && m.Data.Material.StartsWith("ZAR 345"));   // automático
            p["aco"] = "ASTM A36";                                              // o aço do relatório da TRELICA_130
            Assert.All(Apoio.Gerar(p, out _).Members, m => Assert.Equal("ASTM A36", m.Data.Material));
        }

        [Fact]
        public void N04_Galpao_trelicado_emenda_os_banzos()
        {
            Apoio.Catalogo();
            var p = ShedDef.Defaults(); p.Set("npor", 2); p["tipo"] = "Treliça (tesoura)";
            ShedBuilder b = null;
            var s = Apoio.Rodar((db, tr) => { b = new ShedBuilder(db, tr, p); b.Build(); });
            int talas = s.Parts.Count(x => x.Data.ConnType == ChordSplice.ConnType);
            Assert.True(talas >= 2 * 3, $"talas no galpão de 20 m com barra de 6 m: {talas}");     // por pórtico: inferior de 20 m (3) + superiores
            p.Set("emenda", false);
            Assert.Equal(0, Apoio.Rodar((db, tr) => { b = new ShedBuilder(db, tr, p); b.Build(); }).Parts.Count(x => x.Data.ConnType == ChordSplice.ConnType));
        }
    }
}
