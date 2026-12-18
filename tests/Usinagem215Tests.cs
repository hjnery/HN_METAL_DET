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
    /// <summary>Usinagem avulsa da 2.15: corte de ponta por plano, meia-esquadria e boca de lobo.</summary>
    public class Usinagem215Tests
    {
        static Profile Viga() { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Shape == ShapeKind.I && x.D >= 300 && x.D <= 420); }
        static Profile Tubo(double dmin, double dmax) { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Shape == ShapeKind.TC && x.D >= dmin && x.D <= dmax); }
        static ObjectId Peca(Database db, Transaction tr, string perfil, Point3d a, Point3d b, Justify j = Justify.Centro) =>
            MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = perfil, Material = "ASTM A572 Gr.50", Justify = j }, a, b);
        // o simulador não calcula sólidos: aqui só se confere que o sólido é refeito sem erro; a forma é conferida no ZWCAD

        [Fact]
        public void Corte_a_45_em_planta_alonga_a_ponta_ate_o_ponto_mais_comprido_e_guarda_o_plano()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(4000, 0, 3000));
                Assert.Null(Connections.CutEndByAngle(db, tr, MemberGeo.Read(tr, id), 2, 45, true));
                var g = MemberGeo.Read(tr, id);
                Assert.Equal(4000 + prof.Bf / 2, g.Length, 0);                    // 45°: meia largura a mais na ponta comprida
                var c = EndCuts.Parse(g.Data.EndCuts).Single();
                Assert.Equal(2, c.End); Assert.Equal(prof.Bf / 2, c.Ext, 0);
                Assert.Equal(4000, c.Z, 0);                                       // o plano cruza a linha da peça na ponta antiga
                Assert.Equal(Math.Sqrt(0.5), Math.Abs(c.Nz), 3); Assert.Equal(Math.Sqrt(0.5), Math.Abs(c.Nx), 3); Assert.Equal(0, c.Ny, 6);
                Assert.Contains("45", EndCuts.Describe(c, System.Globalization.CultureInfo.GetCultureInfo("pt-BR")));
                // refazer com outro ângulo parte da ponta original, não da alongada
                Assert.Null(Connections.CutEndByAngle(db, tr, g, 2, 30, true));
                g = MemberGeo.Read(tr, id);
                Assert.Equal(4000 + prof.Bf / 2 * Math.Tan(30 * Math.PI / 180), g.Length, 0);
                // apagar devolve o esquadro e o comprimento
                Assert.True(Connections.ClearEndCut(db, tr, g, 2));
                g = MemberGeo.Read(tr, id);
                Assert.Equal(4000, g.Length, 0); Assert.Equal("", g.Data.EndCuts ?? "");
                tr.Commit();
            }
        }

        [Fact]
        public void Corte_na_ponta_1_leva_junto_furos_e_recortes_e_muda_a_marca()
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(4000, 0, 3000));
                var g = MemberGeo.Read(tr, id);
                g.Data.Holes = "A:500:0:18"; g.Data.Cuts = "C:3880:120:40:0";
                string antes = Marks.Key(g.Data);
                Assert.Null(Connections.CutEndByAngle(db, tr, g, 1, 30, false));       // em elevação
                g = MemberGeo.Read(tr, id);
                double ext = g.Length - 4000;
                Assert.True(ext > 10);
                Assert.Equal(500 + ext, MemberHoles.Parse(g.Data.Holes).Single().X, 0);  // o furo continua no mesmo lugar da peça
                Assert.Equal(3880 + ext, MemberCuts.Parse(g.Data.Cuts).Single().X, 0);
                Assert.NotEqual(antes, Marks.Key(g.Data));
                Assert.Contains("|K", Marks.Key(g.Data));
                tr.Commit();
            }
        }

        [Fact]
        public void Meia_esquadria_a_90_graus_corta_as_duas_a_45_e_fecha_o_canto()
        {
            var prof = Tubo(80, 120); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = Peca(db, tr, prof.Name, new Point3d(0, 0, 0), new Point3d(1500, 0, 0));       // para antes do canto
                var b = Peca(db, tr, prof.Name, new Point3d(2000, 300, 0), new Point3d(2000, 2000, 0));
                var avisos = new List<string>();
                Assert.Null(Connections.Miter(db, tr, MemberGeo.Read(tr, a), MemberGeo.Read(tr, b), new Point3d(1400, 0, 0), new Point3d(2000, 400, 0), 0, avisos));
                Assert.Empty(avisos);
                var ga = MemberGeo.Read(tr, a); var gb = MemberGeo.Read(tr, b);
                Assert.Equal(2000 + prof.D / 2, ga.Length, 0);                  // até o canto, mais meio diâmetro (ponta comprida)
                Assert.Equal(2000 + prof.D / 2, gb.Length, 0);
                var ca = EndCuts.Parse(ga.Data.EndCuts).Single(); var cb = EndCuts.Parse(gb.Data.EndCuts).Single();
                Assert.Equal(2, ca.End); Assert.Equal(1, cb.End);
                Assert.Equal(Math.Sqrt(0.5), Math.Abs(ca.Nz), 3); Assert.Equal(Math.Sqrt(0.5), Math.Abs(cb.Nz), 3);
                // com folga de 4 mm cada peça recua 2 mm medidos na normal do plano
                var avisos2 = new List<string>();
                Assert.Null(Connections.Miter(db, tr, ga, gb, new Point3d(1900, 0, 0), new Point3d(2000, 400, 0), 4, avisos2));
                Assert.Equal(2000 + prof.D / 2 - 2 * Math.Sqrt(2), MemberGeo.Read(tr, a).Length, 0);
                tr.Commit();
            }
        }

        [Fact]
        public void Meia_esquadria_recusa_pecas_alinhadas()
        {
            var prof = Tubo(80, 120); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var a = Peca(db, tr, prof.Name, new Point3d(0, 0, 0), new Point3d(1500, 0, 0));
                var b = Peca(db, tr, prof.Name, new Point3d(1600, 0, 0), new Point3d(3000, 0, 0));
                Assert.NotNull(Connections.Miter(db, tr, MemberGeo.Read(tr, a), MemberGeo.Read(tr, b), default, default, 0, new List<string>()));
                Assert.Equal("", MemberGeo.Read(tr, a).Data.EndCuts ?? "");
                tr.Commit();
            }
        }

        [Fact]
        public void Boca_de_lobo_a_90_graus_para_na_orelha_e_tira_material()
        {
            var fino = Tubo(55, 80); var grosso = Tubo(150, 230); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ap = Peca(db, tr, grosso.Name, new Point3d(0, -1000, 0), new Point3d(0, 1000, 0));
                var id = Peca(db, tr, fino.Name, new Point3d(400, 0, 0), new Point3d(2000, 0, 0));
                var avisos = new List<string>();
                Assert.Null(Connections.Saddle(db, tr, MemberGeo.Read(tr, id), 1, MemberGeo.Read(tr, ap), 0, avisos));
                Assert.Empty(avisos);
                var g = MemberGeo.Read(tr, id);
                double R = grosso.D / 2, r = fino.D / 2, orelha = Math.Sqrt(R * R - r * r);
                Assert.Equal(2000 - orelha, g.Length, 0);                          // o ponto mais comprido encosta no tubo de apoio a meia altura
                var c = EndCuts.Parse(g.Data.EndCuts).Single();
                Assert.Equal('S', c.Kind); Assert.Equal(R, c.R, 3);
                Assert.Equal(-orelha, c.Pz, 0);                                    // o eixo do apoio fica atrás da ponta nova
                // com folga de 3 mm a peça encurta
                double l0 = g.Length;
                Assert.Null(Connections.Saddle(db, tr, g, 1, MemberGeo.Read(tr, ap), 3, new List<string>()));
                Assert.Equal(2000 - Math.Sqrt((R + 3) * (R + 3) - r * r), MemberGeo.Read(tr, id).Length, 0);
                Assert.True(MemberGeo.Read(tr, id).Length < l0 - 2);
                tr.Commit();
            }
        }

        [Fact]
        public void Boca_de_lobo_so_aceita_apoio_redondo_e_avisa_quando_a_peca_e_mais_larga()
        {
            var fino = Tubo(55, 80); var grosso = Tubo(150, 230); var viga = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var v = Peca(db, tr, viga.Name, new Point3d(0, -1000, 0), new Point3d(0, 1000, 0));
                var t = Peca(db, tr, fino.Name, new Point3d(400, 0, 0), new Point3d(2000, 0, 0));
                Assert.NotNull(Connections.Saddle(db, tr, MemberGeo.Read(tr, t), 1, MemberGeo.Read(tr, v), 0, new List<string>()));
                var ap = Peca(db, tr, fino.Name, new Point3d(5000, -1000, 0), new Point3d(5000, 1000, 0));
                var larga = Peca(db, tr, grosso.Name, new Point3d(5400, 0, 0), new Point3d(7000, 0, 0));
                var avisos = new List<string>();
                Assert.Null(Connections.Saddle(db, tr, MemberGeo.Read(tr, larga), 1, MemberGeo.Read(tr, ap), 0, avisos));
                Assert.Single(avisos);
                tr.Commit();
            }
        }

        [Fact]
        public void Corte_pela_face_de_outra_peca_para_na_face_com_a_folga()
        {
            var prof = Tubo(80, 120); var viga = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var col = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = viga.Name, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 0), new Point3d(0, 0, 4000));
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 2000), new Point3d(3000, 0, 2000));
                var gc = MemberGeo.Read(tr, col);
                Assert.Null(Connections.CutEndByFace(db, tr, MemberGeo.Read(tr, id), 1, gc, 5));
                var g = MemberGeo.Read(tr, id);
                double meia = Math.Abs(gc.X.DotProduct(Vector3d.XAxis)) > 0.9 ? viga.Bf / 2 : viga.D / 2;
                Assert.Equal(meia + 5, Math.Min(g.P1.X, g.P2.X), 0);
                Assert.Equal(1, Math.Abs(EndCuts.Parse(g.Data.EndCuts).Single().Nz), 3);   // corte no esquadro, só encostado na face
                tr.Commit();
            }
        }

        [Fact]
        public void Corte_de_ponta_acompanha_inverter_quebrar_e_espelhar_e_avisa_no_NC1()
        {
            var prof = Tubo(80, 120); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 0), new Point3d(3000, 0, 0));
                Assert.Null(Connections.CutEndByAngle(db, tr, MemberGeo.Read(tr, id), 2, 45, true));
                var g = MemberGeo.Read(tr, id);
                var c0 = EndCuts.Parse(g.Data.EndCuts).Single();
                Assert.Contains("ATENCAO", Nc1.Build("OBRA", "1", "P1", prof, "A36", 1, g.Length, g.Data.Holes, g.Data.Cuts, g.Data.EndCuts));
                Assert.DoesNotContain("ATENCAO", Nc1.Build("OBRA", "1", "P1", prof, "A36", 1, g.Length));
                Connections.FlipMember(db, tr, g);
                g = MemberGeo.Read(tr, id);
                var c1 = EndCuts.Parse(g.Data.EndCuts).Single();
                Assert.Equal(1, c1.End); Assert.Equal(g.Length - c0.Z, c1.Z, 1);
                // a normal continua apontando para dentro da peça (para a ponta 2)
                Assert.True(c1.Nz > 0.5);
                var nova = Connections.SplitMember(db, tr, g, new Point3d(1500, 0, 0), 0);
                Assert.False(nova.IsNull);
                int comCorte = new[] { id, nova }.Count(x => !string.IsNullOrEmpty(MemberGeo.Read(tr, x).Data.EndCuts));
                Assert.Equal(1, comCorte);                                                  // só o pedaço que ficou com a ponta cortada
                var esp = Connections.MirrorMember(db, tr, MemberGeo.Read(tr, id), new Point3d(5000, 0, 0), new Point3d(5000, 100, 0), true);
                Assert.Equal(MemberGeo.Read(tr, id).Data.EndCuts == "" ? 0 : 1, EndCuts.Parse(MemberGeo.Read(tr, esp).Data.EndCuts).Count);
                tr.Commit();
            }
        }

        [Fact]
        public void Texto_do_corte_grava_e_le_igual()
        {
            string s = "P:1:25.5:0.7071:0:0.7071:57.15|S:2:0:0:3100:0:1:0:84.15:-12.5";
            var cs = EndCuts.Parse(s);
            Assert.Equal(2, cs.Count);
            Assert.Equal(s, EndCuts.Serialize(cs));
            Assert.Equal(EndCuts.Key(s), EndCuts.Key(EndCuts.Serialize(cs)));
            var r = EndCuts.Parse(EndCuts.Reverse(s, 4000));
            Assert.Equal(2, r.Single(c => c.Kind == 'P').End); Assert.Equal(4000 - 25.5, r.Single(c => c.Kind == 'P').Z, 3);
            Assert.Equal(900, r.Single(c => c.Kind == 'S').Pz, 3);
        }

        [Fact]
        public void Cobertura_avulsa_abre_com_600_no_apoio_como_o_galpao()
        {
            Assert.Equal(600, CoverDef.Defaults().Num("h0"));
            Assert.Equal(600, ShedDef.Defaults().Num("h0"));
        }

        /// <summary>Pedido do dono (18/12/2026): a prancha cota o avanço e o ângulo do corte inclinado, na vista em que ele aparece inclinado.</summary>
        [Theory]
        [InlineData(false, "VISTA FRONTAL")]
        [InlineData(true, "VISTA SUPERIOR")]
        public void Corte_inclinado_sai_com_avanco_e_angulo_cotados_na_prancha(bool planta, string vista)
        {
            var prof = Viga(); var db = new Database();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var id = Peca(db, tr, prof.Name, new Point3d(0, 0, 3000), new Point3d(4000, 0, 3000));
                Assert.Null(Connections.CutEndByAngle(db, tr, MemberGeo.Read(tr, id), 2, 30, planta));
                tr.Commit();
            }
            var views = SheetPlanner.Plan(ModelReader.Snapshot(db), "A1").Pages.SelectMany(pg => pg.Views).ToList();
            var v = views.Single(x => x.Title.EndsWith(vista));
            double larg = planta ? prof.Bf : prof.D, avanco = larg * Math.Tan(30 * Math.PI / 180);
            var hor = v.Dims.Where(d => d[5] < 0.5).Select(d => Math.Abs(d[2] - d[0])).ToList();
            Assert.Contains(hor, x => Math.Abs(x - avanco) < 1.5);
            var a = Assert.Single(v.Angles);
            double ux = a[2] - a[0], uy = a[3] - a[1], wx = a[4] - a[0], wy = a[5] - a[1];
            double graus = Math.Acos((ux * wx + uy * wy) / Math.Sqrt((ux * ux + uy * uy) * (wx * wx + wy * wy))) * 180 / Math.PI;
            Assert.Equal(30, graus, 0);
            Assert.Equal(0, ux, 3);                                     // um lado do ângulo é o esquadro da peça
            // o arco (a 0,8 do lado) fica perto da borda oposta, senão o texto cai dentro da peça e some no preenchimento
            double arco = 0.8 * Math.Sqrt(ux * ux + uy * uy), borda = larg / Math.Cos(15 * Math.PI / 180);
            Assert.InRange(arco, borda - 5 * v.Scale, borda);
            // na outra vista o corte não aparece inclinado: nenhuma cota de ângulo
            Assert.All(views.Where(x => x != v && (x.Title.EndsWith("VISTA FRONTAL") || x.Title.EndsWith("VISTA SUPERIOR"))), x => Assert.Empty(x.Angles));
        }
    }
}
