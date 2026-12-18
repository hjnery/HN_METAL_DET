using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HnMetal.Core
{
    /// <summary>
    /// Um recorte na peça: tira a largura inteira da seção, de cima (C) ou de baixo (B), num trecho do comprimento.
    /// Encostado numa ponta é o recorte de ponta (HN_RECORTE); no meio é o entalhe (HN_ENTALHE).
    /// </summary>
    public class MemberCut
    {
        public char Side = 'C';   // C = em cima, B = embaixo (na seção com giro zero)
        public double X;          // início do recorte, a partir da ponta 1 (mm)
        public double Len;        // comprimento ao longo da peça (mm)
        public double Depth;      // quanto entra na altura da seção (mm)
        public double R;          // raio dos cantos de dentro (mm)
        public bool AtEnd1 => X <= 0.05;
        public bool AtEnd2(double length) => X + Len >= length - 0.05;
        /// <summary>Raio que cabe: não passa da profundidade nem do comprimento disponível para os cantos de dentro.</summary>
        public double Radius(double length)
        {
            int cantos = (AtEnd1 ? 0 : 1) + (AtEnd2(length) ? 0 : 1);
            if (cantos == 0) return 0;
            return Math.Max(0, Math.Min(R, Math.Min(Depth, Len / cantos)));
        }
    }

    public static class MemberCuts
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture, Br = CultureInfo.GetCultureInfo("pt-BR");

        public static List<MemberCut> Parse(string s)
        {
            var r = new List<MemberCut>();
            foreach (var item in (s ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = item.Split(':');
                if (c.Length != 5 || c[0].Length != 1) continue;
                double[] v = new double[4]; bool ok = true;
                for (int i = 0; i < 4; i++) ok &= double.TryParse(c[i + 1], NumberStyles.Float, Inv, out v[i]);
                char side = char.ToUpperInvariant(c[0][0]);
                if (!ok || (side != 'C' && side != 'B') || v[1] <= 0 || v[2] <= 0) continue;
                r.Add(new MemberCut { Side = side, X = v[0], Len = v[1], Depth = v[2], R = Math.Max(0, v[3]) });
            }
            return r;
        }

        static string N(double v) => Math.Round(v, 1).ToString("R", Inv);

        public static string Serialize(IEnumerable<MemberCut> cs) =>
            string.Join("|", cs.OrderBy(c => c.Side).ThenBy(c => c.X).Select(c => c.Side + ":" + N(c.X) + ":" + N(c.Len) + ":" + N(c.Depth) + ":" + N(c.R)));

        /// <summary>Chave para a marca: peças com recorte diferente são peças de fabricação diferentes.</summary>
        public static string Key(string s) => Serialize(Parse(s));

        public static string SideName(char side) => side == 'C' ? "em cima" : "embaixo";

        /// <summary>Formas que aceitam recorte (o redondo pede boca de lobo; o composto, cada perfil à parte).</summary>
        public static bool Accepts(ShapeKind s) => s != ShapeKind.BR && s != ShapeKind.TC && s != ShapeKind.COMP;

        /// <summary>Confere se o recorte cabe na peça, sem cair em cima de outro recorte ou de furo. Null = cabe; senão, o motivo.</summary>
        public static string Validate(Profile p, double length, MemberCut c, IEnumerable<MemberCut> outros = null, IEnumerable<MemberHole> furos = null)
        {
            if (p == null) return "peça sem perfil";
            if (!Accepts(p.Shape)) return "este tipo de perfil não aceita recorte";
            if (c.Len <= 0 || c.Depth <= 0) return "comprimento e profundidade têm de ser maiores que zero";
            if (c.X < -0.05 || c.X + c.Len > length + 0.05) return "o recorte fica fora do comprimento da peça";
            if (c.Len >= length - 0.05) return "o recorte pega o comprimento inteiro da peça";
            if (c.Depth >= p.D - 0.05) return "o recorte corta a altura inteira da peça (" + p.D.ToString("0.#", Br) + " mm)";
            foreach (var o in outros ?? new MemberCut[0])
            {
                bool cruza = c.X < o.X + o.Len - 0.05 && o.X < c.X + c.Len - 0.05;
                if (!cruza) continue;
                if (o.Side == c.Side) return "cai em cima de outro recorte do mesmo lado";
                if (o.Depth + c.Depth >= p.D - 0.05) return "junto com o recorte do outro lado, corta a altura inteira da peça";
            }
            foreach (var h in furos ?? new MemberHole[0])
            {
                if (h.X + h.HalfAlong <= c.X || h.X - h.HalfAlong >= c.X + c.Len) continue;
                bool pega = h.Face == 'S' ? c.Side == 'C' : h.Face == 'I' ? c.Side == 'B'
                    : c.Side == 'C' ? h.Y + h.HalfAcross > p.D / 2 - c.Depth : h.Y - h.HalfAcross < -p.D / 2 + c.Depth;
                if (pega) return "cai em cima de um furo avulso (x = " + h.X.ToString("0", Br) + " mm)";
            }
            return null;
        }

        /// <summary>Recortes depois de inverter a peça (pontas trocadas).</summary>
        public static string Reverse(string s, double length) =>
            Serialize(Parse(s).Select(c => new MemberCut { Side = c.Side, X = length - c.X - c.Len, Len = c.Len, Depth = c.Depth, R = c.R }));

        /// <summary>Recortes que ficam no trecho [a, b] da peça, com o início contado de a. O que atravessa a borda é aparado.</summary>
        public static string Clip(string s, double a, double b) =>
            Serialize(Parse(s).Select(c =>
            {
                double x0 = Math.Max(c.X, a), x1 = Math.Min(c.X + c.Len, b);
                return x1 - x0 < 1 ? null : new MemberCut { Side = c.Side, X = x0 - a, Len = x1 - x0, Depth = c.Depth, R = c.R };
            }).Where(c => c != null));

        /// <summary>Recortes deslocados (para juntar peças): x' = x0 + x, ou x0 − x − comp quando a peça entra invertida.</summary>
        public static IEnumerable<MemberCut> Shift(string s, double x0, bool mesmoSentido) =>
            Parse(s).Select(c => new MemberCut { Side = c.Side, X = mesmoSentido ? x0 + c.X : x0 - c.X - c.Len, Len = c.Len, Depth = c.Depth, R = c.R });

        /// <summary>Junta recortes novos aos que já existem (os repetidos não entram duas vezes).</summary>
        public static string Merge(string atual, IEnumerable<MemberCut> novos)
        {
            var all = Parse(atual);
            foreach (var c in novos)
                if (!all.Any(q => q.Side == c.Side && Math.Abs(q.X - c.X) < 0.5 && Math.Abs(q.Len - c.Len) < 0.5)) all.Add(c);
            return Serialize(all);
        }

        /// <summary>Contorno da vista lateral (x ao longo, y da borda de baixo), em sentido anti-horário; o terceiro número é o raio do canto.</summary>
        public static List<double[]> SideOutline(Profile p, double length, IEnumerable<MemberCut> cuts)
        {
            double h = p.D; var pts = new List<double[]>();
            void Add(double x, double y, double r = 0) { if (pts.Count == 0 || Math.Abs(pts[pts.Count - 1][0] - x) > 1e-6 || Math.Abs(pts[pts.Count - 1][1] - y) > 1e-6) pts.Add(new[] { x, y, r }); }
            var baixo = cuts.Where(c => c.Side == 'B').OrderBy(c => c.X).ToList(); var cima = cuts.Where(c => c.Side == 'C').OrderByDescending(c => c.X).ToList();
            Add(0, baixo.Any(c => c.AtEnd1) ? baixo.First(c => c.AtEnd1).Depth : 0);
            foreach (var c in baixo)
            {
                double r = c.Radius(length);
                if (!c.AtEnd1) { Add(c.X, 0); Add(c.X, c.Depth, r); }
                if (!c.AtEnd2(length)) { Add(c.X + c.Len, c.Depth, r); Add(c.X + c.Len, 0); } else Add(length, c.Depth);
            }
            Add(length, baixo.Any(c => c.AtEnd2(length)) ? baixo.First(c => c.AtEnd2(length)).Depth : 0);
            Add(length, cima.Any(c => c.AtEnd2(length)) ? h - cima.First(c => c.AtEnd2(length)).Depth : h);
            foreach (var c in cima)
            {
                double r = c.Radius(length);
                if (!c.AtEnd2(length)) { Add(c.X + c.Len, h); Add(c.X + c.Len, h - c.Depth, r); }
                if (!c.AtEnd1) { Add(c.X, h - c.Depth, r); Add(c.X, h); } else Add(0, h - c.Depth);
            }
            Add(0, cima.Any(c => c.AtEnd1) ? h - cima.First(c => c.AtEnd1).Depth : h);
            if (pts.Count > 1 && Math.Abs(pts[0][0] - pts[pts.Count - 1][0]) < 1e-6 && Math.Abs(pts[0][1] - pts[pts.Count - 1][1]) < 1e-6) pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        /// <summary>
        /// Blocos AK do NC1 (DSTV): contorno da alma na vista lateral e, quando o recorte passa da mesa, o que sobra de cada mesa.
        /// Só a sintaxe foi conferida (não foi testado em máquina).
        /// </summary>
        public static string Nc1Blocks(Profile p, double length, string cuts)
        {
            var cs = Parse(cuts);
            if (cs.Count == 0 || p == null) return "";
            var sb = new StringBuilder();
            string L(string face, double x, double y, double r) =>
                "  " + face + x.ToString("0.00", Inv).PadLeft(10) + "u" + y.ToString("0.00", Inv).PadLeft(10) + r.ToString("0.00", Inv).PadLeft(8) + "\r\n";
            var lado = SideOutline(p, length, cs);
            sb.Append("AK\r\n");
            for (int i = 0; i <= lado.Count; i++) { var q = lado[i % lado.Count]; sb.Append(L(i == 0 ? "v" : " ", q[0], q[1], i == lado.Count ? 0 : q[2])); }
            bool mesas = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || p.Shape == ShapeKind.UD || p.Shape == ShapeKind.UE || p.Shape == ShapeKind.Z || p.Shape == ShapeKind.ZE;
            if (!mesas) return sb.ToString();
            double tf = p.Shape == ShapeKind.I || p.Shape == ShapeKind.U ? p.Tf : p.T, b = SectionExtra.Width(p);
            foreach (char side in "CB")
            {
                var corta = cs.Where(c => c.Side == side && c.Depth >= tf - 0.05).OrderBy(c => c.X).ToList();
                if (corta.Count == 0) continue;
                string face = side == 'C' ? "o" : "u";
                double x = 0;
                foreach (var c in corta.Concat(new[] { new MemberCut { X = length, Len = 0 } }))
                {
                    if (c.X - x > 0.5)
                    {
                        sb.Append("AK\r\n");
                        sb.Append(L(face, x, 0, 0)).Append(L(" ", c.X, 0, 0)).Append(L(" ", c.X, b, 0)).Append(L(" ", x, b, 0)).Append(L(" ", x, 0, 0));
                    }
                    x = c.X + c.Len;
                }
            }
            return sb.ToString();
        }

        /// <summary>Texto de um recorte para listas e mensagens.</summary>
        public static string Describe(MemberCut c, double length) =>
            (c.AtEnd1 || c.AtEnd2(length) ? "Recorte de ponta " : "Entalhe ") + SideName(c.Side) + ", " + c.Len.ToString("0.#", Br) + " × " + c.Depth.ToString("0.#", Br) + " mm"
            + (c.Radius(length) > 0 ? ", raio " + c.Radius(length).ToString("0.#", Br) : "")
            + (c.AtEnd1 ? " (ponta 1)" : c.AtEnd2(length) ? " (ponta 2)" : " a " + c.X.ToString("0.#", Br) + " mm da ponta 1");
    }

    /// <summary>Janelas da usinagem avulsa da 2.14 (proposta aprovada em 17/12/2026): recorte de ponta e entalhe. Só verificações construtivas.</summary>
    public static partial class ConnectionDefs
    {
        public const string Cope = "RECORTE";
        public const string Notch = "ENTALHE";
        public static readonly string[] CopeSides = { "Em cima", "Embaixo", "Em cima e embaixo" };
        public static readonly string[] NotchSides = { "Em cima", "Embaixo" };
        /// <summary>Folga do recorte em relação à viga de apoio (decisão do dono em 17/12/2026).</summary>
        public const double CopeClear = 10;

        static ConnDef Get214(string type) => type == Cope ? CopeDef() : type == Notch ? NotchDef() : Get220(type);
        static string Title214(string type) => type == Cope ? "Recorte de ponta" : type == Notch ? "Entalhe" : Title220(type);

        static double Ceil5(double v) => Math.Ceiling(v / 5 - 1e-9) * 5;

        /// <summary>
        /// Medidas iniciais do recorte. Com a viga de apoio: comprimento = meia mesa menos meia alma + 10; altura = mesa + 10
        /// (o catálogo não traz o raio de laminação: a janela avisa). Arredonda para cima de 5 em 5. Sem apoio: 100 × 40.
        /// </summary>
        public static ConnParams DefaultsCope(Profile apoio = null)
        {
            var p = new ConnParams();
            p["lados"] = CopeSides[0]; p.Set("raio", 10);
            bool mesa = apoio != null && (apoio.Shape == ShapeKind.I || apoio.Shape == ShapeKind.U);
            if (mesa)
            {
                p.Set("comp", Ceil5(apoio.Bf / 2 - apoio.Tw / 2 + CopeClear));
                p.Set("altura", Ceil5(apoio.Tf + CopeClear));
                p["_apoio"] = apoio.Name;
            }
            else { p.Set("comp", 100); p.Set("altura", 40); }
            return p;
        }

        static void CutChecks(List<CheckItem> r, ConnParams p, double len, double prof, bool dois)
        {
            double D = p.Num("_D"), L = p.Num("_L");
            if (len <= 0 || prof <= 0) r.Add(new CheckItem(CheckLevel.Erro, "Comprimento e profundidade têm de ser maiores que zero."));
            if (p.Num("raio") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Raio negativo."));
            if (D > 0 && (dois ? 2 * prof : prof) >= D) r.Add(new CheckItem(CheckLevel.Erro, $"O recorte corta a altura inteira da peça ({D.ToString("0.#", Br)} mm)."));
            if (L > 0 && len >= L) r.Add(new CheckItem(CheckLevel.Erro, "O recorte pega o comprimento inteiro da peça."));
            if (D > 0 && prof > 0 && (dois ? 2 * prof : prof) < D)
                r.Add(new CheckItem(CheckLevel.Ok, $"Sobram {(D - (dois ? 2 * prof : prof)).ToString("0.#", Br)} mm de altura na seção recortada (resistência: conferir fora do programa)"));
        }

        static ConnDef CopeDef()
        {
            var d = new ConnDef
            {
                Type = Cope, Title = "Recorte de ponta", Subtitle = "Tira a mesa e parte da alma na ponta da viga, para ela entrar na viga de apoio",
                Tip = "O recorte sai no sólido, muda a marca da peça e entra no NC1. A seção que sobra (resistência) fica por sua conta."
            };
            d.Fields.Add(FieldDef.Pick("Recorte", "lados", "Onde", () => CopeSides, "Em cima, embaixo ou os dois lados da ponta clicada."));
            d.Fields.Add(FieldDef.Num("Recorte", "comp", "Comprimento", "mm", "Ao longo da viga, a partir da ponta."));
            d.Fields.Add(FieldDef.Num("Recorte", "altura", "Altura", "mm", "Quanto entra na altura da seção."));
            d.Fields.Add(FieldDef.Num("Recorte", "raio", "Raio do canto", "mm", "Canto de dentro arredondado; 0 = canto vivo."));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                CutChecks(r, p, p.Num("comp"), p.Num("altura"), (p["lados"] ?? "").EndsWith("embaixo") && (p["lados"] ?? "").StartsWith("Em cima"));
                if (!string.IsNullOrEmpty(p["_apoio"]))
                {
                    r.Add(new CheckItem(CheckLevel.Ok, $"Medidas iniciais tiradas da viga de apoio {p["_apoio"]}: meia mesa − meia alma + {CopeClear:0} mm e mesa + {CopeClear:0} mm, arredondadas de 5 em 5"));
                    r.Add(new CheckItem(CheckLevel.Atencao, "O catálogo não traz o raio de laminação do apoio: em perfil laminado, some o raio à altura do recorte."));
                }
                return r;
            };
            return d;
        }

        static ConnDef NotchDef()
        {
            var d = new ConnDef
            {
                Type = Notch, Title = "Entalhe", Subtitle = "Rasgo na largura inteira da seção, em qualquer ponto do comprimento",
                Tip = "A posição é contada da ponta mais próxima do clique até o começo do entalhe. Sai no sólido, na marca e no NC1."
            };
            d.Fields.Add(FieldDef.Pick("Entalhe", "lado", "Onde", () => NotchSides, "Em cima ou embaixo da seção."));
            d.Fields.Add(FieldDef.Num("Entalhe", "pos", "Posição (da ponta)", "mm", "Da ponta mais próxima do clique até o começo do entalhe."));
            d.Fields.Add(FieldDef.Num("Entalhe", "comp", "Comprimento", "mm", "Ao longo da peça."));
            d.Fields.Add(FieldDef.Num("Entalhe", "prof", "Profundidade", "mm", "Quanto entra na altura da seção."));
            d.Fields.Add(FieldDef.Num("Entalhe", "raio", "Raio dos cantos", "mm", "Cantos de dentro arredondados; 0 = canto vivo."));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                CutChecks(r, p, p.Num("comp"), p.Num("prof"), false);
                if (p.Num("pos") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Posição negativa."));
                if (p.Num("_L") > 0 && p.Num("pos") + p.Num("comp") > p.Num("_L")) r.Add(new CheckItem(CheckLevel.Erro, "O entalhe passa da outra ponta da peça."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsNotch(double pos = 500)
        {
            var p = new ConnParams();
            p["lado"] = NotchSides[0]; p.Set("pos", Math.Round(pos)); p.Set("comp", 150); p.Set("prof", 50); p.Set("raio", 10);
            return p;
        }
    }
}
