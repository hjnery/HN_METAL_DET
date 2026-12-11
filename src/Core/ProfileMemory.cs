using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Perfis favoritos e usados por último na escolha de perfil. Dois arquivos de texto em %APPDATA%\HN_METAL
    /// (um nome por linha). É só atalho de tela: nada do catálogo nem do cálculo muda.
    /// </summary>
    public static class ProfileMemory
    {
        public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HN_METAL");
        public const int MaxRecent = 12;

        static string Fav => Path.Combine(Folder, "perfis_favoritos.txt");
        static string Rec => Path.Combine(Folder, "perfis_recentes.txt");

        static List<string> Read(string f)
        {
            try { if (File.Exists(f)) return File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
            catch { }
            return new List<string>();
        }

        static void Write(string f, IEnumerable<string> names)
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllLines(f, names); } catch { }
        }

        /// <summary>Favoritos, na ordem em que foram marcados.</summary>
        public static List<string> Favorites() => Read(Fav);
        /// <summary>Usados por último, o mais novo primeiro.</summary>
        public static List<string> Recents() => Read(Rec);

        public static bool IsFavorite(string name) => Favorites().Contains(name ?? "", StringComparer.OrdinalIgnoreCase);

        /// <summary>Marca ou desmarca; devolve o estado novo.</summary>
        public static bool ToggleFavorite(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var l = Favorites();
            int i = l.FindIndex(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) l.RemoveAt(i); else l.Add(name.Trim());
            Write(Fav, l);
            return i < 0;
        }

        public static void Touch(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var l = Recents();
            l.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            l.Insert(0, name.Trim());
            Write(Rec, l.Take(MaxRecent));
        }
    }
}
