using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    public class Etapa3Tests
    {
        [Fact]
        public void N03_Marca_e_gravada_na_peca_e_nao_muda_quando_o_modelo_cresce()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                new CoverBuilder(db, tr, Apoio.Trelica130()).Build();
                Assert.Equal(110, MarkWriter.Apply(db, tr));
                tr.Commit();
            }
            string MarcaGravada(string perfil, double compr)
            {
                using (var tr = db.TransactionManager.StartTransaction())
                    foreach (ObjectId id in DwgStore.ModelSpace(db, tr))
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                        if (br == null || !DwgStore.IsMember(br, tr)) continue;
                        var m = DwgStore.ReadMember(br, tr);
                        if (m.Profile == perfil && Math.Abs(m.Length - compr) < 1) return m.Mark;
                    }
                return null;
            }
            Assert.Equal("MT1", MarcaGravada("L 2\" x 1/4\"", 1284));
            // segunda treliça, com outra altura: as marcas da primeira não mudam e as novas não repetem
            var p2 = Apoio.Trelica130(); p2.Set("h0", 1000);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var b = new CoverBuilder(db, tr, p2); b.Place(new ZwSoft.ZwCAD.Geometry.Point3d(5000, 0, 0), ZwSoft.ZwCAD.Geometry.Vector3d.YAxis); b.Build();
                Assert.True(MarkWriter.Apply(db, tr) > 0);
                Assert.Equal(0, MarkWriter.Apply(db, tr));           // rodar de novo não mexe em nada
                tr.Commit();
            }
            Assert.Equal("MT1", MarcaGravada("L 2\" x 1/4\"", 1284));
            Assert.Equal("MT2", MarcaGravada("L 2\" x 1/4\"", 1034));
            // banzos iguais nas duas treliças: continuam só BS1 e BI1 (4 peças, 2 marcas)
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var banzos = DwgStore.ModelSpace(db, tr).Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead) as BlockReference)
                    .Where(br => br != null && DwgStore.IsMember(br, tr)).Select(br => DwgStore.ReadMember(br, tr)).Where(m => m.Profile == "U 150x50x3" && Math.Abs(m.Length - 17275) < 1).ToList();
                Assert.Equal(4, banzos.Count);
                Assert.Equal(new[] { "BI1", "BS1" }, banzos.Select(m => m.Mark).Distinct().OrderBy(x => x).ToArray());
            }
        }

        [Fact]
        public void N05_Lista_traz_as_barras_do_banzo_emendado()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var rows = MarkList.Build(s.Members, s.Parts);
            Assert.Equal("3 barras: 6000 + 5931 + 5344", rows.Single(r => r.Mark == "BS1").Bars);
            Assert.Equal("3 barras: 5344 + 5931 + 6000", rows.Single(r => r.Mark == "BI1").Bars);
            Assert.Equal("", rows.Single(r => r.Mark == "MT1").Bars);
        }

        [Fact]
        public void D07_Chapas_iguais_tem_um_croqui_so()
        {
            var s = Apoio.Gerar(Apoio.Trelica130(), out _);
            var cro = SheetPlanner.PlateSketches(s).Select(v => v.Title).ToList();
            Assert.Single(cro, t => t.Contains("TALA DE EMENDA"));
            Assert.Contains(cro, t => t.Contains("TALA DE EMENDA") && t.Contains("4 UNID."));
            Assert.Single(cro, t => t.Contains("BANZO SUPERIOR"));
        }

        [Fact]
        public void D08_Chamadas_do_detalhe_de_apoio_sem_repeticao_e_curtas()
        {
            var v = VistaTrelicaTests.Vistas(out _).First(x => x.Title.Contains("DETALHE DO APOIO A") && x.Title.EndsWith("FRONTAL"));
            var txt = v.Callouts.Select(c => c.Item3).ToList();
            Assert.Equal(txt.Count, txt.Distinct().Count());
            Assert.All(txt, t => Assert.True(t.Length <= 60, t));
            Assert.Contains(txt, t => t.StartsWith("8 × CHUMBADOR"));          // 4 por chapa, duas chapas: uma chamada só
            Assert.Equal("Chapa lateral do banzo superior CH 12.5 x 260 x 182", Annot2D.ShortSpec("Chapa lateral do banzo superior CH 12.5 x 260 x 182 (insert: chumbadores soldados atrás; treliça soldada em obra)"));
        }

        [Fact]
        public void D09_Vista_lateral_do_apoio_olha_de_dentro_do_vao()
        {
            var vs = VistaTrelicaTests.Vistas(out _);
            var a = vs.First(x => x.Title.Contains("DETALHE DO APOIO A") && x.Title.EndsWith("LATERAL"));
            Assert.True(a.Dir.Y > 0.9, "apoio A fica no início do vão (Y pequeno): o olho fica do lado +Y");
        }
    }
}
