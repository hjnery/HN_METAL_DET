using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>2.7: chapa por contorno e viga soldada de alma variável (com aberturas circulares opcionais).</summary>
    public static partial class ConnectionDefs
    {
        public const string ContourPlate = "CHAPA_CONTORNO";
        public const string TaperBeam = "VIGA_VARIAVEL";
        static readonly CultureInfo Inv27 = CultureInfo.InvariantCulture;

        public static string PtsText(IEnumerable<P2> pts) =>
            string.Join(";", pts.Select(q => Math.Round(q.X, 2).ToString("R", Inv27) + "," + Math.Round(q.Y, 2).ToString("R", Inv27)));

        public static List<P2> PtsParse(string s)
        {
            var r = new List<P2>();
            foreach (var item in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = item.Split(',');
                if (c.Length == 2 && double.TryParse(c[0], NumberStyles.Float, Inv27, out double x) && double.TryParse(c[1], NumberStyles.Float, Inv27, out double y)) r.Add(new P2(x, y));
            }
            return r;
        }

        public static double PtsArea(IList<P2> q)
        {
            double a = 0;
            for (int i = 0; i < q.Count; i++) { var u = q[i]; var v = q[(i + 1) % q.Count]; a += u.X * v.Y - v.X * u.Y; }
            return Math.Abs(a) / 2;
        }

        static ConnDef ContourPlateDef()
        {
            var d = new ConnDef
            {
                Type = ContourPlate, Title = "Chapa por contorno", Subtitle = "Chapa com o contorno de uma polilinha fechada do desenho",
                Tip = "A chapa nasce em cima da polilinha, com a espessura para o lado positivo do plano dela. Entra na lista de material e no DXF de chapas."
            };
            d.Fields.Add(FieldDef.Pick("Chapa", "t", "Espessura", Thick, ""));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double t = p.Num("t");
                if (t <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha a espessura.")); return r; }
                var pts = PtsParse(p["_pts"]);
                if (pts.Count >= 3)
                {
                    double a = PtsArea(pts), w = pts.Max(q => q.X) - pts.Min(q => q.X), h = pts.Max(q => q.Y) - pts.Min(q => q.Y);
                    r.Add(new CheckItem(CheckLevel.Ok, $"CH {t.ToString("0.##", Br)} · {pts.Count} vértices · envolvente {w.ToString("0.#", Br)} × {h.ToString("0.#", Br)} · {(a / 1e6).ToString("0.000", Br)} m² · {(a * t * 7.85e-6).ToString("0.0", Br)} kg"));
                }
                else r.Add(new CheckItem(CheckLevel.Ok, "O peso aparece depois de escolher a polilinha."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsContourPlate()
        {
            var p = new ConnParams();
            p.Set("t", CommercialOr(9.5));
            return p;
        }

        /// <summary>Altura da viga de alma variável na distância s do início.</summary>
        public static double TaperHeight(ConnParams p, double L, double s) =>
            L <= 0 ? p.Num("h1") : p.Num("h1") + (p.Num("h2") - p.Num("h1")) * Math.Max(0, Math.Min(1, s / L));

        /// <summary>Centros das aberturas circulares ao longo da viga (vazio se não tem aberturas).</summary>
        public static List<double> TaperOpenings(ConnParams p, double L)
        {
            var r = new List<double>();
            if (!p.Bool("abert")) return r;
            double da = p.Num("da"), pa = p.Num("pa"), e0 = p.Num("e0");
            if (da <= 0 || pa <= da || e0 < da / 2) return r;
            for (double s = e0; s <= L - e0 + 0.01 && r.Count < 500; s += pa) r.Add(s);
            return r;
        }

        static ConnDef TaperBeamDef()
        {
            var d = new ConnDef
            {
                Type = TaperBeam, Title = "Viga soldada de alma variável", Subtitle = "Duas mesas e alma em chapa, com altura diferente em cada ponta; aberturas circulares opcionais",
                Tip = "A linha clicada é a face de cima da mesa superior. Com as duas alturas iguais sai um perfil soldado comum. Soldas mesa × alma e resistência: confira, o programa não calcula."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Seção", "h1", "Altura no início", "mm", "Altura total da viga no primeiro ponto clicado."),
                FieldDef.Num("Seção", "h2", "Altura no fim", "mm", "Altura total da viga no segundo ponto clicado."),
                FieldDef.Num("Seção", "bf", "Largura das mesas", "mm", ""),
                FieldDef.Pick("Seção", "tf", "Espessura das mesas", Thick, ""),
                FieldDef.Pick("Seção", "tw", "Espessura da alma", Thick, ""),
                FieldDef.Check("Aberturas", "abert", "Alma com aberturas circulares", "Viga celular: furos grandes na alma, no meio da altura."),
                FieldDef.Num("Aberturas", "da", "Diâmetro da abertura", "mm", ""),
                FieldDef.Num("Aberturas", "pa", "Passo entre centros", "mm", ""),
                FieldDef.Num("Aberturas", "e0", "Primeira abertura", "mm", "Do início da viga ao centro da primeira abertura; a mesma distância é respeitada no fim."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double h1 = p.Num("h1"), h2 = p.Num("h2"), bf = p.Num("bf"), tf = p.Num("tf"), tw = p.Num("tw"), L = p.Num("_L");
                if (h1 <= 0 || h2 <= 0 || bf <= 0 || tf <= 0 || tw <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Informe as alturas, a largura das mesas e as espessuras.")); return r; }
                double hmin = Math.Min(h1, h2);
                if (hmin <= 2 * tf + 20) { r.Add(new CheckItem(CheckLevel.Erro, $"Altura de {hmin.ToString("0.#", Br)} mm não deixa alma entre as duas mesas de {tf.ToString("0.##", Br)} mm.")); return r; }
                if (tw >= bf) { r.Add(new CheckItem(CheckLevel.Erro, "Alma mais grossa que a largura das mesas.")); return r; }
                r.Add(new CheckItem(CheckLevel.Ok, $"Mesas CH {tf.ToString("0.##", Br)} × {bf.ToString("0.#", Br)} · alma CH {tw.ToString("0.##", Br)} · altura {h1.ToString("0.#", Br)} → {h2.ToString("0.#", Br)} mm"));
                if (p.Bool("abert"))
                {
                    double da = p.Num("da"), pa = p.Num("pa"), e0 = p.Num("e0");
                    if (da <= 0) r.Add(new CheckItem(CheckLevel.Erro, "Informe o diâmetro das aberturas."));
                    else if (da >= hmin - 2 * tf) r.Add(new CheckItem(CheckLevel.Erro, $"Abertura de {da.ToString("0.#", Br)} mm não cabe na alma (altura livre mínima {(hmin - 2 * tf).ToString("0.#", Br)} mm)."));
                    else if (pa <= da) r.Add(new CheckItem(CheckLevel.Erro, "O passo precisa ser maior que o diâmetro das aberturas."));
                    else if (e0 < da / 2) r.Add(new CheckItem(CheckLevel.Erro, "A primeira abertura fica cortada pela ponta da viga."));
                    else
                    {
                        r.Add(new CheckItem(CheckLevel.Ok, $"Aberturas Ø {da.ToString("0.#", Br)} a cada {pa.ToString("0.#", Br)} mm · alma cheia entre aberturas {(pa - da).ToString("0.#", Br)} mm" + (L > 0 ? $" · {TaperOpenings(p, L).Count} abertura(s)" : "")));
                        r.Add(new CheckItem(CheckLevel.Atencao, "Viga com aberturas: a resistência da alma não é verificada pelo programa."));
                    }
                }
                if (L > 0)
                {
                    double kg = (2 * bf * tf * L + (h1 + h2) / 2 * tw * L) * 7.85e-6;
                    r.Add(new CheckItem(CheckLevel.Ok, $"Comprimento {L.ToString("0", Br)} mm · peso aproximado {kg.ToString("0", Br)} kg (sem descontar aberturas)"));
                }
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsTaperBeam()
        {
            var p = new ConnParams();
            p.Set("h1", 600); p.Set("h2", 300); p.Set("bf", 200); p.Set("tf", CommercialOr(12.5)); p.Set("tw", CommercialOr(6.3));
            p.Set("abert", false); p.Set("da", 200); p.Set("pa", 300); p.Set("e0", 300);
            return p;
        }
    }
}
