using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>T-13: a largura dos textos das pranchas segue a métrica da Arial (no ZWCAD as notas passavam da borda).</summary>
    public class TextoPranchaTests
    {
        [Fact]
        public void Largura_bate_com_a_Arial_do_estilo_HN_TEXTO()
        {
            // "ESCALA" em Arial: 667+667+722+667+556+667 = 3946 milésimos do corpo; altura do texto = 0,716 do corpo; fator 0,9
            double esperado = 3.946 / 0.716 * 0.9 * 5;
            Assert.InRange(DrawStd.TextW("ESCALA", 5), esperado, esperado * 1.04);
            // maiúsculas são bem mais largas que a média antiga de 0,66 por caractere
            Assert.True(DrawStd.TextW("NOTAS GERAIS", 3.5) > 12 * 3.5 * 0.66 * 1.15);
            // acento não ocupa largura
            Assert.Equal(DrawStd.TextW("LIGACAO", 5), DrawStd.TextW("LIGAÇÃO", 5), 6);
            Assert.Equal(0, DrawStd.TextW("", 5));
        }

        [Fact]
        public void Quebra_de_linha_respeita_a_largura_da_coluna()
        {
            string nota = "TODAS AS SOLDAS DE FILETE DEVEM SER CONTÍNUAS, COM ELETRODO E70XX, SALVO INDICAÇÃO EM CONTRÁRIO NOS DETALHES.";
            var linhas = DrawStd.WrapW(nota, 3.5, 90);
            Assert.True(linhas.Count >= 3);
            Assert.All(linhas, l => Assert.True(DrawStd.TextW(l, 3.5) <= 90, l));
            Assert.Equal(nota, string.Join(" ", linhas));
            Assert.EndsWith("…", DrawStd.FitW(nota, 3.5, 40)); Assert.True(DrawStd.TextW(DrawStd.FitW(nota, 3.5, 40), 3.5) <= 40);
            Assert.Equal("CH 6,3", DrawStd.FitW("CH 6,3", 3.5, 40));
        }

        [Fact]
        public void Largura_calculada_bate_com_a_medida_no_ZWCAD()
        {
            // medidas tiradas no ZWCAD 2025 (PC-01) com fator de largura 1; as pranchas gravam 0,9 em cada texto
            var dir = System.AppContext.BaseDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(dir, "tests", "dados"))) dir = System.IO.Path.GetDirectoryName(dir);
            var linhas = System.IO.File.ReadAllLines(System.IO.Path.Combine(dir, "tests", "dados", "pranchas_zwcad_2_10_3", "larguras_arial.tsv"))
                .Where(l => !l.StartsWith("#") && l.Contains("\t")).Select(l => l.Split('\t')).ToList();
            Assert.True(linhas.Count > 800);
            foreach (var a in linhas)
            {
                double real = double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) * DrawStd.TxFator;
                if (real <= 0) continue;
                double calc = DrawStd.TextW(a[0], 1);
                Assert.True(calc >= real * 0.995, $"texto mais largo que o calculado: [{a[0]}] real {real:F3} calc {calc:F3}");
                Assert.True(calc <= real * 1.06, $"folga demais: [{a[0]}] real {real:F3} calc {calc:F3}");
            }
        }
    }
}
