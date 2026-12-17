using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Ligações da 2.11 (proposta aprovada em 16/12/2026): consolo em toco de perfil, viga apoiada em concreto,
    /// flange avulso, tubo de ponta amassada (variante do tubo com chapa) e travejamento de perfis paralelos.
    /// Só verificações construtivas. Chumbadores: os mesmos mínimos da placa de base. Passo das presilhas: a regra
    /// das presilhas da treliça (TieRule), por decisão do dono.
    /// </summary>
    public static partial class ConnectionDefs
    {
        public const string StubBracket = "CONSOLO_TOCO";
        public const string BeamOnConcrete = "VIGA_CONCRETO";
        public const string Flange = "FLANGE";
        public const string Batten = "TRAVEJAMENTO";

        public const string TubeFlat = "Ponta amassada (sem chapa)";
        public static bool IsTubeFlat(ConnParams p) => (p["var"] ?? "").StartsWith("Ponta amassada");

        /// <summary>
        /// Valores iniciais que dependem da solução escolhida no cartão, antes de a janela abrir.
        /// Ponta amassada: uma linha só de parafusos, no eixo do tubo (decisão do dono, 17/12/2026).
        /// </summary>
        public static void VariantDefaults(string type, ConnParams p)
        {
            if (type == TubePlate && IsTubeFlat(p)) p.Set("nl", 1);
        }

        public static readonly string[] FlangeShapes = { "Redondo", "Retangular" };
        public static readonly string[] FlangeOpenings = { "Cego (sem abertura)", "Vazado (tubo redondo)" };
        public static readonly string[] BattenVars = { "Presilhas", "Treliçado simples", "Treliçado em X" };
        public static readonly string[] BattenFaces = { "Duas faces", "Uma face" };
        public static readonly string[] Bearings = { "Fixo", "Deslizante (furos oblongos na mesa da viga)" };

        static ConnDef Get211(string type)
        {
            switch (type)
            {
                case StubBracket: return StubBracketDef();
                case BeamOnConcrete: return BeamOnConcreteDef();
                case Flange: return FlangeDef();
                case Batten: return BattenDef();
                default: return Get212(type);
            }
        }

        static string Title211(string type) =>
            type == StubBracket ? "Consolo em toco de perfil" : type == BeamOnConcrete ? "Viga apoiada em concreto"
            : type == Flange ? "Flange" : type == Batten ? "Travejamento" : Title212(type);

        // ================================================================ CONSOLO EM TOCO DE PERFIL

        static ConnDef StubBracketDef()
        {
            var d = new ConnDef
            {
                Type = StubBracket, Title = "Consolo em toco de perfil", Subtitle = "Apoio de viga em pilar — pedaço de perfil I soldado no pilar",
                Tip = "A viga apoia na mesa de cima do toco e é presa por parafusos na mesa inferior. Resistência do toco, da solda e do pilar: conferir fora do programa."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Prof("Toco", "perfilToco", "Perfil do toco", "Perfil I/H. Padrão: o da viga."),
                FieldDef.Num("Toco", "L", "Comprimento do toco", "mm", "Da face do pilar até a ponta."),
                FieldDef.Num("Toco", "folga", "Folga viga × pilar", "mm", "Entre a ponta da viga e a face do pilar."),
                FieldDef.Pick("Fixação da viga", "parafc", "Parafuso", BoltNames, "Prende a mesa inferior da viga na mesa do toco."),
                FieldDef.Pick("Fixação da viga", "np", "Quantidade", () => new[] { "2", "4" }, ""),
                FieldDef.Num("Fixação da viga", "gp", "Gabarito (na largura)", "mm", "Distância entre as duas filas."),
                FieldDef.Num("Fixação da viga", "xp", "Do pilar ao 1º parafuso", "mm", "Medido da face do pilar."),
                FieldDef.Num("Fixação da viga", "sp", "Passo (com 4 parafusos)", "mm", ""),
                FieldDef.Check("Enrijecedores", "enrToco", "Enrijecedor no toco", "Par de chapas entre as mesas do toco, sob a reação da viga."),
                FieldDef.Pick("Enrijecedores", "te", "Espessura (toco)", Thick, "").When(p => p.Bool("enrToco")),
                FieldDef.Check("Enrijecedores", "enrPilar", "Enrijecedores no pilar", "Dois pares entre as mesas do pilar, na altura das mesas do toco. Só quando o toco chega na mesa de um pilar I/H."),
                FieldDef.Pick("Enrijecedores", "tep", "Espessura (pilar)", Thick, "").When(p => p.Bool("enrPilar")),
                FieldDef.Num("Solda", "perna", "Filete toco × pilar", "mm", "Em todo o contorno do toco."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var toco = Catalog.Find(p["perfilToco"]);
                var b = Catalog.FindBolt(p["parafc"]);
                if (toco == null || toco.Shape != ShapeKind.I) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha um perfil I/H para o toco.")); return r; }
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso de fixação da viga.")); return r; }
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Viga sem medidas.")); return r; }
                double L = p.Num("L"), gp = p.Num("gp"), xp = p.Num("xp"), folga = p.Num("folga"), bf = p.Num("_bf"), tf = p.Num("_tf"), tw = p.Num("_tw"), face = p.Num("_face");
                bool quatro = p["np"] == "4"; double ult = xp + (quatro ? p.Num("sp") : 0);
                if (face > 0 && toco.Bf > face + 0.01) r.Add(new CheckItem(CheckLevel.Erro, $"Toco com mesa de {toco.Bf:0} mm mais largo que a face do pilar ({face:0} mm)."));
                Nbr8800.CheckEdge(r, "Mesa do toco, lateral", (toco.Bf - gp) / 2, b.D, toco.Tf);
                // ponta do toco: só o mínimo (o toco passa dos parafusos de propósito, para receber o enrijecedor)
                if (L - ult + 0.01 < Nbr8800.MinEdge(b.D)) r.Add(new CheckItem(CheckLevel.Erro, $"Mesa do toco, ponta: borda {Nbr8800.Mm(L - ult)} < mínimo {Nbr8800.Mm(Nbr8800.MinEdge(b.D))}", "NBR 8800 Tab. 14"));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Mesa do toco, ponta: borda {Nbr8800.Mm(L - ult)} (mín. {Nbr8800.Mm(Nbr8800.MinEdge(b.D))})", "Tab. 14"));
                Nbr8800.CheckEdge(r, "Mesa da viga, lateral", (bf - gp) / 2, b.D, tf);
                Nbr8800.CheckEdge(r, "Mesa da viga, ponta", xp - folga, b.D, tf);
                if (quatro) Nbr8800.CheckSpacing(r, "Fixação da viga", p.Num("sp"), b.D, Math.Min(tf, toco.Tf));
                if ((gp - Math.Max(tw, toco.Tw)) / 2 < b.D + 8) r.Add(new CheckItem(CheckLevel.Atencao, "Furos muito perto da alma: sem espaço para a porca."));
                double f = Nbr8800.MinFillet(Math.Min(toco.Tf, toco.Tw));
                if (p.Num("perna") + 0.01 < f) r.Add(new CheckItem(CheckLevel.Atencao, $"Filete de {p.Num("perna"):0} mm menor que o mínimo de {f:0} mm para a espessura do toco.", "NBR 8800 Tab. 10"));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Solda toco × pilar: filete {p.Num("perna"):0} mm em todo o contorno (mín. {f:0} mm)", "NBR 8800 Tab. 10"));
                if (!p.Bool("enrPilar")) r.Add(new CheckItem(CheckLevel.Ok, "Sem enrijecedor no pilar: confira a mesa e a alma do pilar na altura das mesas do toco."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsStubBracket(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            double bf = beam?.Bf ?? 150;
            var toco = beam != null && beam.Shape == ShapeKind.I ? beam : Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.I && x.Bf >= bf);
            p["perfilToco"] = toco?.Name ?? "";
            var b = BoltBySize(Math.Min(bf, toco?.Bf ?? bf));
            double db = b?.D ?? 19.05, e = EdgeFor(db);
            p.Set("folga", 15);
            p["parafc"] = b?.Name ?? ""; p["np"] = "2";
            p.Set("xp", 15 + e + 5); p.Set("sp", R5(3 * db));
            p.Set("L", Math.Max(260, R10(15 + 2 * e + 5 + 60)));
            double bmin = Math.Min(bf, toco?.Bf ?? bf);
            double gp = R10(bmin * 0.55);
            if ((bmin - gp) / 2 < Nbr8800.MinEdge(db)) gp = Math.Floor((bmin - 2 * Nbr8800.MinEdge(db)) / 5) * 5;
            p.Set("gp", Math.Max(gp, 0));
            p.Set("enrToco", true); p.Set("te", CommercialOr(Math.Max(6.3, toco?.Tw ?? 6.3)));
            p.Set("enrPilar", false); p.Set("tep", CommercialOr(Math.Max(9.5, toco?.Tf ?? 9.5)));
            p.Set("perna", Math.Max(6, Nbr8800.MinFillet(Math.Min(toco?.Tf ?? 10, toco?.Tw ?? 6))));
            p.Set("encurtar", true);
            return p;
        }

        // ================================================================ VIGA APOIADA EM CONCRETO

        static ConnDef BeamOnConcreteDef()
        {
            var d = new ConnDef
            {
                Type = BeamOnConcrete, Title = "Viga apoiada em concreto", Subtitle = "Viga metálica sobre viga, pilar ou parede de concreto — chapa de apoio, graute e chumbadores",
                Tip = "O topo do concreto fica abaixo da viga: chapa + graute. Chumbadores com os mesmos mínimos da placa de base. A ancoragem no concreto não é calculada."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Chapa de apoio", "Lc", "Comprimento (ao longo da viga)", "mm", "Comprimento de apoio da viga."),
                FieldDef.Num("Chapa de apoio", "w", "Largura", "mm", "Padrão: mesa da viga + sobras para os chumbadores."),
                FieldDef.Pick("Chapa de apoio", "t", "Espessura", Thick, ""),
                FieldDef.Num("Chapa de apoio", "recuo", "Recuo da ponta da viga", "mm", "Da borda da chapa até a ponta da viga."),
                FieldDef.Num("Chapa de apoio", "graute", "Graute de nivelamento", "mm", "0 = sem graute."),
                FieldDef.Pick("Chumbadores", "chumb", "Bitola", AnchorNames, "Tabela de chumbadores (catalogo\\fixacao)."),
                FieldDef.Pick("Chumbadores", "n", "Quantidade", () => new[] { "2", "4" }, "2: um de cada lado da alma. 4: dois de cada lado."),
                FieldDef.Pick("Chumbadores", "tipo", "Ponta do chumbador", () => AnchorShapes, ""),
                FieldDef.Num("Chumbadores", "comp", "Comprimento total", "mm", ""),
                FieldDef.Num("Chumbadores", "gab", "Gabarito (na largura)", "mm", "Distância entre as duas filas, atravessando a mesa da viga."),
                FieldDef.Num("Chumbadores", "sp", "Passo (com 4)", "mm", "Ao longo da viga.").When(p => p["n"] == "4"),
                FieldDef.Num("Chumbadores", "bordaConc", "Do chumbador à borda do concreto", "mm", "Menor distância do eixo do chumbador à face do concreto."),
                FieldDef.Pick("Apoio", "apoio", "Tipo de apoio", () => Bearings, "Deslizante: furos oblongos na mesa da viga, no sentido do eixo. Sai na descrição."),
                FieldDef.Check("Apoio", "enr", "Enrijecedor de apoio na alma", "Par de chapas entre as mesas, sobre o centro da chapa de apoio."),
                FieldDef.Pick("Apoio", "te", "Espessura do enrijecedor", Thick, "").When(p => p.Bool("enr")),
                FieldDef.Check("Apoio", "bloco", "Desenhar o concreto", "Bloco sob a chapa, para compatibilização."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var a = Catalog.FindAnchor(p["chumb"]);
                if (a == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de chumbadores vazia.")); return r; }
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Viga sem medidas.")); return r; }
                double Lc = p.Num("Lc"), w = p.Num("w"), t = p.Num("t"), gab = p.Num("gab"), bf = p.Num("_bf"), tf = p.Num("_tf"), tw = p.Num("_tw");
                bool quatro = p["n"] == "4"; double sp = quatro ? p.Num("sp") : 0;
                double furo = a.D + 1.5;
                Nbr8800.CheckEdge(r, "Mesa da viga, lateral", (bf - gab) / 2, a.D, tf);
                Nbr8800.CheckEdge(r, "Chapa de apoio, lateral", (w - gab) / 2, a.D, t);
                Nbr8800.CheckEdge(r, "Chapa de apoio, ponta", (Lc - sp) / 2, a.D, t);
                if (quatro) Nbr8800.CheckSpacing(r, "Chumbadores", sp, a.D, Math.Min(t, tf));
                if ((gab - tw) / 2 < a.D + 10) r.Add(new CheckItem(CheckLevel.Atencao, "Chumbadores muito perto da alma: sem espaço para a porca e a chave."));
                // mesmos mínimos da placa de base: embutimento 12 d (erro) e 6 d da borda do concreto (atenção)
                double proj = a.WasherT + a.D + 25;
                double embed = p.Num("comp") - proj - tf - t - p.Num("graute");
                if (embed + 1 < a.MinEmbed)
                    r.Add(new CheckItem(CheckLevel.Erro, $"Embutimento {Nbr8800.Mm(embed)} < 12 d = {Nbr8800.Mm(a.MinEmbed)}. Aumente o comprimento.", "AISC DG1 / prática"));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Embutimento no concreto: {Nbr8800.Mm(embed)} (mín. {Nbr8800.Mm(a.MinEmbed)})"));
                if (p.Num("bordaConc") < 6 * a.D) r.Add(new CheckItem(CheckLevel.Atencao, $"Chumbador a {Nbr8800.Mm(p.Num("bordaConc"))} da borda do concreto (< 6 d recomendado)."));
                if ((p["apoio"] ?? "").StartsWith("Desl")) r.Add(new CheckItem(CheckLevel.Ok, $"Apoio deslizante: furos oblongos {furo:0.#} × {furo + a.D:0.#} mm na mesa da viga, no sentido do eixo."));
                r.Add(new CheckItem(CheckLevel.Ok, "Pressão no concreto, ancoragem e alma da viga no apoio: conferir fora do programa."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsBeamOnConcrete(Profile beam)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            double bf = beam?.Bf ?? 150, tf = p.Num("_tf", 10);
            var a = Catalog.Anchors.FirstOrDefault(x => x.Name.StartsWith("5/8")) ?? Catalog.Anchors.FirstOrDefault();
            double da = a?.D ?? 16, e = EdgeFor(da);
            double gab = R10(bf * 0.55);
            if ((bf - gab) / 2 < Nbr8800.MinEdge(da)) gab = Math.Floor((bf - 2 * Nbr8800.MinEdge(da)) / 5) * 5;
            p.Set("Lc", R10(Math.Max(200, 2 * e + 3 * da))); p.Set("w", R10(Math.Max(bf + 40, gab + 2 * e))); p.Set("t", CommercialOr(Math.Max(12.5, tf)));
            p.Set("recuo", 0); p.Set("graute", 25);
            p["chumb"] = a?.Name ?? ""; p["n"] = "2"; p["tipo"] = AnchorShapes[0];
            p.Set("comp", 400); p.Set("gab", Math.Max(gab, 0)); p.Set("sp", R5(3 * da)); p.Set("bordaConc", R10(Math.Max(150, 6 * da)));
            p["apoio"] = Bearings[0]; p.Set("enr", false); p.Set("te", CommercialOr(Math.Max(6.3, p.Num("_tw", 6.3)))); p.Set("bloco", false);
            return p;
        }

        // ================================================================ FLANGE AVULSO

        /// <summary>Posições dos furos do flange (x, y no plano; origem no eixo da peça).</summary>
        public static List<P2> FlangeHoles(ConnParams p)
        {
            var l = new List<P2>(); int n = Math.Max(2, p.Int("n", 4));
            if ((p["forma"] ?? "").StartsWith("Red"))
            {
                double rc = p.Num("dc") / 2;
                for (int i = 0; i < n; i++) { double a = 2 * Math.PI * (i + 0.5) / n; l.Add(new P2(rc * Math.Cos(a), rc * Math.Sin(a))); }
                return l;
            }
            double gx = p.Num("gx") / 2, gy = p.Num("gy") / 2;
            l.Add(new P2(-gx, -gy)); l.Add(new P2(gx, -gy)); l.Add(new P2(gx, gy)); l.Add(new P2(-gx, gy));
            if (n >= 6) { l.Add(new P2(-gx, 0)); l.Add(new P2(gx, 0)); }
            if (n >= 8) { l.Add(new P2(0, -gy)); l.Add(new P2(0, gy)); }
            return l;
        }

        static ConnDef FlangeDef()
        {
            bool Red(ConnParams p) => (p["forma"] ?? "").StartsWith("Red");
            var d = new ConnDef
            {
                Type = Flange, Title = "Flange", Subtitle = "Chapa de flange na ponta de um tubo ou perfil, com furação; opcionalmente com o contraflange",
                Tip = "A face de fora do flange fica na ponta atual da peça: a peça recua a espessura. Com contraflange, saem os parafusos."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Flange", "forma", "Forma", () => FlangeShapes, ""),
                FieldDef.Num("Flange", "de", "Diâmetro externo", "mm", "").When(Red),
                FieldDef.Num("Flange", "bx", "Largura", "mm", "Na direção da largura do perfil.").When(p => !Red(p)),
                FieldDef.Num("Flange", "by", "Altura", "mm", "Na direção da altura do perfil.").When(p => !Red(p)),
                FieldDef.Pick("Flange", "t", "Espessura", Thick, ""),
                FieldDef.Pick("Flange", "abertura", "Abertura central", () => FlangeOpenings, "Vazado só em tubo redondo (furo do diâmetro do tubo + folga). Nos outros perfis a abertura é marcada no croqui."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Pick("Parafusos", "n", "Quantidade", () => new[] { "4", "6", "8", "12", "16" }, "Retangular: 4, 6 ou 8."),
                FieldDef.Num("Parafusos", "dc", "Círculo de furação", "mm", "").When(Red),
                FieldDef.Num("Parafusos", "gx", "Gabarito na largura", "mm", "").When(p => !Red(p)),
                FieldDef.Num("Parafusos", "gy", "Gabarito na altura", "mm", "").When(p => !Red(p)),
                FieldDef.Check("Par", "par", "Criar o contraflange", "Segundo flange igual, encostado, com os parafusos."),
                FieldDef.Num("Solda", "perna", "Filete peça × flange", "mm", "Em todo o contorno."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha o parafuso.")); return r; }
                if (p.Num("_d") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Peça sem medidas.")); return r; }
                bool red = Red(p); double t = p.Num("t"), tt = Math.Max(p.Num("_tw"), 1);
                double dx = p.Num("_larg", p.Num("_bf")), dy = p.Num("_d");
                var hs = FlangeHoles(p);
                if (red)
                {
                    double de = p.Num("de"), dc = p.Num("dc"), dt = Math.Max(dx, dy);
                    if (de < dt + 2 * p.Num("perna") + 10) r.Add(new CheckItem(CheckLevel.Erro, $"Flange de Ø {de:0} mm não cobre a peça ({dt:0} mm) com sobra para a solda."));
                    Nbr8800.CheckEdge(r, "Flange, borda externa", (de - dc) / 2, b.D, t);
                    double livre = (dc - dt) / 2 - p.Num("perna");
                    if (livre < b.D + 5) r.Add(new CheckItem(CheckLevel.Atencao, $"Só {livre:0} mm entre o furo e a solda da peça: pouco espaço para a porca e a chave."));
                    else r.Add(new CheckItem(CheckLevel.Ok, $"Folga furo × solda da peça: {livre:0} mm"));
                    if (hs.Count > 1) Nbr8800.CheckSpacing(r, "Parafusos (corda)", dc * Math.Sin(Math.PI / hs.Count), b.D, t, false);
                }
                else
                {
                    double bx = p.Num("bx"), by = p.Num("by"), gx = p.Num("gx"), gy = p.Num("gy");
                    if (p.Int("n", 4) > 8) r.Add(new CheckItem(CheckLevel.Atencao, "Flange retangular: use 4, 6 ou 8 parafusos (foram criados 8)."));
                    if (bx < dx + 2 * p.Num("perna") + 10 || by < dy + 2 * p.Num("perna") + 10) r.Add(new CheckItem(CheckLevel.Erro, $"Flange {bx:0} × {by:0} mm não cobre a peça ({dx:0} × {dy:0} mm) com sobra para a solda."));
                    Nbr8800.CheckEdge(r, "Flange, borda na largura", (bx - gx) / 2, b.D, t);
                    Nbr8800.CheckEdge(r, "Flange, borda na altura", (by - gy) / 2, b.D, t);
                    bool fora = gx / 2 > dx / 2 + p.Num("perna") + b.D / 2 + 5 || gy / 2 > dy / 2 + p.Num("perna") + b.D / 2 + 5;
                    if (!fora) r.Add(new CheckItem(CheckLevel.Atencao, "Furos dentro da projeção da peça ou encostados na solda: aumente o gabarito."));
                    Nbr8800.CheckSpacing(r, "Parafusos", Math.Min(gx, gy) / (p.Int("n", 4) >= 6 ? 2 : 1), b.D, t, false);
                }
                double f = Nbr8800.MinFillet(Math.Min(t, tt));
                if (p.Num("perna") + 0.01 < f) r.Add(new CheckItem(CheckLevel.Atencao, $"Filete de {p.Num("perna"):0} mm menor que o mínimo de {f:0} mm.", "NBR 8800 Tab. 10"));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Solda peça × flange: filete {p.Num("perna"):0} mm em todo o contorno (mín. {f:0} mm)", "NBR 8800 Tab. 10"));
                if ((p["abertura"] ?? "").StartsWith("Vaz") && p["_forma"] != "TC") r.Add(new CheckItem(CheckLevel.Atencao, "Abertura vazada só é desenhada em tubo redondo: o flange saiu cego. Marque a abertura no croqui."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsFlange(Profile h)
        {
            var p = new ConnParams();
            PutHost(p, h);
            p["_forma"] = Forma(h);
            bool tc = h != null && h.Shape == ShapeKind.TC;
            double dx = tc ? h.D : (h?.Bf ?? 100), dy = h?.D ?? 100, tt = Math.Max(p.Num("_tw"), 3);
            p.Set("_larg", dx);
            var b = BoltBySize(Math.Max(dx, dy));
            double db = b?.D ?? 15.88, e = EdgeFor(db);
            double perna = Math.Max(Nbr8800.MinFillet(tt), Math.Min(8, Math.Ceiling(tt)));
            p["forma"] = tc ? FlangeShapes[0] : FlangeShapes[1];
            double dc = R10(Math.Max(dx, dy) + 2 * perna + 2 * (db + 5) + db);
            p.Set("dc", dc); p.Set("de", R10(dc + 2 * e));
            double gx = R10(dx + 2 * perna + db + 12 + db), gy = R10(dy + 2 * perna + db + 12 + db);
            p.Set("gx", gx); p.Set("gy", gy); p.Set("bx", R10(gx + 2 * e)); p.Set("by", R10(gy + 2 * e));
            p.Set("t", CommercialOr(Math.Max(12.5, 1.5 * tt)));
            p["abertura"] = FlangeOpenings[0];
            p["paraf"] = b?.Name ?? ""; p["n"] = tc && Math.Max(dx, dy) > 150 ? "8" : "4";
            p.Set("par", false); p.Set("perna", perna); p.Set("encurtar", true);
            return p;
        }

        // ================================================================ TRAVEJAMENTO

        /// <summary>Quantidade de presilhas intermediárias: a regra das presilhas da treliça, ou o passo digitado.</summary>
        public static int BattenCount(ConnParams p, Profile prof, double livre)
        {
            double passo = p.Num("passo");
            if (passo > 0) return Math.Max(0, (int)Math.Ceiling(livre / passo) - 1);
            return prof == null ? 0 : TieRule.Count(prof, livre);
        }

        /// <summary>
        /// Contas do travejamento a partir das medidas das duas peças (_dist, _trecho, _mA, _mB) e do que está na janela:
        /// largura da chapa, quantidade, passo e ângulo. A janela e a criação usam a mesma conta.
        /// </summary>
        public static void BattenCalc(ConnParams p)
        {
            double dist = p.Num("_dist"), trecho = p.Num("_trecho"), hch = p.Num("h");
            if (dist <= 0 || trecho <= 0) return;
            p.Set("_wchapa", dist + p.Num("_mA") + p.Num("_mB") - 2 * p.Num("sobra"));
            bool ext = p.Bool("extremidade");
            if ((p["var"] ?? "").StartsWith("Pres"))
            {
                double livre = trecho - (ext ? hch : 0);
                int ni = Math.Max(0, BattenCount(p, Catalog.Find(p["_perfil"]), livre));
                p.Set("_n", ni); p.Set("_passo", livre / (ni + 1));
            }
            else
            {
                double livre = trecho - (ext ? 2 * hch : 0);
                if (livre <= 0) return;
                double ang = Math.Max(20, Math.Min(80, p.Num("ang", 60))) * Math.PI / 180;
                int np = Math.Max(1, (int)Math.Round(livre / (dist / Math.Tan(ang))));
                p.Set("_n", np); p.Set("_ang", Math.Atan2(dist, livre / np) * 180 / Math.PI);
            }
        }

        static ConnDef BattenDef()
        {
            bool Pres(ConnParams p) => (p["var"] ?? "").StartsWith("Pres");
            var d = new ConnDef
            {
                Type = Batten, Title = "Travejamento", Subtitle = "Dois perfis paralelos unidos por presilhas (chapas) ou por diagonais em barra chata, soldadas",
                Tip = "As chapas ficam nas faces dos dois perfis. Passo 0 = quantidade pela regra das presilhas da treliça. Resistência da barra composta: conferir fora do programa."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Tipo", "var", "Tipo", () => BattenVars, ""),
                FieldDef.Pick("Tipo", "faces", "Faces", () => BattenFaces, ""),
                FieldDef.Num("Chapas", "h", "Altura da chapa (ao longo da peça)", "mm", "Presilhas e chapas de extremidade."),
                FieldDef.Pick("Chapas", "t", "Espessura", Thick, ""),
                FieldDef.Num("Chapas", "sobra", "Recuo da borda do perfil", "mm", "A chapa termina este tanto antes da borda de fora de cada perfil, para a solda."),
                FieldDef.Num("Chapas", "passo", "Passo das presilhas", "mm", "0 = automático, pela regra das presilhas da treliça.").When(Pres),
                FieldDef.Check("Chapas", "extremidade", "Chapas de extremidade", "Uma chapa em cada ponta."),
                FieldDef.Num("Diagonais", "bd", "Largura da barra chata", "mm", "").When(p => !Pres(p)),
                FieldDef.Pick("Diagonais", "td", "Espessura da barra chata", Thick, "").When(p => !Pres(p)),
                FieldDef.Num("Diagonais", "ang", "Ângulo com o eixo da peça", "graus", "Entre 45° e 60°. O programa ajusta para fechar painéis inteiros.").When(p => !Pres(p)),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                BattenCalc(p);
                if (p.Num("_dist") <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Clique dois perfis paralelos.")); return r; }
                if (p.Num("_paralelo", 1) < 0.999) r.Add(new CheckItem(CheckLevel.Erro, "Os dois perfis não são paralelos."));
                if (Math.Abs(p.Num("_dL")) > 5) r.Add(new CheckItem(CheckLevel.Atencao, $"Perfis com comprimentos diferentes ({Math.Abs(p.Num("_dL")):0} mm): o travejamento cobre só o trecho comum."));
                double larg = p.Num("_wchapa");
                if (larg < 40) r.Add(new CheckItem(CheckLevel.Erro, "Perfis muito próximos: não há largura para a chapa."));
                if (Pres(p))
                {
                    r.Add(new CheckItem(CheckLevel.Ok, p.Num("passo") > 0
                        ? $"{p.Int("_n")} presilha(s) intermediária(s) por face, passo digitado ≤ {p.Num("passo"):0} mm (real {p.Num("_passo"):0} mm)"
                        : $"{p.Int("_n")} presilha(s) intermediária(s) por face, pela regra das presilhas da treliça (passo {p.Num("_passo"):0} mm)"));
                }
                else
                {
                    double a = p.Num("_ang");
                    if (a < 44.5 || a > 60.5) r.Add(new CheckItem(CheckLevel.Atencao, $"Diagonais a {a:0}° do eixo: o usual é entre 45° e 60°."));
                    else r.Add(new CheckItem(CheckLevel.Ok, $"{p.Int("_n")} painel(is), diagonais a {a:0}° do eixo"));
                    if (!p.Bool("extremidade")) r.Add(new CheckItem(CheckLevel.Atencao, "Treliçado sem chapas de extremidade: confira."));
                }
                double f = Nbr8800.MinFillet(Math.Min(p.Num("t"), Math.Max(p.Num("_tf"), 1)));
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda chapa × perfil: filete mínimo {f:0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsBatten(Profile a)
        {
            var p = new ConnParams();
            PutHost(p, a);
            double tt = Math.Max(p.Num("_tf"), 3);
            p["var"] = BattenVars[0]; p["faces"] = BattenFaces[0];
            p.Set("h", 150); p.Set("t", CommercialOr(Math.Max(6.3, tt))); p.Set("sobra", 10); p.Set("passo", 0); p.Set("extremidade", true);
            p.Set("bd", 50); p.Set("td", CommercialOr(Math.Max(6.3, tt))); p.Set("ang", 60);
            return p;
        }
    }
}
