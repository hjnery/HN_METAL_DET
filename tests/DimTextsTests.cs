using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>2.20.1: textos das cotas pequenas em cadeia não se cobrem.</summary>
    public class DimTextsTests
    {
        static bool Cobre(double[] a, double[] b) => a[0] < b[2] && a[2] > b[0] && a[1] < b[3] && a[3] > b[1];
        static double[] Caixa(double[] c, string t, bool vert)
        {
            double w = DrawStd.TextW(t, DrawStd.TxCota), h = DrawStd.TxCota;
            return vert ? new[] { c[0] - h / 2, c[1] - w / 2, c[0] + h / 2, c[1] + w / 2 } : new[] { c[0] - w / 2, c[1] - h / 2, c[0] + w / 2, c[1] + h / 2 };
        }

        [Fact]
        public void Cota_que_cabe_fica_onde_o_cad_poe()
        {
            var d = new DimTexts();
            Assert.Null(d.Place(0, 0, 60, 0, -10, false, null, 20, DrawStd.TxCota));     // 1200 em 60 mm de papel
            Assert.Equal(0, d.Movidas);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Quatro_cotas_pequenas_seguidas_nao_se_cobrem(bool vert)
        {
            // 25 / 24 / 25 / 24 mm na escala 1:20: trechos de 1,25 mm de papel, texto bem mais largo que o trecho
            var d = new DimTexts(); var caixas = new List<double[]>(); double x = 0;
            foreach (double v in new[] { 25.0, 24, 25, 24 })
            {
                double x2 = x + v / 20;
                var c = vert ? d.Place(0, x, 0, x2, -10, true, null, 20, DrawStd.TxCota) : d.Place(x, 0, x2, 0, -10, false, null, 20, DrawStd.TxCota);
                Assert.NotNull(c);
                caixas.Add(Caixa(c, v.ToString("0"), vert));
                x = x2;
            }
            for (int i = 0; i < caixas.Count; i++)
                for (int j = i + 1; j < caixas.Count; j++)
                    Assert.False(Cobre(caixas[i], caixas[j]), $"textos {i} e {j} se cobrem");
            Assert.Equal(4, d.Movidas);
            Assert.Equal(0, d.SemLugar);
        }

        [Fact]
        public void Cota_pequena_ao_lado_de_cota_grande_nao_cobre_o_texto_dela()
        {
            var d = new DimTexts();
            Assert.Null(d.Place(0, 0, 14, 0, -10, false, null, 20, DrawStd.TxCota));       // 280: cabe, fica acima da linha
            var c = d.Place(14, 0, 15.2, 0, -10, false, null, 20, DrawStd.TxCota);         // 24: não cabe
            Assert.NotNull(c);
            var grande = new[] { 7 - DrawStd.TextW("280", DrawStd.TxCota) / 2, -10 + DrawStd.DimTxtGap, 7 + DrawStd.TextW("280", DrawStd.TxCota) / 2, -10 + DrawStd.DimTxtGap + DrawStd.TxCota };
            Assert.False(Cobre(Caixa(c, "24", false), grande));
        }
        [Fact]
        public void Cota_total_nao_fica_embaixo_da_cota_pequena_que_desceu()
        {
            // visto no ZWCAD (pranchas de detalhes, 1:10): cadeia 31 / 70 / 31 e, 8 mm abaixo, a cota total 132.
            // O "70" descia para baixo da linha dele e a total, que cabe, ficava no lugar padrão: um em cima do outro.
            var d = new DimTexts(); var caixas = new List<double[]>(); double x = 0;
            foreach (double v in new[] { 31.0, 70, 31 })
            {
                var c = d.Place(x, 0, x + v / 10, 0, -10, false, null, 10, DrawStd.TxCota);
                Assert.NotNull(c);
                caixas.Add(Caixa(c, v.ToString("0"), false));
                x += v / 10;
            }
            var total = d.Place(0, 0, 13.2, 0, -18, false, null, 10, DrawStd.TxCota);
            Assert.NotNull(total);                                    // saiu do lugar padrão
            caixas.Add(Caixa(total, "132", false));
            for (int i = 0; i < caixas.Count; i++)
                for (int j = i + 1; j < caixas.Count; j++)
                    Assert.False(Cobre(caixas[i], caixas[j]), $"textos {i} e {j} se cobrem");
            Assert.Equal(0, d.SemLugar);
        }
    }
}
