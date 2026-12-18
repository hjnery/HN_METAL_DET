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
    /// <summary>2.17 (sugestão do dono): o suporte de terça pode ser deslocado ao longo da terça e recua sozinho na terça que termina no apoio.</summary>
    public class Suporte217Tests
    {
        static Profile Ue() { Apoio.Catalogo(); return Catalog.AllProfiles.First(x => x.Name.StartsWith("Ue 150")); }
        static Profile Viga(double bfMin) { Apoio.Catalogo(); return Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.I && x.Bf >= bfMin).OrderBy(x => x.Bf).First(); }

        /// <summary>Terça ao longo de X sobre uma viga ao longo de Y em x = 0. Devolve o x mínimo e máximo da chapa do suporte, os avisos e o recuo.</summary>
        static (double x0, double x1, List<CheckItem> avisos, string recuo) Montar(double xIni, double xFim, string variante, double desl, double bfApoio = 100)
        {
            double x0 = 0, x1 = 0; List<CheckItem> ck = null; string rec = null;
            var ue = Ue(); var vg = Viga(bfApoio);
            var s = Apoio.Rodar((db, tr) =>
            {
                var sup = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, new Point3d(0, -2000, 3000), new Point3d(0, 2000, 3000));
                var ter = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = ue.Name, Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca }, new Point3d(xIni, 0, 3000), new Point3d(xFim, 0, 3000));
                var p = ConnectionDefs.DefaultsCleat(ue); p["var"] = variante; p.Set("desl", desl);
                ck = Connections.PurlinCleat(db, tr, MemberGeo.Read(tr, ter), MemberGeo.Read(tr, sup), p, Connections.NewId());
                rec = p["_recuo"];
            });
            var ch = s.Parts.First(q => (q.Data.Spec ?? "").StartsWith("Suporte de terça"));
            // a chapa nasce em (0,0)-(w,h) no sistema local, com x local ao longo da terça
            // a largura (ao longo da terça) é a segunda medida da descrição: "… CH 6,3 x largura x altura"
            var nums = System.Text.RegularExpressions.Regex.Matches(ch.Data.Spec, @"x\s*(\d+(?:,\d+)?)").Cast<System.Text.RegularExpressions.Match>().Select(m => double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var xs = new[] { 0.0, nums[0] }.Select(u => ch.M[0] * u + ch.M[3]).ToList();
            return (xs.Min(), xs.Max(), ck, rec);
        }

        [Fact]
        public void Deslocamento_move_o_suporte_inteiro_ao_longo_da_terca()
        {
            var a = Montar(-3000, 3000, ConnectionDefs.CleatVars[0], 0);
            var b = Montar(-3000, 3000, ConnectionDefs.CleatVars[0], 60);
            Assert.Equal(0, (a.x0 + a.x1) / 2, 1);                  // sem deslocamento: centrado no eixo do apoio
            Assert.Equal(a.x0 + 60, b.x0, 1); Assert.Equal(a.x1 + 60, b.x1, 1);
            Assert.True(string.IsNullOrEmpty(a.recuo)); Assert.True(string.IsNullOrEmpty(b.recuo));
        }

        [Fact]
        public void Com_zero_e_a_terca_terminando_no_apoio_o_suporte_recua_para_nao_passar_da_ponta()
        {
            var a = Montar(0, 6000, ConnectionDefs.CleatVars[0], 0);       // a terça começa no eixo do apoio
            Assert.True(a.x0 >= -0.6, $"chapa começa em {a.x0:0.0}");
            Assert.False(string.IsNullOrEmpty(a.recuo));
            var b = Montar(-6000, 0, ConnectionDefs.CleatVars[0], 0);      // a terça termina no eixo do apoio
            Assert.True(b.x1 <= 0.6, $"chapa termina em {b.x1:0.0}");
            // com deslocamento digitado o programa não recua sozinho: só avisa
            var c = Montar(0, 6000, ConnectionDefs.CleatVars[0], -30);
            Assert.True(c.x0 < -1); Assert.True(string.IsNullOrEmpty(c.recuo));
            Assert.Contains(c.avisos, k => k.Level == CheckLevel.Atencao && k.Text.Contains("passa"));
        }

        [Fact]
        public void Cantoneira_parafusada_no_banzo_so_recua_ate_onde_os_parafusos_da_aba_ficam_no_apoio()
        {
            var a = Montar(0, 6000, ConnectionDefs.CleatStd, 0, 100);      // apoio estreito: não dá para recuar tudo
            Assert.Contains(a.avisos, k => k.Level == CheckLevel.Atencao && k.Text.Contains("não tem largura para recuar"));
            Assert.DoesNotContain(a.avisos, k => k.Text.Contains("borda menor que a mínima no apoio"));
            var b = Montar(-3000, 3000, ConnectionDefs.CleatStd, 80, 100); // deslocamento digitado que tira os parafusos do apoio: avisa
            Assert.Contains(b.avisos, k => k.Level == CheckLevel.Atencao && k.Text.Contains("borda menor que a mínima no apoio"));
        }
        [Fact]
        public void Janela_do_suporte_de_terca_abre_com_todos_os_numeros_preenchidos()
        {
            // visto no ZWCAD: "Deslocamento ao longo da terça" abria vazio e o OK recusava a janela com os valores iniciais
            Apoio.Catalogo();
            var def = ConnectionDefs.Get(ConnectionDefs.PurlinCleat);
            var p = ConnectionDefs.DefaultsCleat(Catalog.Find("Ue 150x60x20x2,65"));
            Assert.All(def.Fields.Where(f => f.Kind == FieldKind.Number && (f.Visible == null || f.Visible(p))), f => Assert.True(Catalog.TryNum(p[f.Key], out _), f.Label));
            // suporte gravado por versão anterior (sem o campo): a janela completa com 0
            var antigo = p.Clone(); antigo["desl"] = ""; antigo["emAngulo"] = "";
            FieldDef.FillEmpty(def.Fields, antigo);
            Assert.Equal("0", antigo["desl"]);
            Assert.Equal(ConnectionDefs.CleatAngled[0], antigo["emAngulo"]);
        }
        [Fact]
        public void Suporte_de_duas_tercas_alinhadas_sem_deslocamento_nao_avisa_que_passa_da_ponta()
        {
            // visto no ZWCAD (galpão e HN_TERCAS): todo apoio do meio saía com "Com esse deslocamento o suporte passa 95 mm da ponta da terça"
            var ue = Ue(); var vg = Viga(100); List<CheckItem> ck = null;
            Apoio.Rodar((db, tr) =>
            {
                var sup = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = vg.Name, Material = "ASTM A572 Gr.50", Justify = Justify.Topo }, new Point3d(0, -2000, 3000), new Point3d(0, 2000, 3000));
                var a = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = ue.Name, Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca }, new Point3d(-5000, 0, 3000), new Point3d(-2.5, 0, 3000));
                var b2 = MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = ue.Name, Material = "ASTM A36", Justify = Justify.Base, Role = Roles.Terca }, new Point3d(2.5, 0, 3000), new Point3d(5000, 0, 3000));
                var p = ConnectionDefs.DefaultsCleat(ue);
                ck = Connections.PurlinCleat(db, tr, MemberGeo.Read(tr, a), MemberGeo.Read(tr, sup), p, Connections.NewId(), 2);
            });
            Assert.DoesNotContain(ck, c => c.Text.Contains("ponta da terça"));
        }
    }
}
