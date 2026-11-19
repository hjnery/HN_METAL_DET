using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>D-05: a vista frontal da treliça (HN_DES_TRELICA) sai com os painéis e as alturas cotados.</summary>
    public class VistaTrelicaTests
    {
        public static List<SheetView> Vistas(out ModelSnapshot s)
        {
            s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var pick = s.Members.First(m => Roles.Of(m.Data) == Roles.Diagonal);
            return SheetPlanner.TrussViews(s, pick.Handle, out _);
        }

        [Fact]
        public void Paineis_cotados_um_a_um()
        {
            var v = Vistas(out _).First(x => x.Title.EndsWith("VISTA FRONTAL") && !x.Title.Contains("DETALHE"));
            var horiz = v.Dims.Where(d => d[5] < 0.5).Select(d => Math.Abs(d[2] - d[0])).ToList();
            int paineis = horiz.Count(l => Math.Abs(l - 639.8) < 3);        // (17 500 - 2 x 112,5) / 27
            Assert.True(paineis >= 25 && horiz.Count <= 32, $"cotas de painel encontradas: {paineis} de 27 (cotas horizontais: {horiz.Count})");
        }

        [Fact]
        public void Alturas_entre_eixos_e_fora_a_fora()
        {
            var v = Vistas(out _).First(x => x.Title.EndsWith("VISTA FRONTAL") && !x.Title.Contains("DETALHE"));
            var vert = v.Dims.Where(d => d[5] > 0.5).Select(d => Math.Round(Math.Abs(d[3] - d[1]))).ToList();
            Assert.Contains(1250.0, vert);      // entre eixos dos banzos
            Assert.Contains(1300.0, vert);      // fora a fora (TRELICA_130)
            Assert.DoesNotContain(vert, h => h > 20 && h < 200);            // sem cotas soltas de 85 / 116
        }

        [Fact]
        public void Escala_da_serie_e_textos_do_padrao()
        {
            foreach (var v in Vistas(out _)) Assert.Contains(v.Scale, ScaleStd.Series);
            Assert.Equal(5.0, DrawStd.TxCota); Assert.Equal(10.0, DrawStd.TxTitulo);
        }
    }
}
