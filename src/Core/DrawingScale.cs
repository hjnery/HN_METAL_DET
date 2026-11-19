using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Tipo de desenho: define a escala padrão e a faixa permitida (apresentação).</summary>
    public enum DrawingKind { Eixos, Locacao, Planta, Elevacao, Peca, CortePeca, Ligacao, Chapa, Ampliado, Perspectiva }

    /// <summary>
    /// Escalas dos desenhos. Série da NBR 8196 (1:1, 1:2, 1:5, 1:10 e múltiplos decimais) mais 1:25 e 1:75, usuais em
    /// projeto de estruturas (desligue com escalas_extra=0 em catalogo\plotagem.cfg). A escala é do TIPO de desenho:
    /// cada tipo tem a escala padrão e uma faixa; dentro da faixa o programa sobe se o desenho não couber no papel
    /// disponível e desce se ele ficar pequeno demais. Nunca sai da série.
    /// </summary>
    public static class ScaleStd
    {
        /// <summary>Inclui 1:25 e 1:75 na série.</summary>
        public static bool Extra = true;
        static readonly double[] Nbr = { 1, 2, 5, 10, 20, 50, 100, 200, 500 };
        static readonly double[] NbrExtra = { 1, 2, 5, 10, 20, 25, 50, 75, 100, 200, 500 };
        public static double[] Series => Extra ? NbrExtra : Nbr;

        /// <summary>Escala padrão, mínima (maior desenho) e máxima (menor desenho) do tipo — denominadores.</summary>
        public static void Range(DrawingKind k, out double def, out double min, out double max)
        {
            switch (k)
            {
                case DrawingKind.Eixos: def = 100; min = 50; max = 200; break;
                case DrawingKind.Locacao: def = 50; min = 50; max = 200; break;
                case DrawingKind.Planta: def = 50; min = 50; max = 200; break;
                case DrawingKind.Elevacao: def = 50; min = 25; max = 100; break;
                case DrawingKind.Peca: def = 20; min = 10; max = 50; break;
                case DrawingKind.CortePeca: def = 10; min = 5; max = 20; break;
                case DrawingKind.Ligacao: def = 10; min = 5; max = 20; break;
                case DrawingKind.Chapa: def = 5; min = 2; max = 10; break;
                case DrawingKind.Ampliado: def = 2; min = 1; max = 5; break;
                default: def = 100; min = 50; max = 200; break;
            }
        }

        public static string Name(DrawingKind k) =>
            k == DrawingKind.Eixos ? "Eixos" : k == DrawingKind.Locacao ? "Locação" : k == DrawingKind.Planta ? "Planta" : k == DrawingKind.Elevacao ? "Elevação"
            : k == DrawingKind.Peca ? "Peça" : k == DrawingKind.CortePeca ? "Corte de peça" : k == DrawingKind.Ligacao ? "Ligação" : k == DrawingKind.Chapa ? "Chapa"
            : k == DrawingKind.Ampliado ? "Detalhe ampliado" : "Perspectiva";

        /// <summary>
        /// Escala do desenho: a padrão do tipo; sobe (até a máxima) enquanto o desenho passar de maxW × maxH mm de papel;
        /// desce (até a mínima) se o maior lado ficar com menos de <paramref name="small"/> mm e a escala maior ainda couber.
        /// </summary>
        public static double Pick(DrawingKind k, double modelW, double modelH, double maxW = 760, double maxH = 520, double small = 70)
        {
            Range(k, out double def, out double min, out double max);
            var s = Series.Where(x => x >= min - 1e-9 && x <= max + 1e-9).ToList();
            if (s.Count == 0) return def;
            int i = s.IndexOf(def); if (i < 0) i = s.FindIndex(x => x >= def); if (i < 0) i = s.Count - 1;
            bool Fits(double sc) => modelW / sc <= maxW && modelH / sc <= maxH;
            while (i + 1 < s.Count && !Fits(s[i])) i++;
            while (i > 0 && Math.Max(modelW, modelH) / s[i] < small && Fits(s[i - 1])) i--;
            return s[i];
        }

        /// <summary>Menor escala da série (a partir de minScale) em que o desenho cabe na área — usada ao arrumar a folha.</summary>
        public static double Fit(double modelW, double modelH, double areaW, double areaH, double minScale)
        {
            foreach (var s in Series)
                if (s >= minScale && modelW / s <= areaW && modelH / s + 12 <= areaH) return s;
            return Series.Last();
        }
    }
}
