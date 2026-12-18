using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    public class BoltRow { public string Class, Spec, Material; public int Shop, Field; public int Total => Shop + Field; }
    public class WeldRow { public string ConnId, Title, Site, Details; public int Plates, Count = 1; }
    public class HoleRow { public string Mark, Profile, Face, Size; public int Pieces; public double X, Y, D; }

    /// <summary>
    /// Montagem (2.8): onde cada parafuso é apertado e cada chapa é soldada — fábrica ou obra — e as listas que saem disso
    /// (parafusos, soldas e furos avulsos). Não calcula nada: só organiza o que já está no modelo.
    /// Sem marcação, vale o usual: parafuso, chumbador e esticador em obra; solda na fábrica (ou o que a ligação já diz em "Onde é feita a solda").
    /// </summary>
    public static class Erection
    {
        public const string Shop = "F", Field = "O";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static bool IsFastener(PartKind k) => k == PartKind.Parafuso || k == PartKind.Chumbador || k == PartKind.Esticador;
        public static string Name(string site) => site == Field ? "Obra" : "Fábrica";

        /// <summary>Local padrão de uma peça de ligação quando ninguém marcou. <paramref name="mainParams"/>: parâmetros da ligação.</summary>
        public static string Default(PartKind kind, string mainParams)
        {
            if (IsFastener(kind)) return Field;
            if (kind != PartKind.Chapa) return Field;     // graute, bloco, telha: sempre em obra
            string onde = ConnParams.Parse(mainParams ?? "")["soldaOnde"] ?? "";
            return onde.StartsWith("Em obra", StringComparison.OrdinalIgnoreCase) ? Field : Shop;
        }

        public static string SiteOf(PartData p, string mainParams) => p.Site == Shop || p.Site == Field ? p.Site : Default(p.Kind, mainParams);

        static Dictionary<string, string> MainParams(IEnumerable<PartData> parts) =>
            parts.Where(p => !string.IsNullOrEmpty(p.ConnId) && !string.IsNullOrEmpty(p.Params))
                 .GroupBy(p => p.ConnId).ToDictionary(g => g.Key, g => g.First().Params);

        /// <summary>Parafusos, chumbadores e esticadores por especificação, separados em fábrica e obra.</summary>
        public static List<BoltRow> Bolts(IEnumerable<PartData> all)
        {
            var parts = all.ToList(); var mp = MainParams(parts);
            string P(PartData p) => mp.TryGetValue(p.ConnId ?? "", out var s) ? s : "";
            return parts.Where(p => IsFastener(p.Kind))
                .GroupBy(p => (p.Kind, Spec: (p.Spec ?? "").Trim(), Mat: (p.Material ?? "").Trim()))
                .Select(g => new BoltRow
                {
                    Class = g.Key.Kind == PartKind.Parafuso ? "Parafuso" : g.Key.Kind == PartKind.Chumbador ? "Chumbador" : "Esticador",
                    Spec = g.Key.Spec, Material = g.Key.Mat,
                    Shop = g.Count(p => SiteOf(p, P(p)) == Shop), Field = g.Count(p => SiteOf(p, P(p)) == Field)
                })
                .OrderBy(r => r.Class == "Parafuso" ? 0 : r.Class == "Chumbador" ? 1 : 2).ThenBy(r => r.Spec, StringComparer.Ordinal).ToList();
        }

        public static string BoltsCsv(IEnumerable<PartData> all, string obra = "")
        {
            var rows = Bolts(all); var sb = new StringBuilder();
            sb.AppendLine("LISTA DE PARAFUSOS — FÁBRICA × OBRA" + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine("Quantidades do modelo, sem sobra. Sem marcação: parafusos, chumbadores e esticadores contam como de obra.");
            sb.AppendLine();
            sb.AppendLine("Tipo;Especificação;Material;Fábrica;Obra;Total");
            foreach (var r in rows) sb.AppendLine(string.Join(";", r.Class, r.Spec, r.Material, r.Shop.ToString(Br), r.Field.ToString(Br), r.Total.ToString(Br)));
            sb.AppendLine(string.Join(";", "TOTAL", "", "", rows.Sum(r => r.Shop).ToString(Br), rows.Sum(r => r.Field).ToString(Br), rows.Sum(r => r.Total).ToString(Br)));
            return sb.ToString();
        }

        /// <summary>Os campos do grupo "Solda" da ligação, com o valor de cada um (o que a janela da ligação mostra).</summary>
        public static string WeldDetails(string type, ConnParams p)
        {
            try
            {
                var def = ConnectionDefs.Get(type);
                var items = def.Fields.Where(f => f.Group == "Solda" && f.Key != "soldaOnde" && (f.Visible == null || f.Visible(p)) && !string.IsNullOrEmpty(p[f.Key]))
                    .Select(f => f.Label + ": " + (f.Kind == FieldKind.Number ? p.Num(f.Key).ToString("0.##", Br) : p[f.Key]) + (string.IsNullOrEmpty(f.Unit) ? "" : " " + f.Unit));
                string campos = string.Join(" · ", items);
                if (campos.Length > 0) return campos;
                // 2.20.1: ligação sem campo de solda na janela: vale o que as verificações da própria ligação já dizem da solda
                if (def.Check == null) return "";
                var linhas = def.Check(p).Where(c => c.Level != CheckLevel.Erro && (c.Text ?? "").IndexOf("filete", StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(c => c.Text.Trim().TrimEnd('.')).Distinct().ToList();
                return string.Join(" · ", linhas);
            }
            catch { return ""; }
        }

        /// <summary>Uma linha por grupo de ligações iguais que têm chapa (logo, solda): onde é soldada e o que a ligação define de solda.</summary>
        public static List<WeldRow> Welds(IEnumerable<PartData> all)
        {
            var rows = new List<WeldRow>();
            foreach (var g in all.Where(p => !string.IsNullOrEmpty(p.ConnId)).GroupBy(p => p.ConnId))
            {
                var plates = g.Where(p => p.Kind == PartKind.Chapa).ToList();
                if (plates.Count == 0) continue;
                var main = g.FirstOrDefault(p => !string.IsNullOrEmpty(p.Params)) ?? g.First();
                var sites = plates.Select(p => SiteOf(p, main.Params)).Distinct().ToList();
                string title; try { title = ConnectionDefs.TitleOf(main.ConnType); } catch { title = main.ConnType; }
                rows.Add(new WeldRow
                {
                    ConnId = g.Key, Title = string.IsNullOrEmpty(title) ? main.ConnType : title, Plates = plates.Count,
                    Site = sites.Count > 1 ? "Fábrica e obra" : Name(sites[0]),
                    Details = WeldDetails(main.ConnType, ConnParams.Parse(main.Params ?? ""))
                });
            }
            return rows.GroupBy(r => (r.Title, r.Site, r.Details, r.Plates))
                .Select(g => { var r = g.First(); r.Count = g.Count(); return r; })
                .OrderBy(r => r.Title, StringComparer.Ordinal).ThenBy(r => r.Site, StringComparer.Ordinal).ToList();
        }

        public static string WeldsCsv(IEnumerable<PartData> all, string obra = "")
        {
            var rows = Welds(all); var sb = new StringBuilder();
            sb.AppendLine("RELATÓRIO DE SOLDAS — FÁBRICA × OBRA" + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine("Ligações com chapa soldada. Sem marcação, a solda conta como de fábrica. Onde a ligação não define a solda, vale o filete mínimo da norma, a conferir no detalhe.");
            sb.AppendLine();
            sb.AppendLine("Ligação;Quantidade;Chapas por ligação;Onde solda;Solda definida na ligação");
            foreach (var r in rows) sb.AppendLine(string.Join(";", r.Title, r.Count.ToString(Br), r.Plates.ToString(Br), r.Site, string.IsNullOrEmpty(r.Details) ? "(não definida na ligação)" : r.Details));
            sb.AppendLine();
            sb.AppendLine($"Ligações soldadas na fábrica;{rows.Where(r => r.Site == "Fábrica").Sum(r => r.Count).ToString(Br)}");
            sb.AppendLine($"Ligações soldadas em obra;{rows.Where(r => r.Site == "Obra").Sum(r => r.Count).ToString(Br)}");
            sb.AppendLine($"Ligações com solda nos dois lugares;{rows.Where(r => r.Site == "Fábrica e obra").Sum(r => r.Count).ToString(Br)}");
            return sb.ToString();
        }

        /// <summary>Furos avulsos das peças, um por linha, juntando as peças iguais (mesma marca ou, sem marca, mesmo perfil e furação).</summary>
        public static List<HoleRow> Holes(IEnumerable<MemberData> members)
        {
            var rows = new List<HoleRow>();
            foreach (var g in members.Where(m => !string.IsNullOrEmpty(m.Holes))
                .GroupBy(m => string.IsNullOrWhiteSpace(m.Mark) ? "?" + Marks.Key(m) : m.Mark.Trim())
                .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var m = g.First();
                foreach (var h in MemberHoles.Parse(m.Holes).OrderBy(h => h.Face).ThenBy(h => h.X).ThenBy(h => h.Y))
                    rows.Add(new HoleRow { Mark = string.IsNullOrWhiteSpace(m.Mark) ? "(sem marca)" : m.Mark.Trim(), Profile = m.Profile, Pieces = g.Count(), Face = MemberHoles.FaceName(h.Face, Catalog.Find(m.Profile)?.Shape ?? ShapeKind.I), X = h.X, Y = h.Y, D = h.D, Size = h.SizeText(Br) });
            }
            return rows;
        }

        public static string HolesCsv(IEnumerable<MemberData> members, string obra = "")
        {
            var rows = Holes(members); var sb = new StringBuilder();
            sb.AppendLine("LISTA DE FUROS AVULSOS" + (string.IsNullOrWhiteSpace(obra) ? "" : " — " + obra));
            sb.AppendLine("Furos lançados com HN_FURO. X a partir da ponta 1 da peça; Y a partir do meio da face. Os furos das ligações estão nos desenhos das chapas.");
            sb.AppendLine();
            sb.AppendLine("Marca;Perfil;Peças iguais;Face;X (mm);Y (mm);Diâmetro (mm);Furo");
            foreach (var r in rows) sb.AppendLine(string.Join(";", r.Mark, r.Profile, r.Pieces.ToString(Br), r.Face, r.X.ToString("0.#", Br), r.Y.ToString("0.#", Br), r.D.ToString("0.#", Br), r.Size ?? r.D.ToString("0.#", Br)));
            sb.AppendLine();
            sb.AppendLine("Resumo por diâmetro");
            sb.AppendLine("Diâmetro (mm);Furos (contando as peças iguais)");
            foreach (var g in rows.GroupBy(r => r.D).OrderBy(g => g.Key)) sb.AppendLine(g.Key.ToString("0.#", Br) + ";" + g.Sum(r => r.Pieces).ToString(Br));
            return sb.ToString();
        }
    }
}
