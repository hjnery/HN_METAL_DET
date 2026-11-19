using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>L-01: no nó, a diagonal não pode atravessar o montante nem o fechamento da ponta.</summary>
    public class NoTests
    {
        static double Largura(MemberSnap m) { var p = Catalog.Find(m.Data.Profile); return p.Shape == ShapeKind.L ? Math.Max(p.Bf, p.D) : p.Bf; }

        static void SemInterferencia(ConnParams p, double folgaMin)
        {
            var s = Apoio.Gerar(p, out _);
            var diag = s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal).ToList();
            var mont = s.Members.Where(m => Roles.Of(m.Data) == Roles.Montante).ToList();
            Assert.NotEmpty(diag); Assert.NotEmpty(mont);
            double menor = double.MaxValue;
            foreach (var d in diag)
                foreach (var m in mont)
                {
                    if (Math.Abs(d.X1 - m.X1) > 200) continue;                                   // outra treliça
                    if (Math.Min(Math.Abs(d.Y1 - m.Y1), Math.Abs(d.Y2 - m.Y1)) > 400) continue;  // outro nó
                    menor = Math.Min(menor, Geo.Dist(Geo.Faixa(d, Largura(d)), Geo.Faixa(m, Largura(m))));
                }
            Assert.True(menor >= folgaMin - 0.5, $"menor folga entre diagonal e montante = {menor:0.0} mm (mínimo {folgaMin})");
        }

        [Fact] public void Trelica130_diagonal_nao_atravessa_montante() => SemInterferencia(Apoio.Trelica130(), 12);

        [Fact]
        public void Duas_aguas_Pratt_diagonal_nao_atravessa_montante()
        {
            Apoio.Catalogo();
            var p = CoverDef.Defaults(); p.Set("ntrel", 1); p["escopo"] = CoverDef.Scopes[1];
            SemInterferencia(p, 12);
        }

        [Fact]
        public void Folga_do_no_e_configuravel()
        {
            var p = Apoio.Trelica130(); p.Set("folgaNo", 20);
            SemInterferencia(p, 20);
        }

        [Fact]
        public void Excentricidade_do_no()
        {
            // 2L 2" (meia largura 25,4) em banzo U 150x50x3 (alma interna a 22 - 5 = 17 mm do eixo), diagonal a 60°
            double e = TrussNode.Shift(25.4, 25.4, 60 * Math.PI / 180, 17, 12);
            Assert.InRange(e, 55, 70);
            // nunca menor que meia largura do montante + folga, e cresce 1:1 com a folga
            Assert.True(TrussNode.Shift(25.4, 25.4, 35 * Math.PI / 180, 17, 12) > 25.4 + 12);
            Assert.Equal(e + 8, TrussNode.Shift(25.4, 25.4, 60 * Math.PI / 180, 17, 20), 6);
        }
    }
}
