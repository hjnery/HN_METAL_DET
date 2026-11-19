using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    public class BaseTests
    {
        [Fact]
        public void Trelica130_gera_as_pecas_da_referencia()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out var b);
            int N(string role, string prof) => s.Members.Count(m => Roles.Of(m.Data) == role && m.Data.Profile == prof);
            Assert.Equal(1, N(Roles.BanzoSup, "U 150x50x3"));
            Assert.Equal(1, N(Roles.BanzoInf, "U 150x50x3"));
            Assert.Equal(2, N(Roles.Montante, "U 150x50x3"));            // fechamentos com o perfil do banzo
            Assert.Equal(26 * 2, N(Roles.Montante, "L 2\" x 1/4\""));    // 26 montantes em cantoneira dupla
            Assert.Equal(27 * 2, N(Roles.Diagonal, "L 2\" x 1/4\""));    // 27 diagonais em cantoneira dupla
        }
    }
}
