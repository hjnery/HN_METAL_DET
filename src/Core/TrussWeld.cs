using System;

namespace HnMetal.Core
{
    /// <summary>
    /// Solda de uma barra de alma (cantoneira) na aba do banzo, no nó soldado direto: filete em todo o contorno do
    /// contato. Perna = mínima da NBR 8800 (Tabela 10) pela menor espessura da junta, limitada à espessura da borda.
    /// NÃO é dimensionamento: o programa indica a solda mínima construtiva; o esforço da barra é verificado no cálculo.
    /// </summary>
    public class TrussWeld
    {
        public double Leg;          // perna do filete (mm)
        public double Along;        // comprimento de cada cordão ao longo da barra, sobre a aba do banzo (mm)
        public double Across;       // cordão de topo, na largura da aba da cantoneira (mm)
        public double Total => 2 * Along + Across;
        public string Text => $"FILETE {Leg:0.#} mm EM TODO O CONTORNO DO CONTATO (2 x {Along:0} + {Across:0} mm POR CANTONEIRA)";

        /// <summary>
        /// chord/web: perfis; theta: ângulo barra × banzo; folga: folga da ponta da barra até a alma do banzo.
        /// </summary>
        public static TrussWeld For(Profile chord, Profile web, double theta, double folga)
        {
            double tc = chord == null ? 3 : chord.Shape == ShapeKind.U ? chord.Tf : chord.T;
            double tw = web == null ? 4.75 : web.T > 0 ? web.T : web.Tw;
            if (tc <= 0) tc = chord?.T ?? 3;
            double leg = Nbr8800.MinFillet(Math.Min(tc, tw));
            // limite pela borda da cantoneira: até 6,35 mm a perna pode ser igual à espessura; acima, espessura - 1,5 mm
            double maxLeg = tw < 6.35 ? tw : tw - 1.5;
            leg = Math.Min(leg, Math.Max(3, Math.Floor(maxLeg)));
            double depth = chord == null ? 50 : (chord.Shape == ShapeKind.U || chord.Shape == ShapeKind.UD || chord.Shape == ShapeKind.UE) ? chord.Bf : chord.D;
            double tWebChord = chord == null ? 3 : chord.Shape == ShapeKind.U ? chord.Tw : chord.T;
            double sin = Math.Max(0.2, Math.Abs(Math.Sin(theta)));
            double along = Math.Max(0, (depth - tWebChord - folga) / sin);
            double across = web == null ? 50 : Math.Max(web.Bf, web.D);
            return new TrussWeld { Leg = leg, Along = Math.Round(along), Across = Math.Round(across) };
        }
    }
}
