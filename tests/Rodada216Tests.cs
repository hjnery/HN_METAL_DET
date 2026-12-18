using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>Rodada 2.16 (sugestões do dono, "Treliças e pilares"): ajuste de uma ponta e níveis guardados no pilar.</summary>
    public class Rodada216Tests
    {
        static Profile Perfil() { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 200 && x.D <= 320); }
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, Point3d a, Point3d b, string nb = null, string nt = null) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = Perfil().Name, Material = "ASTM A572 Gr.50", Justify = Justify.Centro, LevelBase = nb, LevelTop = nt }, a, b);
        static List<Level> Niveis() => new List<Level> { new Level { Name = "N1", Elevation = 0 }, new Level { Name = "N2", Elevation = 3000 }, new Level { Name = "N3", Elevation = 6000 } };

        [Theory]
        [InlineData(1, 40)] [InlineData(1, -40)] [InlineData(2, 40)] [InlineData(2, -40)]
        public void Ajuste_muda_so_a_ponta_pedida_e_os_furos_ficam_no_mesmo_lugar_fisico(int ponta, double delta)
        {
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, MemberKind.Barra, new Point3d(0, 0, 0), new Point3d(3000, 0, 0));
                var g = MemberGeo.Read(tr, id);
                g.Data.Holes = MemberHoles.Serialize(new[] { new MemberHole { Face = 'A', X = 500, Y = 0, D = 18 } });
                MemberFactory.Rebuild(db, tr, (BlockReference)tr.GetObject(id, OpenMode.ForWrite), g.Data);
                g = MemberGeo.Read(tr, id);
                Assert.Null(Connections.AdjustEnd(db, tr, g, ponta, delta));
                g = MemberGeo.Read(tr, id);
                Assert.Equal(3000 + delta, g.Length, 3);
                Assert.Equal(ponta == 1 ? -delta : 0, g.P1.X, 3);
                Assert.Equal(ponta == 2 ? 3000 + delta : 3000, g.P2.X, 3);
                var h = MemberHoles.Parse(g.Data.Holes).Single();
                Assert.Equal(500, g.P1.X + h.X, 3);          // o furo continua a 500 mm da posição antiga da ponta 1
                tr.Commit();
            }
        }

        [Fact]
        public void Ajuste_recusa_zero_e_encurtar_a_peca_inteira_e_o_corte_de_ponta_acompanha_a_ponta()
        {
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, MemberKind.Barra, new Point3d(0, 0, 0), new Point3d(1000, 0, 0));
                var g = MemberGeo.Read(tr, id);
                Assert.NotNull(Connections.AdjustEnd(db, tr, g, 2, 0));
                Assert.NotNull(Connections.AdjustEnd(db, tr, g, 2, -980));
                Assert.Equal(1000, MemberGeo.Read(tr, id).Length, 3);
                Assert.Null(Connections.CutEndByAngle(db, tr, g, 2, 30, false));
                g = MemberGeo.Read(tr, id);
                double z0 = EndCuts.Parse(g.Data.EndCuts).Single().Z, l0 = g.Length;
                Assert.Null(Connections.AdjustEnd(db, tr, g, 2, 100));
                g = MemberGeo.Read(tr, id);
                Assert.Equal(l0 + 100, g.Length, 3);
                Assert.Equal(z0 + 100, EndCuts.Parse(g.Data.EndCuts).Single().Z, 3);
                tr.Commit();
            }
        }

        [Fact]
        public void Niveis_descricao_deslocamento_e_pilar_antigo_pega_o_mais_proximo()
        {
            var lv = Niveis();
            Assert.Equal("N1 −100", ColumnLevels.Describe(ColumnLevels.Resolve(lv, null, -100), -100));
            Assert.Equal("N3 +0", ColumnLevels.Describe(ColumnLevels.Resolve(lv, "N3", 6000), 6000));
            Assert.Equal("N2", ColumnLevels.Resolve(lv, "apagado", 3400).Name);            // nível que não existe mais: o mais próximo
            Assert.Equal("N1", ColumnLevels.Resolve(lv, "N1", 5900).Name);                  // nome gravado vale mais que a distância
            Assert.Equal(-100, ColumnLevels.ParseOffset("−100")); Assert.Equal(12.5, ColumnLevels.ParseOffset("+12,5")); Assert.Null(ColumnLevels.ParseOffset("abc"));
            var m = MemberData.FromDict(new MemberData { Profile = "x", LevelBase = "N1", LevelTop = "N3" }.ToDict());
            Assert.Equal("N1", m.LevelBase); Assert.Equal("N3", m.LevelTop);
            Assert.False(new MemberData { Profile = "x" }.ToDict().ContainsKey("nivelBase"));   // peça antiga continua gravando igual
        }

        [Fact]
        public void Propriedades_do_pilar_levam_base_e_topo_ao_nivel_e_deslocamento_pedidos()
        {
            var db = new Database(); var lv = Niveis();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, MemberKind.Pilar, new Point3d(1000, 2000, 0), new Point3d(1000, 2000, 6000));   // pilar antigo, sem nível gravado
                Assert.Null(ColumnLevelOps.SetColumnLevels(db, tr, MemberGeo.Read(tr, id), lv, null, -100, "N2", 50));
                var g = MemberGeo.Read(tr, id);
                Assert.Equal(1, ColumnLevelOps.Vertical(g, out double zb, out double zt));
                Assert.Equal(-100, zb, 3); Assert.Equal(3050, zt, 3);
                Assert.Equal(1000, g.P1.X, 3); Assert.Equal(2000, g.P2.Y, 3);
                Assert.Equal("N1", g.Data.LevelBase); Assert.Equal("N2", g.Data.LevelTop);
                Assert.NotNull(ColumnLevelOps.SetColumnLevels(db, tr, g, lv, "N3", 0, null, null));                 // base acima do topo
                var inc = Peca(db, tr, MemberKind.Pilar, new Point3d(0, 0, 0), new Point3d(500, 0, 6000));
                Assert.NotNull(ColumnLevelOps.SetColumnLevels(db, tr, MemberGeo.Read(tr, inc), lv, "N1", 0, null, null));   // inclinado
                tr.Commit();
            }
        }

        [Fact]
        public void Nivel_que_muda_de_cota_leva_so_os_pilares_presos_a_ele_mantendo_o_deslocamento()
        {
            var db = new Database(); var antes = Niveis(); var depois = Niveis(); depois[2].Elevation = 6500;
            var mudou = ColumnLevels.Changes(antes, depois);
            Assert.Equal(500, Assert.Single(mudou).Value); Assert.Equal("N3", mudou.Keys.Single());
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var preso = Peca(db, tr, MemberKind.Pilar, new Point3d(0, 0, -100), new Point3d(0, 0, 5950), "N1", "N3");
                var outro = Peca(db, tr, MemberKind.Pilar, new Point3d(5000, 0, 0), new Point3d(5000, 0, 3000), "N1", "N2");
                var antigo = Peca(db, tr, MemberKind.Pilar, new Point3d(9000, 0, 0), new Point3d(9000, 0, 6000));
                Assert.Equal(1, ColumnLevelOps.CountAttached(db, tr, mudou.Keys));
                Assert.Equal(1, ColumnLevelOps.FollowLevels(db, tr, mudou));
                ColumnLevelOps.Vertical(MemberGeo.Read(tr, preso), out double zb, out double zt);
                Assert.Equal(-100, zb, 3); Assert.Equal(6450, zt, 3);                       // N3 −50, como antes
                Assert.Equal(3000, MemberGeo.Read(tr, outro).Length, 3);
                Assert.Equal(6000, MemberGeo.Read(tr, antigo).Length, 3);                   // sem nível gravado: não é mexido
                tr.Commit();
            }
        }
    }
}
