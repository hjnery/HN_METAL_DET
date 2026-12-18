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
    /// <summary>2.19 (sugestões do dono): gusset "Nas peças" e cantoneira de esticamento no contravento.</summary>
    public class Ligacoes219Tests
    {
        internal static Profile L() { Apoio.Catalogo(); return Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.L && x.Bf >= 50 && x.T >= 4.7).OrderBy(x => x.Bf).ThenBy(x => x.T).First(); }
        static Profile Banzo() { Apoio.Catalogo(); return Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.Bf >= 140).OrderBy(x => x.Bf).First(); }

        static MemberGeo Barra(Database db, Transaction tr, string perfil, Point3d a, Point3d b) =>
            MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Material = "ASTM A36", Justify = Justify.Centro }, a, b));

        /// <summary>Banzo ao longo de X em z = 0 e três barras (montante e duas diagonais) saindo de perto de x = 3000, no plano XZ.</summary>
        internal static ModelSnapshot No(string perfilBarra, Action<ConnParams> ajuste, out List<CheckItem> ck, out int criadas, out List<double> antes)
        {
            List<CheckItem> c = new List<CheckItem>(); int n = 0; var comps = new List<double>();
            var s = Apoio.Rodar((db, tr) =>
            {
                var bz = Banzo();
                Barra(db, tr, bz.Name, new Point3d(0, 0, 0), new Point3d(6000, 0, 0));
                double z0 = bz.D / 2 + 60;
                var bars = new List<MemberGeo>
                {
                    Barra(db, tr, perfilBarra, new Point3d(3000, 0, z0), new Point3d(3000, 0, 1500)),
                    Barra(db, tr, perfilBarra, new Point3d(2880, 0, z0 + 40), new Point3d(1800, 0, 1500)),
                    Barra(db, tr, perfilBarra, new Point3d(4200, 0, 1500), new Point3d(3120, 0, z0 + 40)),      // esta chega pela ponta 2
                };
                comps.AddRange(bars.Select(x => x.Length));
                var p = ConnectionDefs.DefaultsGusset(bars[0].Profile); p["pos"] = ConnectionDefs.GussetPos[1];
                ajuste?.Invoke(p);
                n = Connections.GussetNodes(db, tr, bars, p, c);
            });
            ck = c; criadas = n; antes = comps;
            return s;
        }

        [Fact]
        public void Gusset_nas_pecas_uma_chapa_por_no_e_nenhuma_barra_muda()
        {
            var l = L();
            var s = No(l.Name, null, out var ck, out int n, out var antes);
            Assert.Equal(1, n);
            var chapas = s.Parts.Where(q => (q.Data.Spec ?? "").StartsWith("Chapa gusset de nó")).ToList();
            Assert.Single(chapas);
            var barras = s.Members.Where(m => m.Data.Profile == l.Name).ToList();
            Assert.Equal(3, barras.Count);
            for (int i = 0; i < 3; i++) Assert.Equal(antes[i], Apoio.L(barras[i]), 3);            // comprimento intacto
            var p = ConnParams.Parse(chapas[0].Data.Params);
            Assert.Equal("1", p["_no"]); Assert.Equal(3, p["_barras"].Split(';').Length); Assert.Equal("0;0;1", p["_pontas"]);
            Assert.Equal(4, chapas[0].Data.Hosts.Split(',').Length);                                // 1ª barra, apoio, outras duas
            Assert.Equal(6, s.Parts.Count(q => q.Data.ConnId == chapas[0].Data.ConnId && q.Data.Kind == PartKind.Parafuso));     // 2 por barra
            Assert.Contains(ck, k => k.Level == CheckLevel.Ok && k.Text.Contains("nenhuma barra foi alterada"));
            Assert.DoesNotContain(ck, k => k.Level == CheckLevel.Erro);
            // a chapa nasce na face do banzo (z = d/2) e cobre as três barras ao longo do banzo
            Assert.Equal(Banzo().D / 2, chapas[0].Z, 0);
            Assert.True(chapas[0].Data.AreaMm2 > 300 * 100, $"área {chapas[0].Data.AreaMm2:0}");
        }

        [Fact]
        public void Chapa_de_no_encosta_na_face_de_fora_da_aba_da_cantoneira()
        {
            // visto no ZWCAD (passo 228): a chapa ficava a meia espessura do eixo da barra, longe da aba e cortando a aba deitada
            var l = L();
            Apoio.Rodar((db, tr) =>
            {
                var g = Barra(db, tr, l.Name, new Point3d(0, 0, 0), new Point3d(0, 0, 1500));
                foreach (var e2 in new[] { g.X, g.Y, -g.X })
                {
                    Assert.True(Connections.LegFace(g, e2, out double face, out int lado));
                    var pr = HnMetal.Core.SectionGeometry.Loops(g.Profile, g.Data.Justify).Where(q => !q.Hole).SelectMany(q => q.Points).Select(q => (g.X * q.X + g.Y * q.Y).DotProduct(e2)).ToList();
                    Assert.Equal(lado > 0 ? pr.Max() : pr.Min(), face, 3);                  // face de fora = extremo da seção
                    // do outro lado da face, a menos de uma espessura, tem aço em toda a largura da aba (é a aba, não a ponta da outra)
                    Assert.True(pr.Count(v => Math.Abs(v - face) < 0.01) >= 2);
                }
                Assert.False(Connections.LegFace(g, (g.X + g.Y).GetNormal(), out _, out _));   // seção girada: fica como antes
            });
            var s = No(l.Name, null, out var ck, out _, out _);
            Assert.DoesNotContain(ck, k => k.Level == CheckLevel.Erro);
        }

        [Fact]
        public void Gusset_nas_pecas_soldado_nao_tem_parafuso()
        {
            var s = No(L().Name, p => p["var"] = ConnectionDefs.GussetVars[1], out var ck, out int n, out _);
            Assert.Equal(1, n);
            Assert.DoesNotContain(s.Parts, q => q.Data.Kind == PartKind.Parafuso);
            Assert.Contains(ck, k => k.Text.Contains("solda de campo"));
        }

        [Theory]
        [InlineData(10, null, 1)]                       // vão 10 ≥ chapa 6,3: uma no centro
        [InlineData(0, null, 2)]                        // encostados: duas por fora
        [InlineData(10, "Duas chapas por fora", 2)]     // forçado na janela
        public void Perfil_composto_uma_chapa_no_centro_ou_duas_por_fora(double vao, string forcar, int chapasEsperadas)
        {
            var l = L();
            string nome = "2CC " + l.Name + (vao > 0 ? " #" + vao.ToString("0") : "");
            Assert.NotNull(Catalog.Find(nome));
            var s = No(nome, p => { p.Set("t", 6.3); if (forcar != null) p["comp2"] = forcar; }, out var ck, out int n, out _);
            Assert.Equal(1, n);
            Assert.Equal(chapasEsperadas, s.Parts.Count(q => (q.Data.Spec ?? "").StartsWith("Chapa gusset de nó")));
            Assert.Contains(ck, k => k.Text.Contains(chapasEsperadas == 1 ? "UMA chapa no centro" : "DUAS chapas por fora"));
        }

        [Fact]
        public void Gusset_no_apoio_continua_o_padrao()
        {
            var p = ConnectionDefs.DefaultsGusset(L());
            Assert.Equal(ConnectionDefs.GussetPos[0], p["pos"]);
            Assert.False(ConnectionDefs.GussetAtBars(p));
            Assert.False(ConnectionDefs.GussetAtBars(new ConnParams()));         // ligações antigas, sem o campo
        }

        static ModelSnapshot Contravento(Action<ConnParams> ajuste, out List<CheckItem> ck)
        {
            List<CheckItem> c = null;
            var s = Apoio.Rodar((db, tr) =>
            {
                var col = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = Banzo().Name, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 0), new Point3d(0, 0, 6000)));
                var br = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.BR && x.D >= 15);
                var rod = Barra(db, tr, br.Name, new Point3d(150, 0, 300), new Point3d(5000, 0, 5500));
                var p = ConnectionDefs.DefaultsRodPlate(br);
                ajuste?.Invoke(p);
                c = Connections.RodPlate(db, tr, rod, 0, col, p, "C1");
            });
            ck = c; return s;
        }

        [Fact]
        public void Cantoneira_de_esticamento_substitui_a_chapa_e_pode_ser_invertida()
        {
            var normal = Contravento(p => p["var"] = ConnectionDefs.RodPlateVars[2], out var ck1);
            var cant = normal.Parts.Single(q => (q.Data.Spec ?? "").StartsWith("Cantoneira de esticamento"));
            Assert.DoesNotContain(normal.Parts, q => (q.Data.Spec ?? "").StartsWith("Chapa de contravento"));
            Assert.True(cant.Data.WeightKg > 0.1);
            Assert.Contains(ck1, k => k.Text.Contains("do lado em que a barra chega"));
            Assert.DoesNotContain(ck1, k => k.Level == CheckLevel.Erro);
            Assert.Equal(3, normal.Parts.Count(q => q.Data.ConnId == "C1" && q.Data.Kind == PartKind.Parafuso));      // arruela, porca e contraporca
            Contravento(p => { p["var"] = ConnectionDefs.RodPlateVars[2]; p.Set("invCant", true); }, out var ck2);
            Assert.Contains(ck2, k => k.Text.Contains("invertida"));
        }

        [Fact]
        public void Chapa_de_contravento_de_sempre_nao_muda()
        {
            var s = Contravento(null, out var ck);
            Assert.Single(s.Parts.Where(q => (q.Data.Spec ?? "").StartsWith("Chapa de contravento")));
            Assert.DoesNotContain(s.Parts, q => (q.Data.Spec ?? "").StartsWith("Cantoneira"));
            var br = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.BR && x.D >= 15);
            Assert.False(string.IsNullOrEmpty(ConnectionDefs.DefaultsRodPlate(br)["cant"]));         // já vem uma cantoneira proposta
        }
    }
}
