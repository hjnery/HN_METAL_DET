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
    /// <summary>2.18 (sugestão do dono): terças com apoios em leque, ponta chanfrada na emenda e suporte para duas terças em ângulo.</summary>
    public class Tercas218Tests
    {
        static Profile Viga() { Apoio.Catalogo(); return Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.Bf >= 140).OrderBy(x => x.Bf).First(); }
        static Profile Ue() { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Name.StartsWith("Ue 150")); }

        /// <summary>Apoios horizontais saindo do centro em leque (raio 2000 a 8000), ou paralelos quando passo = 0.</summary>
        static List<MemberGeo> Apoios(Database db, Transaction tr, int n, double passoGraus, bool deDentroParaFora = true)
        {
            var r = new List<MemberGeo>(); var vg = Viga();
            for (int i = 0; i < n; i++)
            {
                Point3d a, b;
                if (passoGraus > 0)
                {
                    double t = i * passoGraus * Math.PI / 180;
                    a = new Point3d(2000 * Math.Cos(t), 2000 * Math.Sin(t), 3000); b = new Point3d(8000 * Math.Cos(t), 8000 * Math.Sin(t), 3000);
                }
                else { a = new Point3d(i * 5000, 0, 3000); b = new Point3d(i * 5000, 6000, 3000); }
                if (!deDentroParaFora) { var x = a; a = b; b = x; }
                var id = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, a, b);
                r.Add(MemberGeo.Read(tr, id));
            }
            return r;
        }

        static ConnParams Janela(bool suportes)
        {
            var p = PurlinDef.Defaults(6000, "", 0);
            p["esp"] = "500; 2*; 500"; p.Set("suportes", suportes); p.Set("folga", 10);
            return p;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Apoios_em_leque_a_ponta_de_baixo_e_a_de_fora_e_as_tercas_ficam_a_mesma_distancia_dela(bool deDentroParaFora)
        {
            PurlinMacro.Water w = null; var msgs = new List<CheckItem>();
            var s = Apoio.Rodar((db, tr) =>
            {
                w = PurlinMacro.Read(Apoios(db, tr, 3, 20, deDentroParaFora));
                PurlinMacro.Build(db, tr, w, Janela(false), msgs);
            });
            Assert.True(w.Fan);
            foreach (var sp in w.Sup) Assert.Equal(8000, Math.Sqrt(sp.Low.X * sp.Low.X + sp.Low.Y * sp.Low.Y), 0);      // ponta de baixo = a de fora
            Assert.True(w.FanMin < w.FanMax);
            var tercas = s.Members.Where(m => m.Data.Role == Roles.Terca).ToList();
            Assert.Equal(6, tercas.Count);                                    // 3 fileiras × 2 vãos
            // cada terça tem uma ponta num apoio de fora (reta, no eixo) e uma no apoio do meio (chanfrada)
            foreach (var m in tercas)
            {
                var cortes = EndCuts.Parse(m.Data.EndCuts);
                Assert.Single(cortes);
                var c = cortes[0];
                // ponta reta: sobre o eixo de um apoio de fora, a 500, 3000 ou 5500 mm da ponta de fora (raio 7500, 5000 ou 2500)
                double xr = c.End == 1 ? m.X2 : m.X1, yr = c.End == 1 ? m.Y2 : m.Y1;
                double raio = Math.Sqrt(xr * xr + yr * yr);
                Assert.Contains(new[] { 7500.0, 5000, 2500 }, v => Math.Abs(v - raio) < 1);
                double graus = Math.Atan2(yr, xr) * 180 / Math.PI;
                Assert.True(Math.Abs(graus) < 0.01 || Math.Abs(graus - 40) < 0.01, $"ponta reta a {graus:0.00}°");
            }
            Assert.Contains(msgs, k => k.Text.StartsWith("6 ponta(s) de terça cortada(s) paralela(s) ao apoio"));
        }

        [Fact]
        public void Ponta_chanfrada_fica_paralela_ao_apoio_com_meia_folga_de_cada_lado()
        {
            var s = Apoio.Rodar((db, tr) =>
            {
                var w = PurlinMacro.Read(Apoios(db, tr, 3, 20));
                PurlinMacro.Build(db, tr, w, Janela(false), null);
            });
            // apoio do meio a 20°: normal em planta do plano que passa pelo eixo dele
            double t = 20 * Math.PI / 180; var nrm = new V3(-Math.Sin(t), Math.Cos(t), 0);
            foreach (var m in s.Members.Where(x => x.Data.Role == Roles.Terca))
            {
                var c = EndCuts.Parse(m.Data.EndCuts).Single();
                var a = Apoio.A(m); var b = Apoio.B(m);
                var z = new V3(b.X - a.X, b.Y - a.Y, b.Z - a.Z); double L = Apoio.L(m); z = new V3(z.X / L, z.Y / L, z.Z / L);
                // normal do corte no mundo: Nz ao longo do eixo; a componente em planta tem de ser a normal do apoio
                // ponto do corte sobre o eixo da terça: a c.Z da ponta
                double zc = c.Z;                                              // sempre medido da ponta 1
                var pc = new V3(a.X + z.X * zc, a.Y + z.Y * zc, a.Z + z.Z * zc);
                double dist = Math.Abs(pc.X * nrm.X + pc.Y * nrm.Y);         // distância do ponto do corte ao plano do eixo do apoio
                Assert.Equal(5, dist, 1);                                     // meia folga (10 / 2)
                Assert.True(Math.Abs(c.Nz) < 0.999, "corte no esquadro: devia ser chanfrado");
            }
        }

        [Fact]
        public void Apoios_paralelos_ficam_como_sempre_sem_corte_de_ponta()
        {
            PurlinMacro.Water w = null; var msgs = new List<CheckItem>();
            var s = Apoio.Rodar((db, tr) =>
            {
                w = PurlinMacro.Read(Apoios(db, tr, 3, 0));
                PurlinMacro.Build(db, tr, w, Janela(true), msgs);
            });
            Assert.False(w.Fan);
            var tercas = s.Members.Where(m => m.Data.Role == Roles.Terca).ToList();
            Assert.Equal(6, tercas.Count);
            Assert.All(tercas, m => Assert.True(string.IsNullOrEmpty(m.Data.EndCuts)));
            Assert.All(tercas, m => Assert.Equal(4995, Apoio.L(m), 0));       // 5000 menos meia folga no apoio do meio
            Assert.DoesNotContain(msgs, k => k.Text.Contains("paralela(s) ao apoio"));
            Assert.DoesNotContain(s.Parts, q => (q.Data.Spec ?? "").Contains("dobrado"));
            Assert.Equal(9, s.Parts.Count(q => (q.Data.Spec ?? "").StartsWith("Suporte de terça")));        // 3 fileiras × 3 apoios
        }

        [Fact]
        public void Duas_tercas_em_angulo_recebem_chapa_dobrada_com_furos_a_partir_da_dobra()
        {
            var s = Apoio.Rodar((db, tr) =>
            {
                var w = PurlinMacro.Read(Apoios(db, tr, 3, 20));
                PurlinMacro.Build(db, tr, w, Janela(true), null);
            });
            var sup = s.Parts.Where(q => (q.Data.Spec ?? "").StartsWith("Suporte de terça")).ToList();
            Assert.Equal(9, sup.Count);                                       // 3 fileiras × 3 apoios: um suporte só por cruzamento
            var dobrados = sup.Where(q => q.Data.Spec.Contains("dobrado a 20°")).ToList();
            Assert.Equal(3, dobrados.Count);                                  // os do apoio do meio
            foreach (var d in dobrados)
            {
                var p = ConnParams.Parse(d.Data.Params);
                Assert.Equal("2", p["_lados"]); Assert.False(string.IsNullOrEmpty(p["_hostB"]));
                Assert.Equal(3, d.Data.Hosts.Split(',').Length);              // terça, apoio, segunda terça
                // planificada: duas metades de (25 + 1 espaço + borda)
                double meia = Math.Max(p.Num("e"), 25) + p.Num("s") + p.Num("e");
                Assert.Contains(("x " + (2 * meia).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))), d.Data.Spec);
                // 4 parafusos nas terças (2 por terça) + 2 no banzo, na mesma ligação
                Assert.Equal(6, s.Parts.Count(q => q.Data.ConnId == d.Data.ConnId && q.Data.Kind == PartKind.Parafuso));
            }
        }

        [Fact]
        public void Opcao_duas_chapas_e_terças_alinhadas_nao_mudam()
        {
            List<CheckItem> ck = null; string hostB = null;
            var s = Apoio.Rodar((db, tr) =>
            {
                var ue = Ue(); var vg = Viga();
                var sup = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, new Point3d(0, -2000, 3000), new Point3d(0, 2000, 3000)));
                MemberGeo T(Point3d a, Point3d b) => MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = ue.Name, Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca }, a, b));
                double t = 15 * Math.PI / 180;
                var a1 = T(new Point3d(-5000 * Math.Cos(t), -5000 * Math.Sin(t), 3000), new Point3d(-5, 0, 3000));
                var a2 = T(new Point3d(5, 0, 3000), new Point3d(5000 * Math.Cos(t), -5000 * Math.Sin(t), 3000));
                var p = ConnectionDefs.DefaultsCleat(ue); p["emAngulo"] = ConnectionDefs.CleatAngled[1];
                ck = Connections.PurlinCleat(db, tr, a1, sup, p, "A1", 2, a2);
                // alinhadas (1° de desvio): mesmo passando a segunda terça, sai o suporte reto de sempre
                var sup2 = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, new Point3d(20000, -2000, 3000), new Point3d(20000, 2000, 3000)));
                double u = 1 * Math.PI / 180;
                var b1 = T(new Point3d(15000, 0, 3000), new Point3d(19995, 0, 3000));
                var b2 = T(new Point3d(20005, 0, 3000), new Point3d(20005 + 5000 * Math.Cos(u), 5000 * Math.Sin(u), 3000));
                var p2 = ConnectionDefs.DefaultsCleat(ue);
                Connections.PurlinCleat(db, tr, b1, sup2, p2, "B1", 2, b2);
                hostB = p2["_hostB"];
            });
            var duas = s.Parts.Where(q => q.Data.ConnId == "A1" && (q.Data.Spec ?? "").StartsWith("Suporte de terça")).ToList();
            Assert.Equal(2, duas.Count);
            Assert.Contains(duas, q => q.Data.Spec.Contains("2ª chapa"));
            Assert.DoesNotContain(duas, q => q.Data.Spec.Contains("dobrado"));
            Assert.Contains(ck, k => k.Level == CheckLevel.Ok && k.Text.Contains("duas chapas"));
            var reta = s.Parts.Where(q => q.Data.ConnId == "B1" && (q.Data.Spec ?? "").StartsWith("Suporte de terça")).ToList();
            Assert.Single(reta);
            Assert.DoesNotContain("dobrado", reta[0].Data.Spec);
            Assert.True(string.IsNullOrEmpty(hostB));
        }

        [Fact]
        public void Comando_de_suporte_junta_as_duas_tercas_em_angulo_num_suporte_so()
        {
            int n = 0;
            var s = Apoio.Rodar((db, tr) =>
            {
                var w = PurlinMacro.Read(Apoios(db, tr, 3, 20));
                var ids = PurlinMacro.Build(db, tr, w, Janela(false), null);
                var tercas = ids.Select(id => MemberGeo.Read(tr, id)).ToList();
                n = Connections.PurlinCleats(db, tr, tercas, w.Sup.Select(x => x.G).ToList(), ConnectionDefs.DefaultsCleat(Ue()), out _);
            });
            Assert.Equal(9, n);
            Assert.Equal(3, s.Parts.Count(q => (q.Data.Spec ?? "").Contains("dobrado a 20°")));
        }

        [Fact]
        public void Janela_avisa_o_leque_e_tem_a_opcao_de_duas_chapas()
        {
            Apoio.Catalogo();
            var p = PurlinDef.Defaults(6000, "2779;2779", 0); p["_leque"] = "694,6;2778,4".Replace(',', '.');
            Assert.Contains(PurlinDef.Check(p), k => k.Text.Contains("leque") && k.Text.Contains("695 a 2778"));
            Assert.DoesNotContain(PurlinDef.Check(PurlinDef.Defaults(6000, "5000;5000", 10)), k => k.Text.Contains("leque"));
            var f = ConnectionDefs.Get(ConnectionDefs.PurlinCleat).Fields.Single(x => x.Key == "emAngulo");
            Assert.Equal(ConnectionDefs.CleatAngled[0], ConnectionDefs.DefaultsCleat(Ue())["emAngulo"]);
            Assert.NotNull(f);
        }
    }
}
