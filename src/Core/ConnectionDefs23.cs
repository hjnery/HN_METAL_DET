using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Ligações da 2.3: viga × pilar com talas de mesa (rígida) e chapa central do contravento em X.</summary>
    public static partial class ConnectionDefs
    {
        public const string FlangePlates = "TALAS_MESA";
        public const string XPlate = "CHAPA_X";

        // ================================================================ VIGA × PILAR COM TALAS DE MESA

        /// <summary>Comprimento da tala de mesa ou da chapa de alma: folga + borda + passos + borda.</summary>
        public static double TabLen(double folga, int n, double s, double e) => folga + e + (Math.Max(1, n) - 1) * s + e;

        static ConnDef FlangePlatesDef()
        {
            var d = new ConnDef
            {
                Type = FlangePlates, Title = "Viga × pilar com talas de mesa", Subtitle = "Ligação rígida — talas soldadas no pilar e parafusadas nas mesas da viga, chapa simples na alma",
                Tip = "As talas e a chapa de alma são soldadas no pilar na fábrica; a viga é parafusada em obra. Os enrijecedores do pilar ficam na altura das mesas da viga."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Geral", "folga", "Folga viga × pilar", "mm", "Entre a ponta da viga e a face do pilar. Usual 10 a 15 mm."),
                FieldDef.Pick("Geral", "paraf", "Parafuso", BoltNames, "O mesmo nas mesas e na alma."),
                FieldDef.Num("Geral", "e", "Distância à borda", "mm", "Do centro do furo à borda da chapa e à ponta da viga."),
                FieldDef.Pick("Talas de mesa", "tm", "Espessura", Thick, "Pelo menos a espessura da mesa da viga."),
                FieldDef.Num("Talas de mesa", "wsup", "Largura da tala superior", "mm", "Menor que a mesa: solda por cima, nas bordas da tala."),
                FieldDef.Num("Talas de mesa", "winf", "Largura da tala inferior", "mm", "Maior que a mesa: solda por cima, nas bordas da mesa."),
                FieldDef.Num("Talas de mesa", "nm", "Parafusos por fila", "", "Duas filas, uma de cada lado da alma."),
                FieldDef.Num("Talas de mesa", "sm", "Passo", "mm", "Mínimo 3 d."),
                FieldDef.Num("Talas de mesa", "gm", "Gabarito entre as filas", "mm", "Medido na largura da mesa."),
                FieldDef.Check("Chapa de alma", "alma", "Chapa simples na alma", "Soldada no pilar, parafusada na alma da viga."),
                FieldDef.Pick("Chapa de alma", "ta", "Espessura", Thick, "").When(p => p.Bool("alma")),
                FieldDef.Num("Chapa de alma", "nl", "Parafusos na altura", "", "").When(p => p.Bool("alma")),
                FieldDef.Num("Chapa de alma", "sv", "Passo na altura", "mm", "").When(p => p.Bool("alma")),
                FieldDef.Num("Chapa de alma", "nc", "Colunas", "", "").When(p => p.Bool("alma")),
                FieldDef.Num("Chapa de alma", "sa", "Passo entre colunas", "mm", "").When(p => p.Bool("alma") && p.Int("nc", 1) > 1),
                FieldDef.Check("Enrijecedores", "enrij", "Enrijecedores no pilar", "Um par na altura de cada mesa da viga (só quando a viga chega na mesa do pilar)."),
                FieldDef.Pick("Enrijecedores", "te", "Espessura", Thick, "Pelo menos a espessura da mesa da viga.").When(p => p.Bool("enrij")),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                double dd = p.Num("_d"), bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf"), e = p.Num("e"), folga = p.Num("folga");
                if (dd <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Viga sem medidas.")); return r; }
                double tm = p.Num("tm"), gm = p.Num("gm"), wsup = p.Num("wsup"), winf = p.Num("winf"); int nm = Math.Max(1, p.Int("nm", 3));
                if (folga < 0) r.Add(new CheckItem(CheckLevel.Erro, "Folga negativa."));
                Nbr8800.CheckEdge(r, "Tala de mesa, ponta", e, b.D, tm);
                Nbr8800.CheckEdge(r, "Tala superior, lateral", (wsup - gm) / 2, b.D, tm);
                Nbr8800.CheckEdge(r, "Tala inferior, lateral", (winf - gm) / 2, b.D, tm);
                Nbr8800.CheckEdge(r, "Mesa da viga, lateral", (bf - gm) / 2, b.D, tf);
                Nbr8800.CheckEdge(r, "Mesa da viga, ponta", e, b.D, tf);
                if (nm > 1) Nbr8800.CheckSpacing(r, "Tala de mesa", p.Num("sm"), b.D, Math.Min(tm, tf));
                if ((gm - tw) / 2 < b.D + 8) r.Add(new CheckItem(CheckLevel.Atencao, "Furos das mesas muito perto da alma: sem espaço para a porca."));
                if (tm + 0.01 < tf) r.Add(new CheckItem(CheckLevel.Atencao, $"Tala de mesa ({tm:0.##} mm) mais fina que a mesa da viga ({tf:0.##} mm)."));
                if (wsup > bf - 10) r.Add(new CheckItem(CheckLevel.Atencao, "Tala superior quase da largura da mesa: não sobra onde soldar por cima."));
                if (winf < bf + 10) r.Add(new CheckItem(CheckLevel.Atencao, "Tala inferior quase da largura da mesa: não sobra onde soldar por cima."));
                double face = p.Num("_face");
                if (face > 0 && Math.Max(wsup, winf) > face + 0.01) r.Add(new CheckItem(CheckLevel.Erro, $"Tala de {Math.Max(wsup, winf):0} mm mais larga que a face do pilar ({face:0} mm)."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Talas de mesa: CH {tm:0.##} × {TabLen(folga, nm, p.Num("sm"), e):0} mm de comprimento, {2 * nm} parafusos cada"));
                if (p.Bool("alma"))
                {
                    double ta = p.Num("ta"), sv = p.Num("sv"); int nl = Math.Max(1, p.Int("nl", 3)), nc = Math.Max(1, p.Int("nc", 1));
                    double ha = (nl - 1) * sv + 2 * e, livre = dd - 2 * tf - 2 * 15;
                    Nbr8800.CheckEdge(r, "Chapa de alma, bordas", e, b.D, ta);
                    if (nl > 1) Nbr8800.CheckSpacing(r, "Chapa de alma, na altura", sv, b.D, Math.Min(ta, tw));
                    if (nc > 1) Nbr8800.CheckSpacing(r, "Chapa de alma, entre colunas", p.Num("sa"), b.D, Math.Min(ta, tw));
                    if (ha > livre) r.Add(new CheckItem(CheckLevel.Erro, $"Chapa de alma de {ha:0} mm não cabe entre as mesas da viga (livre {livre:0} mm)."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Chapa de alma: CH {ta:0.##} × {ha:0} × {TabLen(folga, nc, p.Num("sa"), e):0}"));
                }
                if (p.Bool("enrij") && p.Num("te") + 0.01 < tf) r.Add(new CheckItem(CheckLevel.Atencao, "Enrijecedor mais fino que a mesa da viga."));
                double fl = Nbr8800.MinFillet(Math.Min(tm, 12.5));
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda das talas e da chapa de alma no pilar: filete mínimo {fl:0} mm (ou penetração total, pelo cálculo)", "NBR 8800 Tab. 10"));
                r.Add(new CheckItem(CheckLevel.Atencao, "Ligação rígida: a resistência das talas, parafusos e soldas ao momento não é calculada pelo programa."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsFlangePlates(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            double bf = beam?.Bf ?? 150, dd = beam?.D ?? 300, tf = p.Num("_tf", 10), tw = p.Num("_tw", 6);
            var b = BoltBySize(bf);
            double db = b?.D ?? 19.05, e = EdgeFor(db);
            p.Set("folga", 10); p["paraf"] = b?.Name ?? ""; p.Set("e", e);
            p.Set("tm", CommercialOr(Math.Max(9.5, tf)));
            p.Set("wsup", Math.Floor((bf - 20) / 5) * 5); p.Set("winf", R10(bf + 30));
            p.Set("nm", 3); p.Set("sm", R5(3 * db));
            double gm = R10(bf * 0.55);
            if ((p.Num("wsup") - gm) / 2 < Nbr8800.MinEdge(db)) gm = Math.Floor((p.Num("wsup") - 2 * Nbr8800.MinEdge(db)) / 5) * 5;
            p.Set("gm", Math.Max(gm, 0));
            p.Set("alma", true); p.Set("ta", CommercialOr(Math.Max(6.3, tw)));
            double sv = R5(3 * db + 10), livre = dd - 2 * tf - 30;
            int nl = Math.Max(2, Math.Min(6, (int)Math.Floor((livre - 2 * e) / sv) + 1));
            p.Set("nl", nl); p.Set("sv", sv); p.Set("nc", 1); p.Set("sa", R5(3 * db));
            p.Set("enrij", true); p.Set("te", CommercialOr(Math.Max(9.5, tf)));
            p.Set("encurtar", true);
            return p;
        }

        // ================================================================ CHAPA CENTRAL DO CONTRAVENTO EM X

        static ConnDef XPlateDef()
        {
            var d = new ConnDef
            {
                Type = XPlate, Title = "Chapa central do contravento em X", Subtitle = "Uma diagonal passa inteira; a outra é cortada no cruzamento e as duas metades parafusam na chapa",
                Tip = "A chapa fica encostada na aba das cantoneiras que está no plano do contravento."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, "Pelo menos a espessura da aba."),
                FieldDef.Num("Chapa", "folga", "Folga entre as diagonais", "mm", "Entre a ponta da diagonal cortada e a borda da que passa."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Num("Parafusos", "n", "Parafusos em cada metade", "", "Na diagonal que passa vão sempre 2."),
                FieldDef.Num("Parafusos", "s", "Passo", "mm", "Mínimo 3 d."),
                FieldDef.Num("Parafusos", "e", "Distância à borda", "mm", ""),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                double t = p.Num("t"), aba = Math.Max(p.Num("_d"), p.Num("_bf")), tb = p.Num("_tf");
                Nbr8800.CheckEdge(r, "Chapa central, bordas", p.Num("e"), b.D, t);
                Nbr8800.CheckSpacing(r, "Chapa central", p.Num("s"), b.D, Math.Min(t, Math.Max(tb, 1)));
                if (aba > 0) Nbr8800.CheckEdge(r, "Aba da cantoneira", aba / 2, b.D, Math.Max(tb, 1));
                if (tb > 0 && t + 0.01 < tb) r.Add(new CheckItem(CheckLevel.Atencao, "Chapa mais fina que a aba da cantoneira."));
                if (p.Int("n", 2) < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Um parafuso só em cada metade: a barra pode girar. Use 2 ou mais."));
                return r;
            };
            return d;
        }

        /// <summary>Cantoneira proposta para o contravento em X: a primeira do catálogo cuja aba comporta o parafuso da proposta.</summary>
        public static Profile XBraceProfile()
        {
            var ls = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.L).ToList();
            return ls.FirstOrDefault(x => Get(XPlate).Check(DefaultsXPlate(x)).All(c => c.Level != CheckLevel.Erro)) ?? ls.FirstOrDefault();
        }

        public static ConnParams DefaultsXPlate(Profile bar)
        {
            var p = new ConnParams();
            PutHost(p, bar);
            double aba = Math.Max(bar?.Bf ?? 50, bar?.D ?? 50), tb = bar != null ? (bar.T > 0 ? bar.T : bar.Tw) : 4.75;
            p.Set("_tf", tb);
            string nome = aba < 60 ? "A325 1/2" : aba < 90 ? "A325 5/8" : "A325 3/4";
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith(nome)) ?? Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A325 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 12.7;
            p.Set("t", CommercialOr(Math.Max(6.3, tb))); p.Set("folga", 15);
            p["paraf"] = b?.Name ?? ""; p.Set("n", 2); p.Set("s", R5(3 * db + 5)); p.Set("e", R5(Nbr8800.MinEdge(db) + 3));
            return p;
        }
    }
}
