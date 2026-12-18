using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// 2.20.6: recorte das chapas "duas por fora" onde passam as abas deitadas do 2CC (decisão do dono, 18/12/2026).
    public class Gusset2206Tests
    {
        static List<P2> Q(params double[] v) { var l = new List<P2>(); for (int i = 0; i < v.Length; i += 2) l.Add(new P2(v[i], v[i + 1])); return l; }

        [Fact]
        public void Recorte_de_faixa_tira_a_area_de_dentro()
        {
            var quad = Q(0, 0, 100, 0, 100, 100, 0, 100);
            var faixa = Q(40, -10, 60, -10, 60, 50, 40, 50);       // entra pela borda de baixo até y = 50
            var r = PolyCut.Notch(quad, faixa);
            Assert.NotNull(r);
            Assert.Equal(8, r.Count);
            Assert.True(Math.Abs(Math.Abs(PolyCut.SignedArea(r)) - (10000 - 20 * 50)) < 1e-6);
        }

        [Fact]
        public void Faixa_que_nao_corta_a_borda_devolve_nulo()
        {
            var quad = Q(0, 0, 100, 0, 100, 100, 0, 100);
            Assert.Null(PolyCut.Notch(quad, Q(200, 0, 220, 0, 220, 50, 200, 50)));      // fora
            Assert.Null(PolyCut.Notch(quad, Q(40, 20, 60, 20, 60, 50, 40, 50)));        // furo interno, não recorte
        }

        static List<P2> Contorno(string shape)
        {
            var parte = shape.Split('|')[3];
            return parte.Split(';').Where(x => x.Length > 0).Select(x => { var a = x.Split(','); return new P2(double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); }).ToList();
        }

        [Fact]
        public void Duas_chapas_por_fora_em_2CC_saem_recortadas()
        {
            var l = Ligacoes219Tests.L();
            var s = Ligacoes219Tests.No("2CC " + l.Name, p => p.Set("t", 6.3), out var ck, out int n, out _);
            Assert.Equal(1, n);
            var chapas = s.Parts.Where(q => (q.Data.Spec ?? "").StartsWith("Chapa gusset de nó")).ToList();
            Assert.Equal(2, chapas.Count);
            Assert.Contains(ck, k => k.Text.Contains("DUAS chapas por fora"));
            Assert.Contains(ck, k => k.Text.Contains("recortadas onde passam as abas deitadas"));
            Assert.DoesNotContain(ck, k => k.Text.Contains("Não consegui recortar"));
            // o montante vertical do teste fica com as costas perpendiculares à chapa: não é recortado (a aba passaria nos furos) e avisa
            Assert.Contains(ck, k => k.Level == CheckLevel.Atencao && k.Text.Contains("está girada"));
            foreach (var c in chapas)
            {
                var o = Contorno(c.Data.Shape);
                Assert.True(o.Count >= 14, "contorno sem os dois recortes das diagonais: " + o.Count + " vértices");
                double furos = c.Data.Shape.Split('|')[4].Split(';').Length * System.Math.PI * 14.2 * 14.2 / 4;
                Assert.True(System.Math.Abs(PolyCut.SignedArea(o)) - furos - c.Data.AreaMm2 < 1, "área da lista não desconta o recorte");
            }
        }

        [Fact]
        public void Uma_chapa_no_centro_nao_e_recortada()
        {
            var l = Ligacoes219Tests.L();
            var s = Ligacoes219Tests.No("2CC " + l.Name + " #10", p => p.Set("t", 6.3), out var ck, out _, out _);
            Assert.DoesNotContain(ck, k => k.Text.Contains("recortadas"));
        }
    }
}
