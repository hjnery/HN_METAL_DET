using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Marcas de peça. Peças iguais (mesma função, mesmo perfil, mesmo material, mesmo comprimento ao milímetro)
    /// recebem a MESMA marca; peças diferentes nunca repetem marca. A marca é o prefixo da função + um número:
    /// BS (banzo superior), BI (banzo inferior), FE (fechamento de extremidade), MT (montante), DG (diagonal),
    /// P (pilar), V (viga), T (terça), LG (longarina), FR (frechal), CV (contravento), CR (corrente), MF (mão-francesa),
    /// AG (agulha), PT (barra de pilar treliçado), PC (demais).
    /// A numeração é determinística: dentro de cada prefixo, do perfil mais pesado e da peça mais longa para a menor.
    /// Marcas já gravadas na peça (digitadas pelo usuário) são respeitadas e não são reutilizadas.
    /// </summary>
    public static class Marks
    {
        public static readonly string[] Order = { "BS", "BI", "FE", "MT", "DG", "P", "PT", "V", "FR", "T", "LG", "MF", "AG", "CV", "CR", "PC" };

        public static string Prefix(MemberData m)
        {
            string r = Roles.Of(m);
            string note = (m.Note ?? "").ToLowerInvariant();
            if (r == Roles.BanzoSup) return "BS";
            if (r == Roles.BanzoInf) return "BI";
            if (r == Roles.Montante) return note.Contains("fechamento") ? "FE" : "MT";
            if (r == Roles.Diagonal) return "DG";
            if (r == Roles.PilarTrel) return "PT";
            if (r == Roles.Pilar || r == Roles.PilarOitao) return "P";
            if (r == Roles.Viga) return "V";
            if (r == Roles.Frechal) return "FR";
            if (r == Roles.Terca) return "T";
            if (r == Roles.Longarina) return "LG";
            if (r == Roles.MaoFrancesa) return "MF";
            if (r == Roles.Contravento) return "CV";
            if (r == Roles.Corrente) return "CR";
            if (r.ToLowerInvariant().StartsWith("agulha")) return "AG";
            return "PC";
        }

        /// <summary>Chave de igualdade de fabricação: prefixo, perfil, material e comprimento (mm inteiro).</summary>
        public static string Key(MemberData m) =>
            Prefix(m) + "|" + (m.Profile ?? "").Trim().ToUpperInvariant() + "|" + (m.Material ?? "").Trim().ToUpperInvariant() + "|" + Math.Round(m.Length).ToString("0")
            + (string.IsNullOrEmpty(m.Holes) ? "" : "|F" + MemberHoles.Key(m.Holes))
            + (string.IsNullOrEmpty(m.Cuts) ? "" : "|R" + MemberCuts.Key(m.Cuts))
            + (string.IsNullOrEmpty(m.EndCuts) ? "" : "|K" + EndCuts.Key(m.EndCuts));

        /// <summary>Preenche a marca das barras que ainda não têm. Devolve quantas marcas distintas existem no fim.</summary>
        public static int Assign(IList<MemberData> members)
        {
            var used = new HashSet<string>(members.Where(m => !string.IsNullOrWhiteSpace(m.Mark)).Select(m => m.Mark.Trim()), StringComparer.OrdinalIgnoreCase);
            // uma peça já marcada "empresta" a marca às iguais sem marca
            var byKey = new Dictionary<string, string>();
            foreach (var m in members.Where(m => !string.IsNullOrWhiteSpace(m.Mark)))
                if (!byKey.ContainsKey(Key(m))) byKey[Key(m)] = m.Mark.Trim();
            var pending = members.Where(m => string.IsNullOrWhiteSpace(m.Mark)).GroupBy(Key).ToList();
            double Kg(string prof) => Catalog.Find(prof)?.KgM ?? 0;
            foreach (var g in pending
                .OrderBy(g => Array.IndexOf(Order, Prefix(g.First())))
                .ThenByDescending(g => Kg(g.First().Profile))
                .ThenBy(g => g.First().Profile, StringComparer.Ordinal)
                .ThenByDescending(g => Math.Round(g.First().Length))
                .ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                if (!byKey.TryGetValue(g.Key, out string mark))
                {
                    string pre = Prefix(g.First());
                    int n = 1;
                    while (used.Contains(pre + n)) n++;
                    mark = pre + n;
                    used.Add(mark); byKey[g.Key] = mark;
                }
                foreach (var m in g) m.Mark = mark;
            }
            return used.Count;
        }
    }

    /// <summary>Linha da lista de material por marca.</summary>
    public class MarkRow
    {
        public string Mark, Profile, Material, Role;
        public int Count;
        public double LengthMm, KgUnit, KgTotal, PaintM2;      // pintura: área externa total das peças da linha
        public bool UnknownProfile;
        /// <summary>Banzo emendado na fábrica: as barras que o formam (ex.: "3 barras: 6000 + 5931 + 5344").</summary>
        public string Bars = "";
    }

    public static class MarkList
    {
        /// <summary>Lista por marca (uma linha por marca), na ordem das marcas.</summary>
        public static List<MarkRow> Build(IEnumerable<MemberData> members)
        {
            var list = members.ToList();
            Marks.Assign(list);
            int Ord(string mark)
            {
                string pre = new string(mark.TakeWhile(char.IsLetter).ToArray());
                int i = Array.IndexOf(Marks.Order, pre);
                return i < 0 ? 999 : i;
            }
            int Num(string mark) { string d = new string(mark.SkipWhile(ch => !char.IsDigit(ch)).TakeWhile(char.IsDigit).ToArray()); return int.TryParse(d, out int n) ? n : 0; }
            return list.GroupBy(m => m.Mark)
                .Select(g =>
                {
                    var f = g.First();
                    var p = Catalog.Find(f.Profile);
                    double len = g.Average(m => m.Length);
                    double kg = p != null ? p.KgM * len / 1000 : 0;
                    double per = p != null ? SectionGeometry.PaintPerimeter(p) : 0;
                    return new MarkRow
                    {
                        Mark = g.Key, Profile = f.Profile, Material = f.Material, Role = Roles.Of(f), Count = g.Count(), LengthMm = Math.Round(len),
                        KgUnit = kg, KgTotal = kg * g.Count(), PaintM2 = per * len * g.Count() / 1e6, UnknownProfile = p == null
                    };
                })
                .OrderBy(r => Ord(r.Mark)).ThenBy(r => Num(r.Mark)).ThenBy(r => r.Mark, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Lista por marca a partir do modelo lido, com as barras de cada banzo emendado na fábrica (posição das talas
        /// ao longo da peça): é o que a fábrica precisa para cortar.
        /// </summary>
        public static List<MarkRow> Build(IEnumerable<MemberSnap> members, IEnumerable<PartSnap> parts)
        {
            var ms = members.ToList();
            var rows = Build(ms.Select(m => m.Data));
            var talas = (parts ?? new PartSnap[0]).Where(p => p.Data.ConnType == ChordSplice.ConnType).ToList();
            if (talas.Count == 0) return rows;
            foreach (var r in rows)
            {
                var m = ms.FirstOrDefault(x => x.Data.Mark == r.Mark);
                if (m == null) continue;
                var mine = talas.Where(t => (t.Data.Hosts ?? "").Split(',').Any(h => h.Trim() == m.Handle)).ToList();
                if (mine.Count == 0) continue;
                V3 a = new V3(m.X1, m.Y1, m.Z1), b = new V3(m.X2, m.Y2, m.Z2); V3 d = (b - a).Unit; double len = a.Dist(b);
                var pos = new List<double>();
                foreach (var t in mine)
                    if (Draw2D.PartBox(t, out V3 lo, out V3 hi)) pos.Add(((lo + hi) * 0.5 - a).Dot(d));
                var segs = ChordSplice.Segments(len, pos.Where(x => x > 1 && x < len - 1));
                r.Bars = $"{segs.Count} barras: " + string.Join(" + ", segs.Select(x => Math.Round(x).ToString("0")));
            }
            return rows;
        }

        public static double TotalKg(IEnumerable<MarkRow> rows) => rows.Sum(r => r.KgTotal);
        public static double TotalPaint(IEnumerable<MarkRow> rows) => rows.Sum(r => r.PaintM2);
    }
}
