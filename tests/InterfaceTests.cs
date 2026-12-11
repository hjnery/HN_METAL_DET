using System;
using System.IO;
using System.Linq;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>Interface 2.0: navegador do projeto, etapas da paleta e modelos com nome (tudo fora do CAD).</summary>
    public class InterfaceTests
    {
        [Fact]
        public void Navegador_conta_todas_as_pecas_uma_unica_vez()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var root = ProjectTree.Build(s);
            var pecas = root.Children.First(c => c.Title == "Peças");
            Assert.Equal(s.Members.Count, pecas.Children.Sum(c => c.Handles.Count));
            Assert.Equal(s.Members.Count, pecas.Children.SelectMany(c => c.Handles).Distinct().Count());
            foreach (var cat in pecas.Children) Assert.Equal(cat.Handles.Count, cat.Children.Sum(g => g.Handles.Count));
        }

        [Fact]
        public void Navegador_marcas_e_ligacoes_batem_com_o_modelo()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var root = ProjectTree.Build(s);
            var mk = root.Children.First(c => c.Title == "Marcas");
            Assert.Equal(s.Members.Select(m => m.Data.Mark).Where(x => x != "").Distinct().Count(), mk.Children.Count);
            var lig = root.Children.First(c => c.Title == "Ligações");
            Assert.Equal(ProjectTree.ConnectionCount(s).ToString(), lig.Count);
            Assert.Equal(ProjectTree.ConnectionCount(s), lig.Children.Sum(c => int.Parse(c.Count)));
        }

        [Fact]
        public void Resumo_usa_virgula_decimal_e_peso_do_catalogo()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            double kg = ProjectTree.MembersKg(s);
            Assert.True(kg > 0);
            Assert.Equal(s.Members.Sum(m => Catalog.Find(m.Data.Profile).KgM * m.Data.Length / 1000.0), kg, 6);
            string r = ProjectTree.Summary(s);
            Assert.StartsWith(s.Members.Count + " peças", r);
            Assert.DoesNotContain(".", r);
            Assert.Equal("modelo vazio", ProjectTree.Summary(new ModelSnapshot()));
        }

        [Theory]
        [InlineData("", -1)]
        [InlineData("0 erro(s), 0 atenção", 0)]
        [InlineData("0 erro(s), 2 atenção", 1)]
        [InlineData("1 erro(s), 0 atenção", 2)]
        [InlineData("12 erro(s), 3 atenção", 2)]
        public void Estado_das_verificacoes(string resumo, int esperado) => Assert.Equal(esperado, ProjectTree.StateOf(resumo));

        [Fact]
        public void Estado_le_o_resumo_gerado_pelo_proprio_programa()
        {
            var erro = new System.Collections.Generic.List<CheckItem> { new CheckItem(CheckLevel.Erro, "x") };
            Assert.Equal(2, ProjectTree.StateOf(ConnectionDefs.Summary(erro)));
            Assert.Equal(0, ProjectTree.StateOf(ConnectionDefs.Summary(new System.Collections.Generic.List<CheckItem>())));
        }

        [Fact]
        public void Etapas_seguem_o_que_falta_fazer()
        {
            var vazio = new ModelSnapshot();
            Assert.Equal(Stage.Projeto, ProjectTree.CurrentStage(vazio));
            Assert.All(ProjectTree.StagesDone(vazio), d => Assert.False(d));
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var st = ProjectTree.CurrentStage(s);
            Assert.True(st == Stage.Modelo || st == Stage.Ligacoes || st == Stage.Conferir);
            Assert.True(ProjectTree.StagesDone(s)[1]);
        }

        [Fact]
        public void Busca_do_navegador_acha_marca_dentro_dos_grupos()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var root = ProjectTree.Build(s);
            Assert.True(ProjectTree.Matches(root, "BS1"));
            Assert.False(ProjectTree.Matches(root, "marca que não existe"));
        }

        [Fact]
        public void Modelos_gravam_so_os_campos_e_voltam_iguais()
        {
            string old = Presets.Folder;
            Presets.Folder = Path.Combine(Path.GetTempPath(), "hn_modelos_" + Guid.NewGuid().ToString("N"));
            try
            {
                var p = new ConnParams(); p["B"] = "300"; p["tp"] = "19,05"; p["interno"] = "não gravar"; p["nome com espaço"] = "a=b&c";
                Presets.Save("Placa de base", "W200 · 4 chumbadores", p, new[] { "B", "tp", "nome com espaço" });
                Presets.Save("Placa de base", "A outra", p, new[] { "B" });
                Assert.Equal(new[] { "A outra", "W200 · 4 chumbadores" }, Presets.Names("Placa de base"));
                var q = Presets.Load("Placa de base", "w200 · 4 CHUMBADORES");
                Assert.Equal("300", q["B"]); Assert.Equal("19,05", q["tp"]); Assert.Equal("a=b&c", q["nome com espaço"]);
                Assert.False(q.Values.ContainsKey("interno"));
                p["B"] = "350"; Presets.Save("Placa de base", "W200 · 4 chumbadores", p, new[] { "B" });
                Assert.Equal(2, Presets.Names("Placa de base").Count);
                Assert.Equal("350", Presets.Load("Placa de base", "W200 · 4 chumbadores")["B"]);
                Presets.Delete("Placa de base", "A outra");
                Assert.Single(Presets.Names("Placa de base"));
                Assert.Empty(Presets.Names("Outra janela"));
                Assert.Null(Presets.Load("Placa de base", "não existe"));
                Assert.Throws<ArgumentException>(() => Presets.Save("Placa de base", "  ", p, new[] { "B" }));
                Assert.Equal("ligacao_viga_pilar", Presets.Slug("Ligação viga × pilar"));
            }
            finally { try { Directory.Delete(Presets.Folder, true); } catch { } Presets.Folder = old; }
        }
    }
}
