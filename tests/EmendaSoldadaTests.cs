using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>T-21: HN_EMENDA em U dobrado cria a tala soldada por dentro da alma (a mesma do assistente de treliças).</summary>
    public class EmendaSoldadaTests
    {
        [Fact]
        public void Tala_fica_por_dentro_da_alma_no_ponto_pedido()
        {
            Apoio.Catalogo();
            string handle = null; PartData pd = null; MemberGeo g = null;
            var s = Apoio.Rodar((db, tr) =>
            {
                g = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = "U 150x60x3", Material = "ASTM A36", Role = Roles.BanzoInf },
                    new Point3d(0, 0, 3000), new Point3d(8000, 0, 3000)));
                handle = g.Handle;
                pd = TrussKit.SplicePlate(db, tr, g, g.Profile, -g.X, g.Y, g.Z, g.At(0, g.YMid, 3000));
            });
            var tala = Assert.Single(s.Parts.Where(p => p.Data.ConnType == ChordSplice.ConnType));
            Assert.Equal(handle, tala.Data.Hosts);
            ChordSplice.Plate(g.Profile, out double t, out double w, out double len);
            Assert.Equal(t, tala.Data.Thickness, 2);
            // origem da tala: meia tala antes do ponto, meia largura abaixo do meio da alma, com a face encostada por dentro da alma (lado -X)
            double almaDentro = g.Profile.Bf / 2 - g.Profile.T;
            Point3d esperado = g.At(0, g.YMid, 3000) - g.X * (almaDentro - t) - g.Y * (w / 2) - g.Z * (len / 2);
            Assert.Equal(esperado.X, tala.X, 0); Assert.Equal(esperado.Y, tala.Y, 0); Assert.Equal(esperado.Z, tala.Z, 0);
            Assert.Equal(w * len, tala.Data.AreaMm2, 0);
        }

        [Theory]
        [InlineData(8000, 300, false)]
        [InlineData(8000, 7700, false)]
        [InlineData(8000, 600, true)]
        [InlineData(8000, 4000, true)]
        public void Ponto_da_emenda_respeita_o_menor_trecho_de_barra(double comprimento, double z, bool aceita)
        {
            Assert.Equal(aceita, ChordSplice.CheckAt(comprimento, z) == null);
        }

        [Fact]
        public void Emenda_perto_do_no_e_medida()
        {
            V3 a = new V3(0, 0, 0), b = new V3(6000, 0, 0);
            var pontas = new[] { new V3(1500, 0, 45), new V3(1500, 0, 1000), new V3(3000, 0, 60) };   // a 2ª é a outra ponta do montante: não chega no banzo
            Assert.Equal(100, ChordSplice.NodeDistance(a, b, 1600, pontas), 3);
            Assert.Equal(750, ChordSplice.NodeDistance(a, b, 2250, pontas), 3);
            Assert.True(double.IsPositiveInfinity(ChordSplice.NodeDistance(a, b, 1600, new[] { new V3(1600, 0, 900) })));
        }
    }
}
