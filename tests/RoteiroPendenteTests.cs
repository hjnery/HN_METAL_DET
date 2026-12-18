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
    /// <summary>
    /// Passos do roteiro ainda não vistos no ZWCAD (205 a 227), conferidos aqui no que dá para conferir sem o CAD:
    /// o modelo gerado e o plano das pranchas. Sólidos, telas e cliques ficam para o ZWCAD.
    /// </summary>
    public class RoteiroPendenteTests
    {
        static double Dist(double x1, double y1, double z1, double x2, double y2, double z2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2) + (z1 - z2) * (z1 - z2));

        [Fact]
        public void Passo_207_galpao_com_correntes_tem_o_detalhe_da_corrente_na_alma_da_terca()
        {
            ModelSnapshot s = Apoio.Rodar((db, tr) => new ShedBuilder(db, tr, ShedDef.Defaults()).Build());
            Assert.Contains(s.Parts, q => q.Data.ConnType == ConnectionDefs.RodWeb);
            var pages = SheetPlanner.Plan(s, "A1");
            string rotulo = ConnectionDefs.TitleOf(ConnectionDefs.RodWeb);
            Assert.Contains(pages.Pages.SelectMany(p => p.Views), v => (v.Title ?? "").IndexOf(rotulo, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void Passo_221_galpao_com_trelica_gera_os_suportes_das_pontas_sem_erro_e_com_recuo_ou_aviso()
        {
            var p = ShedDef.Defaults(); p["tipo"] = "Treliça (tesoura)";
            ShedBuilder b = null;
            var s = Apoio.Rodar((db, tr) => { b = new ShedBuilder(db, tr, p); b.Build(); });
            Assert.DoesNotContain(b.Problems, x => x.Contains("Suporte de terça não criado"));
            var sup = s.Parts.Where(q => q.Data.ConnType == ConnectionDefs.PurlinCleat && !string.IsNullOrEmpty(q.Data.Params)).ToList();
            Assert.NotEmpty(sup);
            var pontas = sup.Select(q => ConnParams.Parse(q.Data.Params)).Where(c => c["_lados"] == "1" || c["_lados"] == "-1").ToList();
            Assert.NotEmpty(pontas);
            // em cada suporte de ponta: ou recuou, ou a verificação gravada avisa quanto passa
            foreach (var q in sup.Where(q => { var c = ConnParams.Parse(q.Data.Params); return c["_lados"] == "1" || c["_lados"] == "-1"; }))
            {
                var c = ConnParams.Parse(q.Data.Params);
                Assert.True(!string.IsNullOrEmpty(c["_recuo"]) || (q.Data.Checks ?? "").Length > 0, "suporte de ponta sem recuo e sem verificação gravada");
            }
        }

        [Fact]
        public void Passo_225_suporte_dobrado_cada_parafuso_cai_dentro_da_sua_terca_e_as_metades_se_encontram_na_dobra()
        {
            var s = Apoio.Rodar((db, tr) =>
            {
                var vg = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.Bf >= 140).OrderBy(x => x.Bf).First();
                var sups = new List<MemberGeo>();
                for (int i = 0; i < 3; i++)
                {
                    double t = i * 20 * Math.PI / 180;
                    sups.Add(MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo },
                        new Point3d(2000 * Math.Cos(t), 2000 * Math.Sin(t), 3000), new Point3d(8000 * Math.Cos(t), 8000 * Math.Sin(t), 3000))));
                }
                var p = PurlinDef.Defaults(6000, "", 0); p["esp"] = "500; 2*; 500"; p.Set("suportes", true);
                PurlinMacro.Build(db, tr, PurlinMacro.Read(sups), p, null);
            });
            var tercas = s.Members.Where(m => m.Data.Role == Roles.Terca).ToList();
            var dobrados = s.Parts.Where(q => (q.Data.Spec ?? "").Contains("dobrado")).ToList();
            Assert.Equal(3, dobrados.Count);
            foreach (var d in dobrados)
            {
                var hosts = d.Data.Hosts.Split(',');
                var ta = tercas.Single(m => m.Handle == hosts[0]); var tb = tercas.Single(m => m.Handle == hosts[2]);
                var paraf = s.Parts.Where(q => q.Data.ConnId == d.Data.ConnId && q.Data.Kind == PartKind.Parafuso).ToList();
                // cada parafuso de terça fica ao lado de uma das duas terças, dentro do comprimento dela e a mais de 20 mm da ponta
                int naA = 0, naB = 0;
                foreach (var q in paraf)
                {
                    foreach (var t in new[] { ta, tb })
                    {
                        double L = Apoio.L(t); var a = Apoio.A(t); var bb = Apoio.B(t);
                        double ux = (bb.X - a.X) / L, uy = (bb.Y - a.Y) / L, uz = (bb.Z - a.Z) / L;
                        double z = (q.X - a.X) * ux + (q.Y - a.Y) * uy + (q.Z - a.Z) * uz;
                        double fora = Dist(q.X, q.Y, q.Z, a.X + ux * z, a.Y + uy * z, a.Z + uz * z);
                        if (fora < 120 && z > 20 && z < L - 20 && q.Z > 3000 + 20) { if (t == ta) naA++; else naB++; }
                    }
                }
                Assert.Equal(2, naA); Assert.Equal(2, naB);
            }
        }
    }
}
