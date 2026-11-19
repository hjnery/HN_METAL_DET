using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>Referência a outra entidade (#123).</summary>
    public struct StepRef
    {
        public int Id;
        public StepRef(int id) { Id = id; }
        public override string ToString() => "#" + Id;
    }

    /// <summary>Valor tipado: POSITIVE_LENGTH_MEASURE(310.)</summary>
    public class StepTyped
    {
        public string Type;
        public List<object> Args = new List<object>();
    }

    /// <summary>Uma parte de entidade: tipo + argumentos. Entidades complexas têm várias partes.</summary>
    public class StepPart
    {
        public string Type;
        public List<object> Args = new List<object>();
    }

    public class StepEntity
    {
        public int Id;
        public List<StepPart> Parts = new List<StepPart>();
        public string Type => Parts.Count == 1 ? Parts[0].Type : string.Join("+", Parts.Select(p => p.Type));
        public bool Is(string t) => Parts.Any(p => p.Type == t);
        public bool StartsWith(string t) => Parts.Any(p => p.Type.StartsWith(t, StringComparison.Ordinal));
        public IEnumerable<object> AllArgs => Parts.SelectMany(p => p.Args);
        public StepPart Part(string t) => Parts.FirstOrDefault(p => p.Type == t);
    }

    /// <summary>
    /// Leitor de arquivos STEP (ISO 10303-21), usado para CIS/2 e IFC.
    /// Lê a seção DATA inteira para um dicionário de entidades; não depende do esquema.
    /// </summary>
    public class StepFile
    {
        public readonly Dictionary<int, StepEntity> Entities = new Dictionary<int, StepEntity>();
        public string Schema = "";
        public readonly List<string> Warnings = new List<string>();

        public static StepFile Load(string path)
        {
            var f = new StepFile();
            string text = File.ReadAllText(path, Encoding.GetEncoding("iso-8859-1"));
            int sch = text.IndexOf("FILE_SCHEMA", StringComparison.OrdinalIgnoreCase);
            if (sch >= 0) { int e = text.IndexOf(';', sch); if (e > sch) f.Schema = text.Substring(sch, e - sch); }
            int data = text.IndexOf("DATA;", StringComparison.OrdinalIgnoreCase);
            if (data < 0) throw new InvalidDataException("Arquivo sem seção DATA: não parece um STEP/CIS/2.");
            int pos = data + 5;
            var sb = new StringBuilder();
            bool inStr = false;
            // junta as instruções terminadas em ';' (fora de strings)
            for (int i = pos; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\'') inStr = !inStr;   // '' dentro de string alterna duas vezes: ok
                if (!inStr && c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? text.Length : end + 1;
                    continue;
                }
                if (!inStr && c == ';')
                {
                    string stmt = sb.ToString().Trim();
                    sb.Clear();
                    if (stmt.StartsWith("ENDSEC", StringComparison.OrdinalIgnoreCase)) break;
                    if (stmt.Length > 0) f.ParseStatement(stmt);
                    continue;
                }
                if (!inStr && (c == '\r' || c == '\n')) continue;
                sb.Append(c);
            }
            return f;
        }

        void ParseStatement(string s)
        {
            try
            {
                int eq = s.IndexOf('=');
                if (eq < 0 || s[0] != '#') return;
                int id = int.Parse(s.Substring(1, eq - 1).Trim(), CultureInfo.InvariantCulture);
                string body = s.Substring(eq + 1).Trim();
                var ent = new StepEntity { Id = id };
                int p = 0;
                if (body.StartsWith("("))
                {
                    // entidade complexa: (A(...)B(...))
                    p = 1;
                    while (p < body.Length && body[p] != ')')
                    {
                        SkipWs(body, ref p);
                        if (p < body.Length && body[p] == ')') break;
                        ent.Parts.Add(ParsePart(body, ref p));
                        SkipWs(body, ref p);
                    }
                }
                else ent.Parts.Add(ParsePart(body, ref p));
                Entities[id] = ent;
            }
            catch (Exception ex)
            {
                if (Warnings.Count < 20) Warnings.Add("Linha ignorada: " + (s.Length > 60 ? s.Substring(0, 60) + "…" : s) + " (" + ex.Message + ")");
            }
        }

        static void SkipWs(string s, ref int p) { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }

        static StepPart ParsePart(string s, ref int p)
        {
            SkipWs(s, ref p);
            int st = p;
            while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_')) p++;
            var part = new StepPart { Type = s.Substring(st, p - st).ToUpperInvariant() };
            SkipWs(s, ref p);
            if (p < s.Length && s[p] == '(') part.Args = ParseList(s, ref p);
            return part;
        }

        static List<object> ParseList(string s, ref int p)
        {
            var list = new List<object>();
            p++; // '('
            while (true)
            {
                SkipWs(s, ref p);
                if (p >= s.Length) break;
                if (s[p] == ')') { p++; break; }
                list.Add(ParseValue(s, ref p));
                SkipWs(s, ref p);
                if (p < s.Length && s[p] == ',') p++;
            }
            return list;
        }

        static object ParseValue(string s, ref int p)
        {
            char c = s[p];
            if (c == '$' || c == '*') { p++; return null; }
            if (c == '#')
            {
                int st = ++p;
                while (p < s.Length && char.IsDigit(s[p])) p++;
                return new StepRef(int.Parse(s.Substring(st, p - st), CultureInfo.InvariantCulture));
            }
            if (c == '\'')
            {
                var sb = new StringBuilder();
                p++;
                while (p < s.Length)
                {
                    if (s[p] == '\'')
                    {
                        if (p + 1 < s.Length && s[p + 1] == '\'') { sb.Append('\''); p += 2; continue; }
                        p++; break;
                    }
                    sb.Append(s[p++]);
                }
                return Decode(sb.ToString());
            }
            if (c == '.')
            {
                int end = s.IndexOf('.', p + 1);
                string en = s.Substring(p + 1, end - p - 1);
                p = end + 1;
                return "." + en + ".";   // enumeração (ex.: .T., .MILLI.)
            }
            if (c == '(') return ParseList(s, ref p);
            if (char.IsDigit(c) || c == '-' || c == '+')
            {
                int st = p;
                p++;
                while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.' || s[p] == 'E' || s[p] == 'e' || s[p] == '-' || s[p] == '+')) p++;
                string num = s.Substring(st, p - st);
                if (double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
                return num;
            }
            if (char.IsLetter(c))
            {
                // valor tipado: NOME(...)
                var part = ParsePart(s, ref p);
                return new StepTyped { Type = part.Type, Args = part.Args };
            }
            p++;
            return null;
        }

        /// <summary>Decodifica \X\hh e \X2\hhhh\X0\ (acentos em STEP).</summary>
        static string Decode(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 3 < s.Length && s[i + 1] == 'X' && s[i + 2] == '\\')
                {
                    if (int.TryParse(s.Substring(i + 3, 2), NumberStyles.HexNumber, null, out int v)) { sb.Append((char)v); i += 4; continue; }
                }
                if (s[i] == '\\' && i + 4 < s.Length && s.Substring(i, 4) == "\\X2\\")
                {
                    int end = s.IndexOf("\\X0\\", i + 4, StringComparison.Ordinal);
                    if (end > 0)
                    {
                        string hex = s.Substring(i + 4, end - i - 4);
                        for (int k = 0; k + 4 <= hex.Length; k += 4)
                            if (int.TryParse(hex.Substring(k, 4), NumberStyles.HexNumber, null, out int u)) sb.Append((char)u);
                        i = end + 3;
                        continue;
                    }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        // ------------------------------------------------ ajudas de navegação

        public StepEntity Get(object refOrNull) => refOrNull is StepRef r && Entities.TryGetValue(r.Id, out var e) ? e : null;

        public IEnumerable<StepEntity> OfType(string type) => Entities.Values.Where(e => e.Is(type));
        public IEnumerable<StepEntity> StartingWith(string prefix) => Entities.Values.Where(e => e.StartsWith(prefix));

        /// <summary>Número de um argumento (aceita valor tipado como LENGTH_MEASURE(3.)).</summary>
        public static double? Num(object a)
        {
            if (a is double d) return d;
            if (a is StepTyped t && t.Args.Count > 0 && t.Args[0] is double d2) return d2;
            return null;
        }

        /// <summary>Coordenadas de um CARTESIAN_POINT.</summary>
        public bool Point(StepEntity e, out double x, out double y, out double z)
        {
            x = y = z = 0;
            var p = e?.Part("CARTESIAN_POINT");
            if (p == null) return false;
            var coords = p.Args.OfType<List<object>>().FirstOrDefault();
            if (coords == null || coords.Count < 2) return false;
            x = Num(coords[0]) ?? 0; y = Num(coords[1]) ?? 0; z = coords.Count > 2 ? Num(coords[2]) ?? 0 : 0;
            return true;
        }

        /// <summary>Primeira referência (direta ou dentro de listas) que aponta para uma entidade do tipo dado.</summary>
        public StepEntity FindRef(IEnumerable<object> args, Func<StepEntity, bool> pred)
        {
            foreach (var a in args)
            {
                if (a is StepRef) { var e = Get(a); if (e != null && pred(e)) return e; }
                else if (a is List<object> l) { var e = FindRef(l, pred); if (e != null) return e; }
            }
            return null;
        }
    }
}
