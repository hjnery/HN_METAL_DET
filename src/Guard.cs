using System;
using ZwApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace HnMetal
{
    /// <summary>
    /// Proteção dos comandos: qualquer exceção vira uma mensagem legível na linha de comando (com o nome do comando e
    /// o ponto do código), em vez do erro cru do CAD. As transações usam "using", então o que estava em andamento é
    /// desfeito sozinho.
    /// </summary>
    public static class Guard
    {
        public static void Run(string command, Action body)
        {
            try { body(); }
            catch (Exception ex)
            {
                try
                {
                    var ed = ZwApp.DocumentManager.MdiActiveDocument?.Editor;
                    string where = "";
                    try { var line = (ex.StackTrace ?? "").Split('\n'); foreach (var l in line) if (l.Contains("HnMetal")) { where = l.Trim(); break; } } catch { }
                    ed?.WriteMessage($"\n[HN METAL DET] {command} não terminou: {ex.Message}\n    O que estava em andamento foi desfeito." +
                                     (where.Length > 0 ? "\n    Onde: " + where : "") + "\n    Mande esta mensagem (F2) para corrigirmos.\n");
                }
                catch { }
            }
        }
    }

    /// <summary>
    /// Registro dos erros que o gerador de desenhos contorna (uma vista que não fecha, um texto que não cabe…):
    /// em vez de sumirem, são contados e mostrados no fim do comando.
    /// </summary>
    public static class Diag
    {
        static readonly System.Collections.Generic.List<string> items = new System.Collections.Generic.List<string>();
        public static void Note(Exception ex, [System.Runtime.CompilerServices.CallerMemberName] string where = "")
        {
            if (ex == null) return;
            lock (items) { if (items.Count < 200) items.Add(where + ": " + ex.Message); }
        }
        public static void Clear() { lock (items) items.Clear(); }
        /// <summary>Resumo para a linha de comando ("" se não houve nada) e limpa o registro.</summary>
        public static string Flush()
        {
            lock (items)
            {
                if (items.Count == 0) return "";
                var g = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var s in items) { g.TryGetValue(s, out int c); g[s] = c + 1; }
                var sb = new System.Text.StringBuilder($"\n[HN METAL DET] {items.Count} item(ns) de desenho foram pulados por erro:");
                int k = 0; foreach (var kv in g) { if (k++ >= 8) { sb.Append("\n    …"); break; } sb.Append($"\n    {kv.Value}× {kv.Key}"); }
                items.Clear();
                return sb.ToString();
            }
        }
    }
}
