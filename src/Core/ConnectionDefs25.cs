using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>2.5: conectores de cisalhamento (pino com cabeça) e caderno de ligações.</summary>
    public static partial class ConnectionDefs
    {
        public const string Studs = "CONECTORES";
        public static readonly string[] StudDiams = { "16", "19", "22" };
        public static readonly string[] StudRows = { "1 fila (no eixo)", "2 filas" };

        static ConnDef StudsDef()
        {
            var d = new ConnDef
            {
                Type = Studs, Title = "Conectores de cisalhamento", Subtitle = "Pinos com cabeça soldados na mesa de cima da viga (viga mista)",
                Tip = "O programa só distribui os pinos e confere os espaçamentos. A quantidade de conectores vem do cálculo da viga mista."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Pino", "d", "Diâmetro do pino (mm)", () => StudDiams, "Usuais: 19 e 22 mm."),
                FieldDef.Num("Pino", "h", "Altura do pino", "mm", "Depois de soldado. Pelo menos 4 diâmetros."),
                FieldDef.Pick("Distribuição", "filas", "Filas", () => StudRows, "Uma fila sobre a alma ou duas, uma de cada lado."),
                FieldDef.Num("Distribuição", "g", "Distância entre as filas", "mm", "Só para 2 filas. Mínimo 4 diâmetros."),
                FieldDef.Num("Distribuição", "s", "Passo ao longo da viga", "mm", "Mínimo 6 diâmetros."),
                FieldDef.Num("Distribuição", "e0", "Distância da ponta da viga ao primeiro pino", "mm", ""),
                FieldDef.Num("Distribuição", "laje", "Espessura total da laje (0 = não informar)", "mm", "Com ela o programa confere o passo máximo (8 vezes a espessura)."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double dia = p.Num("d"), h = p.Num("h"), s = p.Num("s"), g = p.Num("g"), bf = p.Num("_bf"), tf = p.Num("_tf"), laje = p.Num("laje");
                bool duas = p["filas"] == StudRows[1];
                var br = CultureInfo.GetCultureInfo("pt-BR");
                string N(double v) => v.ToString("0.#", br);
                if (dia <= 0 || s <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Informe o diâmetro e o passo.")); return r; }
                r.Add(new CheckItem(CheckLevel.Atencao, "A quantidade de conectores não é calculada pelo programa: use a do cálculo da viga mista."));
                r.Add(new CheckItem(s + 0.01 >= 6 * dia ? CheckLevel.Ok : CheckLevel.Erro, $"Passo ao longo da viga: {N(s)} mm (mín. 6 d = {N(6 * dia)} mm)", "Anexo O"));
                if (laje > 0) r.Add(new CheckItem(s <= 8 * laje + 0.01 ? CheckLevel.Ok : CheckLevel.Erro, $"Passo ao longo da viga: {N(s)} mm (máx. 8 × laje = {N(8 * laje)} mm)", "Anexo O"));
                r.Add(new CheckItem(h + 0.01 >= 4 * dia ? CheckLevel.Ok : CheckLevel.Erro, $"Altura do pino: {N(h)} mm (mín. 4 d = {N(4 * dia)} mm)", "Anexo O"));
                if (duas)
                {
                    r.Add(new CheckItem(g + 0.01 >= 4 * dia ? CheckLevel.Ok : CheckLevel.Erro, $"Entre as filas: {N(g)} mm (mín. 4 d = {N(4 * dia)} mm)", "Anexo O"));
                    if (bf > 0) r.Add(new CheckItem(g + dia + 2 * 25 <= bf + 0.01 ? CheckLevel.Ok : CheckLevel.Erro, $"Filas na mesa: sobram {N((bf - g - dia) / 2)} mm até a borda da mesa de {N(bf)} mm (mín. 25 mm)"));
                    if (tf > 0) r.Add(new CheckItem(dia <= 2.5 * tf + 0.01 ? CheckLevel.Ok : CheckLevel.Erro, $"Pino fora da alma: Ø {N(dia)} mm (máx. 2,5 × mesa = {N(2.5 * tf)} mm)", "Anexo O"));
                }
                if (p.Num("e0") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Distância da ponta negativa."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsStuds(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            double tf = beam != null ? (beam.Tf > 0 ? beam.Tf : beam.T) : 0, bf = beam?.Bf ?? 0;
            p.Set("_tf", tf);
            p["d"] = "19"; p.Set("h", 105);
            p["filas"] = StudRows[0]; p.Set("g", bf > 0 ? R5(Math.Max(4 * 19, bf / 2)) : 80);
            p.Set("s", 200); p.Set("e0", 100); p.Set("laje", 0);
            return p;
        }

        /// <summary>Posições dos pinos ao longo da viga (a partir da ponta 1), simétricas: mesma sobra nas duas pontas.</summary>
        public static List<double> StudPositions(double length, double e0, double s)
        {
            var r = new List<double>();
            if (s <= 0 || length <= 2 * e0) { if (length > 0 && e0 <= length / 2) r.Add(length / 2); return r; }
            int n = (int)Math.Floor((length - 2 * e0) / s + 1e-9);
            double x0 = (length - n * s) / 2;
            for (int i = 0; i <= n; i++) r.Add(x0 + i * s);
            return r;
        }
    }

    /// <summary>Caderno de ligações: as ligações do modelo agrupadas por tipo e por parâmetros iguais.</summary>
    public class ConnBookRow
    {
        public string Type = "", Title = "", Checks = "", Params = "";
        public int Count;
        public List<string> ConnIds = new List<string>();
    }

    public static class ConnBook
    {
        public static List<ConnBookRow> Build(IEnumerable<PartData> parts)
        {
            var mains = parts.Where(p => !string.IsNullOrEmpty(p.ConnId) && !string.IsNullOrEmpty(p.Params))
                             .GroupBy(p => p.ConnId).Select(g => g.First());
            return mains.GroupBy(p => p.ConnType + "\u0001" + Visible(p.Params))
                .Select(g =>
                {
                    var f = g.First();
                    return new ConnBookRow { Type = f.ConnType, Title = ConnectionDefs.TitleOf(f.ConnType) ?? f.ConnType, Count = g.Count(),
                        Params = Visible(f.Params), Checks = string.Join(" | ", g.Select(x => x.Checks ?? "").Distinct()), ConnIds = g.Select(x => x.ConnId).ToList() };
                })
                .OrderBy(r => r.Title, StringComparer.Ordinal).ThenByDescending(r => r.Count).ToList();
        }

        /// <summary>Só os campos que o usuário vê (os que começam com "_" são internos de cada nó).</summary>
        static string Visible(string serialized)
        {
            var p = ConnParams.Parse(serialized);
            return string.Join(" · ", p.Values.Where(kv => !kv.Key.StartsWith("_") && kv.Key != "encurtar").OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => kv.Key + " = " + kv.Value.Replace('.', ',')));
        }

        public static string ToCsv(List<ConnBookRow> rows, string obra)
        {
            var sb = new StringBuilder();
            sb.AppendLine("CADERNO DE LIGAÇÕES;" + obra);
            sb.AppendLine();
            sb.AppendLine("Nº;Ligação;Quantidade;Verificações;Parâmetros");
            int n = 0;
            foreach (var r in rows) sb.AppendLine($"L{++n};{r.Title};{r.Count};{r.Checks};{r.Params.Replace(';', ',')}");
            sb.AppendLine();
            sb.AppendLine($"Total de ligações;{rows.Sum(r => r.Count)}");
            return sb.ToString();
        }
    }
}
