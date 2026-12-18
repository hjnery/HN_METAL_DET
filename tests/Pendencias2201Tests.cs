using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>2.20.1: pendências antigas (HN_MOVEREIXO com correntes e mãos-francesas; relatório de soldas).</summary>
    public class Pendencias2201Tests
    {
        static AxisGrid Malha() => new AxisGrid
        {
            AxesX = new List<GridAxis> { new GridAxis { Label = "1", Position = 0 }, new GridAxis { Label = "2", Position = 6000 }, new GridAxis { Label = "3", Position = 12000 } },
            AxesY = new List<GridAxis> { new GridAxis { Label = "A", Position = 0 }, new GridAxis { Label = "B", Position = 8000 } }
        };
        static MemberSnap M(string h, string role, double x1, double y1, double z1, double x2, double y2, double z2) =>
            new MemberSnap { Handle = h, X1 = x1, Y1 = y1, Z1 = z1, X2 = x2, Y2 = y2, Z2 = z2, Data = new MemberData { Role = role } };

        [Fact]
        public void Mao_francesa_presa_no_eixo_anda_inteira()
        {
            var ends = AxisMove.Ends(Malha(), "2", new List<MemberSnap> { M("MF", Roles.MaoFrancesa, 6000, 2000, 5500, 6700, 2000, 6200) });
            var e = Assert.Single(ends);
            Assert.True(e.End1 && e.End2);
            Assert.Equal(1, e.Factor, 6);
        }

        [Fact]
        public void Mao_francesa_presa_na_lateral_do_banzo_tambem_anda_inteira()
        {
            // medidas do galpão padrão no ZWCAD: pontas a 56,5 e 324,5 mm do eixo, uma de cada lado do pórtico
            var ms = new List<MemberSnap>
            {
                M("E", Roles.MaoFrancesa, 5943.5, 1854, 5764, 5675.5, 1803, 6278),
                M("D", Roles.MaoFrancesa, 6056.5, 1854, 5764, 6324.5, 1803, 6278),
                M("OUTRA", Roles.MaoFrancesa, 11943.5, 1854, 5764, 11675.5, 1803, 6278)     // é do eixo 3: fica
            };
            var ends = AxisMove.Ends(Malha(), "2", ms);
            Assert.Equal(new[] { "E", "D" }, ends.Select(e => e.Handle).ToArray());
            Assert.All(ends, e => { Assert.True(e.End1 && e.End2); Assert.Equal(1, e.Factor, 6); });
        }

        [Fact]
        public void Corrente_do_vao_vizinho_guarda_a_proporcao_no_vao()
        {
            var ms = new List<MemberSnap>
            {
                M("C12", Roles.Corrente, 3000, 1000, 6000, 3000, 2500, 6150),      // meio do vão 1–2
                M("C23", Roles.Corrente, 10000, 1000, 6000, 10000, 2500, 6150),    // a 1/3 do eixo 3, no vão 2–3
                M("C0", Roles.Corrente, 15000, 1000, 6000, 15000, 2500, 6150),     // além do eixo 3: não é vão vizinho do 2
                M("T", Roles.Terca, 3000, 1000, 6000, 3000, 2500, 6150)            // outra função no meio do vão: fica
            };
            var ends = AxisMove.Ends(Malha(), "2", ms);
            Assert.Equal(2, ends.Count);
            Assert.Equal(0.5, ends.Single(e => e.Handle == "C12").Factor, 6);
            Assert.Equal(1.0 / 3, ends.Single(e => e.Handle == "C23").Factor, 6);
            Assert.All(ends, e => Assert.True(e.End1 && e.End2));
        }

        [Fact]
        public void Relatorio_de_soldas_usa_a_solda_das_verificacoes_quando_a_janela_nao_tem_campo_de_solda()
        {
            Apoio.Catalogo();
            var w = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 250);
            var casos = new List<Tuple<string, ConnParams>>
            {
                Tuple.Create(ConnectionDefs.BasePlate, ConnectionDefs.DefaultsBasePlate(w)),
                Tuple.Create(ConnectionDefs.EndPlate, ConnectionDefs.DefaultsEndPlate(w, w, false, false))
            };
            int comSolda = 0;
            foreach (var caso in casos)
            {
                var def = ConnectionDefs.Get(caso.Item1); var p = caso.Item2;
                bool campos = def.Fields.Any(f => f.Group == "Solda" && f.Key != "soldaOnde" && (f.Visible == null || f.Visible(p)) && !string.IsNullOrEmpty(p[f.Key]));
                if (campos) continue;
                string s = Erection.WeldDetails(caso.Item1, p);
                if (def.Check(p).Any(c => c.Level != CheckLevel.Erro && c.Text.IndexOf("filete", StringComparison.OrdinalIgnoreCase) >= 0))
                { Assert.Contains("filete", s, StringComparison.OrdinalIgnoreCase); comSolda++; }
            }
            Assert.True(comSolda > 0, "nenhuma ligação de teste tem solda nas verificações");
        }
    }
}
