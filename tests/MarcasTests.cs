using System;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>D-03 / D-04: marcas únicas e lista de material por marca, conferida contra o modelo.</summary>
    public class MarcasTests
    {
        [Fact]
        public void Toda_barra_tem_marca_e_marca_igual_significa_peca_igual()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            Assert.All(s.Members, m => Assert.False(string.IsNullOrWhiteSpace(m.Data.Mark)));
            foreach (var g in s.Members.GroupBy(m => m.Data.Mark))
            {
                Assert.Single(g.Select(m => m.Data.Profile).Distinct());
                Assert.True(g.Max(m => m.Data.Length) - g.Min(m => m.Data.Length) < 1.0, $"marca {g.Key} com comprimentos diferentes");
            }
            // e peça diferente nunca repete marca
            Assert.Equal(s.Members.Select(m => Marks.Key(m.Data)).Distinct().Count(), s.Members.Select(m => m.Data.Mark).Distinct().Count());
        }

        [Fact]
        public void Trelica130_marcas_por_funcao()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            int N(string mark) => s.Members.Count(m => m.Data.Mark == mark);
            Assert.Equal(1, N("BS1")); Assert.Equal(1, N("BI1"));
            Assert.Equal(2, N("FE1"));
            Assert.Equal(52, N("MT1"));                                   // 26 montantes iguais, 2 cantoneiras cada
            Assert.Equal(54, s.Members.Count(m => m.Data.Mark.StartsWith("DG")));
        }

        [Fact]
        public void Marca_digitada_pelo_usuario_e_respeitada()
        {
            Apoio.Catalogo();
            var a = new MemberData { Profile = "U 150x50x3", Role = Roles.BanzoSup, Length = 6000, Mark = "X7" };
            var b = new MemberData { Profile = "U 150x50x3", Role = Roles.BanzoSup, Length = 6000 };
            var c = new MemberData { Profile = "U 150x50x3", Role = Roles.BanzoSup, Length = 5000 };
            Marks.Assign(new[] { a, b, c });
            Assert.Equal("X7", a.Mark); Assert.Equal("X7", b.Mark);       // igual à marcada: herda
            Assert.Equal("BS1", c.Mark);
        }

        [Fact]
        public void Numeracao_e_deterministica()
        {
            var s1 = Apoio.Gerar(Apoio.Trelica130(), out _); var s2 = Apoio.Gerar(Apoio.Trelica130(), out _);
            Assert.Equal(s1.Members.Select(m => m.Data.Mark), s2.Members.Select(m => m.Data.Mark));
        }

        [Fact]
        public void Lista_por_marca_bate_com_o_modelo()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var rows = MarkList.Build(s.Members.Select(m => m.Data));
            Assert.Equal(s.Members.Count, rows.Sum(r => r.Count));
            double kgModelo = s.Members.Sum(m => Catalog.Find(m.Data.Profile).KgM * m.Data.Length / 1000);
            Assert.Equal(kgModelo, MarkList.TotalKg(rows), 1);
            Assert.All(rows, r => Assert.True(r.PaintM2 > 0));
            // U 150x50x3: perímetro externo = 2 x (150 + 2 x 50) - cantos ~ 0,49 m por metro de barra
            var bs = rows.First(r => r.Mark == "BS1");
            Assert.InRange(bs.PaintM2 / (bs.LengthMm / 1000), 0.45, 0.52);
        }
    }
}
