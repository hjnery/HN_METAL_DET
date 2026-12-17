using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Corte de ponta da 2.15 (corte por plano, meia-esquadria, boca de lobo), nas coordenadas da peça:
    /// x = largura da seção, y = altura, z = ao longo, a partir da ponta 1, sobre a linha de inserção.
    /// Plano "P": cruza a linha da peça em Z e a normal (Nx, Ny, Nz) aponta para o lado que fica.
    /// Boca de lobo "S": cilindro do tubo de apoio (ponto P, direção A, raio R já com a folga).
    /// Ext = quanto a ponta foi levada além da posição original para o ponto mais comprido caber (negativo = encurtou).
    /// </summary>
    public class EndCut
    {
        public char Kind = 'P';
        public int End = 1;
        public double Z, Nx, Ny, Nz;
        public double Px, Py, Pz, Ax, Ay, Az, R;
        public double Ext;
    }

    public static class EndCuts
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => Math.Round(v, 4).ToString("0.####", Inv);
        static double D(string s) => double.Parse(s, NumberStyles.Float, Inv);

        public static List<EndCut> Parse(string s)
        {
            var r = new List<EndCut>();
            foreach (var it in (s ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var f = it.Split(':');
                try
                {
                    if (f[0] == "P" && f.Length >= 7) r.Add(new EndCut { Kind = 'P', End = int.Parse(f[1], Inv), Z = D(f[2]), Nx = D(f[3]), Ny = D(f[4]), Nz = D(f[5]), Ext = D(f[6]) });
                    else if (f[0] == "S" && f.Length >= 10) r.Add(new EndCut { Kind = 'S', End = int.Parse(f[1], Inv), Px = D(f[2]), Py = D(f[3]), Pz = D(f[4]), Ax = D(f[5]), Ay = D(f[6]), Az = D(f[7]), R = D(f[8]), Ext = D(f[9]) });
                }
                catch (FormatException) { }
            }
            return r;
        }

        public static string Serialize(IEnumerable<EndCut> cs) => string.Join("|", (cs ?? new EndCut[0]).OrderBy(c => c.End).Select(c => c.Kind == 'S'
            ? $"S:{c.End}:{F(c.Px)}:{F(c.Py)}:{F(c.Pz)}:{F(c.Ax)}:{F(c.Ay)}:{F(c.Az)}:{F(c.R)}:{F(c.Ext)}"
            : $"P:{c.End}:{F(c.Z)}:{F(c.Nx)}:{F(c.Ny)}:{F(c.Nz)}:{F(c.Ext)}"));

        /// <summary>Chave de fabricação: a mesma forma de corte (arredondada) na mesma ponta; a extensão não entra (já está no comprimento).</summary>
        public static string Key(string s) => string.Join("|", Parse(s).OrderBy(c => c.End).Select(c => c.Kind == 'S'
            ? $"S{c.End}:{c.Px:0}:{c.Py:0}:{c.Pz:0}:{c.Ax:0.000}:{c.Ay:0.000}:{c.Az:0.000}:{c.R:0.0}"
            : $"P{c.End}:{c.Z:0}:{c.Nx:0.000}:{c.Ny:0.000}:{c.Nz:0.000}").Select(x => x.Replace("-0.000", "0.000").Replace(',', '.')));

        /// <summary>Peça virada ponta com ponta (giro de 180° em torno da altura): x troca de sinal e z passa a contar da outra ponta.</summary>
        public static string Reverse(string s, double length) => Serialize(Parse(s).Select(c => new EndCut
        {
            Kind = c.Kind, End = 3 - c.End, Ext = c.Ext, Z = length - c.Z, Nx = -c.Nx, Ny = c.Ny, Nz = -c.Nz,
            Px = -c.Px, Py = c.Py, Pz = length - c.Pz, Ax = -c.Ax, Ay = c.Ay, Az = -c.Az, R = c.R
        }));

        /// <summary>Peça espelhada (pontas trocadas, mesma largura e altura): só z passa a contar da outra ponta.</summary>
        public static string Mirror(string s, double length) => Serialize(Parse(s).Select(c => new EndCut
        {
            Kind = c.Kind, End = 3 - c.End, Ext = c.Ext, Z = length - c.Z, Nx = c.Nx, Ny = c.Ny, Nz = -c.Nz,
            Px = c.Px, Py = c.Py, Pz = length - c.Pz, Ax = c.Ax, Ay = c.Ay, Az = -c.Az, R = c.R
        }));

        /// <summary>A ponta 1 andou: tudo o que é medido dela anda junto.</summary>
        public static List<EndCut> Shift(IEnumerable<EndCut> cs, double dz) { var l = cs.ToList(); foreach (var c in l) { c.Z += dz; c.Pz += dz; } return l; }

        /// <summary>Texto para o usuário (vírgula decimal).</summary>
        public static string Describe(EndCut c, CultureInfo br)
        {
            if (c.Kind == 'S') return $"boca de lobo na ponta {c.End} (raio {c.R.ToString("0.#", br)} mm)";
            double ang = Math.Acos(Math.Min(1, Math.Abs(c.Nz))) * 180 / Math.PI;
            return $"corte a {ang.ToString("0.#", br)}° do esquadro na ponta {c.End}";
        }

        /// <summary>Aviso do NC1: os cortes inclinados e a boca de lobo não entram no arquivo (decisão do dono, 17/12/2026).</summary>
        public static string Nc1Note(string s)
        {
            var cs = Parse(s);
            if (cs.Count == 0) return "";
            return "** ATENCAO: ponta(s) " + string.Join(" e ", cs.Select(c => c.End).Distinct().OrderBy(x => x)) + " com corte inclinado ou boca de lobo - NAO esta neste arquivo, ver desenho da peca. Comprimento = o maior.\r\n";
        }
    }
}
