using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;
using ZwSoft.ZwCAD.Geometry;

namespace HnMetal.Tests
{
    /// <summary>2.5: placa de base dupla, conectores de cisalhamento e caderno de ligações.</summary>
    public class Versao25Tests
    {
        static ObjectId Peca(Database db, Transaction tr, MemberKind k, string perfil, Point3d a, Point3d b) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = k, Profile = perfil, Role = k == MemberKind.Pilar ? Roles.Pilar : Roles.Viga, Material = "ASTM A572 Gr.50", Justify = Justify.Centro }, a, b);

        [Fact]
        public void Placa_de_base_dupla_fica_centrada_entre_os_dois_pilares_e_cobre_os_dois()
        {
            Apoio.Catalogo();
            var db = new Database(); double d, bf;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var g1 = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(1000, 500, 0), new Point3d(1000, 500, 4000)));
                var g2 = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(1600, 500, 0), new Point3d(1600, 500, 4000)));
                d = g1.Profile.D; bf = g1.Profile.Bf;
                var env = Connections.TwinColumn(g1, g2, out string why);
                Assert.Null(why);
                Assert.Equal(g1.Handle + "," + g2.Handle, env.Handle);
                // os pilares em pé têm a alma ao longo de Y do mundo: na direção X (entre eles) a medida é a largura da mesa
                Assert.Equal(600 + bf, env.Profile.D, 1); Assert.Equal(d, env.Profile.Bf, 1);
                var p = ConnectionDefs.DefaultsBasePlate(env.Profile);
                var ck = Connections.BasePlate(db, tr, env, p, "pb2");
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            var snap = ModelReader.Snapshot(db);
            var placa = snap.Parts.Single(x => x.Data.ConnType == ConnectionDefs.BasePlate && x.Data.Kind == PartKind.Chapa && x.Data.Spec.StartsWith("Placa de base"));
            Assert.True(Draw2D.PartBox(placa, out V3 lo, out V3 hi));
            Assert.Equal(1300, (lo.X + hi.X) / 2, 1); Assert.Equal(500, (lo.Y + hi.Y) / 2, 1); Assert.Equal(0, hi.Z, 1);
            Assert.True(lo.X <= 1000 - bf / 2 && hi.X >= 1600 + bf / 2, $"placa cobre os dois pilares em X: {lo.X:0}..{hi.X:0}");
            Assert.True(lo.Y <= 500 - d / 2 && hi.Y >= 500 + d / 2, $"placa cobre os pilares em Y: {lo.Y:0}..{hi.Y:0}");
            Assert.Equal(2, placa.Data.Hosts.Split(',').Length);
        }

        [Fact]
        public void Placa_de_base_dupla_recusa_pares_invalidos()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(0, 0, 0), new Point3d(0, 0, 4000)));
                var longe = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(5000, 0, 0), new Point3d(5000, 0, 4000)));
                var alto = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(500, 0, 300), new Point3d(500, 0, 4000)));
                var viga = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Viga, "W200x35,9", new Point3d(0, 0, 4000), new Point3d(500, 0, 4000)));
                Assert.Null(Connections.TwinColumn(a, longe, out string w1)); Assert.Contains("longe", w1);
                Assert.Null(Connections.TwinColumn(a, alto, out string w2)); Assert.Contains("níveis", w2);
                Assert.Null(Connections.TwinColumn(a, viga, out string w3)); Assert.Contains("verticais", w3);
                tr.Commit();
            }
        }

        [Fact]
        public void Conectores_ficam_em_cima_da_mesa_com_o_passo_pedido_e_sao_refeitos_ao_editar()
        {
            Apoio.Catalogo();
            var db = new Database(); double d; ConnParams p; ObjectId idV;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                idV = Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 3000), new Point3d(6000, 0, 3000));
                var v = MemberGeo.Read(tr, idV);
                d = v.Profile.D;
                p = ConnectionDefs.DefaultsStuds(v.Profile); p.Set("s", 250); p.Set("e0", 100);
                var ck = Connections.Studs(db, tr, v, p, "st1");
                Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                Assert.Contains(ck, c => c.Level == CheckLevel.Atencao && c.Text.Contains("não é calculada"));
                tr.Commit();
            }
            var pinos = ModelReader.Snapshot(db).Parts.Where(x => x.Data.ConnType == ConnectionDefs.Studs).ToList();
            Assert.Equal(24, pinos.Count);                                  // (6000 − 200) / 250 = 23 passos → 24 pinos, sobra igual nas pontas
            Assert.Single(pinos.Where(x => x.Data.Params != ""));
            var xs = pinos.Select(x => { Assert.True(Draw2D.PartBox(x, out V3 lo, out V3 hi)); Assert.Equal(3000 + d / 2, lo.Z, 1); Assert.Equal(3000 + d / 2 + 105, hi.Z, 1); Assert.Equal(0, (lo.Y + hi.Y) / 2, 1); return (lo.X + hi.X) / 2; }).OrderBy(x => x).ToList();
            Assert.Equal(125, xs[0], 1); Assert.Equal(6000 - 125, xs[xs.Count - 1], 1); Assert.Equal(250, xs[1] - xs[0], 1);

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = MemberGeo.Read(tr, idV);
                var p2 = p.Clone(); p2["filas"] = ConnectionDefs.StudRows[1]; p2.Set("g", 90);
                var ck = Connections.RebuildNew(db, tr, ConnectionDefs.Studs, "st1", v, null, p2, "st2");
                Assert.NotNull(ck); Assert.DoesNotContain(ck, c => c.Level == CheckLevel.Erro);
                tr.Commit();
            }
            pinos = ModelReader.Snapshot(db).Parts.Where(x => x.Data.ConnType == ConnectionDefs.Studs).ToList();
            Assert.Equal(48, pinos.Count); Assert.All(pinos, x => Assert.Equal("st2", x.Data.ConnId));
            Assert.Equal(2, pinos.Select(x => { Draw2D.PartBox(x, out V3 lo, out V3 hi); return Math.Round((lo.Y + hi.Y) / 2); }).Distinct().Count(y => Math.Abs(Math.Abs(y) - 45) < 1));
        }

        [Fact]
        public void Conectores_conferem_passo_altura_e_filas()
        {
            Apoio.Catalogo();
            var w = Catalog.Find("W310x38,7");
            var p = ConnectionDefs.DefaultsStuds(w);
            var def = ConnectionDefs.Get(ConnectionDefs.Studs);
            Assert.DoesNotContain(def.Check(p), c => c.Level == CheckLevel.Erro);
            p.Set("s", 100); Assert.Contains(def.Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("6 d"));
            p.Set("s", 200); p.Set("h", 60); Assert.Contains(def.Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("4 d"));
            p.Set("h", 105); p.Set("laje", 20); Assert.Contains(def.Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("8 × laje"));
            p.Set("laje", 0); p["filas"] = ConnectionDefs.StudRows[1]; p.Set("g", 50); Assert.Contains(def.Check(p), c => c.Level == CheckLevel.Erro && c.Text.Contains("Entre as filas"));
            Assert.Equal(new[] { 3000.0 }, ConnectionDefs.StudPositions(6000, 3000, 200));
            Assert.True(ConnSketch.For(ConnectionDefs.Studs, "").Count > 5);
            Assert.Contains(ConnSketch.Families, f => f[0] == ConnectionDefs.Studs && f[3] == "HN_CONECTORES");
        }

        [Fact]
        public void Caderno_de_ligacoes_agrupa_ligacoes_iguais()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                for (int i = 0; i < 3; i++)
                {
                    var c = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Pilar, "W200x35,9", new Point3d(i * 5000, 0, 0), new Point3d(i * 5000, 0, 4000)));
                    var p = ConnectionDefs.DefaultsBasePlate(c.Profile);
                    if (i == 2) p.Set("t", 25);
                    Connections.BasePlate(db, tr, c, p, "pb" + i);
                }
                var v = MemberGeo.Read(tr, Peca(db, tr, MemberKind.Viga, "W310x38,7", new Point3d(0, 0, 4000), new Point3d(5000, 0, 4000)));
                Connections.Studs(db, tr, v, ConnectionDefs.DefaultsStuds(v.Profile), "st");
                tr.Commit();
            }
            var rows = ConnBook.Build(ModelReader.Snapshot(db).Parts.Select(x => x.Data));
            Assert.Equal(3, rows.Count);
            Assert.Equal(new[] { 2, 1 }, rows.Where(r => r.Type == ConnectionDefs.BasePlate).Select(r => r.Count).ToArray());
            Assert.Equal(1, rows.Single(r => r.Type == ConnectionDefs.Studs).Count);
            Assert.DoesNotContain(rows, r => r.Params.Contains("_"));
            string csv = ConnBook.ToCsv(rows, "Obra");
            Assert.Contains("L1;", csv); Assert.Contains("Total de ligações;4", csv);
        }
    }
}
