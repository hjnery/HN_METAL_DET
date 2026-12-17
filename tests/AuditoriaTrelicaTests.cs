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
        static List<AuditIssue> Galpao(string aguas, out List<AuditMember> ms, int flecha = 0)
        {
            Apoio.Catalogo(); Database d = null;
            Apoio.Rodar((db, tr) =>
            {
                d = db; var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)";
                if (aguas != null) p["aguas"] = aguas; p.Set("flecha", flecha);
                new ShedBuilder(db, tr, p).Build();
            });
            return AuditRunner.Run(d, out ms, out _);
        }

        [Theory]
        [InlineData(null, 0)]
        [InlineData(RoofArc.StraightBottom, 0)]
        [InlineData(RoofArc.ParallelBottom, 0)]
        [InlineData(RoofArc.ParallelBottom, 3000)]
        public void Trelica_do_assistente_nao_gera_aviso_falso(string aguas, int flecha)
        {
            var iss = Galpao(aguas, out var ms, flecha);
            Assert.DoesNotContain(iss, i => i.Title.Contains("fora dos eixos"));                       // montante não é pilar
            // o toco do banzo no pilar não é terça (T-28)
            Assert.DoesNotContain(iss.Where(i => i.Title.Contains("terça × viga")).SelectMany(i => i.Handles).SelectMany(h => h.Split(',')),
                h => ms.Any(m => m.Handle == h && m.Role == Roles.BanzoInf && m.Horizontal));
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

        /// <summary>T-16: cobertura sem pilares de aço (só treliças sobre apoios): montante não é pilar sem placa de base.</summary>
        [Theory]
        [InlineData("2 águas")] [InlineData(RoofArc.StraightBottom)] [InlineData(RoofArc.ParallelBottom)]
        public void Cobertura_sem_pilares_nao_pede_placa_de_base(string forma)
        {
            Apoio.Catalogo(); Database d = null;
            Apoio.Rodar((db, tr) => { d = db; var p = CoverDef.Defaults(); if (forma != "2 águas") p["forma"] = forma; new CoverBuilder(db, tr, p).Build(); });
            var iss = AuditRunner.Run(d, out _, out _);
            Assert.DoesNotContain(iss, i => i.Title.ToLowerInvariant().Contains("placa de base"));
            Assert.DoesNotContain(iss, i => i.Title.Contains("pilar"));
            // banzo sobre chapa de apoio não está solto, e nunca se oferece apagar (T-30)
            Assert.DoesNotContain(iss, i => i.Title.StartsWith("Barra solta") || i.Title.StartsWith("Ponta solta") || i.Fix == FixKind.DeleteMember);
            Assert.DoesNotContain(iss, i => i.Severity == Severity.Erro && i.Category == "Geometria");
        }

        [Fact]
        public void Banzo_sem_apoio_avisa_mas_nao_oferece_apagar()
        {
            var ms = new List<AuditMember> { Barra("B", Roles.BanzoInf, "U 150x60x3", new V3(0, 0, 3000), new V3(6000, 0, 3000)) };
            for (int i = 1; i < 4; i++) ms.Add(Barra("M" + i, Roles.Montante, "U 150x60x3", new V3(1500 * i, 0, 3020), new V3(1500 * i, 0, 4000)));
            var iss = Audit.Run(ms, new List<AuditPart>(), new ProjectData());
            Assert.Contains(iss, i => i.Title.StartsWith("Ponta solta") && i.Handles.Contains("B"));
            Assert.DoesNotContain(iss, i => i.Fix == FixKind.DeleteMember && i.Handles.Contains("B"));
            // sozinha no espaço, sem nada chegando nela, continua sendo sobra do modelo
            Assert.Contains(Audit.Run(ms.Take(1).ToList(), new List<AuditPart>(), new ProjectData()), i => i.Title.StartsWith("Barra solta") && i.Fix == FixKind.DeleteMember);
        }

        /// <summary>Cada plano com o seu raio: U deitado tem rx fora do plano e ry no plano da treliça.</summary>
        [Theory]
        [InlineData(1500, 5800, false)]   // fora: 5800/58 = 100; no plano: 1500/18 = 82
        [InlineData(1500, 12000, true)]   // fora: 12000/58 = 206
        [InlineData(4000, 4000, true)]    // no plano: 4000/18 = 217
        public void Banzo_usa_o_raio_de_cada_plano(double nos, double terças, bool reprova)
        {
            const double L = 12000; var y = new V3(0, 1, 0);      // treliça no plano XZ; altura do U na direção Y (deitado)
            var ms = new List<AuditMember> { new AuditMember { Handle = "B", Role = Roles.BanzoSup, Profile = "U 150x60x3", P1 = new V3(0, 0, 0), P2 = new V3(L, 0, 0), D = 150, Bf = 60, Shape = ShapeKind.U, SecY = y } };
            for (double x = nos; x < L - 1; x += nos) ms.Add(Barra("M" + x, Roles.Montante, "U 150x60x3", new V3(x, 0, -20), new V3(x, 0, -1000)));
            for (double x = terças; x < L - 1; x += terças) ms.Add(Barra("T" + x, Roles.Terca, "U 150x60x3", new V3(x, -2500, 150), new V3(x, 2500, 150)));
            var esb = Audit.Run(ms, new List<AuditPart>(), new ProjectData()).Where(i => i.Category == "Esbeltez").SelectMany(i => i.Handles);
            Assert.Equal(reprova, esb.Contains("B"));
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

        /// <summary>Teste no ZWCAD (2.10.4, passo 154): a correção só refazia 28 das 96 correntes e duas caíam no mesmo furo.</summary>
        [Fact]
        public void Correcao_refaz_todas_as_correntes_sem_repetir_furo()
        {
            Apoio.Catalogo(); Database d = null;
            Apoio.Rodar((db, tr) => { d = db; new ShedBuilder(db, tr, ShedDef.Defaults()).Build(); });
            List<MemberSnap> Cor() => ModelReader.Snapshot(d).Members.Where(m => m.Data.Role == Roles.Corrente).ToList();
            var antes = Cor(); Assert.NotEmpty(antes);
            using (var tr = d.TransactionManager.StartTransaction())
            {
                foreach (var m in antes) tr.GetObject(AuditRunner.IdOf(d, m.Handle), OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            var aviso = AuditRunner.Run(d, out _, out _).Single(i => i.Title.Contains("sem correntes"));
            AuditRunner.Apply(d, aviso);
            var resta = AuditRunner.Run(d, out var pecas, out _).Where(i => i.Title.Contains("sem correntes")).SelectMany(i => i.Handles).ToList();
            Assert.DoesNotContain(pecas, m => resta.Contains(m.Handle) && m.Role != Roles.Frechal);   // frechal não tem vizinha para ligar
            var depois = Cor();
            // toda corrente apagada volta, entre as mesmas terças (o furo pode mudar de lado)
            V3 Meio(MemberSnap m) => new V3((m.X1 + m.X2) / 2, (m.Y1 + m.Y2) / 2, (m.Z1 + m.Z2) / 2);
            Assert.All(antes, a => Assert.Contains(depois, b => Meio(a).Dist(Meio(b)) < 130));   // furo a 30 ou a 90 mm da linha
            // nenhuma passa do vão entre vizinhas nem divide furo com outra
            var pontas = depois.SelectMany(m => new[] { new V3(m.X1, m.Y1, m.Z1), new V3(m.X2, m.Y2, m.Z2) }.Select(q => new { m, q })).ToList();
            for (int i = 0; i < pontas.Count; i++)
                for (int j = i + 1; j < pontas.Count; j++)
                    if (pontas[i].m != pontas[j].m && pontas[i].q.Dist(pontas[j].q) < 150)
                        Assert.True(System.Math.Abs(pontas[i].q.X - pontas[j].q.X) > 50, "duas correntes no mesmo furo");
        }

        [Fact]
        public void Titulo_das_vistas_cabe_antes_da_coluna_de_notas()
        {
            Apoio.Catalogo();
            var s = Apoio.Rodar((db, tr) => { var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)"; new ShedBuilder(db, tr, p).Build(); });
            var u = SheetFormats.Usable("A1");
            foreach (var v in SheetPlanner.Plan(s, "A1").Pages.SelectMany(g => g.Views))
                Assert.True(DrawStd.TextW(v.Title ?? "", DrawStd.TxTitulo) <= u[2] - u[0], v.Title);
        }
    }
}
