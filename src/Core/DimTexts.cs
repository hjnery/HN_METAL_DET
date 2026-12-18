using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Lugar do texto das cotas pequenas (2.20.1). Quando o número não cabe entre as linhas de chamada, o CAD joga o
    /// texto para o lado e ele cai em cima do texto da cota vizinha. Aqui o texto fica centrado no trecho e alterna:
    /// acima da linha, abaixo, segunda fila acima, segunda fila abaixo: o primeiro lugar livre. Cota que cabe não muda.
    /// Medidas em mm de papel.
    /// </summary>
    public class DimTexts
    {
        readonly List<double[]> occ = new List<double[]>();     // x0, y0, x1, y1
        public int Movidas, SemLugar;

        bool Hit(double[] r) => occ.Any(o => r[0] < o[2] - 0.01 && r[2] > o[0] + 0.01 && r[1] < o[3] - 0.01 && r[3] > o[1] + 0.01);

        /// <summary>Devolve o centro do texto quando ele precisa sair do lugar padrão; null quando a cota fica como o CAD põe.</summary>
        public double[] Place(double x1, double y1, double x2, double y2, double line, bool vert, string text, double scale, double h)
        {
            double len = Math.Abs(vert ? y2 - y1 : x2 - x1), mid = vert ? (y1 + y2) / 2 : (x1 + x2) / 2;
            if (string.IsNullOrEmpty(text)) text = Math.Round(len * scale).ToString("0", CultureInfo.InvariantCulture);
            double w = DrawStd.TextW(text, h), gap = DrawStd.DimTxtGap;
            // afastamento do centro do texto até a linha de cota, por fila (positivo = lado padrão: acima / à esquerda)
            double[] filas = { gap + h / 2, -(gap + h / 2), gap + h + 1 + h / 2, -(gap + h + 1 + h / 2) };
            double[] Box(double off)
            {
                double c = vert ? line - off : line + off;
                return vert ? new[] { c - h / 2, mid - w / 2, c + h / 2, mid + w / 2 } : new[] { mid - w / 2, c - h / 2, mid + w / 2, c + h / 2 };
            }
            // a cota que cabe fica como o CAD põe, a não ser que uma cota pequena da cadeia de dentro já tenha descido para esse
            // lugar (visto no ZWCAD em 18/12/2026: o "70" de 31/70/31 caía em cima do "132" da cota total): aí ela também procura lugar
            if (w + 1 <= len && !Hit(Box(filas[0]))) { occ.Add(Box(filas[0])); return null; }
            double escolhida = filas[0]; bool achou = false;
            foreach (double f in filas)
                if (!Hit(Box(f))) { escolhida = f; achou = true; break; }
            if (!achou) SemLugar++;
            var b = Box(escolhida); occ.Add(b);
            Movidas++;
            return new[] { (b[0] + b[2]) / 2, (b[1] + b[3]) / 2 };
        }
    }
}
