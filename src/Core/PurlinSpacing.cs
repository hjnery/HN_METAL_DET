using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Espaçamentos das terças ao longo da água, escritos como lista: "280; 2*; 100".
    /// Cada item é um espaço em mm, contado a partir da ponta de referência (beiral):
    ///   300      um espaço de 300;
    ///   6*1500   seis espaços de 1500;
    ///   2*       duas partes iguais do que sobrar da água (só um item assim por lista).
    /// Com um item "n*", a lista fecha a água: sai uma terça no fim de cada espaço, menos do último (que é a
    /// distância da última terça à outra ponta; 0 = terça na ponta). Sem "n*", sai uma terça no fim de cada espaço.
    /// </summary>
    public static class PurlinSpacing
    {
        public class Result
        {
            public List<double> Pos = new List<double>();
            public string Error;
            public double Water;
            public bool Ok => Error == null && Pos.Count > 0;

            /// <summary>Resumo para a janela: quantas linhas, a primeira, os espaços e a última.</summary>
            public string Summary()
            {
                if (!Ok) return Error ?? "Nenhuma terça.";
                var s = $"{Pos.Count} linha(s) de terças · água {F(Water)} mm · 1ª a {F(Pos[0])} do beiral";
                if (Pos.Count > 1)
                {
                    var gaps = new List<double>();
                    for (int i = 1; i < Pos.Count; i++) gaps.Add(Math.Round(Pos[i] - Pos[i - 1], 1));
                    var grp = new List<string>(); int k = 0;
                    while (k < gaps.Count)
                    {
                        int j = k; while (j + 1 < gaps.Count && Math.Abs(gaps[j + 1] - gaps[k]) < 0.11) j++;
                        grp.Add(j > k ? $"{j - k + 1}×{F(gaps[k])}" : F(gaps[k])); k = j + 1;
                    }
                    s += " · entre terças: " + string.Join(" + ", grp);
                }
                double rest = Water - Pos[Pos.Count - 1];
                s += rest >= -0.05 ? $" · última a {F(Math.Max(0, rest))} da ponta de cima" : $" · última {F(-rest)} além da ponta de cima";
                return s;
            }
        }

        static string F(double v) => Math.Round(v, 1).ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"));

        public static Result Parse(string expr, double water)
        {
            var r = new Result { Water = water };
            if (water <= 0) { r.Error = "Água sem comprimento: selecione os apoios."; return r; }
            // separadores: ponto e vírgula ou espaço; a vírgula separa itens só quando vem seguida de espaço ("280, 2*, 100")
            var txt = (expr ?? "").Replace(", ", ";").Replace(" ", ";");
            var toks = txt.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (toks.Length == 0) { r.Error = "Escreva os espaços. Ex.: 300; 6*1500; 800 ou 280; 2*; 100."; return r; }
            var items = new List<double>(); int starAt = -1, starN = 0;
            foreach (var raw in toks)
            {
                string t = raw.Trim().ToLowerInvariant().Replace('x', '*');
                int k = t.IndexOf('*');
                if (k < 0)
                {
                    if (!Num(t, out double v)) { r.Error = $"Não entendi \"{raw}\"."; return r; }
                    items.Add(v);
                }
                else
                {
                    if (!int.TryParse(t.Substring(0, k), out int n) || n < 1 || n > 200) { r.Error = $"Não entendi \"{raw}\": antes do * vai a quantidade."; return r; }
                    string rest = t.Substring(k + 1);
                    if (rest == "")
                    {
                        if (starAt >= 0) { r.Error = "Só um item do tipo \"n*\" (partes iguais do que sobra) por lista."; return r; }
                        starAt = items.Count; starN = n;
                        for (int i = 0; i < n; i++) items.Add(double.NaN);
                    }
                    else
                    {
                        if (!Num(rest, out double v) || v <= 0) { r.Error = $"Não entendi \"{raw}\"."; return r; }
                        for (int i = 0; i < n; i++) items.Add(v);
                    }
                }
            }
            for (int i = 0; i < items.Count; i++)
                if (!double.IsNaN(items[i]) && items[i] < 0 && i != 0) { r.Error = "Espaço negativo só no primeiro item (terça antes do beiral)."; return r; }
            if (starAt >= 0)
            {
                double fix = items.Where(v => !double.IsNaN(v)).Sum(), sobra = water - fix;
                if (sobra <= 1) { r.Error = $"Os espaços fixos somam {F(fix)} mm e a água tem {F(water)} mm: não sobra o que dividir."; return r; }
                for (int i = 0; i < items.Count; i++) if (double.IsNaN(items[i])) items[i] = sobra / starN;
            }
            double acc = 0; int nOut = starAt >= 0 ? items.Count - 1 : items.Count;
            for (int i = 0; i < nOut; i++) { acc += items[i]; r.Pos.Add(Math.Round(acc, 3)); }
            if (r.Pos.Count == 0) r.Error = "A lista não gera nenhuma terça: acrescente um espaço.";
            for (int i = 1; i < r.Pos.Count && r.Error == null; i++)
                if (r.Pos[i] - r.Pos[i - 1] < 1) r.Error = "Duas terças no mesmo lugar: confira os espaços.";
            return r;
        }

        // número em mm: vírgula ou ponto como decimal
        static bool Num(string t, out double v) =>
            double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
