using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum CheckLevel { Ok, Atencao, Erro }

    /// <summary>Resultado de uma verificação de detalhamento, com a referência da norma.</summary>
    public class CheckItem
    {
        public CheckLevel Level;
        public string Text;
        public string Ref;
        /// <summary>Sem corrigir isto nada pode ser criado: a janela não oferece "aplicar mesmo assim".</summary>
        public bool Block;
        public CheckItem(CheckLevel l, string t, string r = "") { Level = l; Text = t; Ref = r; }
        public override string ToString() => (Level == CheckLevel.Ok ? "✓ " : Level == CheckLevel.Atencao ? "! " : "✗ ") + Text + (Ref != "" ? "  [" + Ref + "]" : "");
    }

    /// <summary>
    /// Regras de detalhamento da ABNT NBR 8800:2024 usadas pelo plugin.
    /// O plugin confere geometria; o dimensionamento (esforços) é feito no programa de cálculo.
    /// </summary>
    public static class Nbr8800
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Furo-padrão (Tabela 12): d + 1,5 mm.</summary>
        public static double StandardHole(double d) => d + 1.5;

        // Tabela 14 — distância mínima do centro do furo-padrão à borda (mm)
        // d (mm) ; borda cortada com serra ou tesoura ; borda laminada ou cortada a maçarico
        static readonly double[,] Table14 =
        {
            { 12.7, 22, 19 }, { 15.875, 29, 22 }, { 16, 29, 22 }, { 19.05, 32, 26 }, { 20, 35, 27 },
            { 22, 38, 29 }, { 22.225, 38, 29 }, { 24, 42, 31 }, { 25.4, 44, 32 }, { 27, 48, 34 },
            { 28.575, 51, 38 }, { 30, 52, 38 }, { 31.75, 57, 42 }, { 36, 64, 46 }
        };

        /// <summary>Distância mínima furo–borda (Tabela 14). sheared = borda cortada com serra/tesoura (mais exigente).</summary>
        public static double MinEdge(double d, bool sheared = true)
        {
            for (int i = 0; i < Table14.GetLength(0); i++)
                if (d <= Table14[i, 0] + 0.05) return sheared ? Table14[i, 1] : Table14[i, 2];
            return (sheared ? 1.75 : 1.25) * d;
        }

        /// <summary>Distância máxima furo–borda (6.3.11): 12 t e 150 mm.</summary>
        public static double MaxEdge(double tPlate) => Math.Min(12 * tPlate, 150);

        /// <summary>Espaçamento mínimo entre furos (6.3.9): 3 d recomendado, 2,7 d absoluto.</summary>
        public static double MinSpacing(double d) => 3 * d;
        public static double MinSpacingAbs(double d) => 2.7 * d;

        /// <summary>Espaçamento máximo (6.3.10, elementos pintados): 24 t e 300 mm.</summary>
        public static double MaxSpacing(double tPlate) => Math.Min(24 * tPlate, 300);

        /// <summary>Perna mínima do filete (Tabela 10), pela menor espessura do metal-base na junta.</summary>
        public static double MinFillet(double tMin) => tMin <= 6.35 ? 3 : tMin <= 12.5 ? 5 : tMin <= 19 ? 6 : 8;

        public const double MaxSlendernessCompression = 200;   // 5.3.4
        public const double MaxSlendernessTension = 300;       // 5.2.8

        // ------------------------------------------------ verificações prontas

        public static string Mm(double v) => v.ToString("0.#", Br) + " mm";

        public static void CheckEdge(List<CheckItem> r, string what, double edge, double d, double tPlate)
        {
            double min = MinEdge(d), max = MaxEdge(tPlate);
            if (edge + 0.01 < min)
                r.Add(new CheckItem(CheckLevel.Erro, $"{what}: borda {Mm(edge)} < mínimo {Mm(min)}", "NBR 8800 Tab. 14"));
            else if (edge > max + 0.01)
                r.Add(new CheckItem(CheckLevel.Atencao, $"{what}: borda {Mm(edge)} > máximo {Mm(max)} (12 t / 150 mm)", "NBR 8800 6.3.11"));
            else
                r.Add(new CheckItem(CheckLevel.Ok, $"{what}: borda {Mm(edge)} (mín. {Mm(min)})", "Tab. 14"));
        }

        public static void CheckSpacing(List<CheckItem> r, string what, double s, double d, double tPlate, bool checkMax = true)
        {
            if (s <= 0) return;
            double min = MinSpacing(d), abs = MinSpacingAbs(d), max = MaxSpacing(tPlate);
            if (s + 0.01 < abs)
                r.Add(new CheckItem(CheckLevel.Erro, $"{what}: espaçamento {Mm(s)} < 2,7 d = {Mm(abs)}", "NBR 8800 6.3.9"));
            else if (s + 0.01 < min)
                r.Add(new CheckItem(CheckLevel.Atencao, $"{what}: espaçamento {Mm(s)} < 3 d = {Mm(min)} recomendado", "NBR 8800 6.3.9"));
            else if (checkMax && s > max + 0.01)
                r.Add(new CheckItem(CheckLevel.Atencao, $"{what}: espaçamento {Mm(s)} > máximo {Mm(max)}", "NBR 8800 6.3.10"));
            else
                r.Add(new CheckItem(CheckLevel.Ok, $"{what}: espaçamento {Mm(s)} (mín. 3 d = {Mm(min)})", "6.3.9"));
        }

        /// <summary>Esbeltez de barra (K = 1, comprimento total — verificação indicativa).</summary>
        public static CheckItem Slenderness(MemberData m, Profile p)
        {
            if (p == null || m.Length <= 0) return null;
            var sp = SectionGeometry.Props(p);
            if (sp.rmin <= 0) return null;
            double lr = m.Length / sp.rmin;
            bool roundBar = p.Shape == ShapeKind.BR;
            if (m.Kind == MemberKind.Pilar && lr > MaxSlendernessCompression)
                return new CheckItem(CheckLevel.Atencao, $"{m.KindLabel} {p.Name}: L/r = {lr:0} > 200 (sem travamentos intermediários)", "NBR 8800 5.3.4");
            if (m.Kind == MemberKind.Barra && !roundBar && lr > MaxSlendernessTension)
                return new CheckItem(CheckLevel.Erro, $"Barra {p.Name}: L/r = {lr:0} > 300", "NBR 8800 5.2.8");
            if (m.Kind == MemberKind.Barra && !roundBar && lr > MaxSlendernessCompression)
                return new CheckItem(CheckLevel.Atencao, $"Barra {p.Name}: L/r = {lr:0} > 200 — só pode trabalhar à tração", "NBR 8800 5.3.4");
            return null;
        }
    }
}
