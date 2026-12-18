using System.Collections.Generic;
using HnMetal.Core;
using Xunit;

namespace HnMetal.Tests
{
    /// <summary>2.20.3: achados do teste dos passos 228 a 245 no ZWCAD 2025 (18/12/2026).</summary>
    public class Teste2203Tests
    {
        [Fact]
        public void Aviso_de_correntes_diz_o_que_sao_as_pecas()
        {
            var l = new List<AuditMember>();
            for (int i = 0; i < 40; i++) l.Add(new AuditMember { Role = Roles.Longarina });
            for (int i = 0; i < 8; i++) l.Add(new AuditMember { Role = Roles.Frechal });
            Assert.Equal("40 longarina(s) e 8 frechais acima de 4,5 m sem correntes", Audit.SemCorrentes(l));
            l.Add(new AuditMember { Role = Roles.Terca }); l.Add(new AuditMember { Role = "" });
            Assert.Equal("2 terça(s), 40 longarina(s) e 8 frechais acima de 4,5 m sem correntes", Audit.SemCorrentes(l));
            Assert.Equal("1 terça(s) acima de 4,5 m sem correntes", Audit.SemCorrentes(new List<AuditMember> { new AuditMember { Role = Roles.Terca } }));
        }

        [Fact]
        public void Propagar_pelo_botao_direito_usa_a_ligacao_clicada_como_modelo()
        {
            Assert.Equal("L7", ConnectionDefs.SingleConn(new[] { "L7" }));                 // a chapa clicada
            Assert.Equal("L7", ConnectionDefs.SingleConn(new[] { "L7", "L7", "L7" }));     // a ligação inteira selecionada
            Assert.Null(ConnectionDefs.SingleConn(new[] { "L7", "L8" }));                  // duas ligações: pergunta
            Assert.Null(ConnectionDefs.SingleConn(new[] { "L7", null }));                  // peça do modelo junto: é escopo
            Assert.Null(ConnectionDefs.SingleConn(new string[0]));
        }

        [Fact]
        public void Verificar_conta_o_aviso_de_geometria_gravado_na_ligacao()
        {
            // a ligação gravou 1 atenção ao ser criada (interferência); reconferindo só pelos parâmetros não sai nada
            ConnectionDefs.GeometryOnly("0 erro(s), 1 atenção", new List<CheckItem>(), out int e, out int a);
            Assert.Equal(0, e); Assert.Equal(1, a);
            // o que a reconferência já mostra não conta duas vezes
            var refeito = new List<CheckItem> { new CheckItem(CheckLevel.Atencao, "x"), new CheckItem(CheckLevel.Ok, "y") };
            ConnectionDefs.GeometryOnly("1 erro(s), 2 atenção", refeito, out e, out a);
            Assert.Equal(1, e); Assert.Equal(1, a);
            ConnectionDefs.GeometryOnly(ConnectionDefs.Summary(refeito), refeito, out e, out a);
            Assert.Equal(0, e + a);
            ConnectionDefs.GeometryOnly("", refeito, out e, out a);
            Assert.Equal(0, e + a);
        }
    }
}
