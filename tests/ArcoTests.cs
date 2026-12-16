using System;
using System.Collections.Generic;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    /// <summary>Cobertura treliçada em arco (segmentos retos de nó a nó) nos dois assistentes e correntes desencontradas.</summary>
    public class ArcoTests
    {
        static V3 A(MemberGeo g) => new V3(g.P1.X, g.P1.Y, g.P1.Z);
        static V3 B(MemberGeo g) => new V3(g.P2.X, g.P2.Y, g.P2.Z);

        /// <summary>Peças lidas do desenho simulado, com a posição e os eixos da seção.</summary>
        public static List<MemberGeo> Geos(Database db, Transaction tr)
        {
            var r = new List<MemberGeo>();
            foreach (ObjectId id in DwgStore.ModelSpace(db, tr)) { var g = MemberGeo.Read(tr, id); if (g != null) r.Add(g); }
            return r;
        }

        public static ConnParams Cobertura(string forma, string sistema = "Biapoiada")
        {
            var p = CoverDef.Defaults(); p["forma"] = forma; p["sistema"] = sistema; p["vaos"] = "15000"; p.Set("ntrel", 3); p.Set("flecha", 2000);
            return p;
        }
        public static ConnParams Galpao(string forma)
        {
            var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)"; p["aguas"] = forma; p.Set("npor", 2); p.Set("vao", 18000); p.Set("flecha", 2500);
            return p;
        }

        [Fact]
        public void Segmentos_iguais_com_os_nos_na_circunferencia()
        {
            var a = new RoofArc(0, 15000, 2000, 12);
            Assert.Equal(15062.5, a.R, 1);                                    // (s²/4 + f²) / 2f
            for (int k = 0; k <= 12; k++)
                Assert.Equal(a.R, Math.Sqrt(Math.Pow(a.Y[k] - 7500, 2) + Math.Pow(a.Z[k] + a.R - 2000, 2)), 3);
            var seg = Enumerable.Range(0, 12).Select(k => a.Length(a.Y[k], a.Y[k + 1])).ToList();
            Assert.True(seg.Max() - seg.Min() < 0.01);
            Assert.Equal(2000, a.At(7500), 3);
        }

        [Theory]
        [InlineData(1700)] [InlineData(1200)] [InlineData(2500)] [InlineData(900)]
        public void Tercas_respeitam_o_espacamento_e_fogem_da_quina(double smax)
        {
            var a = new RoofArc(0, 15000, 2000, 12);
            var ys = a.Purlins(150, 7350, smax);
            Assert.Equal(150, ys.First(), 3); Assert.Equal(7350, ys.Last(), 3);
            for (int i = 0; i + 1 < ys.Count; i++) Assert.InRange(a.Length(ys[i], ys[i + 1]), 100, smax + 1);
            foreach (var y in ys.Skip(1).Take(ys.Count - 2))
                foreach (var n in a.Y.Skip(1).Take(11)) Assert.True(Math.Abs(a.Length(Math.Min(y, n), Math.Max(y, n))) > RoofArc.PurlinClear - 1, $"terça em {y:0} na quina {n:0}");
        }

        void Conferir(ModelSnapshot s, List<MemberGeo> ms, List<string> problemas, int trelicas, int segmentos, bool paralelo, double flecha)
        {
            Assert.DoesNotContain(problemas, x => x.Contains("não encontrado") || x.Contains("muito curto") || x.Contains("Exception"));
            var bs = ms.Where(m => m.Data.Role == Roles.BanzoSup).ToList(); var bi = ms.Where(m => m.Data.Role == Roles.BanzoInf).ToList();
            Assert.Equal(trelicas * segmentos, bs.Count);
            Assert.Equal(trelicas * (paralelo ? segmentos + 2 : 1), bi.Count);
            Assert.True(bs.Max(m => m.Data.Length) - bs.Min(m => m.Data.Length) < 0.5, "segmentos do banzo superior diferentes");
            // pontas dos segmentos se encontram e o topo está na flecha
            double z0 = bs.Min(m => Math.Min(m.P1.Z, m.P2.Z)), z1 = bs.Max(m => Math.Max(m.P1.Z, m.P2.Z));
            Assert.Equal(flecha, z1 - z0, 0);
            foreach (var grp in new[] { bs, bi })
                foreach (var t in grp.GroupBy(m => Math.Round(m.P1.X)))
                {
                    var pts = t.SelectMany(m => new[] { A(m), B(m) }).ToList();
                    Assert.Equal(2, pts.Count(q => pts.Count(o => o.Dist(q) < 0.5) == 1));       // só as duas pontas ficam livres
                }
            // abas para dentro: no superior a alma fica acima do eixo; no inferior, abaixo
            Assert.All(bs, m => Assert.True(m.X.Z < -0.5)); Assert.All(bi, m => Assert.True(m.X.Z > 0.5));
            // terças assentadas no banzo: base a meia altura do banzo acima do eixo, sem entrar nem flutuar
            foreach (var t in ms.Where(m => m.Data.Role == Roles.Terca))
            {
                double d = bs.Min(b => Audit.DistPointSeg(new V3(b.P1.X, t.P1.Y, t.P1.Z), A(b), B(b)));
                Assert.InRange(d, bs[0].Profile.Bf / 2 - 0.6, bs[0].Profile.Bf / 2 + 0.6);
            }
            // dois cortes de corrente na mesma terça nunca usam o mesmo furo
            var cor = ms.Where(m => m.Data.Role == Roles.Corrente || m.Data.Role == Roles.Tirante).ToList();
            Assert.NotEmpty(cor);
            for (int i = 0; i < cor.Count; i++)
                for (int j = i + 1; j < cor.Count; j++)
                    foreach (var p in new[] { A(cor[i]), B(cor[i]) }) foreach (var q in new[] { A(cor[j]), B(cor[j]) })
                        Assert.True(p.Dist(q) > 30, "correntes no mesmo furo");
            Assert.Contains(s.Parts, x => x.Data.ConnType == "TELHA" && x.Data.AreaMm2 > 1e7);
        }

        [Theory]
        [InlineData(RoofArc.StraightBottom, "Biapoiada")] [InlineData(RoofArc.ParallelBottom, "Biapoiada")] [InlineData(RoofArc.StraightBottom, "Biapoiada com balanço")]
        public void Cobertura_em_arco(string forma, string sistema)
        {
            List<MemberGeo> ms = null; CoverBuilder b = null; var p = Cobertura(forma, sistema);
            if (sistema.Contains("balanço")) { p.Set("balE", 1500); p.Set("balD", 1500); }
            Assert.DoesNotContain(CoverDef.Check(p), c => c.Level == CheckLevel.Erro);
            var s = Apoio.Rodar((db, tr) => { b = new CoverBuilder(db, tr, p); b.Build(); ms = Geos(db, tr); });
            if (sistema.Contains("balanço")) { Assert.True(s.Members.Count(m => m.Data.Role == Roles.BanzoSup) >= 36); return; }
            Conferir(s, ms, b.Problems, 3, 12, RoofArc.IsParallel(forma), 2000);
        }

        [Theory]
        [InlineData(RoofArc.StraightBottom)] [InlineData(RoofArc.ParallelBottom)]
        public void Galpao_em_arco(string forma)
        {
            List<MemberGeo> ms = null; ShedBuilder b = null; var p = Galpao(forma);
            Assert.DoesNotContain(ShedDef.Check(p), c => c.Level == CheckLevel.Erro);
            var s = Apoio.Rodar((db, tr) => { b = new ShedBuilder(db, tr, p); b.Build(); ms = Geos(db, tr); });
            Conferir(s, ms, b.Problems, 3, new ShedLayout(p).Panels, RoofArc.IsParallel(forma), 2500);
        }

        /// <summary>T-25: no arco, a mão-francesa que cruza o contravento fica mais em pé; as outras não mudam.</summary>
        [Theory]
        [InlineData("galpao", RoofArc.StraightBottom, 20000, 0)] [InlineData("galpao", RoofArc.ParallelBottom, 20000, 3000)]
        [InlineData("galpao", RoofArc.StraightBottom, 15000, 0)] [InlineData("galpao", RoofArc.StraightBottom, 25000, 0)]
        [InlineData("cobertura", RoofArc.StraightBottom, 15000, 0)] [InlineData("cobertura", RoofArc.ParallelBottom, 15000, 0)]
        public void Mao_francesa_nao_cruza_contravento(string motor, string forma, int vao, int flecha)
        {
            List<MemberGeo> ms = null; List<string> avisos = null;
            Apoio.Rodar((db, tr) =>
            {
                if (motor == "galpao")
                {
                    var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)"; p["aguas"] = forma; p.Set("vao", vao); p.Set("flecha", flecha);
                    var b = new ShedBuilder(db, tr, p); b.Build(); avisos = b.Problems;
                }
                else
                {
                    var p = CoverDef.Defaults(); p["forma"] = forma; p.Set("flecha", flecha);
                    var b = new CoverBuilder(db, tr, p); b.Build(); avisos = b.Problems;
                }
                ms = Geos(db, tr);
            });
            var mf = ms.Where(m => m.Data.Role == Roles.MaoFrancesa).ToList();
            var cv = ms.Where(m => m.Data.Role == Roles.Contravento && Math.Abs(m.P2.Y - m.P1.Y) > 500).ToList();
            Assert.NotEmpty(mf); Assert.NotEmpty(cv);
            double menor = mf.Min(a => cv.Min(b => Audit.SegSegDist(A(a), B(a), A(b), B(b), out _, out _)));
            var alcance = mf.GroupBy(m => Math.Round(Math.Abs(m.P2.X - m.P1.X))).OrderByDescending(g => g.Key).Select(g => $"{g.Key}x{g.Count()}");
            _out.WriteLine($"{motor} {forma} {vao}: menor distância {menor:0.0}; alcances {string.Join(" ", alcance)}; {string.Join(" | ", avisos)}");
            Assert.DoesNotContain(avisos, x => x.Contains("não coube mais em pé"));
            Assert.True(menor >= 44, $"menor distância {menor:0.0} mm");
        }

        [Fact]
        public void Mao_francesa_so_muda_quando_encosta()
        {
            // mão-francesa no plano XZ, subindo para +X; contravento paralelo a Y cruzando por cima, a uma distância conhecida
            Tuple<V3, V3> Eixo(double a) => Tuple.Create(new V3(0, 0, 0), new V3(a, 0, 1000));
            Tuple<V3, V3> Barra(double x, double z) => Tuple.Create(new V3(x, -500, z), new V3(x, 500, z));
            double gap = KneeClear.AxisGap(50, 16);
            Assert.Equal(1000, KneeClear.Reach(1000, 500, Eixo, new List<Tuple<V3, V3>>(), gap, out bool ok)); Assert.True(ok);
            Assert.Equal(1000, KneeClear.Reach(1000, 500, Eixo, new[] { Barra(500 + 48 * Math.Sqrt(2), 500) }, gap, out ok)); Assert.True(ok);   // 48 mm: perto, sem encostar
            double r = KneeClear.Reach(1000, 500, Eixo, new[] { Barra(500, 500) }, gap, out ok);
            Assert.True(ok); Assert.InRange(r, 500, 975); var e = Eixo(r); Assert.True(Audit.DistPointSeg(new V3(500, 0, 500), e.Item1, e.Item2) >= gap);
            Assert.Equal(1000, KneeClear.Reach(1000, 950, Eixo, new[] { Barra(500, 500) }, gap, out ok)); Assert.False(ok);                  // não cabe: avisa e mantém
        }

        readonly Xunit.Abstractions.ITestOutputHelper _out;
        public ArcoTests(Xunit.Abstractions.ITestOutputHelper o) { _out = o; }

        [Fact]
        public void Arco_impossivel_nao_deixa_gerar()
        {
            var p = Cobertura(RoofArc.StraightBottom, CoverDef.Systems[2]); Assert.Contains(CoverDef.Check(p), c => c.Block);
            p = Cobertura(RoofArc.ParallelBottom, CoverDef.Systems[1]); Assert.Contains(CoverDef.Check(p), c => c.Block);
            p = Cobertura(RoofArc.StraightBottom); p.Set("flecha", 8000); Assert.Contains(CoverDef.Check(p), c => c.Block);
            p = Galpao(RoofArc.StraightBottom); p["tipo"] = "Alma cheia (viga I)"; Assert.Contains(ShedDef.Check(p), c => c.Block);
        }

        [Fact]
        public void Galpao_padrao_sem_porcas_de_corrente_sobrepostas()
        {
            List<MemberGeo> ms = null;
            Apoio.Rodar((db, tr) => { new ShedBuilder(db, tr, ShedDef.Defaults()).Build(); ms = Geos(db, tr); });
            var cor = ms.Where(m => m.Data.Role == Roles.Corrente || m.Data.Role == Roles.Tirante).ToList();
            for (int i = 0; i < cor.Count; i++)
                for (int j = i + 1; j < cor.Count; j++)
                    Assert.True(Math.Min(Math.Min(A(cor[i]).Dist(A(cor[j])), A(cor[i]).Dist(B(cor[j]))), Math.Min(B(cor[i]).Dist(A(cor[j])), B(cor[i]).Dist(B(cor[j])))) > 30);
        }
    }
}
