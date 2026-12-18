using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Níveis guardados no pilar (2.16): o pilar grava o NOME do nível da base e do topo; o deslocamento é sempre
    /// a diferença entre a cota real da ponta e a cota do nível, então nunca fica em desacordo com o modelo.
    /// Pilar antigo (sem nome gravado) mostra o nível mais próximo.
    /// </summary>
    public static class ColumnLevels
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static Level Nearest(IEnumerable<Level> levels, double z) =>
            (levels ?? new Level[0]).OrderBy(l => Math.Abs(l.Elevation - z)).ThenBy(l => l.Elevation).FirstOrDefault();

        /// <summary>O nível gravado, se ainda existir; senão o mais próximo da cota.</summary>
        public static Level Resolve(IEnumerable<Level> levels, string name, double z)
        {
            var l = string.IsNullOrEmpty(name) ? null : (levels ?? new Level[0]).FirstOrDefault(x => x.Name == name);
            return l ?? Nearest(levels, z);
        }

        /// <summary>Deslocamento com sinal: "+0", "+150", "−100" (sinal de menos tipográfico, como nos desenhos).</summary>
        public static string Offset(double d)
        {
            double r = Math.Round(d, 1);
            return (r < 0 ? "−" : "+") + Math.Abs(r).ToString("0.#", Br);
        }

        /// <summary>"N1 −100": o nível e o deslocamento da cota em relação a ele.</summary>
        public static string Describe(Level l, double z) => l == null ? z.ToString("0.#", Br) : l.Name + " " + Offset(z - l.Elevation);

        /// <summary>Lê um deslocamento digitado ("−100", "-100", "+50", "50", "12,5"). Null = não é número.</summary>
        public static double? ParseOffset(string s)
        {
            s = (s ?? "").Trim().Replace("−", "-").Replace("+", "");
            if (s.Length == 0) return null;
            return double.TryParse(s, NumberStyles.Float, Br, out double v) || double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : (double?)null;
        }

        /// <summary>
        /// Depois de editar os níveis: para cada nível que mudou de cota (mesmo nome), quanto mudou.
        /// Nível novo, apagado ou renomeado não entra.
        /// </summary>
        public static Dictionary<string, double> Changes(IEnumerable<Level> antes, IEnumerable<Level> depois)
        {
            var r = new Dictionary<string, double>();
            foreach (var a in antes ?? new Level[0])
            {
                var d = (depois ?? new Level[0]).FirstOrDefault(x => x.Name == a.Name);
                if (d != null && Math.Abs(d.Elevation - a.Elevation) > 0.01) r[a.Name] = d.Elevation - a.Elevation;
            }
            return r;
        }
    }
}
