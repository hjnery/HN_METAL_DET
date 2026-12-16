using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>Escolhas atuais do usuário (perfil, material...). Guardadas em %APPDATA%\HN_METAL.</summary>
    public static class Settings
    {
        public static string ColumnProfile = "W200x35,9";
        public static string BeamProfile = "W250x25,3";
        public static string BarProfile = "L 2\" x 3/16\"";
        public static string Material = "ASTM A572 Gr.50";
        public static double ColumnRotation = 0;
        public static double BeamRotation = 0;
        public static Justify BeamJustify = Justify.Topo;
        public static bool ShowStartupTips = true;
        public static int TipIndex = 0;
        public static string ActiveLibraries = "";   // chaves separadas por | ("" = todas)
        public static string LastAnchor = "3/4\"";
        public static string LastBolt = "A325 3/4\"";
        public static string LastXBrace = "";
        /// <summary>Pranchas com vistas 2D próprias (projeção com preenchimento e hachura) em vez de janelas no 3D.</summary>
        public static bool Views2D = true;
        /// <summary>Mostrar arestas ocultas (tracejadas) nas vistas 2D.</summary>
        public static bool HiddenLines2D = true;
        /// <summary>Peças longas de seção constante saem com vista interrompida nos desenhos de peça.</summary>
        public static bool BreakLongViews = true;

        static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HN_METAL", "preferencias.txt");

        public static string ProfileFor(MemberKind k) =>
            k == MemberKind.Pilar ? ColumnProfile : k == MemberKind.Viga ? BeamProfile : BarProfile;

        public static void SetProfileFor(MemberKind k, string name)
        {
            if (k == MemberKind.Pilar) ColumnProfile = name;
            else if (k == MemberKind.Viga) BeamProfile = name;
            else BarProfile = name;
            Save();
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                var d = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                string g(string k, string def) => d.TryGetValue(k, out var v) && v != "" ? v : def;
                ColumnProfile = g("perfil_pilar", ColumnProfile);
                BeamProfile = g("perfil_viga", BeamProfile);
                BarProfile = g("perfil_barra", BarProfile);
                Material = g("material", Material);
                Catalog.TryNum(g("giro_pilar", "0"), out ColumnRotation);
                Catalog.TryNum(g("giro_viga", "0"), out BeamRotation);
                if (Enum.TryParse(g("alinhamento_viga", "Topo"), out Justify j)) BeamJustify = j;
                ShowStartupTips = g("dicas_inicio", "1") == "1";
                int.TryParse(g("dica", "0"), out TipIndex);
                ActiveLibraries = g("bibliotecas", "");
                LastAnchor = g("chumbador", LastAnchor);
                LastBolt = g("parafuso", LastBolt);
                LastXBrace = g("contravento_x", LastXBrace);
            }
            catch { /* preferências são só conveniência */ }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var inv = CultureInfo.InvariantCulture;
                File.WriteAllLines(FilePath, new[]
                {
                    "perfil_pilar=" + ColumnProfile,
                    "perfil_viga=" + BeamProfile,
                    "perfil_barra=" + BarProfile,
                    "material=" + Material,
                    "giro_pilar=" + ColumnRotation.ToString(inv),
                    "giro_viga=" + BeamRotation.ToString(inv),
                    "alinhamento_viga=" + BeamJustify,
                    "dicas_inicio=" + (ShowStartupTips ? "1" : "0"),
                    "dica=" + TipIndex,
                    "bibliotecas=" + ActiveLibraries,
                    "chumbador=" + LastAnchor,
                    "parafuso=" + LastBolt,
                    "contravento_x=" + LastXBrace
                }, Encoding.UTF8);
            }
            catch { }
        }
    }
}
