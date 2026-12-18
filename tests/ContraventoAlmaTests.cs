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
    /// <summary>2.20.5: chapa de contravento em pilar I visto pelo lado da alma vai até a alma (decisão do dono em 18/12/2026).</summary>
    public class ContraventoAlmaTests
    {
        static Profile W(double dMin) { Apoio.Catalogo(); return Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.D >= dMin && x.Bf >= 0.4 * x.D).OrderBy(x => x.D).First(); }

        /// <summary>Barra chegando ao pilar pela direção local "lado" (true = normal da alma, X da seção; false = mesas, Y).</summary>
        static (double dist, double tw, double bf, List<CheckItem> ck, ModelSnapshot s) Rodar(Profile col, bool alma, Action<ConnParams> ajuste = null)
        {
            Apoio.Catalogo();
            double dist = 0; List<CheckItem> ck = null;
            var s = Apoio.Rodar((db, tr) =>
            {
                var c = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Pilar, Profile = col.Name, Material = "ASTM A572 Gr.50" }, new Point3d(0, 0, 0), new Point3d(0, 0, 6000)));
                Vector3d lado = alma ? c.X : c.Y;
                lado = new Vector3d(lado.X, lado.Y, 0).GetNormal();
                var br = Catalog.AllProfiles.First(x => x.Shape == ShapeKind.BR && x.D >= 15);
                Point3d c0 = c.At(0, c.YMid, 0); c0 = new Point3d(c0.X, c0.Y, 0);          // centro da seção (o eixo do pilar pode estar na borda)
                var rod = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = br.Name, Material = "SAE 1020" },
                    c0 + lado * 150 + Vector3d.ZAxis * 300, c0 + lado * 5000 + Vector3d.ZAxis * 5500));
                var p = ConnectionDefs.DefaultsRodPlate(br);
                ajuste?.Invoke(p);
                ck = Connections.RodPlate(db, tr, rod, 0, c, p, "C1");
                var g = MemberGeo.Read(tr, rod.Id);
                dist = Math.Sqrt(Math.Pow(g.P1.X - c0.X, 2) + Math.Pow(g.P1.Y - c0.Y, 2));          // ponta nova da barra até o centro da seção, em planta
            });
            return (dist, col.Tw, col.Bf, ck, s);
        }

        [Fact]
        public void Pelo_lado_da_alma_a_chapa_vai_ate_a_alma()
        {
            var col = W(250);
            var alma = Rodar(col, true);
            Assert.DoesNotContain(alma.ck, k => k.Level == CheckLevel.Erro);
            Assert.True(alma.ck.Any(k => k.Text.Contains("na alma do apoio")), string.Join(" | ", alma.ck.Select(k => k.Level + ": " + k.Text)));
            var mesas = Rodar(col, false);
            Assert.DoesNotContain(mesas.ck, k => k.Text.Contains("alma"));
            // pelo lado da alma a barra fica mais curta: a chapa encostou na alma, Bf/2 − tw/2 mais perto do eixo do que antes
            Assert.True(alma.dist < col.Bf / 2, $"ponta a {alma.dist:0} mm do eixo; mesa a {col.Bf / 2:0}");
            Assert.Single(alma.s.Parts.Where(q => (q.Data.Spec ?? "").StartsWith("Chapa de contravento")));
        }

        [Fact]
        public void Cantoneira_de_esticamento_tambem_vai_ate_a_alma()
        {
            var r = Rodar(W(250), true, p => p["var"] = ConnectionDefs.RodPlateVars[2]);
            Assert.DoesNotContain(r.ck, k => k.Level == CheckLevel.Erro);
            Assert.Contains(r.ck, k => k.Text.StartsWith("Cantoneira soldada na alma"));
        }

        [Fact]
        public void Chapa_que_nao_cabe_entre_as_mesas_fica_na_ponta_com_aviso()
        {
            var col = W(150);
            var r = Rodar(col, true, p => p.Set("b", Math.Ceiling(col.D / 10) * 10 + 20));
            Assert.Contains(r.ck, k => k.Level == CheckLevel.Atencao && k.Text.Contains("não cabe entre as mesas"));
            Assert.True(r.dist > col.Bf / 2 - 1, $"ponta a {r.dist:0} mm do eixo");
        }

        [Fact]
        public void Na_alma_o_lado_da_chapa_cresce_ate_a_contraporca_nao_tocar()
        {
            // 2.20.8 (visto no ZWCAD com sólidos): com 80 mm a contraporca entrava na alma; o lado cresce de 10 em 10 mm
            var r = Rodar(W(250), true);
            // 2.20.10: só o lado da alma cresce; a largura continua 80 (as pontas de fora não avançam sobre a chapa vizinha)
            Assert.Contains(r.ck, k => k.Level == CheckLevel.Ok && k.Text.StartsWith("Chapa alongada do lado da alma"));
            Assert.DoesNotContain(r.ck, k => k.Text.Contains("encosta no apoio"));
            var ch = r.s.Parts.Single(q => (q.Data.Spec ?? "").StartsWith("Chapa de contravento"));
            Assert.DoesNotContain("x 80 x 80", ch.Data.Spec);
            Assert.Matches(@"x 80 x \d", ch.Data.Spec);
        }

        [Fact]
        public void Cantoneira_na_alma_afasta_o_furo_da_aba_soldada_ate_a_contraporca_nao_tocar()
        {
            // 2.20.11 (visto no ZWCAD: contraporca 197 mm³ na alma do HE 260 A): o furo anda na aba, a borda livre fica no mínimo da NBR 8800
            var col = Catalog.AllProfiles.FirstOrDefault(x => x.Name.Replace(" ", "").StartsWith("HE260A")) ?? W(250);
            var r = Rodar(col, true, p => p["var"] = ConnectionDefs.RodPlateVars[2]);
            var msg = string.Join(" | ", r.ck.Select(k => k.Level + ": " + k.Text));
            Assert.True(r.ck.Any(k => k.Level == CheckLevel.Ok && k.Text.StartsWith("Furo da cantoneira afastado da aba soldada")), msg);
            Assert.Contains(r.ck, k => k.Text.StartsWith("Cantoneira trocada de L 75x6,3 (dobrada) para L 100x6,3 (dobrada)"));
            Assert.DoesNotContain(r.ck, k => k.Text.StartsWith("Furo × borda da chapa"));      // a borda real está na mensagem do furo afastado
            Assert.Contains(r.s.Parts, q => (q.Data.Spec ?? "").StartsWith("Cantoneira de esticamento L 100x6,3"));
            Assert.DoesNotContain(r.ck, k => k.Text.Contains("encosta no apoio"));
            Assert.DoesNotContain(r.ck, k => k.Level == CheckLevel.Erro);
        }
    }
}
