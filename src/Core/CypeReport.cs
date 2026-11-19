using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace HnMetal.Core
{
    /// <summary>Reação de apoio lida do relatório (envoltória "Concreto em fundações"). Forças em kN, momentos em kN·m, eixos globais.</summary>
    [System.Runtime.Serialization.DataContract]
    public class SupportReaction
    {
        [System.Runtime.Serialization.DataMember] public string Node = "";
        [System.Runtime.Serialization.DataMember] public double X, Y, Z;                  // mm
        [System.Runtime.Serialization.DataMember] public double[] Min = new double[6];    // Rx Ry Rz Mx My Mz
        [System.Runtime.Serialization.DataMember] public double[] Max = new double[6];
        [System.Runtime.Serialization.DataMember] public string Combo = "";
    }

    /// <summary>
    /// Leitor do relatório HTML do CYPE 3D (Listagens › Exportar HTML, com "Geometria › Nós" e "Barras › Descrição";
    /// opcional "Resultados › Nós › Reações › Envoltórias"). Devolve o mesmo modelo do leitor CIS/2, já por PEÇA
    /// (coluna "Peça (Ni/Nf)"), com perfil casado ao catálogo, função proposta e reações de apoio.
    /// As seções são achadas pelo título, não pelo número do capítulo, que muda conforme o que foi marcado na listagem.
    /// </summary>
    public static class CypeReport
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static bool LooksLike(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".html" || ext == ".htm";
        }

        public static CisModel Read(string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            string head = Encoding.ASCII.GetString(raw, 0, Math.Min(raw.Length, 2000)).ToLowerInvariant();
            Encoding enc = head.Contains("utf-8") ? Encoding.UTF8 : Encoding.GetEncoding(1252);
            return Parse(enc.GetString(raw));
        }

        public static CisModel Parse(string t)
        {
            var m = new CisModel { Source = "Relatório HTML do CYPE 3D", UnitToMm = 1000 };

            // ---------- índice das seções pelas âncoras
            var secs = new List<Sec>();
            const string key = "<a name=\"REF_HTML:";
            int p = t.IndexOf(key, StringComparison.Ordinal);
            while (p >= 0)
            {
                int n = t.IndexOf(key, p + key.Length, StringComparison.Ordinal);
                int end = n < 0 ? t.Length : n;
                string title = Clean(t.Substring(p, Math.Min(500, end - p)));
                var mm = Regex.Match(title, @"^((?:\d+\.)+)-\s*(.+)$");
                if (mm.Success) secs.Add(new Sec { Num = mm.Groups[1].Value.TrimEnd('.'), Title = mm.Groups[2].Value, Start = p, End = end });
                p = n;
            }
            if (secs.Count == 0) { m.Log.Add("Não achei as seções do relatório. Gere pelo CYPE 3D em Listagens › Exportar › HTML."); return m; }
            string ParentTitle(Sec s)
            {
                int i = s.Num.LastIndexOf('.');
                if (i < 0) return "";
                string pn = s.Num.Substring(0, i);
                return secs.FirstOrDefault(x => x.Num == pn)?.Title ?? "";
            }
            Sec Find(string start, string parentStart = null) => secs.FirstOrDefault(s =>
                s.Title.StartsWith(start, StringComparison.OrdinalIgnoreCase) &&
                (parentStart == null || ParentTitle(s).StartsWith(parentStart, StringComparison.OrdinalIgnoreCase)));

            // ---------- nós
            var sn = Find("Nós", "Geometria") ?? Find("Nós");
            if (sn == null) { m.Log.Add("O relatório não tem \"Geometria › Nós\". Marque esse item na listagem do CYPE 3D."); return m; }
            var byName = new Dictionary<string, CisNode>();
            double unit = 1000;
            foreach (var r in Rows(t, sn))
            {
                if (r.Any(c => c.StartsWith("X (mm)"))) unit = 1; else if (r.Any(c => c.StartsWith("X (cm)"))) unit = 10;
                if (r.Count < 4 || !Regex.IsMatch(r[0], @"^N\d+$")) continue;
                if (!Num(r[1], out double x) || !Num(r[2], out double y) || !Num(r[3], out double z)) continue;
                var nd = new CisNode { Id = int.Parse(r[0].Substring(1), Inv), Name = r[0], X = x * unit, Y = y * unit, Z = z * unit };
                nd.Support = r.Skip(4).Take(6).Any(c => c == "X");
                byName[nd.Name] = nd; m.Nodes.Add(nd);
            }
            m.UnitToMm = unit;

            // ---------- barras, agrupadas por peça
            var sb = Find("Descrição", "Barras") ?? Find("Descrição");
            if (sb == null) { m.Log.Add("O relatório não tem \"Barras › Descrição\". Marque esse item na listagem do CYPE 3D."); return m; }
            string mat = "";
            var seen = new HashSet<string>();
            int nBars = 0;
            foreach (var r in Rows(t, sb))
            {
                int i = r.FindIndex(c => Regex.IsMatch(c, @"^N\d+/N\d+$"));
                if (i < 0 || i + 2 >= r.Count) continue;
                if (i >= 1 && r[i - 1] != "") mat = r[i - 1];
                nBars++;
                string piece = Regex.IsMatch(r[i + 1], @"^N\d+/N\d+$") ? r[i + 1] : r[i];
                string prof = Regex.IsMatch(r[i + 1], @"^N\d+/N\d+$") ? r[i + 2] : r[i + 1];
                if (!seen.Add(piece)) { var prev = m.Bars.FirstOrDefault(x => x.Name == piece); if (prev != null) prev.Segments++; continue; }
                var ns = piece.Split('/');
                if (!byName.TryGetValue(ns[0], out var a) || !byName.TryGetValue(ns[1], out var b)) { m.Log.Add($"Peça {piece}: nó não encontrado."); continue; }
                var sec = m.Sections.FirstOrDefault(s => s.Name == prof);
                if (sec == null) { sec = ParseSection(prof); sec.Id = m.Sections.Count + 1; m.Sections.Add(sec); }
                sec.Count++;
                m.Bars.Add(new CisBar { Id = m.Bars.Count + 1, Name = piece, N1 = a, N2 = b, Section = sec, Material = MapMaterial(mat), Multiple = sec.Multiple, Gap = sec.Gap });
            }
            m.Log.Add($"Relatório do CYPE 3D: {m.Nodes.Count} nós ({m.Nodes.Count(n => n.Support)} apoios), {nBars} barras em {m.Bars.Count} peças, {m.Sections.Count} perfis.");

            // afastamento dos perfis duplos: vem em "Características mecânicas"
            var sc = Find("Características mecânicas");
            if (sc != null)
                foreach (var r in Rows(t, sc))
                {
                    string d = r.FirstOrDefault(c => c.Contains("Distância entre os perfis"));
                    if (d == null) continue;
                    var g = Regex.Match(d, @"Distância entre os perfis:\s*([\d.,]+)");
                    foreach (var s in m.Sections.Where(s => s.Multiple > 1 && d.Replace(" ", "").StartsWith(BaseName(s.Name).Replace(" ", ""), StringComparison.OrdinalIgnoreCase)))
                        if (g.Success && Num(g.Groups[1].Value, out double gap)) { s.Gap = gap; foreach (var b in m.Bars.Where(b => b.Section == s)) b.Gap = gap; }
                }

            // ---------- reações (envoltórias)
            var sr = Find("Envoltórias", "Reações");
            if (sr != null)
            {
                double fF = 1, fM = 1; SupportReaction cur = null; bool take = false;
                foreach (var r in Rows(t, sr))
                {
                    string h = r.FirstOrDefault(c => c.StartsWith("Rx ("));
                    if (h != null)
                    {
                        fF = h.Contains("(t)") ? 9.80665 : h.Contains("(kgf)") ? 0.00980665 : h.Contains("(N)") ? 0.001 : 1;
                        string hm = r.FirstOrDefault(c => c.StartsWith("Mx (")) ?? "";
                        fM = hm.Contains("(t·m)") ? 9.80665 : hm.Contains("(kgf·m)") ? 0.00980665 : hm.Contains("(N·m)") ? 0.001 : 1;
                        continue;
                    }
                    int k = r.FindIndex(c => c.StartsWith("Valor m"));
                    if (k < 0 || r.Count < k + 7) continue;
                    if (Regex.IsMatch(r[0], @"^N\d+$") && byName.TryGetValue(r[0], out var nd))
                    { cur = new SupportReaction { Node = nd.Name, X = nd.X, Y = nd.Y, Z = nd.Z }; m.Reactions.Add(cur); take = false; }
                    if (cur == null) continue;
                    string combo = k >= 1 ? r[k - 1] : "";
                    if (combo != "") { take = cur.Combo == "" || cur.Combo == combo; if (take) cur.Combo = combo; }
                    if (!take) continue;      // fica com a primeira envoltória (Concreto em fundações = valores de cálculo)
                    var dst = r[k].Contains("mín") ? cur.Min : cur.Max;
                    for (int j = 0; j < 6; j++) if (Num(r[k + 1 + j], out double v)) dst[j] = v * (j < 3 ? fF : fM);
                }
                if (m.Reactions.Count > 0) m.Log.Add($"Reações de apoio: {m.Reactions.Count} nós (envoltória \"{m.Reactions[0].Combo}\").");
            }
            else m.Log.Add("Sem \"Reações › Envoltórias\" no relatório: a tabela de cargas nas fundações não será gerada.");

            MapSections(m);
            Classify(m);
            return m;
        }

        class Sec { public string Num, Title; public int Start, End; }

        static IEnumerable<List<string>> Rows(string t, Sec s)
        {
            int p = s.Start;
            while (true)
            {
                int a = IndexOfCI(t, "<tr", p, s.End);
                if (a < 0) yield break;
                int b = IndexOfCI(t, "</tr>", a, s.End);
                if (b < 0) yield break;
                var cells = new List<string>();
                int q = a;
                while (true)
                {
                    int c = IndexOfCI(t, "<td", q, b); int c2 = IndexOfCI(t, "<th", q, b);
                    if (c < 0 || (c2 >= 0 && c2 < c)) c = c2;
                    if (c < 0) break;
                    int gt = t.IndexOf('>', c);
                    int e = IndexOfCI(t, "</t", gt, b + 5);
                    if (gt < 0 || e < 0) break;
                    cells.Add(Clean(t.Substring(gt + 1, e - gt - 1)));
                    q = e + 4;
                }
                if (cells.Any(x => x != "")) yield return cells;
                p = b + 5;
            }
        }

        static int IndexOfCI(string t, string what, int from, int to)
        {
            if (from < 0 || from >= to) return -1;
            int i = t.IndexOf(what, from, Math.Min(to, t.Length) - from, StringComparison.OrdinalIgnoreCase);
            return i;
        }

        static string Clean(string c)
        {
            c = Regex.Replace(c, @"<br\s*/?>", " ", RegexOptions.IgnoreCase);
            c = Regex.Replace(c, "<[^>]+>", "");
            c = WebUtility.HtmlDecode(c);
            return Regex.Replace(c, @"[\s ]+", " ").Trim();
        }

        static bool Num(string s, out double v) =>
            double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);

        // ------------------------------------------------------------------ perfis

        /// <summary>"2xL 1 1/2 X 1/8(U) (L)" → nome base, série, quantidade e medidas em mm.</summary>
        public static CisSection ParseSection(string full)
        {
            var s = new CisSection { Name = full };
            string n = full.Trim();
            var ser = Regex.Match(n, @"\(([A-Za-z]+)\)\s*$");
            string serie = ser.Success ? ser.Groups[1].Value.ToUpperInvariant() : "";
            if (ser.Success) n = n.Substring(0, ser.Index).Trim();
            var mult = Regex.Match(n, @"^(\d)\s*x\s*", RegexOptions.IgnoreCase);
            if (mult.Success) { s.Multiple = int.Parse(mult.Groups[1].Value, Inv); n = n.Substring(mult.Length); }
            n = Regex.Replace(n, @"\([^)]*\)\s*$", "").Trim();      // disposição do perfil duplo: (U), (T)...
            s.Base = n;
            string letters = Regex.Match(n, @"^[A-Za-z]+").Value.ToUpperInvariant();
            if (serie == "") serie = letters;
            string rest = n.Substring(letters.Length);
            bool inch = Regex.IsMatch(rest, @"\d\s*/\s*\d") || rest.Contains("\"");
            foreach (string part in Regex.Split(rest, @"\s*[xX×]\s*"))
            {
                string q = part.Replace("\"", "").Trim();
                if (q == "") continue;
                double v = 0; bool ok = false;
                var fr = Regex.Match(q, @"^(?:(\d+)\s+)?(\d+)\s*/\s*(\d+)$");
                if (fr.Success) { v = (fr.Groups[1].Success ? double.Parse(fr.Groups[1].Value, Inv) : 0) + double.Parse(fr.Groups[2].Value, Inv) / double.Parse(fr.Groups[3].Value, Inv); ok = true; }
                else ok = Num(q, out v);
                if (ok) s.Dims.Add(inch && serie != "W" && serie != "HP" ? v * 25.4 : v);
            }
            switch (serie)
            {
                case "W": case "HP": case "I": case "IPE": case "HE": case "HEA": case "HEB": case "CS": case "CVS": case "VS": s.Kind = "I"; break;
                case "C": case "UE": s.Kind = "UE"; break;
                case "U": case "UPE": case "UPN": s.Kind = s.Dims.Count >= 3 && !inch ? "UD" : "U"; break;
                case "L": s.Kind = "L"; break;
                case "R": case "BR": case "D": case "Ø": s.Kind = "BR"; break;
                case "TC": case "CHS": case "O": s.Kind = "TC"; break;
                case "TQ": case "TR": case "SHS": case "RHS": case "#": s.Kind = "TR"; break;
                default: s.Kind = serie; break;
            }
            return s;
        }

        static string BaseName(string full) => ParseSection(full).Base;

        /// <summary>Casa cada perfil do relatório com o catálogo: 1º nome exato, 2º mesma forma e medidas (tolerância), senão fica para o usuário.</summary>
        public static void MapSections(CisModel m)
        {
            foreach (var s in m.Sections)
            {
                string b = string.IsNullOrEmpty(s.Base) ? s.Name : s.Base;
                var p = Catalog.Find(CisModel.Clean(b)) ?? Catalog.Find(b);
                string how = "nome";
                if (p == null) { p = ByKind(s, out double err); how = p == null ? "" : $"medidas (dif. {err * 100:0.#}%)"; }
                s.Mapped = p?.Name;
                if (p == null) { var near = ByKind(s, out double e2, 0.20); s.Suggested = near?.Name; how = near == null ? "" : $"mais próximo: {near.Name}, dif. {e2 * 100:0.#}%"; }
                m.Log.Add(p != null ? $"  {s.Name} → {p.Name}  [{how}]" : $"  {s.Name} → sem perfil igual no catálogo (confirmar na lista{(how == "" ? "" : "; " + how)})");
            }
        }

        static Profile ByKind(CisSection s, out double best, double tol = 0.06)
        {
            best = double.MaxValue; Profile bp = null;
            if (s.Dims.Count == 0) return null;
            foreach (var p in Catalog.AllProfiles)
            {
                double[] a, b;
                var d = s.Dims;
                switch (s.Kind)
                {
                    case "BR": if (p.Shape != ShapeKind.BR) continue; a = new[] { d[0] }; b = new[] { p.D }; break;
                    case "UE": if (p.Shape != ShapeKind.UE || d.Count < 4) continue; a = new[] { d[0], d[1], d[2], d[3] }; b = new[] { p.D, p.Bf, p.C, p.T }; break;
                    case "UD": if (p.Shape != ShapeKind.UD || d.Count < 3) continue; a = new[] { d[0], d[1], d[2] }; b = new[] { p.D, p.Bf, p.T }; break;
                    case "L":
                        if (p.Shape != ShapeKind.L || d.Count < 2) continue;
                        a = d.Count >= 3 ? new[] { d[0], d[1], d[2] } : new[] { d[0], d[0], d[1] }; b = new[] { p.D, p.Bf, p.T }; break;
                    case "TC": if (p.Shape != ShapeKind.TC || d.Count < 2) continue; a = new[] { d[0], d[1] }; b = new[] { p.D, p.T }; break;
                    case "TR":
                        if (p.Shape != ShapeKind.TR || d.Count < 2) continue;
                        a = d.Count >= 3 ? new[] { d[0], d[1], d[2] } : new[] { d[0], d[0], d[1] }; b = new[] { p.D, p.Bf, p.T }; break;
                    default: continue;
                }
                double err = 0;
                for (int i = 0; i < a.Length; i++) err = Math.Max(err, Math.Abs(a[i] - b[i]) / Math.Max(b[i], 1e-6));
                if (err < best) { best = err; bp = p; }
            }
            return best <= tol ? bp : null;     // até 6% na pior medida (R 12 → BR 1/2"; C 3,04 → Ue 3,00)
        }

        static string MapMaterial(string cype)
        {
            string c = (cype ?? "").ToUpperInvariant().Replace(" ", "").Replace("-", "");
            string want = c.Contains("A572") ? "ASTM A572 Gr.50" : c.Contains("A36") ? "ASTM A36" : c.Contains("A992") ? "ASTM A992" : c.Contains("A500") ? "ASTM A500 Gr.B" : "";
            return want;     // vazio = o importador usa o material padrão da forma
        }

        // ------------------------------------------------------------------ função das peças

        /// <summary>
        /// Propõe a função de cada peça pela geometria e pelo perfil (o usuário corrige na janela de importação):
        /// pilar / pilar de oitão / montante, banzo superior e inferior, diagonal, terça, longarina, viga, corrente, contravento.
        /// </summary>
        public static void Classify(CisModel m)
        {
            if (m.Bars.Count == 0) return;
            double Dx(CisBar b) => b.N2.X - b.N1.X; double Dy(CisBar b) => b.N2.Y - b.N1.Y; double Dz(CisBar b) => b.N2.Z - b.N1.Z;
            double Len(CisBar b) => Math.Sqrt(Dx(b) * Dx(b) + Dy(b) * Dy(b) + Dz(b) * Dz(b));
            bool Vert(CisBar b) => Math.Abs(Dz(b)) > 0.995 * Len(b);
            bool Horiz(CisBar b) => Math.Abs(Dz(b)) < 0.02 * Len(b);

            // direção do vão: onde estão as peças inclinadas (banzos e diagonais)
            double sx = 0, sy = 0;
            foreach (var b in m.Bars.Where(b => !Vert(b) && !Horiz(b) && b.Section.Kind != "BR")) { sx += Math.Abs(Dx(b)); sy += Math.Abs(Dy(b)); }
            if (sx + sy < 1) foreach (var b in m.Bars.Where(b => Horiz(b) && b.Section.Kind == "I")) { sx += Math.Abs(Dx(b)); sy += Math.Abs(Dy(b)); }
            bool spanY = sy >= sx;
            m.SpanAlongY = spanY;
            double Along(CisBar b) => spanY ? Math.Abs(Dy(b)) : Math.Abs(Dx(b));     // no sentido do vão
            double Across(CisBar b) => spanY ? Math.Abs(Dx(b)) : Math.Abs(Dy(b));    // no sentido dos pórticos (comprimento do galpão)

            var atNode = new Dictionary<CisNode, List<CisBar>>();
            foreach (var b in m.Bars) foreach (var n in new[] { b.N1, b.N2 })
            { if (!atNode.TryGetValue(n, out var l)) atNode[n] = l = new List<CisBar>(); l.Add(b); }
            double zTopCols = m.Bars.Where(b => Vert(b) && b.Section.Kind == "I").Select(b => Math.Max(b.N1.Z, b.N2.Z)).DefaultIfEmpty(0).Max();

            foreach (var b in m.Bars)
            {
                string k = b.Section.Kind; double L = Len(b);
                if (Vert(b))
                {
                    bool support = b.N1.Support || b.N2.Support;
                    b.Role = support || k == "I" || k == "TR" || k == "TC" ? Roles.Pilar : Roles.Montante;
                }
                else if (k == "BR")
                    b.Role = Across(b) < 0.05 * L ? Roles.Corrente : Along(b) < 0.05 * L && Horiz(b) ? Roles.Tirante : Roles.Contravento;
                else if (Across(b) > 0.95 * L)                    // corre no comprimento do galpão
                {
                    double z = Math.Min(b.N1.Z, b.N2.Z);
                    if (k == "UE") b.Role = Roles.Terca;      // terça × longarina decidido adiante (precisa dos banzos)
                    else if (k == "I") b.Role = Roles.Viga;
                    else if (k == "L") b.Role = Roles.Contravento;
                    else b.Role = Roles.Viga;
                }
                else if (Along(b) > 0.3 * L && Across(b) < 0.05 * L)   // no plano do pórtico
                {
                    // alma de treliça: peça curta, de uma barra só e bem inclinada, de qualquer perfil (2L, Ue, U...)
                    bool web = b.Segments == 1 && Math.Abs(Dz(b)) > 0.30 * L && L < 3000;
                    if (k == "L" || (web && k != "I")) b.Role = Roles.Diagonal;
                    else if (k == "I") b.Role = Roles.Viga;
                    else b.Role = "?banzo";
                }
                else b.Role = k == "L" || k == "BR" ? Roles.Contravento : Roles.Barra;
            }

            // banzos: superior se as diagonais/montantes saem para baixo, inferior se saem para cima
            foreach (var b in m.Bars.Where(b => b.Role == "?banzo"))
            {
                int up = 0, down = 0;
                foreach (var n in new[] { b.N1, b.N2 })
                    foreach (var o in atNode[n].Where(o => o != b && (o.Role == Roles.Diagonal || o.Role == Roles.Montante)))
                    {
                        var far = o.N1 == n ? o.N2 : o.N1;
                        if (far.Z > n.Z + 50) up++; else if (far.Z < n.Z - 50) down++;
                    }
                b.Role = up == 0 && down == 0 ? Roles.Viga : down >= up ? Roles.BanzoSup : Roles.BanzoInf;
            }

            // montante de treliça (vertical, sem apoio) só é montante se toca um banzo; senão é pilarete
            // terça × longarina: Ue horizontal abaixo do banzo mais baixo e fora da cobertura vira longarina
            var chords = m.Bars.Where(b => b.Role == Roles.BanzoSup || b.Role == Roles.BanzoInf).ToList();
            if (chords.Count > 0)
            {
                double zRoof = chords.Min(b => Math.Min(b.N1.Z, b.N2.Z));
                foreach (var b in m.Bars.Where(b => b.Role == Roles.Terca && Math.Max(b.N1.Z, b.N2.Z) < zRoof - 300)) b.Role = Roles.Longarina;
            }
            else
                foreach (var b in m.Bars.Where(b => b.Role == Roles.Terca && Math.Max(b.N1.Z, b.N2.Z) < zTopCols - 600)) b.Role = Roles.Longarina;

            // pilares de oitão: sob uma treliça, no mesmo pórtico, os que não estão nas duas pontas do vão
            double Frame(CisBar b) => spanY ? b.N1.X : b.N1.Y; double Pos(CisBar b) => spanY ? b.N1.Y : b.N1.X;
            var cols = m.Bars.Where(b => b.Role == Roles.Pilar).ToList();
            foreach (var g in cols.GroupBy(b => Math.Round(Frame(b) / 50)))
            {
                double a = g.Min(Pos), z = g.Max(Pos);
                foreach (var b in g)
                {
                    var top = b.N1.Z > b.N2.Z ? b.N1 : b.N2;
                    bool underTruss = atNode[top].Any(o => o != b && (o.Role == Roles.BanzoSup || o.Role == Roles.BanzoInf || o.Role == Roles.Diagonal || o.Role == Roles.Montante));
                    if (underTruss && Pos(b) > a + 100 && Pos(b) < z - 100) b.Role = Roles.PilarOitao;
                }
            }
            m.Log.Add("Funções propostas: " + string.Join(", ", m.Bars.GroupBy(b => b.Role).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}")) + $"  ·  vão no sentido {(spanY ? "Y" : "X")}.");
        }

        /// <summary>Linhas da nota "CARGAS NAS FUNDAÇÕES" para a prancha de locação (kN e kN·m, eixos globais do modelo).</summary>
        public static List<string> ReactionNotes(IList<SupportReaction> rs, Func<double, double, string> axisName = null)
        {
            var o = new List<string>();
            if (rs == null || rs.Count == 0) return o;
            var pt = CultureInfo.GetCultureInfo("pt-BR");
            o.Add($"CARGAS NAS FUNDAÇÕES — envoltória \"{rs[0].Combo}\" do CYPE 3D, em kN e kN·m (eixos globais; Rz + = compressão na base):");
            int i = 1;
            foreach (var r in rs.OrderBy(r => r.X).ThenBy(r => r.Y))
            {
                string where = axisName?.Invoke(r.X, r.Y);
                double h(int j) => Math.Max(Math.Abs(r.Min[j]), Math.Abs(r.Max[j]));
                o.Add(string.Format(pt, "P{0}{1}: Rz {2:0.0} a {3:0.0} · Rx ±{4:0.0} · Ry ±{5:0.0} · Mx ±{6:0.0} · My ±{7:0.0}",
                    i++, string.IsNullOrEmpty(where) ? string.Format(pt, " (X {0:0}; Y {1:0})", r.X, r.Y) : " (" + where + ")", r.Min[2], r.Max[2], h(0), h(1), h(3), h(4)));
            }
            return o;
        }
    }
}
