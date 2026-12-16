using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    /// <summary>
    /// A treliça que o assistente gera tem de passar na auditoria sem aviso falso (teste da 2.10.0 no ZWCAD, T-16, T-17 e T-26):
    /// nó soldado não é "nó desencontrado", montante não é pilar, banzo é conferido entre travamentos
    /// e as presilhas seguem a mesma regra do gerador.
    /// </summary>
    public class AuditoriaTrelicaTests
    {
        static List<AuditIssue> Galpao(string aguas, out List<AuditMember> ms)
        {
            Apoio.Catalogo(); Database d = null;
            Apoio.Rodar((db, tr) =>
            {
                d = db; var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)";
                if (aguas != null) p["aguas"] = aguas;
                new ShedBuilder(db, tr, p).Build();
            });
            return AuditRunner.Run(d, out ms, out _);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(RoofArc.StraightBottom)]
        [InlineData(RoofArc.ParallelBottom)]
        public void Trelica_do_assistente_nao_gera_aviso_falso(string aguas)
        {
            var iss = Galpao(aguas, out var ms);
            Assert.DoesNotContain(iss, i => i.Title.StartsWith("Nó desencontrado"));
            Assert.DoesNotContain(iss, i => i.Title.Contains("presilhas a menos"));
            Assert.DoesNotContain(iss, i => i.Title.Contains("sem contraventamento vertical"));
            // nenhum banzo acusado de esbeltez: entre travamentos todos passam
            var banzos = new HashSet<string>(ms.Where(m => m.Role == Roles.BanzoSup || m.Role == Roles.BanzoInf).Select(m => m.Handle));
            Assert.DoesNotContain(iss.Where(i => i.Category == "Esbeltez"), i => i.Handles.Any(banzos.Contains));
        }

        [Fact]
        public void Banzo_e_medido_entre_travamentos()
        {
            Galpao(null, out var ms);
            var sp = Audit.ChordSpans(ms);
            // superior: entre terças (≈ 1,7 m); inferior: entre mãos-francesas (≈ 3,3 m), e não os 10 m e 20 m da peça inteira
            Assert.All(ms.Where(m => m.Role == Roles.BanzoSup), m => Assert.InRange(sp[m.Handle], 1400, 1900));
            Assert.All(ms.Where(m => m.Role == Roles.BanzoInf), m => Assert.InRange(sp[m.Handle], 3000, 3600));
        }

        [Fact]
        public void Banzo_em_segmentos_soma_os_trechos_entre_travamentos()
        {
            Galpao(RoofArc.ParallelBottom, out var ms);
            var sp = Audit.ChordSpans(ms);
            var inf = ms.Where(m => m.Role == Roles.BanzoInf && m.Len > 1000).ToList();
            // cada segmento tem ~1,5 m, mas o trecho destravado fora do plano passa por mais de um segmento
            Assert.Contains(inf, m => sp[m.Handle] > m.Len + 1000);
            Assert.All(inf, m => Assert.InRange(sp[m.Handle], m.Len - 1, 3600));
        }

        static AuditMember Barra(string h, string role, string perfil, V3 a, V3 b) =>
            new AuditMember { Handle = h, Role = role, Profile = perfil, P1 = a, P2 = b, D = 150, Bf = 60, Shape = ShapeKind.U, SecY = new V3(0, 0, 1) };

        [Fact]
        public void Banzo_sem_travamento_fora_do_plano_vale_o_comprimento_todo()
        {
            var ms = new List<AuditMember> { Barra("B", Roles.BanzoSup, "U 150x60x3", new V3(0, 0, 0), new V3(6000, 0, 0)) };
            for (int i = 1; i < 4; i++) ms.Add(Barra("M" + i, Roles.Montante, "U 150x60x3", new V3(1500 * i, 0, -20), new V3(1500 * i, 0, -1000)));
            Assert.Equal(6000, Audit.ChordSpans(ms)["B"], 0);
            // com terças a cada 2 m, o pior passa a ser o trecho entre terças
            for (int i = 1; i < 3; i++) ms.Add(Barra("T" + i, Roles.Terca, "U 150x60x3", new V3(2000 * i, -2500, 150), new V3(2000 * i, 2500, 150)));
            Assert.Equal(2000, Audit.ChordSpans(ms)["B"], 0);
        }

        [Fact]
        public void No_desencontrado_continua_valendo_fora_da_trelica()
        {
            var ms = new List<AuditMember>
            {
                Barra("P", Roles.Pilar, "U 150x60x3", new V3(0, 0, 0), new V3(0, 0, 3000)),
                Barra("V", Roles.Viga, "U 150x60x3", new V3(0, 20, 3000), new V3(0, 5000, 3000)),
                Barra("D", Roles.Diagonal, "U 150x60x3", new V3(0, 30, 2990), new V3(0, 1500, 1500)),
            };
            var nd = Audit.Run(ms, new List<AuditPart>(), new ProjectData()).Where(i => i.Title.StartsWith("Nó desencontrado")).ToList();
            Assert.Single(nd);
            Assert.Equal(new[] { "P", "V" }, nd[0].Handles.OrderBy(h => h).ToArray());   // a diagonal não entra nem é movida
        }
    }
}
