using ZwSoft.ZwCAD.EditorInput;

namespace HnMetal
{
    /// <summary>Pedidos de opção na linha de comando, todos no mesmo formato: "Texto [A/B/C] &lt;A&gt;:".</summary>
    internal static class Ask
    {
        /// <summary>
        /// Opções com valor padrão (Enter aceita). O padrão vai em Keywords.Default e nunca escrito à mão no texto: escrito à mão,
        /// o ZWCAD 2025 repete as opções ou esconde o padrão (visto no teste de 16/12/2026).
        /// </summary>
        public static PromptKeywordOptions Options(string texto, string opcoes, string padrao)
        {
            var o = new PromptKeywordOptions("\n" + texto + " [" + opcoes.Replace(' ', '/') + "]", opcoes) { AllowNone = true };
            o.Keywords.Default = padrao;
            return o;
        }
    }
}
