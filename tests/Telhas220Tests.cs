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
    /// <summary>2.20: HN_TELHAS, telhas planas sobre terças (um pano por água; em leque, um por vão com divisa em chanfro).</summary>
    public class Telhas220Tests
    {
        static MemberGeo Terca(Database db, Transaction tr, Point3d a, Point3d b)
        {
            var m = new MemberData { Kind = MemberKind.Viga, Profile = PurlinDef.Defaults()["perfil"], Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca };
            return MemberGeo.Read(tr, MemberFactory.Create(db, tr, m, a, b));
        }

        /// <summary>Uma água: fileiras a cada 1500 mm em planta, subindo 10 %, cada fileira com duas peças de 6000 mm.</summary>
        static List<MemberGeo> Agua(Database db, Transaction tr, int fileiras, double y0 = 0, double sinal = 1, Func<int, double> ponta = null)
        {
            var l = new List<MemberGeo>();
            for (int i = 0; i < fileiras; i++)
            {
                double y = y0 + sinal * 1500 * i, z = 6000 + 150 * i, x1 = ponta == null ? 12000 : ponta(i);
                l.Add(Terca(db, tr, new Point3d(0, y, z), new Point3d(6000, y, z)));
                l.Add(Terca(db, tr, new Point3d(6000, y, z), new Point3d(x1, y, z)));
            }
            return l;
        }

        static List<PartSnap> Telhas(ModelSnapshot s) => s.Parts.Where(x => x.Data.Kind == PartKind.Telha).ToList();
        static void SemErro(List<CheckItem> r) => Assert.True(!r.Any(c => c.Level == CheckLevel.Erro), string.Join(" | ", r.Select(c => c.Text)));

        [Fact]
        public void Agua_comum_vira_um_pano_do_beiral_a_cumeeira()
        {
            Apoio.Catalogo();
            List<CheckItem> r = null;
            var p = ConnectionDefs.DefaultsFlatSheets(); p.Set("lateral", 150);
            var s = Apoio.Rodar((db, tr) => r = Connections.FlatSheets(db, tr, Agua(db, tr, 5), p));
            SemErro(r);
            var t = Telhas(s);
            Assert.Single(t);
            double agua = Math.Sqrt(6000 * 6000 + 600 * 600) + 100;          // 4 vãos de terça no plano + beiral de baixo
            Assert.True(Math.Abs((12000 + 300) * agua - t[0].Data.AreaMm2) < 100);
            Assert.StartsWith("Telha ", t[0].Data.Spec);
            Assert.Equal("TELHA", t[0].Data.ConnType);
            Assert.NotNull(Catalog.FindRoof(t[0].Data.Spec.Substring(6).Trim()));
        }

        [Fact]
        public void Comprimento_maximo_divide_o_pano_em_pecas_com_transpasse()
        {
            Apoio.Catalogo();
            List<CheckItem> r = null;
            var p = ConnectionDefs.DefaultsFlatSheets(); p.Set("compMax", 3000); p.Set("transp", 200);
            var s = Apoio.Rodar((db, tr) => r = Connections.FlatSheets(db, tr, Agua(db, tr, 5), p));
            SemErro(r);
            double agua = Math.Sqrt(6000 * 6000 + 600 * 600) + 100;
            int n = ConnectionDefs.CurvedPieces(agua, 3000, 200, out double each);
            var t = Telhas(s);
            Assert.Equal(n, t.Count);
            Assert.True(n >= 3 && each <= 3000);
            Assert.All(t, x => Assert.True(Math.Abs(12000 * each - x.Data.AreaMm2) < 100));
        }

        [Fact]
        public void Duas_aguas_viram_dois_panos()
        {
            Apoio.Catalogo();
            List<CheckItem> r = null;
            var s = Apoio.Rodar((db, tr) =>
            {
                var l = Agua(db, tr, 5);
                l.AddRange(Agua(db, tr, 5, 13000, -1));          // a outra água, espelhada: cumeeira entre y = 6000 e y = 7000
                r = Connections.FlatSheets(db, tr, l, ConnectionDefs.DefaultsFlatSheets());
            });
            SemErro(r);
            Assert.Equal(2, Telhas(s).Count);
            Assert.Contains(r, c => c.Text.Contains("um por água"));
        }

        [Fact]
        public void Parar_nas_pontas_segue_a_linha_das_pontas_das_tercas()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var l = Agua(db, tr, 4, 0, 1, i => 9000 + 500 * i);          // pontas em 9000, 9500, 10000, 10500
                var p = ConnectionDefs.DefaultsFlatSheets(); p.Set("lateral", 100);
                var reto = Connections.PlanSheets(l, p).Panos.Single();
                Assert.Equal(10600, Math.Max(Math.Abs(reto.R0), Math.Abs(reto.L0)), 0);      // borda reta pela ponta mais saliente + beiral
                Assert.Equal(reto.R0, reto.R1, 3); Assert.Equal(reto.L0, reto.L1, 3);
                p.Set("pararPontas", true);
                var segue = Connections.PlanSheets(l, p).Panos.Single();
                var bordas = new[] { segue.L0, segue.L1, segue.R0, segue.R1 }.Select(v => Math.Round(Math.Abs(v))).OrderBy(v => v).ToArray();
                Assert.Equal(new double[] { 100, 100, 9100, 10600 }, bordas);                  // lado das pontas: 9000 + 100 embaixo, 10500 + 100 em cima
                var r = Connections.FlatSheets(db, tr, l, p);
                SemErro(r);
            }
        }

        [Fact]
        public void Leque_tem_um_pano_por_vao_com_divisa_sobre_o_apoio()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                Point3d Pt(double raio, double graus) => new Point3d(raio * Math.Cos(graus * Math.PI / 180), raio * Math.Sin(graus * Math.PI / 180), 6000 + (7000 - raio) * 0.1);
                var l = new List<MemberGeo>();
                foreach (double a in new[] { 0.0, 20 })
                    foreach (double raio in new[] { 3000.0, 5000, 7000 })
                        l.Add(Terca(db, tr, Pt(raio, a), Pt(raio, a + 20)));
                var p = ConnectionDefs.DefaultsFlatSheets(); p.Set("lateral", 0); p.Set("beiralBaixo", 0);
                var plan = Connections.PlanSheets(l, p);
                Assert.Null(plan.Erro);
                Assert.True(plan.Leque);
                Assert.Equal(2, plan.Panos.Count);
                Assert.Equal(2, plan.Panos.Count(x => x.DivL) + plan.Panos.Count(x => x.DivR));      // uma divisa, vista dos dois lados
                // todos os cantos caem sobre os apoios (raios a 0°, 20° e 40°)
                foreach (var pano in plan.Panos)
                {
                    Assert.True(pano.Desvio < 1);
                    foreach (double v in new[] { 0.0, pano.VLen })
                        foreach (double a in new[] { pano.Left(v), pano.Right(v) })
                        {
                            Point3d q = pano.At(a, v);
                            double g = Math.Atan2(q.Y, q.X) * 180 / Math.PI;
                            Assert.True(new[] { 0.0, 20, 40 }.Any(x => Math.Abs(g - x) < 0.05), "canto a " + g.ToString("0.00") + "°");
                        }
                }
                var r = Connections.FlatSheets(db, tr, l, p);
                SemErro(r);
                Assert.Contains(r, c => c.Text.Contains("leque") && c.Text.Contains("1 divisa"));
            }
        }

        [Fact]
        public void Uma_fileira_so_nao_gera_telha()
        {
            Apoio.Catalogo();
            var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var l = Agua(db, tr, 1);
                Assert.Contains(Connections.FlatSheets(db, tr, l, ConnectionDefs.DefaultsFlatSheets()), c => c.Level == CheckLevel.Erro);
            }
        }

        [Fact]
        public void Janela_recusa_valores_sem_sentido()
        {
            Apoio.Catalogo();
            var d = ConnectionDefs.Get(ConnectionDefs.FlatSheets);
            Assert.NotNull(d);
            var p = ConnectionDefs.DefaultsFlatSheets();
            Assert.DoesNotContain(d.Check(p), c => c.Level == CheckLevel.Erro);
            p.Set("transp", 7000);
            Assert.Contains(d.Check(p), c => c.Level == CheckLevel.Erro);
            p = ConnectionDefs.DefaultsFlatSheets(); p.Set("lateral", -1);
            Assert.Contains(d.Check(p), c => c.Level == CheckLevel.Erro);
        }
    }
}
