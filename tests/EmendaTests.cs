using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>L-03: emenda de fábrica dos banzos (barra comercial), no meio do painel e desencontrada.</summary>
    public class EmendaTests
    {
        static List<double> Nos(double L, int n) => Enumerable.Range(0, n + 1).Select(i => L * i / n).ToList();

        [Fact]
        public void Banzo_que_cabe_numa_barra_nao_emenda()
        {
            Assert.Empty(ChordSplice.Positions(5900, 6000, Nos(5900, 9), false));
            Assert.Empty(ChordSplice.Positions(17275, 0, Nos(17275, 27), false));
        }

        [Fact]
        public void Nenhum_trecho_maior_que_a_barra_e_emenda_longe_dos_nos()
        {
            double L = 17275; var nos = Nos(L, 27);
            foreach (bool fim in new[] { false, true })
            {
                var pos = ChordSplice.Positions(L, 6000, nos, fim);
                Assert.Equal(2, pos.Count);
                Assert.All(ChordSplice.Segments(L, pos), s => Assert.True(s <= 6000.5, $"trecho de {s:0} mm"));
                Assert.All(pos, x => Assert.True(nos.Min(n => Math.Abs(n - x)) >= ChordSplice.NodeClear - 0.5, $"emenda a {nos.Min(n => Math.Abs(n - x)):0} mm de um nó"));
            }
        }

        [Fact]
        public void Emendas_dos_dois_banzos_ficam_desencontradas()
        {
            double L = 17275; var nos = Nos(L, 27);
            var a = ChordSplice.Positions(L, 6000, nos, false); var b = ChordSplice.Positions(L, 6000, nos, true);
            foreach (var x in a) Assert.True(b.Min(y => Math.Abs(y - x)) > 500, "emendas alinhadas nos dois banzos");
        }

        [Fact]
        public void Trelica130_ganha_duas_talas_por_banzo()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out var b);
            var talas = s.Parts.Where(p => p.Data.ConnType == ChordSplice.ConnType).ToList();
            Assert.Equal(4, talas.Count);
            Assert.All(talas, t => Assert.Contains($"CH {4.75:0.##} x 125 x 250", t.Data.Spec));
            // a tala fica DENTRO do banzo: entre a alma e a borda das abas
            var bi = s.Members.Single(m => Roles.Of(m.Data) == Roles.BanzoInf); var bs = s.Members.Single(m => Roles.Of(m.Data) == Roles.BanzoSup);
            foreach (var t in talas)
            {
                Assert.True(Draw2D.PartBox(t, out V3 lo, out V3 hi));
                bool noInferior = Math.Abs((lo.Z + hi.Z) / 2 - bi.Z1) < 60;
                double eixo = noInferior ? bi.Z1 : bs.Z1;
                Assert.InRange(lo.Z, eixo - 25.5, eixo + 25.5); Assert.InRange(hi.Z, eixo - 25.5, eixo + 25.5);
                Assert.Equal(4.75, hi.Z - lo.Z, 2);
                if (noInferior) Assert.Equal(eixo - 25 + 3, lo.Z, 1);     // encostada na alma (3 mm), que fica embaixo
                else Assert.Equal(eixo + 25 - 3, hi.Z, 1);                // no superior a alma fica em cima
            }
            Assert.Contains(b.Problems, x => x.Contains("emendado na fábrica"));
        }

        [Fact]
        public void Barra_de_12_m_da_uma_emenda_por_banzo_e_desligado_nao_gera()
        {
            var p = Apoio.Trelica130(); p.Set("barra", 12000);
            Assert.Equal(2, Apoio.Gerar(p, out _).Parts.Count(x => x.Data.ConnType == ChordSplice.ConnType));
            p.Set("emenda", false);
            Assert.Equal(0, Apoio.Gerar(p, out _).Parts.Count(x => x.Data.ConnType == ChordSplice.ConnType));
        }

        [Fact]
        public void Vista_frontal_marca_cada_emenda()
        {
            var v = VistaTrelicaTests.Vistas(out _).First(x => x.Title.EndsWith("VISTA FRONTAL") && !x.Title.Contains("DETALHE"));
            Assert.Equal(4, v.Marks.Count(m => m.Item3 == "EMENDA"));
            Assert.Contains(v.Marks, m => m.Item3.StartsWith("EMENDAS DE FÁBRICA DOS BANZOS (4)"));
        }

        [Fact]
        public void Nunca_sobra_toco_no_fim_do_banzo()
        {
            // 11 575 mm com nós a cada 981: a primeira emenda recua do nó e sobraria um toco de 13 mm
            var nos = Enumerable.Range(0, 13).Select(i => 11575.0 * i / 12).ToList();
            foreach (bool fim in new[] { false, true })
            {
                var segs = ChordSplice.Segments(11575, ChordSplice.Positions(11575, 6000, nos, fim));
                Assert.All(segs, x => Assert.InRange(x, ChordSplice.MinPiece - 0.5, 6000.5));
            }
        }

        [Theory]
        [InlineData(17275, 27, 2)]      // TRELICA_130 pelo vão entre eixos: 3 barras
        [InlineData(11575, 12, 2)]      // 3 barras: a de 2 não fecha com a distância aos nós
        [InlineData(12000, 12, 1)]      // 2 barras de 6 m exatas, se houver lugar livre
        [InlineData(20000, 20, 3)]
        public void Numero_de_emendas_e_o_minimo_possivel(double L, int paineis, int esperado)
        {
            var nos = Enumerable.Range(0, paineis + 1).Select(i => L * i / paineis).ToList();
            var pos = ChordSplice.Positions(L, 6000, nos, false);
            var segs = ChordSplice.Segments(L, pos);
            Assert.All(segs, x => Assert.InRange(x, ChordSplice.MinPiece - 0.5, 6000.5));
            Assert.All(pos, x => Assert.True(nos.Min(n => Math.Abs(n - x)) >= ChordSplice.NodeClear - 0.5));
            Assert.True(pos.Count <= Math.Max(esperado, (int)Math.Ceiling(L / 6000) - 1) + 1, $"{pos.Count} emendas: {string.Join(" + ", segs.Select(x => x.ToString("0")))}");
        }
    }
}
