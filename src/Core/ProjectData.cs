using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace HnMetal.Core
{
    [DataContract]
    public class ProjectInfo
    {
        [DataMember] public string Obra = "";
        [DataMember] public string Cliente = "";
        [DataMember] public string Local = "";
        [DataMember] public string Responsavel = "Henrique Nery";
        [DataMember] public string Crea = "";
        [DataMember] public string Numero = "";
        [DataMember] public string MaterialPadrao = "ASTM A572 Gr.50";
        [DataMember] public string Observacoes = "";

        public bool IsFilled => !string.IsNullOrWhiteSpace(Obra) && !string.IsNullOrWhiteSpace(Cliente);
    }

    [DataContract]
    public class GridAxis
    {
        [DataMember] public string Label;
        [DataMember] public double Position;   // mm, a partir da origem da malha
    }

    /// <summary>
    /// Malha de eixos. Eixos "X" são as linhas verticais em planta (numeradas 1, 2, 3...),
    /// posicionadas ao longo de X. Eixos "Y" são as horizontais (letras A, B, C...).
    /// </summary>
    [DataContract]
    public class AxisGrid
    {
        /// <summary>"eixo 3/B" para um ponto em planta (coordenadas do desenho), ou "" se não cair em cruzamento de eixos.</summary>
        public string NameAt(double x, double y, double tol = 400)
        {
            GridAxis ax = null, ay = null;
            if (AxesX != null) foreach (var a in AxesX) if (Math.Abs(OriginX + a.Position - x) <= tol && (ax == null || Math.Abs(OriginX + a.Position - x) < Math.Abs(OriginX + ax.Position - x))) ax = a;
            if (AxesY != null) foreach (var a in AxesY) if (Math.Abs(OriginY + a.Position - y) <= tol && (ay == null || Math.Abs(OriginY + a.Position - y) < Math.Abs(OriginY + ay.Position - y))) ay = a;
            return ax != null && ay != null ? "eixo " + ax.Label + "/" + ay.Label : "";
        }

        [DataMember] public string SpacingX = "";   // ex.: "5000 3x6000"
        [DataMember] public string SpacingY = "";
        [DataMember] public string FirstLabelX = "1";
        [DataMember] public string FirstLabelY = "A";
        [DataMember] public double OriginX, OriginY;
        [DataMember] public double AngleDeg;
        [DataMember] public double Extension = 2000;   // quanto a linha passa do último eixo (mm)
        [DataMember] public double BubbleDiameter = 800;
        [DataMember] public List<GridAxis> AxesX = new List<GridAxis>();
        [DataMember] public List<GridAxis> AxesY = new List<GridAxis>();

        public bool IsEmpty => AxesX.Count == 0 && AxesY.Count == 0;

        /// <summary>Recalcula os eixos a partir dos textos de espaçamento. Retorna erro ou null.</summary>
        public string Rebuild()
        {
            string err = GridParser.Parse(SpacingX, out var px);
            if (err != null) return "Eixos numerados: " + err;
            err = GridParser.Parse(SpacingY, out var py);
            if (err != null) return "Eixos com letras: " + err;
            AxesX = Build(px, FirstLabelX);
            AxesY = Build(py, FirstLabelY);
            return null;
        }

        static List<GridAxis> Build(List<double> positions, string first)
        {
            var list = new List<GridAxis>();
            string label = string.IsNullOrWhiteSpace(first) ? "1" : first.Trim();
            foreach (var pos in positions)
            {
                list.Add(new GridAxis { Label = label, Position = pos });
                label = GridParser.NextLabel(label);
            }
            return list;
        }

        public double LengthX => AxesX.Count > 0 ? AxesX.Max(a => a.Position) : 0;
        public double LengthY => AxesY.Count > 0 ? AxesY.Max(a => a.Position) : 0;
    }

    [DataContract]
    public class Level
    {
        [DataMember] public string Name;
        [DataMember] public double Elevation;   // mm
        public override string ToString() =>
            string.Format(CultureInfo.GetCultureInfo("pt-BR"), "{0}  ({1:+0;-0;0} mm)", Name, Elevation);
    }

    /// <summary>Tudo o que é do projeto e fica gravado dentro do DWG.</summary>
    [DataContract]
    public class ProjectData
    {
        [DataMember] public int Version = 1;
        [DataMember] public ProjectInfo Info = new ProjectInfo();
        [DataMember] public AxisGrid Grid = new AxisGrid();
        [DataMember] public List<Level> Levels = new List<Level>();
        [DataMember] public bool ShowReference3D = true;

        // fluxo de finalização: verificar estrutura → gerar pranchas → auditar pranchas → plotar
        [DataMember] public string ApprovedSignature = "";   // assinatura do modelo quando a estrutura foi aprovada
        [DataMember] public string ApprovedAt = "";
        [DataMember] public bool SheetsGenerated;
        [DataMember] public bool SheetsApproved;
        [DataMember] public string SheetFormat = "A1";
        [DataMember] public string CarimboJson = "";
        [DataMember] public List<SupportReaction> Reactions = new List<SupportReaction>();   // reações de apoio vindas do CYPE 3D          // dados do carimbo usados na última geração

        public List<Level> LevelsSorted => Levels.OrderBy(l => l.Elevation).ToList();

        public string ToJson()
        {
            var ser = new DataContractJsonSerializer(typeof(ProjectData));
            using (var ms = new MemoryStream())
            {
                ser.WriteObject(ms, this);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static ProjectData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new ProjectData();
            var ser = new DataContractJsonSerializer(typeof(ProjectData));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var p = (ProjectData)ser.ReadObject(ms);
                // campos novos em versões futuras podem vir nulos
                if (p.Info == null) p.Info = new ProjectInfo();
                if (p.Grid == null) p.Grid = new AxisGrid();
                if (p.Grid.AxesX == null) p.Grid.AxesX = new List<GridAxis>();
                if (p.Grid.AxesY == null) p.Grid.AxesY = new List<GridAxis>();
                if (p.Levels == null) p.Levels = new List<Level>();
                if (p.Reactions == null) p.Reactions = new List<SupportReaction>();
                return p;
            }
        }
    }

    public static class GridParser
    {
        /// <summary>
        /// "5000 3x6000 4500" → posições 0, 5000, 11000, 17000, 23000, 27500.
        /// Aceita separadores espaço, ";" e "+", multiplicador "x" ou "*", decimal com vírgula.
        /// </summary>
        public static string Parse(string text, out List<double> positions)
        {
            positions = new List<double>();
            if (string.IsNullOrWhiteSpace(text)) return null;   // sem eixos nesta direção
            positions.Add(0);
            double acc = 0;
            var tokens = text.Replace(";", " ").Replace("+", " ").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var tk in tokens)
            {
                string t = tk.ToLowerInvariant().Replace('*', 'x');
                int count = 1; string valTxt = t;
                int ix = t.IndexOf('x');
                if (ix > 0)
                {
                    if (!int.TryParse(t.Substring(0, ix), out count) || count < 1 || count > 200)
                        return $"\"{tk}\" — use o formato 3x6000 (3 vãos de 6000 mm).";
                    valTxt = t.Substring(ix + 1);
                }
                if (!Catalog.TryNum(valTxt, out double v))
                    return $"\"{tk}\" não é um número. Digite os vãos em mm, ex.: 5000 3x6000.";
                if (v <= 0) return $"\"{tk}\": o vão precisa ser maior que zero.";
                if (v < 100) return $"\"{tk}\": vão de {v} mm parece pequeno demais. Os valores são em milímetros (6 m = 6000).";
                for (int i = 0; i < count; i++) { acc += v; positions.Add(acc); }
            }
            if (positions.Count > 300) return "Mais de 300 eixos — confira os valores digitados.";
            return null;
        }

        /// <summary>1→2, 9→10, A→B, Z→AA, A1→A2, 1A→1B.</summary>
        public static string NextLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return "1";
            if (int.TryParse(label, out int n)) return (n + 1).ToString();
            // incrementa o último "dígito" (letra ou número) com transporte
            char[] c = label.ToCharArray();
            int i = c.Length - 1;
            while (i >= 0)
            {
                if (c[i] == 'Z') { c[i] = 'A'; i--; continue; }
                if (c[i] == 'z') { c[i] = 'a'; i--; continue; }
                if (c[i] == '9') { c[i] = '0'; i--; continue; }
                c[i]++;
                return new string(c);
            }
            char first = char.IsDigit(label[0]) ? '1' : (char.IsLower(label[0]) ? 'a' : 'A');
            return first + new string(c);
        }

        /// <summary>Texto amigável dos vãos: "5,00 + 3×6,00 = 23,00 m".</summary>
        public static string Describe(List<double> positions)
        {
            if (positions == null || positions.Count < 2) return "—";
            var ci = CultureInfo.GetCultureInfo("pt-BR");
            var spans = new List<double>();
            for (int i = 1; i < positions.Count; i++) spans.Add(positions[i] - positions[i - 1]);
            var parts = new List<string>();
            int k = 0;
            while (k < spans.Count)
            {
                int run = 1;
                while (k + run < spans.Count && Math.Abs(spans[k + run] - spans[k]) < 0.01) run++;
                string s = (spans[k] / 1000.0).ToString("0.00", ci);
                parts.Add(run > 1 ? $"{run}×{s}" : s);
                k += run;
            }
            return string.Join(" + ", parts) + " = " + (positions.Last() / 1000.0).ToString("0.00", ci) + " m";
        }
    }
}
