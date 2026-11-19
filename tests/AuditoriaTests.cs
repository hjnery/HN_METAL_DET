using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using Xunit.Abstractions;

namespace HnMetal.Tests
{
    /// <summary>
    /// Auditoria contínua do gerador de treliças: uma matriz de formas × tipos × apoios. Para cada combinação o
    /// gerador não pode falhar, nenhuma diagonal pode tocar montante ou fechamento, toda barra tem marca, nenhuma
    /// tala de emenda fica em cima de um nó e os desenhos da treliça saem.
    /// </summary>
    public class AuditoriaTests
    {
        readonly ITestOutputHelper log;
        public AuditoriaTests(ITestOutputHelper o) { log = o; }

        public static IEnumerable<object[]> Casos()
        {
            string lat = "Montante extremo (na lateral do apoio)";
            var apoios = new (string nome, Action<ConnParams> set)[]
            {
                ("concreto lateral 2 chapas", p => { p["apoio"] = CoverDef.Supports[1]; p["apoioPor"] = lat; p["engTipo"] = CoverDef.EndTypes[1]; }),
                ("pilar metálico sobre", p => { p["apoio"] = CoverDef.Supports[0]; }),
                ("viga metálica lateral", p => { p["apoio"] = CoverDef.Supports[4]; p["apoioPor"] = lat; p["vigaMet"] = "W610x101,0"; }),
                ("concreto sobre", p => { p["apoio"] = CoverDef.Supports[1]; }),
            };
            foreach (var forma in new[] { "1 água", "2 águas", "Banzos paralelos (plana)" })
                foreach (var tipo in CoverDef.TrussTypes)
                    foreach (var ap in apoios)
                        yield return new object[] { forma, tipo, ap.nome };
        }

        static void Aplicar(ConnParams p, string apoio)
        {
            string lat = "Montante extremo (na lateral do apoio)";
            if (apoio.StartsWith("concreto lateral")) { p["apoio"] = CoverDef.Supports[1]; p["apoioPor"] = lat; p["engTipo"] = CoverDef.EndTypes[1]; }
            else if (apoio.StartsWith("pilar met")) p["apoio"] = CoverDef.Supports[0];
            else if (apoio.StartsWith("viga met")) { p["apoio"] = CoverDef.Supports[4]; p["apoioPor"] = lat; p["vigaMet"] = "W610x101,0"; }
            else p["apoio"] = CoverDef.Supports[1];
        }

        [Theory]
        [MemberData(nameof(Casos))]
        public void Matriz(string forma, string tipo, string apoio)
        {
            Apoio.Catalogo();
            var p = CoverDef.Defaults(); p.Set("ntrel", 1); p["escopo"] = CoverDef.Scopes[1];
            p["vaos"] = "12000"; p["forma"] = forma; p["trel"] = tipo; p.Set("h0", 500); p.Set("painel", 1000); p.Set("incl", 10);
            Aplicar(p, apoio);
            var s = Apoio.Gerar(p, out var b);
            double Larg(MemberSnap m) { var q = Catalog.Find(m.Data.Profile); return q.Shape == ShapeKind.L ? Math.Max(q.Bf, q.D) : q.Bf; }
            var diag = s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal).ToList();
            var mont = s.Members.Where(m => Roles.Of(m.Data) == Roles.Montante).ToList();
            Assert.NotEmpty(diag); Assert.NotEmpty(mont);
            // 1) interferência no nó
            double menor = double.MaxValue;
            foreach (var d in diag)
                foreach (var m in mont)
                    if (Math.Min(Math.Abs(d.Y1 - m.Y1), Math.Abs(d.Y2 - m.Y1)) < 400)
                        menor = Math.Min(menor, Geo.Dist(Geo.Faixa(d, Larg(d)), Geo.Faixa(m, Larg(m))));
            Assert.True(menor >= 11.5, $"folga diagonal × montante = {menor:0.0} mm");
            // 2) diagonais dentro da treliça: pontas entre os banzos
            double zb = s.Members.Where(m => Roles.Of(m.Data) == Roles.BanzoInf).Min(m => Math.Min(m.Z1, m.Z2));
            Assert.All(diag, d => Assert.True(Math.Min(d.Z1, d.Z2) > zb - 30, "diagonal passa do banzo inferior"));
            // 3) marcas
            Assert.All(s.Members, m => Assert.False(string.IsNullOrEmpty(m.Data.Mark)));
            // 4) emendas longe dos nós
            var nos = mont.Select(m => m.Y1).Distinct().ToList();
            foreach (var t in s.Parts.Where(x => x.Data.ConnType == ChordSplice.ConnType))
            {
                Assert.True(Draw2D.PartBox(t, out V3 lo, out V3 hi));
                double y = (lo.Y + hi.Y) / 2;
                Assert.True(nos.Min(n => Math.Abs(n - y)) >= 150, $"tala a {nos.Min(n => Math.Abs(n - y)):0} mm de um nó");
            }
            // 5) desenhos
            var vs = SheetPlanner.TrussViews(s, diag[0].Handle, out _);
            Assert.True(vs.Count >= 4, $"desenhos da treliça: {vs.Count}");
            Assert.All(vs, v => Assert.Contains(v.Scale, ScaleStd.Series));
            Assert.Contains(vs, v => v.Title.Contains("NÓ TÍPICO"));
        }
    }
}
