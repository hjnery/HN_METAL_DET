using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public class CisNode
    {
        public int Id;
        public string Name = "";
        public double X, Y, Z;     // mm
        public bool Support;
    }

    public class CisSection
    {
        public int Id;
        public string Name = "";
        public string Kind = "";               // I, CHANNEL, ANGLE, TUBE_RECT, TUBE_CIRC, BAR, ...
        public List<double> Dims = new List<double>();   // medidas encontradas (mm), na ordem do arquivo
        public string Mapped;                  // perfil HN escolhido
        public int Count;
        public string Suggested;               // perfil mais próximo quando não há casamento seguro (o usuário confirma)
        public string Base = "";               // nome sem "2x" e sem a série (relatório do CYPE 3D)
        public int Multiple = 1;               // 2 = perfil duplo (2xL)
        public double Gap;                     // afastamento entre os perfis do duplo (mm)
    }

    public class CisBar
    {
        public int Id;
        public string Name = "";
        public CisNode N1, N2;
        public CisSection Section;
        public double RotationDeg;
        public string Material = "";
        public string Role = "";               // função proposta (Roles)
        public int Segments = 1;               // barras do modelo de cálculo que formam a peça
        public int Multiple = 1;
        public double Gap;
    }

    /// <summary>
    /// Modelo lido de um arquivo CIS/2 (LPM/6) exportado pelo Cype3D.
    /// A leitura é tolerante: procura as entidades pelo tipo e as referências pelo tipo do alvo,
    /// sem depender da posição exata dos atributos. Ajustes finos com um arquivo real do escritório.
    /// </summary>
    public class CisModel
    {
        public List<CisNode> Nodes = new List<CisNode>();
        public List<CisBar> Bars = new List<CisBar>();
        public List<CisSection> Sections = new List<CisSection>();
        public List<string> Log = new List<string>();
        public double UnitToMm = 1;
        public string Source = "";
        public List<SupportReaction> Reactions = new List<SupportReaction>();
        public bool SpanAlongY = true;

        public static CisModel Read(string path, double forceUnitToMm = 0)
        {
            var f = StepFile.Load(path);
            var m = new CisModel { Source = f.Schema };
            m.Log.AddRange(f.Warnings);
            m.Log.Add($"Esquema: {f.Schema}  ·  {f.Entities.Count} entidades.");

            // ---------- unidade de comprimento
            m.UnitToMm = forceUnitToMm > 0 ? forceUnitToMm : DetectUnit(f);

            // ---------- seções
            var secById = new Dictionary<int, CisSection>();
            foreach (var e in f.StartingWith("SECTION_PROFILE"))
            {
                var s = new CisSection { Id = e.Id };
                var part = e.Parts.First(p => p.Type.StartsWith("SECTION_PROFILE"));
                s.Kind = part.Type.Replace("SECTION_PROFILE_", "").Replace("SECTION_PROFILE", "GENERIC");
                foreach (var a in e.AllArgs)
                {
                    if (a is string str && str.Length > 1 && !str.StartsWith(".") && s.Name == "" && str.Any(char.IsLetter)) s.Name = str.Trim();
                    var n = StepFile.Num(a);
                    if (a is StepTyped && n.HasValue && n.Value > 0) s.Dims.Add(n.Value * m.UnitToMm);
                }
                if (s.Dims.Count == 0)   // medidas sem tipo explícito
                    foreach (var a in e.AllArgs) if (a is double d && d > 0) s.Dims.Add(d * m.UnitToMm);
                secById[e.Id] = s;
                m.Sections.Add(s);
            }

            // ---------- nós (modelo de análise)
            var nodeById = new Dictionary<int, CisNode>();
            foreach (var e in f.Entities.Values.Where(x => x.Parts.Any(p => p.Type == "NODE" || p.Type.StartsWith("NODE_"))
                                                         && !x.Parts.Any(p => p.Type.Contains("CONNECTIVITY") || p.Type.Contains("DEPENDENCY"))))
            {
                var pt = f.FindRef(e.AllArgs, x => x.Is("CARTESIAN_POINT"));
                if (pt == null || !f.Point(pt, out double x, out double y, out double z)) continue;
                var n = new CisNode { Id = e.Id, X = x * m.UnitToMm, Y = y * m.UnitToMm, Z = z * m.UnitToMm };
                n.Name = e.AllArgs.OfType<string>().FirstOrDefault(s => s.Length > 0 && !s.StartsWith(".")) ?? "";
                nodeById[e.Id] = n;
                m.Nodes.Add(n);
            }

            // ---------- barras (elementos lineares) e conectividade
            var barById = new Dictionary<int, CisBar>();
            foreach (var e in f.StartingWith("ELEMENT_CURVE"))
            {
                var b = new CisBar { Id = e.Id };
                b.Name = e.AllArgs.OfType<string>().FirstOrDefault(s => s.Length > 0 && !s.StartsWith(".")) ?? "";
                var sec = f.FindRef(e.AllArgs, x => x.StartsWith("SECTION_PROFILE"));
                if (sec == null)
                {
                    // seção pode vir por uma entidade intermediária (ex.: ELEMENT_..._SECTION)
                    var mid = f.FindRef(e.AllArgs, x => x.StartsWith("SECTION") || x.StartsWith("ELEMENT_SECTION"));
                    if (mid != null) sec = f.FindRef(mid.AllArgs, x => x.StartsWith("SECTION_PROFILE"));
                }
                if (sec != null && secById.TryGetValue(sec.Id, out var cs)) b.Section = cs;
                var mat = f.FindRef(e.AllArgs, x => x.StartsWith("MATERIAL"));
                if (mat != null) b.Material = mat.AllArgs.OfType<string>().FirstOrDefault(s => s.Length > 0) ?? "";
                barById[e.Id] = b;
                m.Bars.Add(b);
            }
            var conns = new Dictionary<int, List<Tuple<int, CisNode>>>();
            foreach (var e in f.OfType("ELEMENT_NODE_CONNECTIVITY"))
            {
                var node = f.FindRef(e.AllArgs, x => nodeById.ContainsKey(x.Id));
                var el = f.FindRef(e.AllArgs, x => barById.ContainsKey(x.Id));
                if (node == null || el == null) continue;
                int order = (int)(e.AllArgs.Select(StepFile.Num).FirstOrDefault(v => v.HasValue) ?? 0);
                if (!conns.TryGetValue(el.Id, out var l)) conns[el.Id] = l = new List<Tuple<int, CisNode>>();
                l.Add(Tuple.Create(order, nodeById[node.Id]));
            }
            foreach (var kv in conns)
            {
                var ordered = kv.Value.OrderBy(t => t.Item1).ToList();
                var b = barById[kv.Key];
                b.N1 = ordered.First().Item2;
                b.N2 = ordered.Last().Item2;
            }
            // elementos que referenciam nós diretamente (sem conectividade separada)
            foreach (var e in f.StartingWith("ELEMENT_CURVE"))
            {
                var b = barById[e.Id];
                if (b.N1 != null) continue;
                var ns = new List<CisNode>();
                foreach (var a in e.AllArgs.SelectMany(Flatten)) if (a is StepRef r && nodeById.TryGetValue(r.Id, out var nn)) ns.Add(nn);
                if (ns.Count >= 2) { b.N1 = ns[0]; b.N2 = ns[ns.Count - 1]; }
            }

            // ---------- apoios
            foreach (var e in f.Entities.Values.Where(x => x.StartsWith("BOUNDARY_CONDITION") || x.StartsWith("SUPPORT")))
            {
                var node = f.FindRef(e.AllArgs, x => nodeById.ContainsKey(x.Id));
                if (node != null) nodeById[node.Id].Support = true;
            }

            int lost = m.Bars.RemoveAll(b => b.N1 == null || b.N2 == null || b.N1 == b.N2);
            if (lost > 0) m.Log.Add($"{lost} elemento(s) sem os dois nós foram ignorados.");
            foreach (var s in m.Sections) s.Count = m.Bars.Count(b => b.Section == s);
            m.Sections.RemoveAll(s => s.Count == 0);
            m.Log.Add($"{m.Nodes.Count} nós · {m.Bars.Count} barras · {m.Sections.Count} seções · unidade ×{m.UnitToMm:0.###} → mm.");
            if (m.Bars.Count == 0)
                m.Log.Add("Nenhuma barra do modelo de análise encontrada. Mande o arquivo para calibrar o leitor (o Cype3D pode ter exportado só o modelo de projeto).");
            AutoMap(m);
            return m;
        }

        static IEnumerable<object> Flatten(object a)
        {
            if (a is List<object> l) foreach (var x in l.SelectMany(Flatten)) yield return x;
            else yield return a;
        }

        /// <summary>Procura LENGTH_UNIT com prefixo MILLI; senão decide pelo tamanho das coordenadas.</summary>
        static double DetectUnit(StepFile f)
        {
            foreach (var e in f.Entities.Values.Where(x => x.Is("SI_UNIT") && x.Is("LENGTH_UNIT")))
            {
                var prefix = e.Part("SI_UNIT").Args.OfType<string>().FirstOrDefault(s => s.StartsWith("."));
                if (prefix == ".MILLI.") return 1;
                if (prefix == ".CENTI.") return 10;
                return 1000;
            }
            double max = 0;
            foreach (var e in f.OfType("CARTESIAN_POINT").Take(2000))
                if (f.Point(e, out double x, out double y, out double z)) max = Math.Max(max, Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))));
            return max > 0 && max < 500 ? 1000 : 1;   // coordenadas pequenas: estão em metros
        }

        /// <summary>Liga cada seção do Cype3D a um perfil do catálogo: pelo nome; senão pelas medidas.</summary>
        public static void AutoMap(CisModel m)
        {
            foreach (var s in m.Sections)
            {
                var p = Catalog.Find(Clean(s.Name));
                if (p == null) p = ByDims(s);
                s.Mapped = p?.Name;
            }
        }

        /// <summary>"W 310 x 38.7" → "W310x38,7"; "Ue 150x60x20x2.65" → "Ue150x60x20x2,65".</summary>
        public static string Clean(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            string s = n.Trim().Replace(" X ", "x").Replace(" x ", "x").Replace("×", "x");
            return s;
        }

        static Profile ByDims(CisSection s)
        {
            if (s.Dims.Count < 2) return null;
            var dims = s.Dims.OrderByDescending(v => v).ToList();
            Profile best = null; double bestErr = double.MaxValue;
            foreach (var p in Catalog.AllProfiles)
            {
                var pd = new List<double> { p.D, p.Bf, p.Tw > 0 ? p.Tw : p.T, p.Tf > 0 ? p.Tf : p.T }.Where(v => v > 0).OrderByDescending(v => v).ToList();
                int k = Math.Min(pd.Count, dims.Count);
                if (k < 2) continue;
                double err = 0;
                for (int i = 0; i < k; i++) err += Math.Abs(pd[i] - dims[i]) / Math.Max(pd[i], 1);
                err /= k;
                if (err < bestErr) { bestErr = err; best = p; }
            }
            return bestErr < 0.03 ? best : null;   // até 3% de diferença média
        }
    }
}
