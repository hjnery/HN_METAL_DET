using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    /// <summary>
    /// Importação do CYPE 3D: o modelo de cálculo (eixos de nó a nó) tem que virar modelo de fabricação.
    /// Dados: as barras dos relatórios do GALPÃO e do BK (tests/dados/cype_*.txt, extraídas do HTML).
    /// </summary>
    public class ImportacaoTests
    {
        public static CisModel Modelo(string nome)
        {
            Apoio.Catalogo();
            var m = new CisModel(); var ic = CultureInfo.InvariantCulture;
            var nodes = new Dictionary<string, CisNode>(); var secs = new Dictionary<string, CisSection>();
            foreach (var line in File.ReadAllLines(Apoio.Dado("cype_" + nome + ".txt")))
            {
                if (line.StartsWith("#")) { m.SpanAlongY = line.TrimEnd().EndsWith("Y"); continue; }
                var f = line.Split(';'); if (f.Length < 13) continue;
                CisNode N(int i)
                {
                    string k = f[i] + "|" + f[i + 1] + "|" + f[i + 2];
                    if (!nodes.TryGetValue(k, out var n)) { n = new CisNode { Id = nodes.Count + 1, X = double.Parse(f[i], ic), Y = double.Parse(f[i + 1], ic), Z = double.Parse(f[i + 2], ic) }; nodes[k] = n; m.Nodes.Add(n); }
                    return n;
                }
                if (!secs.TryGetValue(f[2], out var s)) { s = new CisSection { Id = secs.Count + 1, Name = f[2], Mapped = f[3] }; secs[f[2]] = s; m.Sections.Add(s); }
                m.Bars.Add(new CisBar { Id = m.Bars.Count + 1, Name = f[0], Role = f[1], Section = s, Multiple = int.Parse(f[4]), Gap = double.Parse(f[5], ic), Material = f[6], N1 = N(7), N2 = N(10) });
            }
            return m;
        }

        static ModelSnapshot Importar(string nome, out CisImporter.Result r)
        {
            var m = Modelo(nome); var db = new Database();
            r = CisImporter.ImportEx(db, m, new CisImporter.Options { CreateGrid = false });
            return ModelReader.Snapshot(db);
        }

        [Fact]
        public void Reconhece_as_trelicas_e_emenda_os_banzos_em_trechos_retos()
        {
            var g = TrussRecognizer.Find(Modelo("galpao"));
            Assert.Equal(3, g.Count);
            foreach (var t in g)
            {
                Assert.Single(t.Chords, c => c.Role == Roles.BanzoInf);                      // 16,10 m numa peça só
                Assert.Equal(16100, t.Chords.Single(c => c.Role == Roles.BanzoInf).Length, 0);
                Assert.Equal(2, t.Chords.Count(c => c.Role == Roles.BanzoSup));              // uma por água
                Assert.Equal(22, t.Diags.Count); Assert.Equal(23, t.Monts.Count);
            }
            var b = TrussRecognizer.Find(Modelo("bk"));
            Assert.Equal(5, b.Count);
            Assert.All(b, t => { Assert.Equal(2, t.Chords.Count); Assert.Equal(15, t.Diags.Count); Assert.Equal(16, t.Monts.Count); });
        }

        [Fact]
        public void GALPAO_trelicas_viram_pecas_de_fabricacao()
        {
            var s = Importar("galpao", out var r);
            Assert.Equal(3, r.Trusses);
            int N(string role, string prof) => s.Members.Count(m => Roles.Of(m.Data) == role && m.Data.Profile == prof);
            Assert.Equal(3, N(Roles.BanzoInf, "U 125x50x6")); Assert.Equal(6, N(Roles.BanzoSup, "U 125x50x6"));
            Assert.Equal(3 * 22 * 2, N(Roles.Diagonal, "L 1 1/2\" x 1/8\""));               // cantoneira dupla
            Assert.Equal(3 * 19 * 2, N(Roles.Montante, "L 1 1/2\" x 1/8\""));
            Assert.Equal(3 * 4, N(Roles.Montante, "U 125x50x6"));                           // 2 fechamentos + 2 sobre os apoios
            // cantoneiras DENTRO das abas do banzo: eixo a (125/2 - 6 - 38,1/2) = 37,5 mm do plano da treliça
            foreach (var d in s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal))
            {
                double off = new[] { 0.0, 5000, 10000 }.Min(x => Math.Abs(Math.Abs(d.X1 - x) - 37.45));
                Assert.True(off < 1.0, $"diagonal a {d.X1:0.0} do plano");
            }
            Assert.True(s.Parts.Count(p => p.Data.ConnType == ChordSplice.ConnType) >= 3 * 4);   // emendas de fábrica
            Assert.Contains(s.Parts, p => (p.Data.Spec ?? "").StartsWith("Presilha"));
        }

        [Theory]
        [InlineData("galpao")]
        [InlineData("bk")]
        public void Nenhuma_diagonal_atravessa_montante_ou_fechamento(string nome)
        {
            var s = Importar(nome, out _);
            double Larg(MemberSnap m) { var q = Catalog.Find(m.Data.Profile); return q.Shape == ShapeKind.L ? Math.Max(q.Bf, q.D) : q.Bf; }
            bool y = true;   // os dois modelos têm o vão em Y
            var diag = s.Members.Where(m => Roles.Of(m.Data) == Roles.Diagonal).ToList();
            var mont = s.Members.Where(m => Roles.Of(m.Data) == Roles.Montante).ToList();
            Assert.NotEmpty(diag);
            double menor = double.MaxValue;
            foreach (var d in diag)
                foreach (var m in mont)
                {
                    if (Math.Abs(d.X1 - m.X1) > 150) continue;
                    if (Math.Min(Math.Abs(d.Y1 - m.Y1), Math.Abs(d.Y2 - m.Y1)) > 400) continue;
                    menor = Math.Min(menor, Geo.Dist(Geo.Faixa(d, Larg(d)), Geo.Faixa(m, Larg(m))));
                }
            Assert.True(y && menor >= 11.5, $"menor folga = {menor:0.0} mm");
        }

        [Fact]
        public void Tercas_ficam_sobre_o_banzo_superior()
        {
            var s = Importar("galpao", out var r);
            Assert.Equal(26, r.PurlinsLifted);
            var tops = s.Members.Where(m => Roles.Of(m.Data) == Roles.BanzoSup).ToList();
            foreach (var t in s.Members.Where(m => Roles.Of(m.Data) == Roles.Terca))
            {
                // distância do eixo da terça ao eixo do banzo que a apoia = meia altura do banzo (25) + meia terça (75)
                V3 p = Apoio.A(t);
                double d = tops.Where(c => Math.Abs(c.X1 - p.X) < 60).Min(c =>
                {
                    V3 a = Apoio.A(c), b = Apoio.B(c), u = (b - a).Unit; V3 q = new V3(c.X1, p.Y, p.Z) - a;
                    return (q - u * q.Dot(u)).Len;
                });
                Assert.InRange(d, 98.5, 100.5);     // 100; na cumeeira a terça única encosta nas duas águas (98,8 em relação à outra)
            }
        }

        [Fact]
        public void Pilar_para_embaixo_do_banzo_e_viga_de_travamento_desce()
        {
            var s = Importar("galpao", out var r);
            Assert.Equal(8, r.ColumnsTrimmed);
            Assert.All(s.Members.Where(m => Roles.Of(m.Data).StartsWith("Pilar")), m => Assert.Equal(4570 - 25, Math.Max(m.Z1, m.Z2), 0));
            Assert.True(r.BeamsLowered > 0);
            // nenhuma viga W na altura do eixo do banzo inferior (4570)
            Assert.DoesNotContain(s.Members, m => Roles.Of(m.Data) == Roles.Viga && Math.Abs(m.Z1 - 4570) < 5 && Math.Abs(m.Z2 - 4570) < 5);
        }

        [Fact]
        public void Tudo_sai_marcado_e_a_treliça_vira_uma_peca_no_desenho()
        {
            var s = Importar("bk", out var r);
            Assert.Equal(5, r.Trusses);
            Assert.All(s.Members, m => Assert.False(string.IsNullOrEmpty(m.Data.Mark)));
            var d = s.Members.First(m => Roles.Of(m.Data) == Roles.Diagonal);
            var vs = SheetPlanner.TrussViews(s, d.Handle, out _);
            Assert.Contains(vs, v => v.Title.EndsWith("VISTA FRONTAL"));
            Assert.Contains(vs, v => v.Title.Contains("NÓ TÍPICO"));
        }

        [Fact]
        public void Sem_reconstruir_continua_importando_barra_a_barra()
        {
            var m = Modelo("galpao"); var db = new Database();
            var r = CisImporter.ImportEx(db, m, new CisImporter.Options { CreateGrid = false, RebuildTrusses = false, PurlinsOnTop = false });
            Assert.Equal(0, r.Trusses); Assert.Equal(r.Created, r.RawBars);
        }

        [Fact]
        public void Avisa_a_terca_unica_na_cumeeira_so_onde_ha_cumeeira()
        {
            Importar("galpao", out var g); Importar("bk", out var b);
            Assert.Contains(g.Log, l => l.StartsWith("2 terça(s) exatamente na cumeeira"));      // duas águas: 2 vãos de terça na cumeeira
            Assert.DoesNotContain(b.Log, l => l.Contains("cumeeira"));                           // BK é de uma água
        }
    }
}
