using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.8: montagem em fábrica ou obra e as listas de parafusos, soldas e furos.</summary>
    public class Versao28Tests
    {
        static PartData Pf(string conn, string site = "") => new PartData { Kind = PartKind.Parafuso, ConnId = conn, Spec = "A325 3/4\" x 2\"", Material = "ASTM A325", Site = site };
        static PartData Ch(string conn, string pars = "", string site = "") => new PartData { Kind = PartKind.Chapa, ConnId = conn, ConnType = ConnectionDefs.BasePlate, Spec = "CH 16", Thickness = 16, Params = pars, Site = site };

        [Fact]
        public void Sem_marcacao_parafuso_e_de_obra_e_solda_e_de_fabrica()
        {
            Assert.Equal(Erection.Field, Erection.SiteOf(Pf("a"), ""));
            Assert.Equal(Erection.Shop, Erection.SiteOf(Ch("a"), ""));
            var p = new ConnParams(); p["soldaOnde"] = "Em obra (solda de campo)";
            Assert.Equal(Erection.Field, Erection.SiteOf(Ch("a"), p.Serialize()));
            Assert.Equal(Erection.Shop, Erection.SiteOf(Ch("a", "", Erection.Shop), p.Serialize()));   // a marcação vence o padrão
        }

        [Fact]
        public void Lista_de_parafusos_separa_fabrica_e_obra_e_fecha_o_total()
        {
            var parts = new List<PartData> { Pf("a"), Pf("a"), Pf("b", Erection.Shop), Pf("b", Erection.Shop), Pf("b", Erection.Shop), Ch("a") };
            var rows = Erection.Bolts(parts);
            var r = Assert.Single(rows);
            Assert.Equal(3, r.Shop); Assert.Equal(2, r.Field); Assert.Equal(5, r.Total);
            string csv = Erection.BoltsCsv(parts, "Galpão");
            Assert.Contains("TOTAL;;;3;2;5", csv);
        }

        [Fact]
        public void Relatorio_de_soldas_junta_ligacoes_iguais_e_diz_onde_solda()
        {
            Apoio.Catalogo();
            var parts = new List<PartData> { Ch("a", "x=1"), Ch("a"), Ch("b", "x=1"), Ch("b"), Ch("c", "x=1", Erection.Field), Pf("d") };
            var rows = Erection.Welds(parts);
            Assert.Equal(2, rows.Count);
            Assert.Equal(2, rows.Single(r => r.Site == "Fábrica").Count);
            Assert.Equal(1, rows.Single(r => r.Site == "Obra").Count);
            Assert.DoesNotContain(rows, r => r.ConnId == "d");     // só parafuso: não tem solda
        }

        [Fact]
        public void Lista_de_furos_junta_pecas_iguais_e_resume_por_diametro()
        {
            Apoio.Catalogo();
            string w = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I).Name;
            string furos = MemberHoles.Serialize(new[] { new MemberHole { Face = 'A', X = 100, Y = 0, D = 18 }, new MemberHole { Face = 'S', X = 200, Y = 30, D = 22 } });
            var ms = new List<MemberData>
            {
                new MemberData { Profile = w, Mark = "V1", Holes = furos, Length = 3000 },
                new MemberData { Profile = w, Mark = "V1", Holes = furos, Length = 3000 },
                new MemberData { Profile = w, Mark = "V2", Length = 3000 }
            };
            var rows = Erection.Holes(ms);
            Assert.Equal(2, rows.Count);
            Assert.All(rows, r => { Assert.Equal("V1", r.Mark); Assert.Equal(2, r.Pieces); });
            string csv = Erection.HolesCsv(ms);
            Assert.Contains("18;2", csv); Assert.Contains("22;2", csv);
        }

        [Fact]
        public void Marcar_a_montagem_grava_nas_pecas_da_ligacao_e_nao_muda_as_outras()
        {
            var snap = Apoio.Rodar((db, tr) =>
            {
                string h = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.I && p.D >= 200 && p.Bf >= 200).Name;
                var ids = new[] { 0.0, 6000.0 }.Select(x => MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = h, Material = "ASTM A572 Gr.50" }, new Point3d(x, 0, 0), new Point3d(x, 0, 4000))).ToList();
                var conns = new List<string>();
                foreach (var id in ids)
                {
                    var g = MemberGeo.Read(tr, id);
                    Connections.BasePlate(db, tr, g, ConnectionDefs.DefaultsBasePlate(g.Profile), Connections.NewId());
                }
                var c0 = Connections.ConnsOfHosts(db, tr, new HashSet<string> { MemberGeo.Read(tr, ids[0]).Handle });
                Assert.Single(c0);
                Assert.True(Connections.SetSite(db, tr, c0[0], null, Erection.Field) > 0);
                Assert.Equal(0, Connections.SetSite(db, tr, c0[0], null, Erection.Field));     // já estava: nada muda
            });
            var chapas = snap.Parts.Where(p => p.Data.Kind == PartKind.Chapa).ToList();
            Assert.Contains(chapas, p => p.Data.Site == Erection.Field);
            Assert.Contains(chapas, p => p.Data.Site == "");
            Assert.All(snap.Parts.Where(p => Erection.IsFastener(p.Data.Kind)), p => Assert.Equal("", p.Data.Site));
            var soldas = Erection.Welds(snap.Parts.Select(p => p.Data));
            Assert.Equal(2, soldas.Sum(r => r.Count));
            Assert.Contains(soldas, r => r.Site == "Obra");
        }

        [Fact]
        public void Peca_sem_marcacao_grava_o_mesmo_dicionario_de_antes()
        {
            Assert.False(new PartData { Kind = PartKind.Chapa }.ToDict().ContainsKey("local"));
            var d = new PartData { Kind = PartKind.Chapa, Site = Erection.Field }.ToDict();
            Assert.Equal(Erection.Field, PartData.FromDict(d).Site);
        }
    }
}
