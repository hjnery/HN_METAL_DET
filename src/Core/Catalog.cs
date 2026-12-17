using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>Forma geométrica da seção.</summary>
    public enum ShapeKind
    {
        I,      // perfil I/H laminado ou soldado (d, bf, tw, tf)
        U,      // U laminado (d, bf, tw, tf)
        UD,     // U simples dobrado (d, bf, t)
        UE,     // U enrijecido dobrado (d, bf, c, t)
        L,      // cantoneira (d = aba vertical, bf = aba horizontal, t)
        TR,     // tubo retangular/quadrado (d, bf, t)
        TC,     // tubo circular (d = diâmetro externo, t)
        BR,     // barra redonda maciça (d)
        FB,     // barra chata (d = espessura, bf = largura)
        T,      // T laminado (d = altura total, bf = mesa, tw = alma, tf = mesa); mesa em cima
        Z,      // Z simples dobrado (d, bf = cada aba medida da face de fora da alma, t)
        ZE,     // Z enrijecido dobrado (d, bf, c, t)
        CA,     // cartola dobrada (d = altura, bf = largura do topo, c = aba de apoio, t)
        COMP    // composto de dois perfis (contornos em Profile.Custom)
    }

    /// <summary>Um perfil do catálogo. Medidas em mm, peso em kg/m.</summary>
    public class Profile
    {
        public string Family;     // nome da família, ex.: "W / HP (Gerdau)"
        public string Name;       // ex.: "W200x26,6"
        public ShapeKind Shape;
        public double D, Bf, Tw, Tf, T, C;
        public double KgM;        // peso linear (kg/m)
        public bool KgMCalculated;
        public List<Loop> Custom;   // só para COMP: contornos prontos, centrados no retângulo envolvente
        public Profile BaseProfile; // só para COMP: o perfil que foi duplicado

        public double Area => SectionGeometry.Area(this);   // mm²

        public string Summary()
        {
            var ci = CultureInfo.GetCultureInfo("pt-BR");
            string dims;
            switch (Shape)
            {
                case ShapeKind.I:
                case ShapeKind.U:
                case ShapeKind.T:
                    dims = string.Format(ci, "d={0:0.#} bf={1:0.#} tw={2:0.##} tf={3:0.##}", D, Bf, Tw, Tf); break;
                case ShapeKind.COMP:
                    dims = string.Format(ci, "2 × {0} · {1:0.#} × {2:0.#}", BaseProfile?.Name, D, Bf); break;
                case ShapeKind.ZE:
                case ShapeKind.CA:
                case ShapeKind.UE:
                    dims = string.Format(ci, "d={0:0.#} bf={1:0.#} c={2:0.#} t={3:0.##}", D, Bf, C, T); break;
                case ShapeKind.TC:
                    dims = string.Format(ci, "Ø{0:0.#} t={1:0.##}", D, T); break;
                case ShapeKind.BR:
                    dims = string.Format(ci, "Ø{0:0.##}", D); break;
                case ShapeKind.FB:
                    dims = string.Format(ci, "{0:0.##} x {1:0.#}", D, Bf); break;
                default:
                    dims = string.Format(ci, "{0:0.#}x{1:0.#} t={2:0.##}", D, Bf, T); break;
            }
            return string.Format(ci, "{0} · {1:0.0#} kg/m{2}", dims, KgM, KgMCalculated ? " (calc.)" : "");
        }

        public override string ToString() => Name;
    }

    /// <summary>Família = um arquivo CSV do catálogo.</summary>
    public class ProfileFamily
    {
        public string Name;
        public ShapeKind Shape;
        public string FilePath;
        public string Note;
        public List<Profile> Profiles = new List<Profile>();
        public Library Library;
        public override string ToString() => Name;
    }

    /// <summary>Biblioteca = pasta em catalogo\bibliotecas com biblioteca.txt e vários CSV de famílias.</summary>
    public class Library
    {
        public string Key;          // nome da pasta
        public string Name;         // nome amigável
        public string Description = "";
        public string Folder;
        public bool Editable;
        public bool Active = true;
        public List<ProfileFamily> Families = new List<ProfileFamily>();
        public int ProfileCount => Families.Sum(f => f.Profiles.Count);
        public override string ToString() => Name;

        public static Library Open(string dir)
        {
            var lib = new Library { Folder = dir, Key = Path.GetFileName(dir), Name = Path.GetFileName(dir) };
            string meta = Path.Combine(dir, "biblioteca.txt");
            if (File.Exists(meta))
                foreach (var line in File.ReadAllLines(meta, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim().ToLowerInvariant(), v = line.Substring(i + 1).Trim();
                    if (k == "nome") lib.Name = v;
                    else if (k == "descricao") lib.Description = v;
                    else if (k == "editavel") lib.Editable = v == "1";
                }
            return lib;
        }
    }

    /// <summary>Telha comercial (tabela catalogo\telhas.csv).</summary>
    public class RoofSheet
    {
        public string Name, Type, Core;
        public double Height, UsefulWidth, Thickness, KgM2;
        public double MaxSpan;     // vão máximo entre terças (mm), estimado — conferir fabricante
        public double MinRadius;   // raio mínimo de calandragem (mm), coluna opcional raio_min; 0 = não informado
        public override string ToString() => Name;
    }

    /// <summary>Chumbador pré-concretado (tabela catalogo\fixacao\chumbadores.csv).</summary>
    public class AnchorSpec
    {
        public string Name, Inch;
        public double D, HoleInPlate, WasherSide, WasherT, Thread, MinEmbed;
        public List<double> Lengths = new List<double>();
        public override string ToString() => "Ø " + Name;
    }

    /// <summary>Parafuso estrutural (tabela catalogo\fixacao\parafusos.csv).</summary>
    public class BoltSpec
    {
        public string Name, Standard, Inch;
        public double D, HeadH, NutH, WasherT;
        public List<double> LengthsInch = new List<double>();
        public double Hole => D + 1.5;   // furo padrão NBR 8800 Tabela 12
        public override string ToString() => Name;

        /// <summary>Comprimento comercial para a pega: pega + arruela + porca + ~3 fios de rosca.</summary>
        public double LengthFor(double grip, out string inchLabel)
        {
            double need = grip + WasherT + NutH + 3 * (D / 8.0);
            foreach (var L in LengthsInch.OrderBy(x => x))
                if (L * 25.4 >= need) { inchLabel = InchText(L); return L * 25.4; }
            double last = LengthsInch.Count > 0 ? LengthsInch.Max() : Math.Ceiling(need / 25.4 * 4) / 4;
            inchLabel = InchText(last) + " (curto!)";
            return Math.Max(last * 25.4, need);
        }

        public static string InchText(double inch)
        {
            int whole = (int)Math.Floor(inch + 1e-6);
            double frac = inch - whole;
            string[] f = { "", "1/4", "1/2", "3/4" };
            int q = (int)Math.Round(frac * 4);
            if (q == 4) { whole++; q = 0; }
            return (whole > 0 ? whole.ToString() : "") + (q > 0 ? (whole > 0 ? " " : "") + f[q] : "") + "\"";
        }
    }

    /// <summary>Material (aço) com fy e fu em MPa.</summary>
    public class Material
    {
        public string Name;
        public double Fy, Fu;
        public string Use;
        public override string ToString() => Name;
    }

    /// <summary>
    /// Catálogo carregado dos CSV em ...\catalogo.
    /// Formato de cada arquivo de perfis:
    ///   # familia=W / HP (Gerdau)
    ///   # forma=I
    ///   # nota=texto livre
    ///   nome;d;bf;tw;tf;kgm
    ///   W150x13,0;148;100;4,3;4,9;13,0
    /// Aceita vírgula ou ponto como decimal. Coluna kgm é opcional (calculada pela área).
    /// </summary>
    public static class Catalog
    {
        public static readonly List<ProfileFamily> Families = new List<ProfileFamily>();
        public static readonly List<Material> Materials = new List<Material>();
        public static readonly List<string> LoadWarnings = new List<string>();
        public static string Folder { get; private set; }

        public const double SteelDensityKgPerMm3 = 7.85e-6;

        public static readonly List<Library> Libraries = new List<Library>();
        public static readonly List<AnchorSpec> Anchors = new List<AnchorSpec>();
        public static readonly List<BoltSpec> Bolts = new List<BoltSpec>();
        public static readonly List<double> PlateThicknesses = new List<double>();
        public static readonly List<RoofSheet> RoofSheets = new List<RoofSheet>();
        public static RoofSheet FindRoof(string name) => RoofSheets.FirstOrDefault(r => r.Name == name) ?? RoofSheets.FirstOrDefault();

        public static string LibrariesFolder => Path.Combine(Folder ?? "", "bibliotecas");

        /// <summary>
        /// Carrega as bibliotecas (cada subpasta de catalogo\bibliotecas com biblioteca.txt),
        /// materiais e tabelas de fixação. Só as bibliotecas ativas alimentam a lista de perfis.
        /// </summary>
        public static void Load(string folder)
        {
            Folder = folder;
            Families.Clear(); Materials.Clear(); LoadWarnings.Clear(); Libraries.Clear();
            Anchors.Clear(); Bolts.Clear(); PlateThicknesses.Clear(); RoofSheets.Clear();

            if (!Directory.Exists(folder))
            {
                LoadWarnings.Add("Pasta do catálogo não encontrada: " + folder);
                return;
            }

            if (Directory.Exists(LibrariesFolder))
            {
                var active = new HashSet<string>(
                    (Settings.ActiveLibraries ?? "").Split('|').Where(s => s.Trim().Length > 0),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var dir in Directory.GetDirectories(LibrariesFolder).OrderBy(d => d))
                {
                    var lib = Library.Open(dir);
                    lib.Active = active.Count == 0 || active.Contains(lib.Key);
                    foreach (var file in Directory.GetFiles(dir, "*.csv").OrderBy(f => f))
                    {
                        try { var fam = LoadFamily(file); fam.Library = lib; if (fam.Profiles.Count > 0) lib.Families.Add(fam); }
                        catch (System.Exception ex) { LoadWarnings.Add(lib.Key + "\\" + Path.GetFileName(file) + ": " + ex.Message); }
                    }
                    Libraries.Add(lib);
                }
            }
            else LoadWarnings.Add("Pasta de bibliotecas não encontrada: " + LibrariesFolder);

            // perfis das bibliotecas ativas; nome repetido: vale o da primeira biblioteca
            var seen = new HashSet<string>();
            foreach (var lib in Libraries.Where(l => l.Active))
                foreach (var fam in lib.Families)
                {
                    var dupes = fam.Profiles.Where(p => !seen.Add(Normalize(p.Name))).ToList();
                    foreach (var d in dupes)
                        LoadWarnings.Add($"{d.Name} existe em mais de uma biblioteca ativa; vale o de {Libraries.First(l => l.Active && l.Families.SelectMany(f => f.Profiles).Any(p => Normalize(p.Name) == Normalize(d.Name))).Key}.");
                    var copy = new ProfileFamily { Name = fam.Name, Shape = fam.Shape, FilePath = fam.FilePath, Note = fam.Note, Library = lib };
                    copy.Profiles.AddRange(fam.Profiles.Except(dupes));
                    if (copy.Profiles.Count > 0) Families.Add(copy);
                }

            string matFile = Path.Combine(folder, "materiais.csv");
            if (File.Exists(matFile)) LoadMaterials(matFile);
            if (Materials.Count == 0)
                Materials.Add(new Material { Name = "ASTM A572 Gr.50", Fy = 345, Fu = 450, Use = "Perfis laminados" });

            LoadFixings(Path.Combine(folder, "fixacao"));
            try
            {
                string tf = Path.Combine(folder, "telhas.csv");
                if (File.Exists(tf))
                    foreach (var c in Rows(tf).Where(c => c.Length >= 6))
                        RoofSheets.Add(new RoofSheet { Name = c[0], Type = c[1], Height = Num(c[2]), UsefulWidth = Num(c[3]), Thickness = Num(c[4]), KgM2 = Num(c[5]), Core = c.Length > 6 ? c[6] : "", MaxSpan = c.Length > 8 ? Num(c[8]) : 0, MinRadius = c.Length > 9 ? Num(c[9]) : 0 });
            }
            catch (System.Exception ex) { LoadWarnings.Add("telhas: " + ex.Message); }
        }

        static IEnumerable<string[]> Rows(string file)
        {
            bool header = true;
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                string line = raw.Trim().TrimStart('﻿');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (header) { header = false; continue; }
                yield return line.Split(';').Select(c => c.Trim()).ToArray();
            }
        }

        static double Num(string s) { TryNum(s, out double v); return v; }

        static void LoadFixings(string dir)
        {
            try
            {
                string f = Path.Combine(dir, "chumbadores.csv");
                if (File.Exists(f))
                    foreach (var c in Rows(f).Where(c => c.Length >= 9))
                        Anchors.Add(new AnchorSpec
                        {
                            Name = c[0], Inch = c[1], D = Num(c[2]), HoleInPlate = Num(c[3]),
                            WasherSide = Num(c[4]), WasherT = Num(c[5]), Thread = Num(c[6]), MinEmbed = Num(c[7]),
                            Lengths = c[8].Split(' ').Select(Num).Where(v => v > 0).ToList()
                        });
                f = Path.Combine(dir, "parafusos.csv");
                if (File.Exists(f))
                    foreach (var c in Rows(f).Where(c => c.Length >= 8))
                        Bolts.Add(new BoltSpec
                        {
                            Name = c[0], Standard = c[1], Inch = c[2], D = Num(c[3]),
                            HeadH = Num(c[4]), NutH = Num(c[5]), WasherT = Num(c[6]),
                            LengthsInch = ParseInchList(c[7])
                        });
                f = Path.Combine(dir, "chapas.csv");
                if (File.Exists(f))
                    foreach (var c in Rows(f).Where(c => c.Length >= 1)) { double t = Num(c[0]); if (t > 0) PlateThicknesses.Add(t); }
            }
            catch (System.Exception ex) { LoadWarnings.Add("fixação: " + ex.Message); }
            if (PlateThicknesses.Count == 0) PlateThicknesses.AddRange(new[] { 6.3, 8.0, 9.5, 12.5, 16.0, 19.0, 22.4, 25.0, 31.5, 37.5 });
        }

        /// <summary>"1 1/2 1 3/4 2 2 1/4" → [1.5, 1.75, 2, 2.25] (polegadas).</summary>
        static List<double> ParseInchList(string s)
        {
            var list = new List<double>();
            var tk = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tk.Length; i++)
            {
                if (tk[i].Contains("/")) { list.Add(Frac(tk[i])); continue; }
                double whole = Num(tk[i]);
                if (i + 1 < tk.Length && tk[i + 1].Contains("/")) { whole += Frac(tk[i + 1]); i++; }
                list.Add(whole);
            }
            return list;
        }

        static double Frac(string f) { var p = f.Split('/'); return p.Length == 2 ? Num(p[0]) / Math.Max(1, Num(p[1])) : Num(f); }

        public static AnchorSpec FindAnchor(string name) => Anchors.FirstOrDefault(a => a.Name == name) ?? Anchors.FirstOrDefault();
        public static BoltSpec FindBolt(string name) => Bolts.FirstOrDefault(b => b.Name == name) ?? Bolts.FirstOrDefault();

        /// <summary>Espessura comercial igual ou imediatamente acima.</summary>
        public static double CommercialThickness(double t) =>
            PlateThicknesses.Where(x => x >= t - 0.01).DefaultIfEmpty(PlateThicknesses.LastOrDefault()).Min();

        // ------------------------------------------------ bibliotecas do usuário

        /// <summary>Cria uma biblioteca editável copiando outra. Retorna a nova ou lança erro com a mensagem.</summary>
        public static Library CreateLibraryFrom(Library source, string newName)
        {
            string key = new string(newName.Where(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' || ch == ' ').ToArray()).Trim().Replace(' ', '_');
            if (key.Length == 0) throw new InvalidOperationException("Dê um nome à biblioteca (letras e números).");
            string dir = Path.Combine(LibrariesFolder, key);
            if (Directory.Exists(dir)) throw new InvalidOperationException($"Já existe uma biblioteca \"{key}\".");
            Directory.CreateDirectory(dir);
            if (source != null)
                foreach (var f in Directory.GetFiles(source.Folder, "*.csv")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            File.WriteAllLines(Path.Combine(dir, "biblioteca.txt"), new[]
            {
                "nome=" + newName.Trim(),
                "descricao=Biblioteca própria" + (source != null ? ", criada a partir de " + source.Name : ""),
                "editavel=1",
                "origem=" + (source?.Key ?? "")
            }, Encoding.UTF8);
            return Library.Open(dir);
        }

        public static IEnumerable<Profile> AllProfiles => Families.SelectMany(f => f.Profiles);

        public static Profile Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string n = Normalize(name);
            return AllProfiles.FirstOrDefault(p => Normalize(p.Name) == n)
                ?? AllProfiles.FirstOrDefault(p => Loose(p.Name) == Loose(name))    // "W150x13" = "W150x13,0"
                ?? CustomProfiles.TryParse(name);                                   // sob medida ("DOB U 150x60x3") e compostos ("2CC ...")
        }

        /// <summary>Comparação tolerante: ignora espaços, ponto/vírgula e ",0" no fim dos números.</summary>
        static string Loose(string s) => System.Text.RegularExpressions.Regex.Replace(Normalize(s), @",0+(?=X|$|\b)", "");

        /// <summary>Nome comercial exato do catálogo para um nome digitado (ou null se não for perfil comercial).</summary>
        public static string CommercialName(string name) => Find(name)?.Name;


        public static ProfileFamily FamilyOf(Profile p) => Families.FirstOrDefault(f => f.Profiles.Contains(p));

        public static Material FindMaterial(string name) =>
            Materials.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

        static string Normalize(string s) => s.Replace(" ", "").Replace('.', ',').ToUpperInvariant();

        static ProfileFamily LoadFamily(string file)
        {
            var fam = new ProfileFamily { FilePath = file, Name = Path.GetFileNameWithoutExtension(file) };
            string[] header = null;
            int lineNo = 0;
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                lineNo++;
                string line = raw.Trim().TrimStart('﻿');
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    string meta = line.TrimStart('#').Trim();
                    int eq = meta.IndexOf('=');
                    if (eq > 0)
                    {
                        string k = meta.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = meta.Substring(eq + 1).Trim();
                        if (k == "familia") fam.Name = v;
                        else if (k == "forma") fam.Shape = (ShapeKind)Enum.Parse(typeof(ShapeKind), v, true);
                        else if (k == "nota") fam.Note = v;
                    }
                    continue;
                }
                var cols = line.Split(';');
                if (header == null) { header = cols.Select(c => c.Trim().ToLowerInvariant()).ToArray(); continue; }

                var p = new Profile { Family = fam.Name, Shape = fam.Shape, Name = cols[0].Trim() };
                for (int i = 1; i < cols.Length && i < header.Length; i++)
                {
                    if (!TryNum(cols[i], out double v)) continue;
                    switch (header[i])
                    {
                        case "d": p.D = v; break;
                        case "bf": case "b": p.Bf = v; break;
                        case "tw": p.Tw = v; break;
                        case "tf": p.Tf = v; break;
                        case "t": p.T = v; break;
                        case "c": p.C = v; break;
                        case "kgm": p.KgM = v; break;
                    }
                }
                // Normalizações por forma
                if (p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE || p.Shape == ShapeKind.L || p.Shape == ShapeKind.TR
                    || p.Shape == ShapeKind.Z || p.Shape == ShapeKind.ZE || p.Shape == ShapeKind.CA)
                { if (p.Tw <= 0) p.Tw = p.T; if (p.Tf <= 0) p.Tf = p.T; }
                if (p.Shape == ShapeKind.TC || p.Shape == ShapeKind.BR) p.Bf = p.D;

                string err = Validate(p);
                if (err != null) { LoadWarnings.Add($"{Path.GetFileName(file)} linha {lineNo}: {p.Name} ignorado ({err})"); continue; }

                if (p.KgM <= 0) { p.KgM = Math.Round(p.Area * SteelDensityKgPerMm3 * 1000.0, 2); p.KgMCalculated = true; }
                fam.Profiles.Add(p);
            }
            return fam;
        }

        internal static string Validate(Profile p)
        {
            if (string.IsNullOrEmpty(p.Name)) return "sem nome";
            if (p.D <= 0) return "d inválido";
            switch (p.Shape)
            {
                case ShapeKind.I:
                case ShapeKind.U:
                    if (p.Bf <= 0 || p.Tw <= 0 || p.Tf <= 0) return "bf/tw/tf inválidos";
                    if (2 * p.Tf >= p.D) return "mesas maiores que a altura";
                    break;
                case ShapeKind.T:
                    if (p.Bf <= 0 || p.Tw <= 0 || p.Tf <= 0) return "bf/tw/tf inválidos";
                    if (p.Tf >= p.D || p.Tw >= p.Bf) return "espessura grande demais";
                    break;
                case ShapeKind.ZE:
                case ShapeKind.CA:
                    if (p.C <= p.T) return "aba c menor que t";
                    goto case ShapeKind.UD;
                case ShapeKind.Z:
                    goto case ShapeKind.UD;
                case ShapeKind.COMP:
                    if (p.Custom == null || p.Custom.Count == 0) return "composto sem contorno";
                    break;
                case ShapeKind.UE:
                    if (p.C <= p.T) return "enrijecedor c menor que t";
                    goto case ShapeKind.UD;
                case ShapeKind.UD:
                case ShapeKind.L:
                case ShapeKind.TR:
                    if (p.Bf <= 0 || p.T <= 0) return "bf/t inválidos";
                    if (2 * p.T >= Math.Min(p.D, p.Bf)) return "espessura grande demais";
                    break;
                case ShapeKind.TC:
                    if (p.T <= 0 || 2 * p.T >= p.D) return "t inválido";
                    break;
                case ShapeKind.FB:
                    if (p.Bf <= 0) return "largura inválida";
                    break;
            }
            return null;
        }

        static void LoadMaterials(string file)
        {
            bool header = true;
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                string line = raw.Trim().TrimStart('﻿');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (header) { header = false; continue; }
                var c = line.Split(';');
                if (c.Length < 3) continue;
                TryNum(c[1], out double fy); TryNum(c[2], out double fu);
                Materials.Add(new Material { Name = c[0].Trim(), Fy = fy, Fu = fu, Use = c.Length > 3 ? c[3].Trim() : "" });
            }
        }

        public static bool TryNum(string s, out double v)
        {
            s = (s ?? "").Trim().Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
    }
}
