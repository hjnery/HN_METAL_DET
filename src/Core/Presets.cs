using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>
    /// Modelos com nome das janelas de ligação e dos assistentes ("Placa W200 4 chumbadores", "Cobertura 15 m").
    /// Um arquivo de texto por janela em %APPDATA%\HN_METAL\modelos, uma linha por modelo: nome, TAB, valores.
    /// Só os campos da janela são gravados; nada do cálculo muda: é o mesmo que digitar os valores de novo.
    /// </summary>
    public static class Presets
    {
        public static string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HN_METAL", "modelos");

        /// <summary>Nome de arquivo a partir do título da janela (sem acento nem símbolo).</summary>
        public static string Slug(string key)
        {
            var sb = new StringBuilder();
            foreach (char c in (key ?? "").Normalize(NormalizationForm.FormD))
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : '_');
            }
            string s = sb.ToString().Trim('_');
            while (s.Contains("__")) s = s.Replace("__", "_");
            return s.Length == 0 ? "janela" : s;
        }

        static string FileOf(string key) => Path.Combine(Folder, Slug(key) + ".txt");

        static List<KeyValuePair<string, string>> Read(string key)
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                string f = FileOf(key);
                if (!File.Exists(f)) return list;
                foreach (string line in File.ReadAllLines(f, Encoding.UTF8))
                {
                    int i = line.IndexOf('\t');
                    if (i <= 0) continue;
                    list.Add(new KeyValuePair<string, string>(line.Substring(0, i), line.Substring(i + 1)));
                }
            }
            catch { }
            return list;
        }

        static void Write(string key, List<KeyValuePair<string, string>> list)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(FileOf(key), list.Select(kv => kv.Key + "\t" + kv.Value), Encoding.UTF8);
        }

        public static List<string> Names(string key) => Read(key).Select(kv => kv.Key).ToList();

        /// <summary>Valores do modelo (null se não existe).</summary>
        public static ConnParams Load(string key, string name)
        {
            foreach (var kv in Read(key))
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) return ConnParams.Parse(kv.Value);
            return null;
        }

        /// <summary>Grava (ou substitui) o modelo. Só as chaves de 'fields' entram.</summary>
        public static void Save(string key, string name, ConnParams values, IEnumerable<string> fields)
        {
            name = (name ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (name.Length == 0) throw new ArgumentException("Dê um nome ao modelo.");
            var p = new ConnParams();
            foreach (string k in fields) if (values.Values.ContainsKey(k)) p[k] = values[k];
            var list = Read(key);
            list.RemoveAll(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase));
            list.Add(new KeyValuePair<string, string>(name, p.Serialize()));
            list.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase));
            Write(key, list);
        }

        public static void Delete(string key, string name)
        {
            var list = Read(key);
            if (list.RemoveAll(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) > 0) Write(key, list);
        }
    }
}
