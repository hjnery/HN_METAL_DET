using System;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>I-01: o STP do CYPE 3D com o modelo de projeto (LOCATED_PART) é lido.</summary>
    public class CisTests
    {
        [Fact]
        public void TRELICA_130_stp_le_as_cinco_pecas()
        {
            Apoio.Catalogo();
            var m = CisModel.Read(Apoio.Dado("TRELICA_130.stp"));
            Assert.Equal(5, m.Bars.Count);
            var L = m.Bars.Select(b => Math.Round(Math.Sqrt(Math.Pow(b.N2.X - b.N1.X, 2) + Math.Pow(b.N2.Y - b.N1.Y, 2) + Math.Pow(b.N2.Z - b.N1.Z, 2)))).OrderBy(x => x).ToArray();
            Assert.Equal(new[] { 100.0, 1300, 1300, 17600, 17700 }, L);
        }

        [Fact]
        public void Pecas_na_posicao_do_modelo()
        {
            Apoio.Catalogo();
            var m = CisModel.Read(Apoio.Dado("TRELICA_130.stp"));
            var sup = m.Bars.Single(b => Math.Abs(Math.Abs(b.N2.Y - b.N1.Y) - 17700) < 1);     // banzo superior
            Assert.Equal(1286.1, sup.N1.Z, 1); Assert.Equal(1286.1, sup.N2.Z, 1);
            Assert.Equal(-100, Math.Min(sup.N1.Y, sup.N2.Y), 1); Assert.Equal(17600, Math.Max(sup.N1.Y, sup.N2.Y), 1);
            var fech = m.Bars.Where(b => Math.Abs(Math.Abs(b.N2.Z - b.N1.Z) - 1300) < 1).ToList(); // fechamentos, em pé
            Assert.Equal(2, fech.Count);
        }

        [Fact]
        public void Perfil_e_material_vem_do_arquivo()
        {
            Apoio.Catalogo();
            var m = CisModel.Read(Apoio.Dado("TRELICA_130.stp"));
            Assert.All(m.Bars, b => Assert.Equal("U 150x50x3", b.Section?.Mapped));
            Assert.All(m.Bars, b => Assert.Equal("A-36", b.Material));
        }
    }
}
