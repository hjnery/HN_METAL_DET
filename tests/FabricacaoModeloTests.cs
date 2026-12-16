using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.4: relatórios de fabricação tirados de um modelo de verdade (pórtico com ligação rígida).</summary>
    public class FabricacaoModeloTests
    {
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, Point3d a, Point3d b) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = k == MemberKind.Pilar ? Roles.Pilar : Roles.Viga, Material = "ASTM A572 Gr.50", Justify = Justify.Centro }, a, b);

        [Fact]
        public void Plano_de_corte_e_compras_saem_do_modelo()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var c1 = Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(6000, 0, 0), new Point3d(6000, 0, 4000));
                var v = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3500), new Point3d(6000, 0, 3500));
                var beam = MemberGeo.Read(tr, v);
                var ck = Connections.FlangePlates(db, tr, beam, Connections.NearEnd(beam, new Point3d(0, 0, 3500)), MemberGeo.Read(tr, c1), ConnectionDefs.DefaultsFlangePlates(beam.Profile), "lig1");
                Assert.False(ck.Any(c => c.Level == CheckLevel.Erro), string.Join(" | ", ck.Select(c => c.Text)));
                tr.Commit();
            }
            var snap = ModelReader.Snapshot(db);
            var plan = FabReports.Plan(snap, "Misto", 5, 0);
            Assert.Equal(2, plan.Count);
            var pil = plan.Single(g => g.Profile == "W250x73");
            Assert.Equal(12000, pil.Stock); Assert.Single(pil.Bars); Assert.Equal(2, pil.Bars[0].Cuts.Count);     // 2 × 4000 numa barra de 12 m
            var rows = Purchase.Build(plan, snap.Parts.Select(p => p.Data));
            Assert.Equal(2, rows.Count(r => r.Class == "Perfil"));
            Assert.True(rows.Any(r => r.Class == "Chapa" && r.Quantity > 0 && r.Kg > 0), string.Join(" / ", snap.Parts.Where(p => p.Data.Kind == PartKind.Chapa).Select(p => p.Data.Spec + " t=" + p.Data.Thickness + " a=" + p.Data.AreaMm2 + " kg=" + p.Data.WeightKg)));
            Assert.True(rows.Where(r => r.Class == "Parafuso").Sum(r => r.Quantity) >= 8, string.Join(" / ", rows.Select(r => r.Class + ":" + r.Item + "=" + r.Quantity)));

            var files = FabReports.NcFiles(snap, out int nc, out int dxf, out _);
            Assert.Equal(2, nc);                                   // uma marca de pilar (2 iguais) e uma de viga
            Assert.True(dxf >= 3, "talas e chapa de alma com DXF: " + dxf);
            Assert.Equal(nc + dxf, files.Count);
            Assert.True(files["P1.nc1"].Contains("  2\r\n  W250x73,0\r\n  I\r\n  4000.00\r\n"), files["P1.nc1"]);
            Assert.All(files.Where(f => f.Key.EndsWith(".dxf")), f => Assert.Contains("POLYLINE", f.Value));
            Assert.Contains(files.Where(f => f.Key.EndsWith(".dxf")), f => f.Value.Contains("CIRCLE"));

            // colisão: a viga foi recuada pela ligação; sem a exclusão de peças ligadas, só encontros de ponta
            var hits = Clash.Find(snap.Members.Select(Clash.BoxOf).Where(b => b != null).ToList(), 10);
            Assert.DoesNotContain(hits, h => !h.AtEnd);
        }

        [Theory]
        [InlineData("TALAS")]
        [InlineData("CONSOLO")]
        public void Propagar_vale_para_viga_pilar_rigida_e_consolo(string qual)
        {
            Apoio.Catalogo();
            var db = new Database(); string tipo = qual == "TALAS" ? ConnectionDefs.FlangePlates : ConnectionDefs.Bracket;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var c1 = Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                Peca(db, tr, MemberKind.Pilar, "W250x73", new Point3d(6000, 0, 0), new Point3d(6000, 0, 4000));
                var v = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3500), new Point3d(6000, 0, 3500));
                var beam = MemberGeo.Read(tr, v); int end = Connections.NearEnd(beam, new Point3d(0, 0, 3500));
                var ck = qual == "TALAS" ? Connections.FlangePlates(db, tr, beam, end, MemberGeo.Read(tr, c1), ConnectionDefs.DefaultsFlangePlates(beam.Profile), "lig1")
                                         : Connections.Bracket(db, tr, beam, end, MemberGeo.Read(tr, c1), ConnectionDefs.DefaultsBracket(beam.Profile), "lig1");
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            int antes = ModelReader.Snapshot(db).Parts.Count;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = ConnCopy.Read(db, tr, "lig1");
                Assert.NotEqual(ConnCopy.Mode.Unsupported, src.Mode);
                var alvo = Assert.Single(ConnCopy.FindEqual(db, tr, src));
                Assert.NotEqual(src.End, alvo.End);
                var ck = ConnCopy.Apply(db, tr, src, alvo);
                Assert.NotNull(ck); Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                Assert.Empty(ConnCopy.FindEqual(db, tr, ConnCopy.Read(db, tr, "lig1")));      // o outro nó já tem: não propõe de novo
                tr.Commit();
            }
            var snap = ModelReader.Snapshot(db);
            Assert.Equal(2 * antes, snap.Parts.Count);
            Assert.Equal(2, snap.Parts.Where(p => p.Data.ConnType == tipo).Select(p => p.Data.ConnId).Distinct().Count());
            // a viga recuou nas duas pontas, do mesmo tanto
            var vg = snap.Members.Single(m => m.Data.Kind == MemberKind.Viga);
            Assert.Equal(vg.X1, 6000 - vg.X2, 1); Assert.True(vg.X1 > 5);
        }
    }
}
