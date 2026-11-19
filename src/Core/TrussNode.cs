using System;

namespace HnMetal.Core
{
    /// <summary>
    /// Nó soldado direto de treliça (padrão HN): o montante vai inteiro até a alma do banzo e a diagonal é
    /// deslocada ao longo do banzo para não tocar no montante. O deslocamento é a excentricidade do nó.
    /// </summary>
    public static class TrussNode
    {
        /// <summary>
        /// Distância, ao longo do banzo, entre o eixo do montante e o ponto de trabalho da diagonal.
        /// montHalf: meia largura do montante no plano (ou a largura inteira, se o eixo de referência é a face de fora
        /// do fechamento); diagHalf: meia largura da diagonal; theta: ângulo diagonal × banzo; webInner: distância do
        /// eixo do banzo até onde a ponta da diagonal para (face interna da alma menos a folga); folgaNo: folga livre.
        /// </summary>
        public static double Shift(double montHalf, double diagHalf, double theta, double webInner, double folgaNo)
        {
            double sin = Math.Max(0.2, Math.Abs(Math.Sin(theta))), cos = Math.Abs(Math.Cos(theta));
            // a ponta (corte reto) avança s além do nó até o canto encostar na alma; o canto do lado do montante fica
            // s·cos + meia largura·sen à frente do ponto de trabalho, medido ao longo do banzo
            double s = (webInner - diagHalf * cos) / sin;        // pode ser negativo: diagonal deitada para antes do eixo
            return montHalf + folgaNo + s * cos + diagHalf * sin;
        }

        /// <summary>Folga padrão entre diagonal e montante no nó (mm).</summary>
        public const double FolgaPadrao = 12;
    }
}
