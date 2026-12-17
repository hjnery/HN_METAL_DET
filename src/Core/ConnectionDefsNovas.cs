using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Ligações da 2.2 (proposta aprovada em 11/12/2026, docs/imagens/proposta_ligacoes): emenda com talas (I/U),
    /// emenda de cantoneira, emenda de tubo com flanges, consolo, tubo com chapa de ponta e inserto em concreto.
    /// Só verificações construtivas (bordas, espaçamentos, espessuras, encaixe), como nas outras ligações.
    /// </summary>
    public static partial class ConnectionDefs
    {
        public const string Splice = "EMENDA_TALAS";
        public const string SpliceL = "EMENDA_L";
        public const string SpliceTube = "EMENDA_TUBO";
        public const string Bracket = "CONSOLO";
        public const string TubePlate = "TUBO_CHAPA";
        public const string Insert = "INSERTO";

        public static readonly string[] SpliceLVars = { "Chapa em cada aba", "Chapa em uma aba", "Cantoneira cobrejunta" };
        public static readonly string[] TubeRibVars = { "Nenhuma", "No meio dos lados", "Nos cantos" };
        public static readonly string[] TubePlateVars = { "Chapa no rasgo", "Chapa sobreposta com tampa", TubeFlat };
        public static readonly string[] InsertAnchors = { "Barra com gancho", "Pino com cabeça", "Barra reta" };
        public static readonly string[] InsertSupports = { "Chapa simples na alma", "Consolo" };

        static ConnDef GetNew(string type)
        {
            switch (type)
            {
                case Splice: return SpliceDef();
                case SpliceL: return SpliceLDef();
                case SpliceTube: return SpliceTubeDef();
                case Bracket: return BracketDef();
                case TubePlate: return TubePlateDef();
                case Insert: return InsertDef();
                case FlangePlates: return FlangePlatesDef();
                case XPlate: return XPlateDef();
                case Studs: return StudsDef();
                case LoosePlate: return LoosePlateDef();
                case ContourPlate: return ContourPlateDef();
                case TaperBeam: return TaperBeamDef();
                default: return Get211(type);
            }
        }

        static string TitleNew(string type) =>
            type == Splice ? "Emenda com talas" : type == SpliceL ? "Emenda de cantoneira" : type == SpliceTube ? "Emenda de tubo com flanges"
            : type == Bracket ? "Consolo" : type == TubePlate ? "Tubo com chapa de ponta" : type == Insert ? "Inserto em concreto"
            : type == FlangePlates ? "Viga × pilar com talas de mesa" : type == XPlate ? "Chapa central do contravento em X" : type == Studs ? "Conectores de cisalhamento" : type == LoosePlate ? "Chapa avulsa" : type == ContourPlate ? "Chapa por contorno" : type == TaperBeam ? "Viga soldada de alma variável" : Title211(type);

        static BoltSpec BoltBySize(double largura)
        {
            string n = largura < 110 ? "A325 1/2" : largura < 160 ? "A325 5/8" : "A325 3/4";
            return Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith(n)) ?? Catalog.FindBolt(Settings.LastBolt);
        }
        static double EdgeFor(double d) => R5(Math.Max(Nbr8800.MinEdge(d), 1.5 * d));
        public static string Forma(Profile h) => h == null ? "I" : h.Shape == ShapeKind.I ? "I" : h.Shape == ShapeKind.U || h.Shape == ShapeKind.UD || h.Shape == ShapeKind.UE ? "U"
            : h.Shape == ShapeKind.L ? "L" : h.Shape == ShapeKind.TC ? "TC" : h.Shape == ShapeKind.TR ? "TR" : h.Shape.ToString();

        // ================================================================ EMENDA COM TALAS (I/H e U)

        /// <summary>Comprimento de uma tala: folga + de cada lado (borda + (n-1) passos + borda).</summary>
        public static double SpliceLen(double folga, int n, double s, double e) => folga + 2 * (2 * e + Math.Max(0, n - 1) * s);

        static ConnDef SpliceDef()
        {
            var d = new ConnDef
            {
                Type = Splice, Title = "Emenda com talas parafusadas", Subtitle = "Duas peças do mesmo perfil I/H ou U, alinhadas — talas nas mesas e na alma",
                Tip = "O comprimento das talas sai dos parafusos: de cada lado, borda + passos + borda. No perfil U a tala de alma fica só do lado plano."
            };
            bool I(ConnParams p) => p["_forma"] != "U";
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Diâmetro e classe, da tabela de fixação."),
                FieldDef.Num("Parafusos", "e", "Distância à borda", "mm", "Do centro do furo à borda da tala e à ponta da peça."),
                FieldDef.Num("Parafusos", "folga", "Folga entre as pontas", "mm", "Usada quando a emenda corta uma peça inteira. Usual 5 mm."),
                FieldDef.Check("Mesas", "mesas", "Talas nas mesas", "Uma tala por fora de cada mesa."),
                FieldDef.Pick("Mesas", "tm", "Espessura da tala", Thick, "Pelo menos a espessura da mesa.").When(p => p.Bool("mesas")),
                FieldDef.Num("Mesas", "nm", "Parafusos por fila, de cada lado", "", "No perfil I são 2 filas (uma de cada lado da alma); no U, 1 fila.").When(p => p.Bool("mesas")),
                FieldDef.Num("Mesas", "sm", "Passo", "mm", "Distância entre parafusos da mesma fila. Mínimo 3 d.").When(p => p.Bool("mesas")),
                FieldDef.Num("Mesas", "gm", "Gabarito entre as filas", "mm", "Distância entre as duas filas, medida na largura da mesa.").When(p => p.Bool("mesas") && I(p)),
                FieldDef.Check("Alma", "alma", "Talas na alma", "No perfil I, dos dois lados ou de um só."),
                FieldDef.Pick("Alma", "ta", "Espessura da tala", Thick, "Com 2 talas, a soma deve passar da espessura da alma.").When(p => p.Bool("alma")),
                FieldDef.Pick("Alma", "lados", "Lados", () => new[] { "2 lados", "1 lado" }, "No perfil U é sempre 1 lado.").When(p => p.Bool("alma") && I(p)),
                FieldDef.Num("Alma", "ha", "Altura da tala", "mm", "Tem de caber entre as mesas.").When(p => p.Bool("alma")),
                FieldDef.Num("Alma", "nl", "Linhas (na altura)", "", "").When(p => p.Bool("alma")),
                FieldDef.Num("Alma", "sv", "Passo na altura", "mm", "").When(p => p.Bool("alma")),
                FieldDef.Num("Alma", "nc", "Colunas de cada lado", "", "").When(p => p.Bool("alma")),
                FieldDef.Num("Alma", "sa", "Passo no comprimento", "mm", "").When(p => p.Bool("alma")),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                double dd = p.Num("_d"), bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf"), e = p.Num("e");
                bool i = I(p), mesas = p.Bool("mesas"), alma = p.Bool("alma");
                double folga = p.Num("_folga", p.Num("folga"));
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                if (dd <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Perfil sem medidas.")); return r; }
                if (!mesas && !alma) { r.Add(new CheckItem(CheckLevel.Erro, "Marque talas nas mesas, na alma ou nas duas.")); return r; }
                if (mesas)
                {
                    double tm = p.Num("tm"), gm = p.Num("gm"); int nm = Math.Max(1, p.Int("nm", 2));
                    Nbr8800.CheckEdge(r, "Tala de mesa, ponta", e, b.D, tm);
                    if (nm > 1) Nbr8800.CheckSpacing(r, "Tala de mesa", p.Num("sm"), b.D, tm);
                    if (i)
                    {
                        Nbr8800.CheckEdge(r, "Tala de mesa, lateral", (bf - gm) / 2, b.D, tm);
                        if ((gm - tw) / 2 < b.D + 10) r.Add(new CheckItem(CheckLevel.Atencao, "Furos da mesa muito perto da alma: sem espaço para a porca."));
                    }
                    else Nbr8800.CheckEdge(r, "Tala de mesa, lateral", (bf - tw) / 2, b.D, tm);
                    if (tm + 0.01 < tf) r.Add(new CheckItem(CheckLevel.Atencao, $"Tala de mesa ({Nbr8800.Mm(tm)}) mais fina que a mesa ({Nbr8800.Mm(tf)})."));
                    if (nm * (i ? 2 : 1) < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por lado em cada tala."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Talas de mesa: CH {Nbr8800.Mm(tm)} × {bf:0} × {SpliceLen(folga, nm, p.Num("sm"), e):0}"));
                }
                if (alma)
                {
                    double ta = p.Num("ta"), ha = p.Num("ha"), sv = p.Num("sv"); int nl = Math.Max(1, p.Int("nl", 2)), nc = Math.Max(1, p.Int("nc", 2));
                    int lados = i && !(p["lados"] ?? "").StartsWith("1") ? 2 : 1;
                    if (ha > dd - 2 * tf - 20 + 0.01) r.Add(new CheckItem(CheckLevel.Erro, $"Tala de alma ({ha:0} mm) não cabe entre as mesas (livre {dd - 2 * tf - 20:0} mm, já com o raio/solda)."));
                    Nbr8800.CheckEdge(r, "Tala de alma, na altura", (ha - (nl - 1) * sv) / 2, b.D, ta);
                    Nbr8800.CheckEdge(r, "Tala de alma, ponta", e, b.D, ta);
                    if (nl > 1) Nbr8800.CheckSpacing(r, "Tala de alma, na altura", sv, b.D, ta);
                    if (nc > 1) Nbr8800.CheckSpacing(r, "Tala de alma, no comprimento", p.Num("sa"), b.D, ta);
                    if (ta * lados + 0.01 < tw) r.Add(new CheckItem(CheckLevel.Atencao, $"Talas de alma ({lados} × {Nbr8800.Mm(ta)}) mais finas que a alma ({Nbr8800.Mm(tw)})."));
                    if (nl * nc < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por lado em cada tala."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Talas de alma: {lados} × CH {Nbr8800.Mm(ta)} × {ha:0} × {SpliceLen(folga, nc, p.Num("sa"), e):0}"));
                }
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsSplice(Profile h)
        {
            var p = new ConnParams();
            PutHost(p, h);
            p["_forma"] = Forma(h);
            bool i = p["_forma"] != "U";
            double d = h?.D ?? 300, bf = h?.Bf ?? 150, tw = p.Num("_tw", 6), tf = p.Num("_tf", 10);
            var b = BoltBySize(i ? bf : bf * 2);
            double db = b?.D ?? 19.05, e = EdgeFor(db), s = R5(3 * db);
            p["paraf"] = b?.Name ?? "A325 3/4\"";
            p.Set("e", e); p.Set("folga", 5);
            p.Set("mesas", true); p.Set("tm", CommercialOr(tf)); p.Set("nm", d >= 400 ? 3 : 2); p.Set("sm", s);
            double gm = R10(bf * 0.55);
            if ((bf - gm) / 2 < Nbr8800.MinEdge(db)) gm = Math.Floor((bf - 2 * Nbr8800.MinEdge(db)) / 5) * 5;
            p.Set("gm", Math.Max(gm, 0));
            p.Set("alma", true); p.Set("ta", CommercialOr(Math.Max(6.3, i ? tw * 0.6 : tw)));
            p["lados"] = "2 lados";
            double livre = d - 2 * tf - 20;
            int nl = Math.Max(1, Math.Min(4, (int)Math.Floor((livre - 2 * e) / s) + 1));
            p.Set("nl", nl); p.Set("sv", s); p.Set("ha", Math.Min(Math.Floor(livre / 5) * 5, R10((nl - 1) * s + 2 * e)));
            p.Set("nc", 2); p.Set("sa", s);
            if (!i && bf - tw < 2 * Nbr8800.MinEdge(db) + 2) p.Set("mesas", false);   // U de aba curta: só a alma
            return p;
        }

        // ================================================================ EMENDA DE CANTONEIRA

        static ConnDef SpliceLDef()
        {
            var d = new ConnDef
            {
                Type = SpliceL, Title = "Emenda de cantoneira", Subtitle = "Duas cantoneiras alinhadas — chapa por dentro de cada aba ou cantoneira cobrejunta",
                Tip = "Os furos ficam no meio da parte livre da aba. Confira se a porca não bate na outra aba."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Tala", "var", "Solução", () => SpliceLVars, "Chapa em cada aba é a mais comum; a cobrejunta usa um pedaço de cantoneira menor por dentro."),
                FieldDef.Pick("Tala", "t", "Espessura", Thick, "Pelo menos a espessura da cantoneira."),
                FieldDef.Num("Tala", "w", "Largura da chapa", "mm", "Padrão: a parte livre da aba (aba − espessura − raio).").When(p => !(p["var"] ?? "").StartsWith("Cantoneira")),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Num("Parafusos", "n", "Parafusos de cada lado", "", "Em cada aba. Mínimo 2."),
                FieldDef.Num("Parafusos", "s", "Passo", "mm", "Mínimo 3 d."),
                FieldDef.Num("Parafusos", "e", "Distância à borda", "mm", "Do furo à ponta da tala e à ponta da cantoneira."),
                FieldDef.Num("Parafusos", "folga", "Folga entre as pontas", "mm", "Usada quando a emenda corta uma peça inteira."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                double a1 = p.Num("_d"), a2 = p.Num("_bf"), tl = p.Num("_tw"), t = p.Num("t"), e = p.Num("e"); int n = Math.Max(1, p.Int("n", 2));
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                if (a1 <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Cantoneira sem medidas.")); return r; }
                bool uma = (p["var"] ?? "").StartsWith("Chapa em uma");
                foreach (var aba in uma ? new[] { a1 } : new[] { a1, a2 }.Distinct())
                {
                    double livre = aba - tl;
                    Nbr8800.CheckEdge(r, $"Furo × borda da aba de {aba:0}", livre / 2, b.D, tl);
                    if (livre / 2 < b.D * 0.9 + 6) r.Add(new CheckItem(CheckLevel.Atencao, $"Aba de {aba:0} mm: furo perto do canto, a porca pode bater na outra aba."));
                }
                Nbr8800.CheckEdge(r, "Tala, ponta", e, b.D, t);
                if (n > 1) Nbr8800.CheckSpacing(r, "Tala", p.Num("s"), b.D, t);
                if (n < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por lado."));
                if (t + 0.01 < tl) r.Add(new CheckItem(CheckLevel.Atencao, "Tala mais fina que a cantoneira: use pelo menos a mesma espessura."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Comprimento da tala: {SpliceLen(p.Num("_folga", p.Num("folga")), n, p.Num("s"), e):0} mm"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsSpliceL(Profile h)
        {
            var p = new ConnParams();
            PutHost(p, h);
            p["_forma"] = "L";
            double a = Math.Min(h?.D ?? 76, h?.Bf ?? 76), t = h?.T ?? 6.35;
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith(a < 60 ? "A307 3/8" : a < 90 ? "A325 1/2" : "A325 5/8")) ?? BoltBySize(a);
            double db = b?.D ?? 12.7;
            p["var"] = SpliceLVars[0];
            p.Set("t", CommercialOr(t)); p.Set("w", Math.Floor((a - 2 * t) / 5) * 5);
            p["paraf"] = b?.Name ?? ""; p.Set("n", 2); p.Set("s", R5(3 * db)); p.Set("e", EdgeFor(db)); p.Set("folga", 5);
            return p;
        }

        // ================================================================ EMENDA DE TUBO COM FLANGES

        /// <summary>Posições dos parafusos do flange no plano da seção (x = largura, y = altura), a partir do centro do tubo.</summary>
        public static List<P2> FlangeBolts(ConnParams p)
        {
            var l = new List<P2>();
            double d = p.Num("_d"), bf = p.Num("_bf"), a = p.Num("a"); int n = p.Int("n", 4);
            if (p["_forma"] == "TC")
            {
                double rr = d / 2 + a;
                for (int k = 0; k < n; k++) { double ang = (2 * Math.PI * k + Math.PI) / Math.Max(1, n); l.Add(new P2(rr * Math.Cos(ang), rr * Math.Sin(ang))); }
                return l;
            }
            double x = bf / 2 + a, y = d / 2 + a;
            l.Add(new P2(-x, -y)); l.Add(new P2(x, -y)); l.Add(new P2(x, y)); l.Add(new P2(-x, y));
            if (n >= 6) { if (d >= bf) { l.Add(new P2(-x, 0)); l.Add(new P2(x, 0)); } else { l.Add(new P2(0, -y)); l.Add(new P2(0, y)); } }
            if (n >= 8) { if (d >= bf) { l.Add(new P2(0, -y)); l.Add(new P2(0, y)); } else { l.Add(new P2(-x, 0)); l.Add(new P2(x, 0)); } }
            return l;
        }

        static ConnDef SpliceTubeDef()
        {
            var d = new ConnDef
            {
                Type = SpliceTube, Title = "Emenda de tubo com flanges", Subtitle = "Tubo quadrado, retangular ou circular — chapa de topo soldada em cada ponta, parafusada",
                Tip = "A aba é a distância da face do tubo ao eixo do parafuso: deixe espaço para a chave e para o filete de solda."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Flange", "t", "Espessura", Thick, "Pelo menos a parede do tubo; usual 2 × a parede."),
                FieldDef.Num("Flange", "a", "Aba (face do tubo → parafuso)", "mm", "Espaço para a chave + filete."),
                FieldDef.Num("Flange", "e", "Parafuso → borda do flange", "mm", ""),
                FieldDef.Check("Flange", "fechado", "Flange inteiro (veda o tubo)", "Desmarcado: furo central de passagem."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Num("Parafusos", "n", "Quantidade", "", "Quadrado/retangular: 4, 6 ou 8. Circular: igualmente espaçados."),
                FieldDef.Num("Solda", "perna", "Perna do filete tubo × flange", "mm", "Em toda a volta."),
                FieldDef.Pick("Nervuras", "nerv", "Nervuras", () => TubeRibVars, "Chapas triangulares entre o tubo e o flange."),
                FieldDef.Pick("Nervuras", "tn", "Espessura da nervura", Thick, "").When(p => !(p["nerv"] ?? "").StartsWith("Nenhuma")),
                FieldDef.Num("Nervuras", "hn", "Altura da nervura", "mm", "Ao longo do tubo.").When(p => !(p["nerv"] ?? "").StartsWith("Nenhuma")),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                double tt = p.Num("_tw"), t = p.Num("t"), a = p.Num("a"), e = p.Num("e"), perna = p.Num("perna"); int n = p.Int("n", 4);
                bool tc = p["_forma"] == "TC";
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Tubo sem medidas.")); return r; }
                if (!tc && n != 4 && n != 6 && n != 8) { r.Add(new CheckItem(CheckLevel.Erro, "Tubo quadrado/retangular: use 4, 6 ou 8 parafusos.")); return r; }
                if (tc && n < 3) { r.Add(new CheckItem(CheckLevel.Erro, "Flange circular: use pelo menos 3 parafusos (usual 4 ou mais).")); return r; }
                Nbr8800.CheckEdge(r, "Parafuso × borda do flange", e, b.D, t);
                var pts = FlangeBolts(p); double min = double.MaxValue;
                for (int i = 0; i < pts.Count; i++) for (int j = i + 1; j < pts.Count; j++) min = Math.Min(min, Math.Sqrt(Math.Pow(pts[i].X - pts[j].X, 2) + Math.Pow(pts[i].Y - pts[j].Y, 2)));
                Nbr8800.CheckSpacing(r, "Entre parafusos", min, b.D, t, false);
                if (a < 1.5 * b.D + perna) r.Add(new CheckItem(CheckLevel.Atencao, $"Aba de {a:0} mm: pouco espaço para a chave entre o parafuso e o tubo (use ≥ {R5(1.5 * b.D + perna):0} mm)."));
                if (t + 0.01 < tt) r.Add(new CheckItem(CheckLevel.Atencao, "Flange mais fino que a parede do tubo."));
                double fmin = Nbr8800.MinFillet(Math.Min(t, tt));
                if (perna + 0.01 < fmin) r.Add(new CheckItem(CheckLevel.Atencao, $"Filete de {perna:0.#} mm menor que o mínimo de {fmin:0} mm.", "NBR 8800 Tab. 10"));
                r.Add(new CheckItem(CheckLevel.Ok, tc ? $"Flange Ø{p.Num("_d") + 2 * (a + e):0} × {Nbr8800.Mm(t)}, {n} parafusos {b.Name}"
                                                      : $"Flange {p.Num("_bf") + 2 * (a + e):0} × {p.Num("_d") + 2 * (a + e):0} × {Nbr8800.Mm(t)}, {n} parafusos {b.Name}"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsSpliceTube(Profile h)
        {
            var p = new ConnParams();
            PutHost(p, h);
            p["_forma"] = Forma(h);
            if (h != null && h.Shape == ShapeKind.TC) p.Set("_bf", h.D);
            double lado = Math.Max(h?.D ?? 100, h?.Bf ?? 100), tt = h?.T ?? 3;
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith(lado <= 80 ? "A325 1/2" : lado <= 150 ? "A325 5/8" : "A325 3/4")) ?? BoltBySize(lado);
            double db = b?.D ?? 15.88;
            double perna = Math.Max(Nbr8800.MinFillet(tt), Math.Ceiling(tt));
            p.Set("t", CommercialOr(Math.Max(8, 2 * tt))); p.Set("a", R5(1.5 * db + perna)); p.Set("e", EdgeFor(db)); p.Set("fechado", true);
            p["paraf"] = b?.Name ?? ""; p.Set("n", 4); p.Set("perna", perna);
            p["nerv"] = TubeRibVars[0]; p.Set("tn", CommercialOr(Math.Max(6.3, tt))); p.Set("hn", R10(Math.Max(60, lado * 0.6)));
            return p;
        }

        // ================================================================ CONSOLO

        static void BracketFields(List<FieldDef> f, Func<ConnParams, bool> when)
        {
            FieldDef W(FieldDef x) => when == null ? x : x.When(when);
            f.Add(W(FieldDef.Num("Assento", "L", "Comprimento do assento", "mm", "Da face do apoio até a ponta.")));
            f.Add(W(FieldDef.Num("Assento", "w", "Largura do assento", "mm", "Padrão: mesa da viga + 20 mm.")));
            f.Add(W(FieldDef.Pick("Assento", "t", "Espessura do assento", Thick, "")));
            f.Add(W(FieldDef.Pick("Nervuras", "nn", "Nervuras", () => new[] { "1", "2" }, "Com assento largo use 2.")));
            f.Add(W(FieldDef.Pick("Nervuras", "tn", "Espessura da nervura", Thick, "Pelo menos a alma da viga.")));
            f.Add(W(FieldDef.Num("Nervuras", "hn", "Altura no apoio", "mm", "Altura da nervura junto ao pilar.")));
            f.Add(W(FieldDef.Num("Nervuras", "hp", "Altura na ponta", "mm", "Altura da nervura na ponta do assento.")));
            f.Add(W(FieldDef.Pick("Fixação da viga", "parafc", "Parafuso", BoltNames, "Prende a mesa inferior da viga no assento.")));
            f.Add(W(FieldDef.Pick("Fixação da viga", "np", "Quantidade", () => new[] { "2", "4" }, "")));
            f.Add(W(FieldDef.Num("Fixação da viga", "gp", "Gabarito (na largura)", "mm", "Distância entre as duas filas.")));
            f.Add(W(FieldDef.Num("Fixação da viga", "xp", "Do apoio ao 1º parafuso", "mm", "Medido da face do pilar/inserto.")));
            f.Add(W(FieldDef.Num("Fixação da viga", "sp", "Passo (com 4 parafusos)", "mm", "")));
            f.Add(W(FieldDef.Check("Fixação da viga", "oblongo", "Furos oblongos no assento", "Para ajuste de montagem: sai na descrição da chapa.")));
        }

        static void BracketChecks(List<CheckItem> r, ConnParams p, string apoio)
        {
            var b = Catalog.FindBolt(p["parafc"]);
            if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso de fixação da viga.")); return; }
            double L = p.Num("L"), w = p.Num("w"), t = p.Num("t"), gp = p.Num("gp"), xp = p.Num("xp"), folga = p.Num("folga");
            double bf = p.Num("_bf"), tw = p.Num("_tw"), tf = p.Num("_tf"), face = p.Num("_face");
            bool quatro = p["np"] == "4"; double ult = xp + (quatro ? p.Num("sp") : 0);
            if (face > 0 && w > face + 0.01) r.Add(new CheckItem(CheckLevel.Erro, $"Assento de {w:0} mm mais largo que a face do {apoio} ({face:0} mm)."));
            Nbr8800.CheckEdge(r, "Assento, lateral", (w - gp) / 2, b.D, t);
            Nbr8800.CheckEdge(r, "Assento, ponta", L - ult, b.D, t);
            Nbr8800.CheckEdge(r, "Mesa da viga, lateral", (bf - gp) / 2, b.D, tf);
            Nbr8800.CheckEdge(r, "Mesa da viga, ponta", xp - folga, b.D, tf);
            if (quatro) Nbr8800.CheckSpacing(r, "Fixação da viga", p.Num("sp"), b.D, t);
            if ((gp - tw) / 2 < b.D + 8) r.Add(new CheckItem(CheckLevel.Atencao, "Furos muito perto da alma da viga: sem espaço para a porca."));
            if (p.Num("tn") + 0.01 < tw) r.Add(new CheckItem(CheckLevel.Atencao, "Nervura mais fina que a alma da viga."));
            if (p.Num("hp") > p.Num("hn")) r.Add(new CheckItem(CheckLevel.Atencao, "Nervura mais alta na ponta que no apoio: confira."));
            if (p.Num("hn") < L * 0.5) r.Add(new CheckItem(CheckLevel.Atencao, "Nervura baixa para o balanço do assento (use altura ≥ metade do comprimento)."));
            double f = Nbr8800.MinFillet(Math.Min(t, p.Num("tn")));
            r.Add(new CheckItem(CheckLevel.Ok, $"Solda do assento e das nervuras no {apoio}: filete mínimo {f:0} mm", "NBR 8800 Tab. 10"));
        }

        static void BracketDefaults(ConnParams p, Profile beam)
        {
            double bf = beam?.Bf ?? 150, tw = p.Num("_tw", 6), tf = p.Num("_tf", 10);
            var b = BoltBySize(bf);
            double db = b?.D ?? 19.05, e = EdgeFor(db);
            p["parafc"] = b?.Name ?? ""; p["np"] = "2";
            p.Set("xp", 10 + e + 5); p.Set("sp", R5(3 * db));
            p.Set("L", R10(10 + 2 * e + 5 + 40)); p.Set("w", R10(bf + 20)); p.Set("t", CommercialOr(Math.Max(9.5, tf)));
            double gp = R10(bf * 0.55);
            if ((bf - gp) / 2 < Nbr8800.MinEdge(db)) gp = Math.Floor((bf - 2 * Nbr8800.MinEdge(db)) / 5) * 5;
            p.Set("gp", Math.Max(gp, 0));
            p["nn"] = bf > 200 ? "2" : "1"; p.Set("tn", CommercialOr(Math.Max(6.3, tw)));
            p.Set("hn", R10(Math.Max(120, p.Num("L")))); p.Set("hp", 30);
            p.Set("oblongo", false);
        }

        static ConnDef BracketDef()
        {
            var d = new ConnDef
            {
                Type = Bracket, Title = "Consolo", Subtitle = "Apoio de viga em pilar — chapa de assento com nervura, soldadas no pilar",
                Tip = "A viga apoia no assento e é presa por parafusos na mesa inferior. O programa não cria o enrijecedor do pilar: confira."
            };
            d.Fields.Add(FieldDef.Num("Assento", "folga", "Folga viga × pilar", "mm", "Entre a ponta da viga e a face do pilar. Usual 10 mm."));
            BracketFields(d.Fields, null);
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Viga sem medidas.")); return r; }
                BracketChecks(r, p, "pilar");
                r.Add(new CheckItem(CheckLevel.Ok, "Confira o enrijecedor do pilar na altura do assento (o programa não cria)."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsBracket(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            p.Set("folga", 10);
            BracketDefaults(p, beam);
            p.Set("encurtar", true);
            return p;
        }

        // ================================================================ TUBO COM CHAPA DE PONTA

        /// <summary>Até onde a chapa de ponta passa da ponta do tubo: recuo + borda + colunas + borda.</summary>
        public static double TubePlateOut(ConnParams p) =>
            ((p["var"] ?? "").StartsWith("Chapa sobreposta") ? p.Num("tp") : 0) + p.Num("c") + 2 * p.Num("e") + Math.Max(0, p.Int("nc", 2) - 1) * p.Num("s");

        static ConnDef TubePlateDef()
        {
            var d = new ConnDef
            {
                Type = TubePlate, Title = "Tubo com chapa de ponta", Subtitle = "Contravento, escora ou diagonal em tubo — chapa na ponta parafusada numa gusset soldada no apoio",
                Tip = "No rasgo, a chapa atravessa o tubo e é soldada dos dois lados. A gusset fica no plano do tubo e do apoio."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa de ponta", "var", "Solução", () => TubePlateVars, "Sobreposta: o tubo é fechado por uma tampa e a chapa é soldada nela. Ponta amassada: só tubo redondo, sem chapa de ponta."),
                FieldDef.Pick("Chapa de ponta", "tp", "Espessura", Thick, "").When(p => !IsTubeFlat(p)),
                FieldDef.Num("Chapa de ponta", "wp", "Largura", "mm", "No rasgo, maior que o tubo para ter onde soldar. Ponta amassada: largura da ponta achatada (cerca de 1,5 Ø)."),
                FieldDef.Num("Chapa de ponta", "lr", "Comprimento do rasgo", "mm", "Trecho da chapa dentro do tubo (soldado).").When(p => (p["var"] ?? "").StartsWith("Chapa no rasgo")),
                FieldDef.Num("Chapa de ponta", "folgar", "Folga do rasgo", "mm", "Largura do rasgo = espessura + folga.").When(p => (p["var"] ?? "").StartsWith("Chapa no rasgo")),
                FieldDef.Num("Chapa de ponta", "trans", "Transição do amassado", "mm", "Trecho em que o tubo passa de redondo a achatado (cerca de 1,5 Ø).").When(IsTubeFlat),
                FieldDef.Num("Chapa de ponta", "c", "Da ponta do tubo à gusset", "mm", "Espaço livre entre a ponta do tubo e a borda da gusset."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Num("Parafusos", "nl", "Linhas (na largura)", "", ""),
                FieldDef.Num("Parafusos", "nc", "Colunas (no comprimento)", "", ""),
                FieldDef.Num("Parafusos", "s", "Passo", "mm", "Vale nas duas direções."),
                FieldDef.Num("Parafusos", "e", "Distância à borda", "mm", ""),
                FieldDef.Pick("Gusset", "tg", "Espessura da gusset", Thick, ""),
                FieldDef.Num("Gusset", "wg", "Largura no apoio", "mm", "Comprimento soldado no apoio."),
                FieldDef.Num("Gusset", "dist", "Da ponta da chapa ao apoio", "mm", "Usado para ajustar o comprimento do tubo na primeira vez."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                bool rasgo = (p["var"] ?? "").StartsWith("Chapa no rasgo");
                double tp = p.Num("tp"), wp = p.Num("wp"), e = p.Num("e"), s = p.Num("s"), tt = p.Num("_tw"); int nl = Math.Max(1, p.Int("nl", 2)), nc = Math.Max(1, p.Int("nc", 2));
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Tubo sem medidas.")); return r; }
                if (IsTubeFlat(p))
                {
                    // ponta amassada: a "chapa" é a própria parede do tubo dobrada (2 t)
                    if (p["_forma"] != "TC") { r.Add(new CheckItem(CheckLevel.Erro, "Ponta amassada é só para tubo redondo.")); return r; }
                    double t2 = 2 * tt;
                    Nbr8800.CheckEdge(r, "Ponta amassada, lateral", (wp - (nl - 1) * s) / 2, b.D, t2);
                    Nbr8800.CheckEdge(r, "Ponta amassada, ponta", e, b.D, t2);
                    if (nl > 1 || nc > 1) Nbr8800.CheckSpacing(r, "Parafusos", s, b.D, Math.Min(t2, p.Num("tg")));
                    if (nl > 1) r.Add(new CheckItem(CheckLevel.Atencao, "Ponta amassada: use uma linha só de parafusos, no eixo do tubo."));
                    if (wp > Math.PI * p.Num("_d") / 2 + 1) r.Add(new CheckItem(CheckLevel.Erro, $"Largura amassada de {wp:0} mm maior que meia circunferência do tubo ({Math.PI * p.Num("_d") / 2:0} mm)."));
                    if (p.Num("tg") + 0.01 < t2) r.Add(new CheckItem(CheckLevel.Atencao, $"Gusset mais fina que a parede dobrada do tubo (2 × {tt:0.##} mm)."));
                    r.Add(new CheckItem(CheckLevel.Atencao, $"O comprimento de corte do tubo na lista NÃO inclui a ponta amassada: acrescente {TubePlateOut(p):0} mm nesta ponta."));
                    r.Add(new CheckItem(CheckLevel.Ok, "Resistência da ponta amassada (seção líquida e esmagamento): conferir fora do programa."));
                    if (p.Num("_cos") > 0.94) r.Add(new CheckItem(CheckLevel.Atencao, "Barra quase paralela ao apoio: a gusset fica muito longa."));
                    return r;
                }
                double larg = p.Num("_larg", Math.Max(p.Num("_d"), p.Num("_bf")));
                if (rasgo && wp < larg + 30 - 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Chapa de {wp:0} mm estreita para o tubo de {larg:0} mm: deixe pelo menos 15 mm de cada lado para a solda."));
                Nbr8800.CheckEdge(r, "Chapa de ponta, lateral", (wp - (nl - 1) * s) / 2, b.D, tp);
                Nbr8800.CheckEdge(r, "Chapa de ponta, ponta", e, b.D, tp);
                if (nl > 1 || nc > 1) Nbr8800.CheckSpacing(r, "Parafusos", s, b.D, Math.Min(tp, p.Num("tg")));
                if (nl * nc < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por ligação."));
                double perna = Nbr8800.MinFillet(Math.Min(tp, tt));
                if (rasgo)
                {
                    if (p.Num("lr") < Math.Max(40, 4 * perna)) r.Add(new CheckItem(CheckLevel.Atencao, "Solda curta: comprimento mínimo de filete 40 mm (e 4 × a perna)."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Rasgo no tubo: {tp + p.Num("folgar"):0.#} × {p.Num("lr"):0} mm; filete mínimo {perna:0} mm nos dois lados", "NBR 8800 Tab. 10"));
                }
                else r.Add(new CheckItem(CheckLevel.Ok, $"Tampa CH {Nbr8800.Mm(tp)} na ponta do tubo; filete mínimo {perna:0} mm", "NBR 8800 Tab. 10"));
                if (p.Num("_cos") > 0.94) r.Add(new CheckItem(CheckLevel.Atencao, "Barra quase paralela ao apoio: a gusset fica muito longa."));
                if (p.Num("tg") + 0.01 < tp) r.Add(new CheckItem(CheckLevel.Atencao, "Gusset mais fina que a chapa de ponta."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsTubePlate(Profile tube)
        {
            var p = new ConnParams();
            PutHost(p, tube);
            p["_forma"] = Forma(tube);
            if (tube != null && tube.Shape == ShapeKind.TC) p.Set("_bf", tube.D);
            double lado = Math.Max(tube?.D ?? 80, tube?.Bf ?? 80), tt = tube?.T ?? 3;
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith(lado <= 100 ? "A325 5/8" : "A325 3/4")) ?? BoltBySize(lado);
            double db = b?.D ?? 15.88, e = EdgeFor(db), s = R5(3 * db);
            p["var"] = TubePlateVars[0];
            double tp = CommercialOr(Math.Max(8, 2 * tt));
            p.Set("tp", tp); p.Set("wp", R10(Math.Max(lado + 40, s + 2 * e))); p.Set("lr", R10(Math.Max(80, lado))); p.Set("folgar", 2); p.Set("c", 20);
            p["paraf"] = b?.Name ?? ""; p.Set("nl", 2); p.Set("nc", 2); p.Set("s", s); p.Set("e", e);
            p.Set("tg", tp); p.Set("wg", R10(p.Num("wp") + 100)); p.Set("dist", 25);
            p.Set("trans", R10(1.5 * lado));
            p.Set("encurtar", true);
            return p;
        }

        // ================================================================ INSERTO EM CONCRETO

        static ConnDef InsertDef()
        {
            var d = new ConnDef
            {
                Type = Insert, Title = "Inserto — viga metálica em concreto", Subtitle = "Chapa com barras de ancoragem embutida no concreto; a viga chega por chapa simples ou consolo",
                Tip = "O inserto é peça da obra civil: sai com marca própria. A ancoragem no concreto não é calculada pelo programa."
            };
            bool Cons(ConnParams p) => (p["apoio"] ?? "").StartsWith("Consolo");
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Inserto", "folga", "Folga viga × inserto", "mm", "Usual 10 mm."),
                FieldDef.Num("Inserto", "hi", "Altura da chapa", "mm", ""),
                FieldDef.Num("Inserto", "wi", "Largura da chapa", "mm", ""),
                FieldDef.Pick("Inserto", "ti", "Espessura da chapa", Thick, ""),
                FieldDef.Num("Inserto", "dy", "Centro da chapa abaixo do eixo da viga", "mm", "0 = centrada na viga. Com consolo, desça a chapa."),
                FieldDef.Pick("Ancoragem", "anc", "Tipo", () => InsertAnchors, "Barra com gancho (CA-50), pino com cabeça (stud) ou barra reta soldada."),
                FieldDef.Num("Ancoragem", "da", "Diâmetro", "mm", ""),
                FieldDef.Num("Ancoragem", "la", "Comprimento reto", "mm", "A partir da face de trás da chapa."),
                FieldDef.Num("Ancoragem", "lg", "Gancho", "mm", "").When(p => (p["anc"] ?? "").StartsWith("Barra com gancho")),
                FieldDef.Num("Ancoragem", "nx", "Quantidade na largura", "", ""),
                FieldDef.Num("Ancoragem", "ny", "Quantidade na altura", "", ""),
                FieldDef.Num("Ancoragem", "eb", "Barra → borda da chapa", "mm", ""),
                FieldDef.Num("Ancoragem", "esp", "Espessura da peça de concreto", "mm", "Para conferir o cobrimento no fundo. 0 = não conferir."),
                FieldDef.Pick("Apoio da viga", "apoio", "Solução", () => InsertSupports, "Chapa simples parafusada na alma, ou consolo soldado no inserto."),
                FieldDef.Pick("Apoio da viga", "ts", "Espessura da chapa simples", Thick, "").When(p => !Cons(p)),
                FieldDef.Num("Apoio da viga", "ws", "Largura da chapa simples", "mm", "Da face do inserto para a viga.").When(p => !Cons(p)),
                FieldDef.Num("Apoio da viga", "hs", "Altura da chapa simples", "mm", "").When(p => !Cons(p)),
                FieldDef.Pick("Apoio da viga", "paraf", "Parafuso", BoltNames, "").When(p => !Cons(p)),
                FieldDef.Num("Apoio da viga", "nl", "Parafusos (na altura)", "", "").When(p => !Cons(p)),
                FieldDef.Num("Apoio da viga", "sv", "Passo", "mm", "").When(p => !Cons(p)),
                FieldDef.Num("Apoio da viga", "e", "Distância à borda", "mm", "").When(p => !Cons(p)),
            });
            BracketFields(d.Fields, Cons);
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double dd = p.Num("_d"), tf = p.Num("_tf"), tw = p.Num("_tw"), da = p.Num("da"), eb = p.Num("eb"), hi = p.Num("hi"), wi = p.Num("wi");
                int nx = Math.Max(1, p.Int("nx", 2)), ny = Math.Max(1, p.Int("ny", 2));
                if (dd <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Viga sem medidas.")); return r; }
                if (da <= 0 || nx * ny < 1) { r.Add(new CheckItem(CheckLevel.Erro, "Informe o diâmetro e a quantidade das barras de ancoragem.")); return r; }
                if (eb < 2 * da) r.Add(new CheckItem(CheckLevel.Atencao, $"Barra a {eb:0} mm da borda da chapa: use pelo menos 2 Ø = {2 * da:0} mm."));
                double sx = nx > 1 ? (wi - 2 * eb) / (nx - 1) : 0, sy = ny > 1 ? (hi - 2 * eb) / (ny - 1) : 0;
                if ((nx > 1 && sx < 4 * da) || (ny > 1 && sy < 4 * da)) r.Add(new CheckItem(CheckLevel.Atencao, $"Barras a menos de 4 Ø ({4 * da:0} mm) uma da outra."));
                if (wi - 2 * eb < 0 || hi - 2 * eb < 0) r.Add(new CheckItem(CheckLevel.Erro, "Chapa do inserto pequena para as bordas das barras."));
                double esp = p.Num("esp");
                if (esp > 0 && p.Num("ti") + p.Num("la") + 30 > esp + 0.01)
                    r.Add(new CheckItem(CheckLevel.Erro, $"Barra de {p.Num("la"):0} mm não cabe na peça de concreto de {esp:0} mm com 30 mm de cobrimento no fundo."));
                if (Cons(p))
                {
                    p.Set("_face", wi);
                    BracketChecks(r, p, "inserto");
                }
                else
                {
                    var b = Catalog.FindBolt(p["paraf"]);
                    if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                    double ts = p.Num("ts"), ws = p.Num("ws"), hs = p.Num("hs"), e = p.Num("e"), sv = p.Num("sv"); int nl = Math.Max(1, p.Int("nl", 2));
                    if (hs > dd - 2 * tf - 20 + 0.01) r.Add(new CheckItem(CheckLevel.Erro, $"Chapa simples ({hs:0} mm) não cabe entre as mesas da viga (livre {dd - 2 * tf - 20:0} mm)."));
                    if (hs > hi + 0.01) r.Add(new CheckItem(CheckLevel.Erro, "Chapa simples mais alta que a chapa do inserto."));
                    Nbr8800.CheckEdge(r, "Chapa simples, na altura", (hs - (nl - 1) * sv) / 2, b.D, ts);
                    Nbr8800.CheckEdge(r, "Chapa simples, ponta", e, b.D, ts);
                    Nbr8800.CheckEdge(r, "Furo × ponta da viga", ws - e - p.Num("folga"), b.D, tw);
                    if (nl > 1) Nbr8800.CheckSpacing(r, "Chapa simples", sv, b.D, ts);
                    if (nl < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por ligação."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Solda chapa simples × inserto: filete mínimo {Nbr8800.MinFillet(Math.Min(ts, p.Num("ti"))):0} mm dos dois lados", "NBR 8800 Tab. 10"));
                }
                r.Add(new CheckItem(CheckLevel.Atencao, "A ancoragem no concreto não é calculada pelo programa: dimensione as barras à parte."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsInsert(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            double d = beam?.D ?? 300, bf = beam?.Bf ?? 150, tw = p.Num("_tw", 6), tf = p.Num("_tf", 10);
            var b = BoltBySize(bf);
            double db = b?.D ?? 19.05, e = EdgeFor(db), s = R5(3 * db);
            p.Set("folga", 10);
            double livre = d - 2 * tf - 20;
            int nl = Math.Max(2, Math.Min(5, (int)Math.Floor((livre - 2 * e) / s) + 1));
            double hs = Math.Min(Math.Floor(livre / 5) * 5, R10((nl - 1) * s + 2 * e));
            p["apoio"] = InsertSupports[0];
            p.Set("ts", CommercialOr(Math.Max(8, tw))); p.Set("ws", R10(10 + 2 * e + 5)); p.Set("hs", hs);
            p["paraf"] = b?.Name ?? ""; p.Set("nl", nl); p.Set("sv", s); p.Set("e", e);
            p.Set("hi", R10(Math.Max(d + 100, hs + 100))); p.Set("wi", R10(Math.Max(200, bf + 60))); p.Set("ti", CommercialOr(12.5)); p.Set("dy", 0);
            p["anc"] = InsertAnchors[0]; p.Set("da", 12.5); p.Set("la", 300); p.Set("lg", 100);
            p.Set("nx", 2); p.Set("ny", d > 350 ? 3 : 2); p.Set("eb", 40); p.Set("esp", 0);
            BracketDefaults(p, beam);
            p.Set("encurtar", true);
            return p;
        }
    }
}
