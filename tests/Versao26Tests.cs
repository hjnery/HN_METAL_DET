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
    /// <summary>2.6: inverter, unir, quebrar e copiar peças; chapa avulsa; comparar conjuntos.</summary>
    public class Versao26Tests
    {
        static ObjectId Peca(Database db, Transaction tr, string perfil, Point3d a, Point3d b, Justify j = Justify.Base, double rot = 0) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Role = Roles.Terca, Material = "ZAR 345", Justify = j, RotationDeg = rot }, a, b);

        static string Ue() { Apoio.Catalogo(); return Catalog.AllProfiles.First(p => p.Shape == ShapeKind.UE && p.D >= 150).Name; }

        [Fact]
        public void Inverter_troca_o_lado_da_abertura_e_mantem_a_alma_e_o_comprimento()
        {
            string ue = Ue(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, ue, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000), Justify.Base, 12);
                var g = MemberGeo.Read(tr, id); Vector3d x0 = g.X, y0 = g.Y; Point3d a = g.P1, b = g.P2;
                Connections.FlipMember(db, tr, g);
                var h = MemberGeo.Read(tr, id);
                // a alma ocupa o mesmo lugar: face de fora antes em −bf/2; depois, a face de dentro da alma é que fica ali
                double bf = g.Bf, t = g.Profile.T;
                double antes = (a + x0 * (-bf / 2 + t / 2)).Y, depois = (h.P1 + h.X * (-bf / 2 + t / 2)).Y;   // meio da espessura da alma
                double antesZ = (a + x0 * (-bf / 2 + t / 2)).Z, depoisZ = (h.P1 + h.X * (-bf / 2 + t / 2)).Z;
                Assert.Equal(antes, depois, 1); Assert.Equal(antesZ, depoisZ, 1);
                Assert.Equal(b.X, h.P1.X, 1); Assert.Equal(a.X, h.P2.X, 1);
                Assert.True(h.Y.DotProduct(y0) > 0.9999, "a alma fica na mesma direção");
                Assert.True(h.X.DotProduct(x0) < -0.9999, "a abertura passa para o outro lado");
                Assert.Equal(6000, h.Data.Length, 1); Assert.Equal(-12, h.Data.RotationDeg, 6);
                Connections.FlipMember(db, tr, h);                                   // duas vezes = volta
                var k = MemberGeo.Read(tr, id);
                Assert.True(k.P1.DistanceTo(a) < 0.01 && k.X.DotProduct(x0) > 0.9999);
                tr.Commit();
            }
            Assert.Single(ModelReader.Snapshot(db).Members);
        }

        [Fact]
        public void Unir_junta_tercas_alinhadas_ponta_com_ponta_e_deixa_as_outras()
        {
            string ue = Ue(); var db = new Database(); var msgs = new List<string>(); int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var geos = new List<MemberGeo>
                {
                    MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(6005, 0, 3000), new Point3d(12000, 0, 3000))),      // vão 2 (selecionada primeiro)
                    MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000))),          // vão 1
                    MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(12005, 0, 3000), new Point3d(18000, 0, 3000))),     // vão 3
                    MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(0, 1500, 3000), new Point3d(6000, 1500, 3000))),    // outra linha: fica
                    MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(18500, 0, 3000), new Point3d(24000, 0, 3000))),     // folga de 500: fica
                };
                n = Connections.JoinMembers(db, tr, geos, 20, msgs);
                tr.Commit();
            }
            Assert.Equal(2, n); Assert.Empty(msgs);
            var ms = ModelReader.Snapshot(db).Members;
            Assert.Equal(3, ms.Count);
            var longa = ms.Single(m => Math.Abs(m.Data.Length - 18000) < 1);
            Assert.Equal(0, Math.Min(longa.X1, longa.X2), 1); Assert.Equal(18000, Math.Max(longa.X1, longa.X2), 1);
        }

        [Fact]
        public void Unir_nao_junta_perfis_diferentes_nem_U_virado()
        {
            string ue = Ue(); var db = new Database(); var msgs = new List<string>();
            string outro = Catalog.AllProfiles.First(p => p.Shape == ShapeKind.UE && p.Name != ue).Name;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(0, 0, 0), new Point3d(3000, 0, 0)));
                var b = MemberGeo.Read(tr, Peca(db, tr, outro, new Point3d(3000, 0, 0), new Point3d(6000, 0, 0)));
                var c = MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(9000, 0, 0), new Point3d(6000, 0, 0)));          // desenhada ao contrário: abertura virada
                var d = MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(-3000, 0, 0), new Point3d(0, 0, 0)));
                Assert.Equal(0, Connections.JoinMembers(db, tr, new[] { a, b }, 20, msgs)); Assert.Single(msgs);
                Assert.Equal(1, Connections.JoinMembers(db, tr, new[] { MemberGeo.Read(tr, a.Id), c, d }, 20, null));   // só a d (antes da a) entra
                tr.Commit();
            }
            Assert.Equal(3, ModelReader.Snapshot(db).Members.Count);
        }

        [Fact]
        public void Copiar_por_vaos_repete_as_pecas_nos_acumulados()
        {
            string ue = Ue(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(0, 0, 0), new Point3d(0, 0, 4000)));
                var b = MemberGeo.Read(tr, Peca(db, tr, ue, new Point3d(0, 0, 4000), new Point3d(0, 8000, 4000)));
                Assert.Null(GridParser.Parse("2x6000 4500", out var pos));
                var ids = Connections.CopyMembers(db, tr, new[] { a, b }, new Vector3d(10, 0, 0), pos.Skip(1));
                Assert.Equal(6, ids.Count);
                tr.Commit();
            }
            var ms = ModelReader.Snapshot(db).Members;
            Assert.Equal(8, ms.Count);
            Assert.Equal(new[] { 0.0, 6000, 12000, 16500 }, ms.Select(m => Math.Round(m.X1)).Distinct().OrderBy(x => x).ToArray());
            Assert.Equal(8, ms.Select(m => m.Data.Id).Distinct().Count());
        }

        [Fact]
        public void Chapa_avulsa_nasce_no_canto_com_furos_centrados_e_e_refeita_no_mesmo_lugar()
        {
            Apoio.Catalogo();
            var db = new Database(); var p = ConnectionDefs.DefaultsLoosePlate();
            p.Set("furos", true); p["paraf"] = Catalog.Bolts.First(b => b.Name.StartsWith("A325 3/4")).Name;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ck = Connections.LoosePlate(db, tr, new Point3d(1000, 2000, 500), Vector3d.XAxis, Vector3d.YAxis, p, "ch1");
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            var ch = ModelReader.Snapshot(db).Parts.Single();
            Assert.True(Draw2D.PartBox(ch, out V3 lo, out V3 hi));
            Assert.Equal(1000, lo.X, 1); Assert.Equal(1200, hi.X, 1); Assert.Equal(2000, lo.Y, 1); Assert.Equal(2300, hi.Y, 1); Assert.Equal(500, lo.Z, 1);
            var pl = PlateDxf.Parse(ch.Data.Shape);
            Assert.Equal(4, pl.Holes.Count); Assert.Equal(20.55, pl.Holes[0][2], 1);
            Assert.Equal(new[] { 50.0, 150 }, pl.Holes.Select(h => Math.Round(h[0])).Distinct().OrderBy(x => x).ToArray());
            Assert.Contains("4 furos", ch.Data.Spec);

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var p2 = ConnParams.Parse(ch.Data.Params); p2.Set("B", 400); p2.Set("furos", false);
                Assert.NotNull(Connections.RebuildLoosePlate(db, tr, "ch1", p2, "ch2"));
                tr.Commit();
            }
            ch = ModelReader.Snapshot(db).Parts.Single();
            Assert.True(Draw2D.PartBox(ch, out lo, out hi));
            Assert.Equal(1000, lo.X, 1); Assert.Equal(1400, hi.X, 1); Assert.Equal("ch2", ch.Data.ConnId); Assert.Empty(PlateDxf.Parse(ch.Data.Shape).Holes);
            // borda curta acusa erro
            var p3 = ConnectionDefs.DefaultsLoosePlate(); p3.Set("furos", true); p3["paraf"] = p["paraf"]; p3.Set("sx", 190);
            Assert.Contains(ConnectionDefs.Get(ConnectionDefs.LoosePlate).Check(p3), c => c.Level == CheckLevel.Erro);
        }

        [Fact]
        public void Comparar_conjuntos_acha_iguais_e_lista_as_diferencas()
        {
            MemberData M(string prof, double len) => new MemberData { Profile = prof, Material = "A36", Length = len };
            PartData C(string spec) => new PartData { Kind = PartKind.Chapa, Spec = spec, Material = "A36" };
            var a = new[] { M("L 2\"", 1500.2), M("L 2\"", 1500), M("U 6\"", 6000) };
            var b = new[] { M("U 6\"", 6000), M("L 2\"", 1499.8), M("L 2\"", 1500) };
            Assert.All(SetCompare.Diff(a, new[] { C("CH 6 x 100 x 200") }, b, new[] { C("CH 6 x 100 x 200") }), r => Assert.True(r.Equal));
            var d = SetCompare.Diff(a, new[] { C("CH 6 x 100 x 200") }, b.Take(2).Concat(new[] { M("L 2\"", 1700) }), new PartData[0]).Where(r => !r.Equal).ToList();
            Assert.Equal(3, d.Count);
            Assert.Contains(d, r => r.Item.Contains("1500") && r.A == 2 && r.B == 1);
            Assert.Contains(d, r => r.Item.Contains("1700") && r.A == 0 && r.B == 1);
            Assert.Contains(d, r => r.Item.Contains("CH 6") && r.A == 1 && r.B == 0);
        }

        [Fact]
        public void Tabela_de_furacao_e_auditoria_de_chapas()
        {
            Apoio.Catalogo();
            string csv = ShopTables.HoleTableCsv();
            var b = Catalog.Bolts.First(x => x.Name.StartsWith("A325 3/4"));
            string linha = csv.Split('\n').Single(l => l.StartsWith(b.Name + ";"));
            Assert.Contains(";20,55;", linha);                                        // 19,05 + 1,5
            Assert.Contains(";" + Nbr8800.MinEdge(b.D).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + ";", linha);
            Assert.Equal(Catalog.Bolts.Count + 2, csv.Split('\n').Count(l => l.Trim().Length > 0));
            double ok = Catalog.PlateThicknesses[2];
            var rows = ShopTables.PlateAudit(new[]
            {
                new PartData { Kind = PartKind.Chapa, Thickness = ok, WeightKg = 2 }, new PartData { Kind = PartKind.Chapa, Thickness = ok, WeightKg = 3 },
                new PartData { Kind = PartKind.Chapa, Thickness = 7.77, WeightKg = 1 }, new PartData { Kind = PartKind.Parafuso, Thickness = 99 },
            });
            Assert.Equal(2, rows.Count);
            Assert.True(rows.Single(r => r.Count == 2).Commercial); Assert.Equal(5, rows.Single(r => r.Count == 2).Kg, 6);
            Assert.False(rows.Single(r => Math.Abs(r.Thickness - 7.77) < 0.01).Commercial);
        }
    }
}
