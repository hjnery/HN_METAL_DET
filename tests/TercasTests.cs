using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    public class EspacamentoTercasTests
    {
        [Fact]
        public void Partes_iguais_do_que_sobra_fecham_a_agua()
        {
            var r = PurlinSpacing.Parse("280, 2*, 100", 1910);
            Assert.True(r.Ok, r.Error);
            Assert.Equal(new[] { 280.0, 1045, 1810 }, r.Pos.ToArray());
            Assert.Equal("3 linha(s) de terças · água 1910 mm · 1ª a 280 do beiral · entre terças: 2×765 · última a 100 da ponta de cima", r.Summary());
        }

        [Fact]
        public void Sem_partes_iguais_sai_uma_terca_no_fim_de_cada_espaco()
        {
            var r = PurlinSpacing.Parse("300; 6*1500; 800", 12000);
            Assert.Equal(8, r.Pos.Count);
            Assert.Equal(300, r.Pos[0]); Assert.Equal(1800, r.Pos[1]); Assert.Equal(10100, r.Pos[7]);
        }

        [Theory]
        [InlineData("0; 4*; 0", 6000, new[] { 0.0, 1500, 3000, 4500, 6000 })]     // terça nas duas pontas
        [InlineData("-200; 2*1000", 3000, new[] { -200.0, 800, 1800 })]            // terça antes do beiral
        [InlineData("150 3x 150", 3300, new[] { 150.0, 1150, 2150, 3150 })]        // espaço como separador e x no lugar de *
        [InlineData("250,5; 1*; 0", 1000, new[] { 250.5, 1000 })]                  // vírgula decimal
        public void Variacoes_da_lista(string expr, double agua, double[] esperado)
        {
            var r = PurlinSpacing.Parse(expr, agua);
            Assert.True(r.Ok, r.Error);
            Assert.Equal(esperado.Length, r.Pos.Count);
            for (int i = 0; i < esperado.Length; i++) Assert.Equal(esperado[i], r.Pos[i], 2);
        }

        [Theory]
        [InlineData("", "Escreva")]
        [InlineData("300; abc", "Não entendi")]
        [InlineData("2*; 3*", "Só um item")]
        [InlineData("1500; 2*; 1500", "não sobra")]
        [InlineData("300; -100", "negativo")]
        public void Erros_explicados(string expr, string trecho)
        {
            var r = PurlinSpacing.Parse(expr, 2000);
            Assert.False(r.Ok); Assert.Contains(trecho, r.Error);
        }

        [Fact]
        public void Janela_propoe_espacos_pela_agua_e_confere()
        {
            Apoio.Catalogo();
            var p = PurlinDef.Defaults(6300, "5000;5000", 10);
            Assert.Equal("150; 4*; 150", p["esp"]);
            var r = PurlinDef.Check(p);
            Assert.DoesNotContain(r, c => c.Level == CheckLevel.Erro);
            Assert.Contains(r, c => c.Text.Contains("5 linha(s)") && c.Text.Contains("4×1500"));
            Assert.Contains(r, c => c.Text.Contains("3 apoios") && c.Text.Contains("10 terça(s)"));
            p["esp"] = "x"; Assert.Contains(PurlinDef.Check(p), c => c.Level == CheckLevel.Erro && c.Block);   // a janela não deixa lançar
        }
    }
}
