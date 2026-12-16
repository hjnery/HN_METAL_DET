using System;
using System.Linq;
using HnMetal.Cad;
using HnMetal.Core;
using Xunit;
using ZwSoft.ZwCAD.DatabaseServices;

namespace HnMetal.Tests
{
    /// <summary>
    /// O galpão que o assistente cria com os valores padrão tem de sair coerente e passar na própria auditoria.
    /// (Teste do ZWCAD em 16/12/2026: 16 contraventos de cobertura saíam com 480 m e a auditoria acusava 82 erros.)
    /// </summary>
    public class GalpaoPadraoTests
    {
        static ModelSnapshot Galpao(out Database banco)
        {
            Database d = null;
            var s = Apoio.Rodar((db, tr) => { d = db; new ShedBuilder(db, tr, ShedDef.Defaults()).Build(); });
            banco = d;
            return s;
        }

        [Fact]
        public void Galpao_do_assistente_nao_acusa_colisao_falsa()
        {
            Apoio.Catalogo(); Database d = null;
            Apoio.Rodar((db, tr) => { d = db; new ShedBuilder(db, tr, ShedDef.Defaults()).Build(); });
            var s = ModelReader.Snapshot(d);
            var ligadas = Clash.Linked(s.Parts);
            var hits = Clash.Find(s.Members.Select(Clash.BoxOf).Where(b => b != null).ToList(), 10).Where(h => !h.AtEnd && !ligadas.Contains(h.A.Handle + "|" + h.B.Handle)).ToList();
            // as vigas unidas na cumeeira não contam; sobram só os tirantes que se cruzam em X, que a HN_COLISAO informa à parte
            Assert.NotEmpty(hits); Assert.All(hits, h => Assert.True(h.RodCross, h.A.Label + " x " + h.B.Label));
        }

        [Fact]
        public void Nenhuma_peca_maior_que_o_galpao()
        {
            var s = Galpao(out _);
            var maior = s.Members.OrderByDescending(m => m.Data.Length).First();
            Assert.True(maior.Data.Length < 12000, $"{maior.Data.Role} {maior.Data.Profile} com {maior.Data.Length:0} mm");
        }

        [Fact]
        public void Contraventos_de_cobertura_ficam_entre_os_porticos()
        {
            var s = Galpao(out _);
            var cv = s.Members.Where(m => m.Data.Role == Roles.Contravento).ToList();
            Assert.Equal(24, cv.Count);
            Assert.All(cv, m => Assert.InRange(m.Data.Length, 6000, 8000));
            Assert.All(cv, m => { Assert.InRange(m.Y1, -10, 20010); Assert.InRange(m.Y2, -10, 20010); Assert.InRange(m.Z2, 0, 7100); });
        }

        [Fact]
        public void Auditoria_do_galpao_padrao_nao_tem_erro()
        {
            Galpao(out var db);
            var erros = AuditRunner.Run(db, out _, out _).Where(i => i.Severity == Severity.Erro).ToList();
            Assert.True(erros.Count == 0, string.Join(" | ", erros.Select(e => e.Title).Distinct()));
        }

        [Fact]
        public void Auditoria_do_galpao_padrao_lista_o_que_sobrou()
        {
            Galpao(out var db);
            var iss = AuditRunner.Run(db, out var ms, out _);
            var linhas = iss.GroupBy(i => i.Severity + " | " + System.Text.RegularExpressions.Regex.Replace(i.Title, @"\d+", "#")).Select(g => g.Count() + " x " + g.Key).ToList();
            // atenções de geometria que a própria ligação resolve não podem voltar
            Assert.DoesNotContain(iss, i => i.Title.StartsWith("Ponta solta") || i.Title.StartsWith("Nó desencontrado") || i.Title.StartsWith("Barra não chega"));
            Assert.True(iss.Count <= 6, string.Join(" || ", linhas));
        }

        [Fact]
        public void Chapa_de_contravento_recusa_barra_paralela_a_face()
        {
            // barra deitada ao longo de uma viga, 100 mm abaixo do eixo: não há face para a chapa e a barra não pode ser esticada
            double antes = 0, depois = 0;
            Apoio.Rodar((db, tr) =>
            {
                var viga = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Viga, Profile = "W310x32,7", Material = "ASTM A572 Gr.50" }, new ZwSoft.ZwCAD.Geometry.Point3d(0, 0, 3000), new ZwSoft.ZwCAD.Geometry.Point3d(0, 6000, 3000)));
                var barra = MemberGeo.Read(tr, MemberFactory.Create(db, tr, new MemberData { Kind = MemberKind.Barra, Profile = "BR 5/8\"", Material = "SAE 1020" }, new ZwSoft.ZwCAD.Geometry.Point3d(0, 500, 2900), new ZwSoft.ZwCAD.Geometry.Point3d(0, 5500, 2900)));
                antes = barra.Length;
                Connections.RodPlate(db, tr, barra, 1, viga, ConnectionDefs.DefaultsRodPlate(barra.Profile), Connections.NewId());
                depois = MemberGeo.Read(tr, barra.Id).Length;
            });
            Assert.InRange(depois, antes - 600, antes + 600);
        }
    }
}
