using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HnMetal.Core
{
    /// <summary>2.7: contornos das formas novas (T, Z, Z enrijecido, cartola e compostos). Cantos vivos, centrados no retângulo envolvente.</summary>
    public static class SectionExtra
    {
        static Loop Poly(params P2[] pts) => new Loop { Points = pts.ToList() };

        public static List<Loop> Raw(Profile p)
        {
            double h = p.D / 2.0, t = p.T;
            var r = new List<Loop>();
            switch (p.Shape)
            {
                case ShapeKind.T:
                {
                    double x1 = p.Bf / 2.0, tw = p.Tw / 2.0, tf = p.Tf;
                    r.Add(Poly(new P2(-x1, h), new P2(x1, h), new P2(x1, h - tf), new P2(tw, h - tf),
                               new P2(tw, -h), new P2(-tw, -h), new P2(-tw, h - tf), new P2(-x1, h - tf)));
                    break;
                }
                case ShapeKind.Z:
                {
                    double a = p.Bf - t / 2;   // a alma fica no centro; a aba de cima vai para +X e a de baixo para -X
                    r.Add(Poly(new P2(-t / 2, h), new P2(a, h), new P2(a, h - t), new P2(t / 2, h - t),
                               new P2(t / 2, -h), new P2(-a, -h), new P2(-a, -h + t), new P2(-t / 2, -h + t)));
                    break;
                }
                case ShapeKind.ZE:
                {
                    double a = p.Bf - t / 2, c = p.C;
                    r.Add(Poly(new P2(-t / 2, h), new P2(a, h), new P2(a, h - c), new P2(a - t, h - c), new P2(a - t, h - t), new P2(t / 2, h - t),
                               new P2(t / 2, -h), new P2(-a, -h), new P2(-a, -h + c), new P2(-a + t, -h + c), new P2(-a + t, -h + t), new P2(-t / 2, -h + t)));
                    break;
                }
                case ShapeKind.CA:
                {
                    double w = p.Bf / 2.0, c = p.C;   // topo fechado em cima, abas de apoio para fora embaixo
                    r.Add(Poly(new P2(-w, h), new P2(w, h), new P2(w, -h + t), new P2(w + c, -h + t), new P2(w + c, -h), new P2(w - t, -h),
                               new P2(w - t, h - t), new P2(-w + t, h - t), new P2(-w + t, -h), new P2(-w - c, -h), new P2(-w - c, -h + t), new P2(-w, -h + t)));
                    break;
                }
                case ShapeKind.COMP:
                    if (p.Custom != null)
                        foreach (var l in p.Custom)
                            r.Add(new Loop { Points = l.Points.ToList(), IsCircle = l.IsCircle, Center = l.Center, Radius = l.Radius, Hole = l.Hole });
                    break;
            }
            return r;
        }

        /// <summary>Largura real ocupada pela seção (a cartola e o Z passam da medida bf).</summary>
        public static double Width(Profile p)
        {
            switch (p.Shape)
            {
                case ShapeKind.Z: case ShapeKind.ZE: return 2 * p.Bf - p.T;
                case ShapeKind.CA: return p.Bf + 2 * p.C;
                default: return p.Bf;
            }
        }

        /// <summary>
        /// Largura da tira antes de dobrar (mm), pela linha média com cantos vivos: não desconta o raio de dobra.
        /// Zero para perfis que não são de chapa dobrada.
        /// </summary>
        public static double Developed(Profile p)
        {
            if (p == null) return 0;
            double t = p.T;
            switch (p.Shape)
            {
                case ShapeKind.L: return (p.D - t / 2) + (p.Bf - t / 2);
                case ShapeKind.UD: case ShapeKind.Z: return (p.D - t) + 2 * (p.Bf - t / 2);
                case ShapeKind.UE: case ShapeKind.ZE: return (p.D - t) + 2 * (p.Bf - t) + 2 * (p.C - t / 2);
                case ShapeKind.CA: return (p.Bf - t) + 2 * (p.D - t) + 2 * (p.C + t / 2);
                default: return 0;
            }
        }

        public static bool IsFolded(Profile p)
        {
            if (p == null) return false;
            if (p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE || p.Shape == ShapeKind.Z || p.Shape == ShapeKind.ZE || p.Shape == ShapeKind.CA) return true;
            return p.Shape == ShapeKind.L && (p.Family ?? "").IndexOf("dobrad", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// 2.7: perfis que não estão no catálogo mas saem do próprio nome.
    /// Sob medida, de chapa dobrada: "DOB L 100x50x3", "DOB U 150x60x3", "DOB UE 200x75x25x3", "DOB Z 200x75x3",
    /// "DOB ZE 200x75x20x3", "DOB CA 100x80x25x2" (medidas em mm: altura x aba [x enrijecedor] x espessura).
    /// Compostos de dois perfis iguais: "2CC &lt;perfil&gt; #10" (costas com costas, afastados 10 mm) e "2CX &lt;perfil&gt;" (caixão).
    /// </summary>
    public static class CustomProfiles
    {
        public const string FoldedFamily = "Sob medida (chapa dobrada)";
        public const string CompFamily = "Composto (dois perfis)";
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static readonly Dictionary<string, Profile> Cache = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex RxDob = new Regex(@"^\s*DOB\s+(UE|ZE|CA|L|U|Z)\s+(.+)$", RegexOptions.IgnoreCase);
        static readonly Regex RxComp = new Regex(@"^\s*2(CC|CX)\s+(.+?)(?:\s*#\s*([0-9.,]+))?\s*$", RegexOptions.IgnoreCase);

        public static void Clear() { lock (Cache) Cache.Clear(); }

        public static Profile TryParse(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string key = name.Trim();
            lock (Cache) { if (Cache.TryGetValue(key, out var hit)) return hit; }
            Profile p = null;
            try { p = Folded(key, out _) ?? Composite(key, out _); } catch { p = null; }
            lock (Cache) { Cache[key] = p; }
            return p;
        }

        static string N(double v) => v.ToString("0.##", Br);

        /// <summary>Nome padronizado de um perfil dobrado sob medida.</summary>
        public static string FoldedName(string forma, double d, double bf, double c, double t)
        {
            forma = (forma ?? "").ToUpperInvariant();
            bool lip = forma == "UE" || forma == "ZE" || forma == "CA";
            return "DOB " + forma + " " + N(d) + "x" + N(bf) + (lip ? "x" + N(c) : "") + "x" + N(t);
        }

        /// <summary>Lê "DOB forma medidas". Devolve null se o nome não é desse tipo; <paramref name="erro"/> diz o que está errado nas medidas.</summary>
        public static Profile Folded(string name, out string erro)
        {
            erro = null;
            var m = RxDob.Match(name ?? "");
            if (!m.Success) return null;
            string forma = m.Groups[1].Value.ToUpperInvariant();
            var v = new List<double>();
            foreach (var s in m.Groups[2].Value.Split(new[] { 'x', 'X', '×' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Catalog.TryNum(s, out double x) || x <= 0) { erro = "medida inválida: " + s.Trim(); return null; }
                v.Add(x);
            }
            bool lip = forma == "UE" || forma == "ZE" || forma == "CA";
            if (v.Count != (lip ? 4 : 3)) { erro = lip ? "informe altura x aba x enrijecedor x espessura" : "informe altura x aba x espessura"; return null; }
            var p = new Profile { Family = FoldedFamily, D = v[0], Bf = v[1] };
            if (lip) { p.C = v[2]; p.T = v[3]; } else p.T = v[2];
            p.Tw = p.T; p.Tf = p.T;
            p.Shape = forma == "L" ? ShapeKind.L : forma == "U" ? ShapeKind.UD : forma == "UE" ? ShapeKind.UE : forma == "Z" ? ShapeKind.Z : forma == "ZE" ? ShapeKind.ZE : ShapeKind.CA;
            p.Name = FoldedName(forma, p.D, p.Bf, p.C, p.T);
            erro = Catalog.Validate(p);
            if (erro == null && lip && p.Shape != ShapeKind.CA && 2 * p.C >= p.D) erro = "enrijecedores maiores que a altura";
            if (erro != null) return null;
            p.KgM = Math.Round(p.Area * Catalog.SteelDensityKgPerMm3 * 1000.0, 2); p.KgMCalculated = true;
            return p;
        }

        public static string CompositeName(string tipo, string baseName, double afast) =>
            "2" + (tipo ?? "CC").ToUpperInvariant() + " " + baseName + (afast > 0.01 ? " #" + N(afast) : "");

        /// <summary>Lê "2CC perfil #afastamento" ou "2CX perfil". Null se o nome não é desse tipo ou o perfil base não serve.</summary>
        public static Profile Composite(string name, out string erro)
        {
            erro = null;
            var m = RxComp.Match(name ?? "");
            if (!m.Success) return null;
            string tipo = m.Groups[1].Value.ToUpperInvariant();
            var b = Catalog.Find(m.Groups[2].Value.Trim());
            if (b == null) { erro = "perfil base não encontrado: " + m.Groups[2].Value.Trim(); return null; }
            double g = 0;
            if (m.Groups[3].Success) Catalog.TryNum(m.Groups[3].Value, out g);
            bool aberto = b.Shape == ShapeKind.L || b.Shape == ShapeKind.U || b.Shape == ShapeKind.UD || b.Shape == ShapeKind.UE;
            if (!aberto) { erro = "o composto vale para cantoneira, U e Ue"; return null; }
            if (tipo == "CX") g = 0;
            var baseLoops = SectionGeometry.Loops(b, Justify.Centro);
            var loops = new List<Loop>();
            double w = b.Bf;
            // perfil base: alma (ou aba vertical) em x = -bf/2, aberto para +X
            void Add(bool mirrorX, bool mirrorY, double dx)
            {
                foreach (var l in baseLoops)
                    loops.Add(new Loop { Hole = l.Hole, Points = l.Points.Select(q => new P2((mirrorX ? -q.X : q.X) + dx, mirrorY ? -q.Y : q.Y)).ToList() });
            }
            double total;
            if (tipo == "CC")
            {
                Add(false, false, w / 2 + g / 2);    // alma em x = +g/2, aberto para a direita
                Add(true, false, -(w / 2 + g / 2));  // alma em x = -g/2, aberto para a esquerda
                total = 2 * w + g;
            }
            else if (b.Shape == ShapeKind.L)
            {
                Add(false, false, 0);                // duas cantoneiras formando caixa d × bf
                Add(true, true, 0);
                total = w;
            }
            else
            {
                Add(false, false, -w / 2);           // abas se encontram no centro
                Add(true, false, w / 2);
                total = 2 * w;
            }
            var p = new Profile
            {
                Family = CompFamily, Shape = ShapeKind.COMP, D = b.D, Bf = total, T = b.T, Tw = b.Tw, Tf = b.Tf, C = b.C,
                Custom = loops, BaseProfile = b, KgM = Math.Round(2 * b.KgM, 2), KgMCalculated = b.KgMCalculated,
                Name = CompositeName(tipo, b.Name, g)
            };
            return p;
        }
    }

    /// <summary>Um furo avulso numa peça. Face: A = alma (ou aba vertical), S = mesa superior, I = mesa inferior (ou aba horizontal).</summary>
    public class MemberHole
    {
        public char Face = 'A';
        public double X;    // ao longo da peça, a partir da ponta 1 (mm)
        public double Y;    // A: acima (+) ou abaixo (−) do meio da altura; S e I: para o lado +X (+) ou −X (−) do meio da largura
        public double D;    // diâmetro do furo (mm)
        public double L;    // oblongo: comprimento total do rasgo (mm); 0 = furo redondo
        public bool T;      // oblongo: true = rasgo transversal à peça; false = ao longo da peça
        public bool Oblong => L > D + 0.05;
        /// <summary>Meia medida do furo ao longo da peça e na transversal (o redondo tem as duas iguais).</summary>
        public double HalfAlong => Oblong && !T ? L / 2 : D / 2;
        public double HalfAcross => Oblong && T ? L / 2 : D / 2;
        /// <summary>Texto do tamanho: "18" ou "18 × 40 oblongo ao longo".</summary>
        public string SizeText(CultureInfo c) => Oblong ? $"{D.ToString("0.#", c)} × {L.ToString("0.#", c)} oblongo {(T ? "transversal" : "ao longo")}" : D.ToString("0.#", c);
    }

    /// <summary>Onde cortar o furo, no sistema local da seção (centrada): eixo X ou Y, de A0 a A1; U é a outra coordenada.</summary>
    public struct HoleCut { public bool AlongX; public double A0, A1, U; }

    public static class MemberHoles
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<MemberHole> Parse(string s)
        {
            var r = new List<MemberHole>();
            foreach (var item in (s ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = item.Split(':');
                if ((c.Length != 4 && c.Length != 6) || c[0].Length != 1) continue;
                if (!double.TryParse(c[1], NumberStyles.Float, Inv, out double x) || !double.TryParse(c[2], NumberStyles.Float, Inv, out double y)
                    || !double.TryParse(c[3], NumberStyles.Float, Inv, out double d) || d <= 0) continue;
                var h = new MemberHole { Face = char.ToUpperInvariant(c[0][0]), X = x, Y = y, D = d };
                if (c.Length == 6 && double.TryParse(c[4], NumberStyles.Float, Inv, out double l) && l > d) { h.L = l; h.T = c[5] == "T"; }
                r.Add(h);
            }
            return r;
        }

        public static string Serialize(IEnumerable<MemberHole> hs) =>
            string.Join("|", hs.OrderBy(h => h.Face).ThenBy(h => h.X).ThenBy(h => h.Y)
                .Select(h => h.Face + ":" + Math.Round(h.X, 1).ToString("R", Inv) + ":" + Math.Round(h.Y, 1).ToString("R", Inv) + ":" + Math.Round(h.D, 1).ToString("R", Inv)
                    + (h.Oblong ? ":" + Math.Round(h.L, 1).ToString("R", Inv) + ":" + (h.T ? "T" : "L") : "")));

        /// <summary>Chave para a marca: peças com furação diferente são peças de fabricação diferentes.</summary>
        public static string Key(string s) => Serialize(Parse(s));

        public static string FaceName(char f, ShapeKind s)
        {
            if (s == ShapeKind.L) return f == 'A' ? "aba vertical" : "aba horizontal";
            return f == 'A' ? "alma" : f == 'S' ? "mesa superior" : "mesa inferior";
        }

        /// <summary>Faces que aceitam furo em cada forma de perfil.</summary>
        public static string Faces(ShapeKind s)
        {
            switch (s)
            {
                case ShapeKind.I: case ShapeKind.U: case ShapeKind.UD: case ShapeKind.UE: case ShapeKind.Z: case ShapeKind.ZE: return "ASI";
                case ShapeKind.T: case ShapeKind.TR: return "AS";
                case ShapeKind.L: return "AI";
                case ShapeKind.CA: return "S";
                case ShapeKind.TC: case ShapeKind.BR: case ShapeKind.FB: return "A";
                default: return "";
            }
        }

        /// <summary>Corte do furo na seção. Null se a face não existe nessa forma.</summary>
        public static HoleCut? Cut(Profile p, MemberHole h)
        {
            if (p == null || Faces(p.Shape).IndexOf(h.Face) < 0) return null;
            double hh = p.D / 2, x0 = -p.Bf / 2, x1 = p.Bf / 2;
            double tw = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.T ? p.Tw : p.T;
            double tf = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.T ? p.Tf : p.T;
            if (h.Face == 'A')
            {
                switch (p.Shape)
                {
                    case ShapeKind.I: case ShapeKind.T: case ShapeKind.Z: case ShapeKind.ZE:
                        return new HoleCut { AlongX = true, A0 = -tw / 2 - 1, A1 = tw / 2 + 1, U = h.Y };
                    case ShapeKind.U: case ShapeKind.UD: case ShapeKind.UE: case ShapeKind.L:
                        return new HoleCut { AlongX = true, A0 = x0 - 1, A1 = x0 + tw + 1, U = h.Y };
                    case ShapeKind.FB:
                        return new HoleCut { AlongX = false, A0 = -hh - 1, A1 = hh + 1, U = h.Y };   // barra chata: atravessa a espessura
                    default:
                        return new HoleCut { AlongX = true, A0 = x0 - 1, A1 = x1 + 1, U = h.Y };     // tubos e barra redonda: atravessa
                }
            }
            if (p.Shape == ShapeKind.TR) return new HoleCut { AlongX = false, A0 = -hh - 1, A1 = hh + 1, U = h.Y };
            if (h.Face == 'S') return new HoleCut { AlongX = false, A0 = hh - tf - 1, A1 = hh + 1, U = h.Y };
            return new HoleCut { AlongX = false, A0 = -hh - 1, A1 = -hh + tf + 1, U = h.Y };
        }

        /// <summary>Confere se o furo cabe na peça. Null = cabe; senão, o motivo.</summary>
        public static string Validate(Profile p, double length, MemberHole h)
        {
            if (p == null) return "peça sem perfil";
            if (h.D <= 0) return "diâmetro inválido";
            if (Faces(p.Shape).Length == 0) return "este tipo de perfil não aceita furo avulso";
            if (Faces(p.Shape).IndexOf(h.Face) < 0) return "este perfil não tem " + FaceName(h.Face, p.Shape);
            if (h.L > 0 && h.L <= h.D) return "o comprimento do furo oblongo tem de ser maior que o diâmetro";
            if (h.X - h.HalfAlong < 0 || h.X + h.HalfAlong > length) return "o furo fica fora do comprimento da peça";
            double tf = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.T ? p.Tf : p.T;
            double meia;
            bool circular = p.Shape == ShapeKind.TC || p.Shape == ShapeKind.BR;
            if (h.Face == 'A')
            {
                if (p.Shape == ShapeKind.FB) meia = p.Bf / 2;
                else if (circular) meia = p.D / 2;
                else if (p.Shape == ShapeKind.T || p.Shape == ShapeKind.L) return TL(p, h, tf);
                else meia = p.D / 2 - tf;
            }
            else meia = p.Shape == ShapeKind.TR ? p.Bf / 2 - p.T : SectionExtra.Width(p) / 2;
            if (Math.Abs(h.Y) + h.HalfAcross > meia + 1e-6) return "o furo não cabe na " + FaceName(h.Face, p.Shape) + " (fica a " + Math.Abs(h.Y).ToString("0.#", CultureInfo.GetCultureInfo("pt-BR")) + " mm do meio)";
            return null;
        }

        // T: a alma vai da base até debaixo da mesa; L: a aba vertical vai de cima até a aba horizontal
        static string TL(Profile p, MemberHole h, double tf)
        {
            double lo = p.Shape == ShapeKind.T ? -p.D / 2 : -p.D / 2 + tf, hi = p.Shape == ShapeKind.T ? p.D / 2 - tf : p.D / 2;
            return h.Y - h.HalfAcross < lo - 1e-6 || h.Y + h.HalfAcross > hi + 1e-6 ? "o furo não cabe na " + FaceName('A', p.Shape) : null;
        }

        /// <summary>Série de furos iguais ao longo da peça.</summary>
        public static List<MemberHole> Series(char face, double x, double y, double d, int n, double passo, double oblongo = 0, bool transversal = false)
        {
            var r = new List<MemberHole>();
            for (int i = 0; i < Math.Max(1, n); i++) r.Add(new MemberHole { Face = face, X = x + i * passo, Y = y, D = d, L = oblongo > d ? oblongo : 0, T = oblongo > d && transversal });
            return r;
        }

        /// <summary>Junta furos novos aos que já existem, sem repetir o mesmo furo.</summary>
        public static string Merge(string atual, IEnumerable<MemberHole> novos)
        {
            var all = Parse(atual);
            foreach (var h in novos)
                if (!all.Any(q => q.Face == h.Face && Math.Abs(q.X - h.X) < 0.5 && Math.Abs(q.Y - h.Y) < 0.5)) all.Add(h);
            return Serialize(all);
        }

        /// <summary>Furos depois de inverter a peça (pontas trocadas): a distância passa a ser contada da outra ponta.</summary>
        public static string Reverse(string s, double length) =>
            Serialize(Parse(s).Select(h => new MemberHole { Face = h.Face, X = length - h.X, Y = h.Y, D = h.D, L = h.L, T = h.T }));

        /// <summary>Linhas do bloco BO do NC1 (DSTV): face, x, referência, y e diâmetro.</summary>
        public static string Nc1Block(Profile p, string holes)
        {
            var hs = Parse(holes);
            if (hs.Count == 0 || p == null) return "";
            var sb = new StringBuilder("BO\r\n");
            foreach (var h in hs.OrderBy(q => q.X))
            {
                string face = h.Face == 'A' ? "v" : h.Face == 'S' ? "o" : "u";
                double y = h.Face == 'A' ? p.D / 2 + h.Y : SectionExtra.Width(p) / 2 + h.Y;   // contado da borda de baixo (alma) ou da borda −X (mesas)
                // oblongo (DSTV): o ponto é o centro do primeiro círculo; depois da profundidade vem "l" e o quanto o rasgo se alonga em x e em y
                double ex = h.Oblong && !h.T ? h.L - h.D : 0, ey = h.Oblong && h.T ? h.L - h.D : 0;
                sb.Append("  ").Append(face).Append((h.X - ex / 2).ToString("0.00", Inv).PadLeft(10)).Append('u').Append((y - ey / 2).ToString("0.00", Inv).PadLeft(10)).Append(h.D.ToString("0.00", Inv).PadLeft(8));
                if (h.Oblong) sb.Append(0.0.ToString("0.00", Inv).PadLeft(8)).Append('l').Append(ex.ToString("0.00", Inv).PadLeft(8)).Append(ey.ToString("0.00", Inv).PadLeft(8)).Append(0.0.ToString("0.00", Inv).PadLeft(8));
                sb.Append("\r\n");
            }
            return sb.ToString();
        }
    }

    /// <summary>Tabela de planificação: largura da tira de cada perfil de chapa dobrada do modelo.</summary>
    public static class FoldedReport
    {
        public class Row { public string Profile; public double T, Width, TotalM, AreaM2, Kg; public int Count; }

        public static List<Row> Rows(IEnumerable<MemberData> members) =>
            members.Select(m => new { m, p = Catalog.Find(m.Profile) }).Where(x => SectionExtra.IsFolded(x.p))
                .GroupBy(x => x.p.Name).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g =>
                {
                    var p = g.First().p; double w = SectionExtra.Developed(p), len = g.Sum(x => x.m.Length);
                    return new Row { Profile = p.Name, T = p.T, Width = w, Count = g.Count(), TotalM = len / 1000, AreaM2 = w * len / 1e6, Kg = g.Sum(x => x.m.WeightKg) };
                }).ToList();

        public static string Csv(IEnumerable<Row> rows)
        {
            var br = CultureInfo.GetCultureInfo("pt-BR");
            var sb = new StringBuilder();
            sb.AppendLine("PLANIFICAÇÃO DOS PERFIS DE CHAPA DOBRADA (largura da tira pela linha média, cantos vivos: não desconta o raio de dobra)");
            sb.AppendLine();
            sb.AppendLine("Perfil;Espessura (mm);Largura da tira (mm);Peças;Comprimento total (m);Área de chapa (m²);Peso (kg)");
            foreach (var r in rows)
                sb.AppendLine(string.Join(";", r.Profile, r.T.ToString("0.##", br), r.Width.ToString("0.#", br), r.Count.ToString(br), r.TotalM.ToString("0.00", br), r.AreaM2.ToString("0.00", br), r.Kg.ToString("0.0", br)));
            return sb.ToString();
        }
    }
}
