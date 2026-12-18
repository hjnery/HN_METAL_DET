using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Assistente de cobertura: só a cobertura (treliças + terças + travamentos + telhas) sobre apoios
    /// escolhidos — pilar metálico, pilar de concreto, console ou viga de concreto —, apoiada pelo banzo inferior
    /// ou pelo montante extremo, nos sistemas biapoiado, com balanço, engastado e livre (marquise) ou contínuo.
    /// </summary>
    public static class CoverDef
    {
        public static readonly string[] Systems = { "Biapoiada", "Biapoiada com balanço", "Engastada e livre (marquise)", "Contínua (vários vãos)" };
        public static readonly string[] Supports = { "Pilar metálico", "Pilar de concreto", "Console de concreto", "Viga de concreto", "Viga metálica" };
        public static readonly string[] TrussTypes = { "Pratt", "Howe", "Warren com montantes", "Sentido único: diagonais sobem para o fim", "Sentido único: diagonais sobem para o início" };
        public static readonly string[] Steels = { "Automático (pelo tipo de perfil)", "ASTM A36", "ASTM A572 Gr.50", "ZAR 345 (NBR 7008)", "CF-26 (NBR 6650)" };
        public static string Steel(ConnParams p) { string a = p["aco"] ?? ""; return a.Length == 0 || a.StartsWith("Autom") ? null : a; }
        public static readonly string[] Scopes = { "Cobertura completa (treliças, terças, travamentos e telha)", "Só as treliças (sem terças, travamentos e telha)" };
        public static readonly string[] InsertTypes =
        {
            "Chumbadores passantes: 2 no eixo do banzo (porca por dentro do U)",
            "Chumbadores passantes: 4 nos cantos (por fora do banzo)",
            "Insert: chumbadores soldados por baixo (treliça soldada na chapa)"
        };
        public static bool OnlyTrusses(ConnParams p) => (p["escopo"] ?? "").StartsWith("Só");
        public static bool SteelBeam(ConnParams p) => (p["apoio"] ?? "").StartsWith("Viga met");
        public static bool ConcBeam(ConnParams p) => (p["apoio"] ?? "").StartsWith("Viga de c");
        public static bool SteelCol(ConnParams p) => (p["apoio"] ?? "").StartsWith("Pilar met");
        public static bool AnySteel(ConnParams p) => SteelCol(p) || SteelBeam(p);
        public static readonly string[] EndTypes = { "Chapa contínua única (todo o montante)", "Duas chapas (uma em cada banzo)" };

        public static List<FieldDef> Fields()
        {
            Func<ConnParams, bool> bal = p => p["sistema"].StartsWith("Biapoiada com");
            Func<ConnParams, bool> cant = p => p["sistema"].StartsWith("Engastada");
            Func<ConnParams, bool> steel = SteelCol;
            Func<ConnParams, bool> anySteel = AnySteel;
            Func<ConnParams, bool> full = p => !OnlyTrusses(p);
            Func<ConnParams, bool> concCol = p => p["apoio"].StartsWith("Pilar de c") || p["apoio"].StartsWith("Console");
            Func<ConnParams, bool> lat = p => p["apoioPor"].StartsWith("Montante") || cant(p);
            var fl = new List<FieldDef>
            {
                FieldDef.Pick("Geometria", "escopo", "O que gerar", () => Scopes, "Só as treliças: para lançar uma treliça (ou algumas) numa estrutura que já existe, sem terças, correntes, contraventos nem telha."),
                FieldDef.Pick("Geometria", "sistema", "Sistema estático", () => Systems, "Biapoiada: um apoio fixo e um móvel (furo oblongo). Engastada e livre: treliça em balanço presa pelos dois banzos. Contínua: passa sobre 3 ou mais apoios."),
                new FieldDef { Group = "Geometria", Key = "vaos", Label = "Vão(s) entre apoios (mm)", Kind = FieldKind.Text, Help = "Um número (ex.: 12000) ou vários para a contínua (ex.: 10000 10000 8000). Na marquise: comprimento do balanço." },
                FieldDef.Num("Geometria", "balE", "Balanço no início", "mm", "0 = sem balanço.").When(bal),
                FieldDef.Num("Geometria", "balD", "Balanço no fim", "mm", "").When(bal),
                FieldDef.Num("Geometria", "ntrel", "Número de treliças", "", "1 = uma treliça só."),
                FieldDef.Num("Geometria", "esp", "Distância entre treliças", "mm", "Usual: 4000 a 6000 mm.").When(p => p.Int("ntrel") > 1),
                FieldDef.Pick("Geometria", "forma", "Forma", () => new[] { "1 água", "2 águas", "Banzos paralelos (plana)", RoofArc.StraightBottom, RoofArc.ParallelBottom }, "Arco: o banzo é feito de segmentos retos de nó a nó, soldados no nó (sem calandra)."),
                FieldDef.Num("Geometria", "incl", "Inclinação da cobertura", "%", "").When(p => !p["forma"].StartsWith("Banzos") && !RoofArc.Is(p["forma"])),
                FieldDef.Num("Geometria", "flecha", "Flecha do arco (0 = vão/8)", "mm", "Altura do meio do banzo superior acima das pontas dele. O raio sai da flecha e do vão.").When(p => RoofArc.Is(p["forma"])),
                FieldDef.Num("Geometria", "zApoio", "Cota do topo do apoio", "mm", "Topo do pilar/console/viga, a partir do piso."),
                FieldDef.Check("Geometria", "eixos", "Criar eixos e níveis", "Eixos nos apoios (letras) e nas treliças (números)."),
                FieldDef.Check("Geometria", "agrupar", "Agrupar peças iguais", "Treliças iguais ficam em grupo: ao alterar um banzo, o programa pergunta se altera todos."),

                FieldDef.Pick("Apoios", "apoio", "Apoio da treliça", () => Supports, "Viga metálica: a treliça senta na mesa superior ou chega pela lateral, parafusada na alma da viga."),
                FieldDef.Check("Apoios", "apGerar", "Desenhar os apoios (pilares, vigas, consoles)", "Desmarque quando o apoio já existe no desenho: saem só a treliça e as chapas."),
                FieldDef.Prof("Apoios", "vigaMet", "Perfil da viga metálica de apoio", "Viga ao longo da linha de apoio, com o topo na cota do apoio.").When(SteelBeam),
                FieldDef.Pick("Apoios", "apoioPor", "Treliça apoiada pelo", () => new[] { "Banzo inferior (sobre o apoio)", "Montante extremo (na lateral do apoio)" }, "Banzo inferior: chapa de apoio no topo. Montante extremo: chapa na face do apoio, parafusada no montante."),
                FieldDef.Prof("Apoios", "pilar", "Perfil do pilar metálico", "").When(steel),
                FieldDef.Num("Apoios", "concB", "Pilar de concreto: lado b (na direção das treliças)", "mm", "Ex.: 200 (seção 20 × 40).").When(concCol),
                FieldDef.Num("Apoios", "concH", "Pilar de concreto: lado h (na direção do vão)", "mm", "").When(concCol),
                FieldDef.Num("Apoios", "consProj", "Console: projeção", "mm", "Quanto sai da face do pilar.").When(p => p["apoio"].StartsWith("Console")),
                FieldDef.Num("Apoios", "consAlt", "Console: altura", "mm", "").When(p => p["apoio"].StartsWith("Console")),
                FieldDef.Num("Apoios", "vigaB", "Viga de concreto: largura", "mm", "").When(ConcBeam),
                FieldDef.Num("Apoios", "vigaH", "Viga de concreto: altura", "mm", "").When(ConcBeam),
                FieldDef.Pick("Apoios", "fixo", "Condição dos apoios", () => new[] { "Um fixo e os outros móveis (furo oblongo)", "Todos fixos" }, "Móvel: furos oblongos na direção do vão para a dilatação.").When(p => !cant(p)),
                FieldDef.Pick("Apoios", "tApoio", "Espessura da chapa de apoio", Thick, "Usual: 12,5 a 16 mm."),
                FieldDef.Pick("Apoios", "chumb", "Chumbadores: diâmetro", () => Catalog.Anchors.Select(a => a.Name).ToArray(), "").When(p => !anySteel(p)),
                FieldDef.Pick("Apoios", "chTipo", "Chumbadores: ponta (dobra)", () => new[] { ConnectionDefs.AnchorShapes[1], ConnectionDefs.AnchorShapes[0], "Reto" }, "Dobra de 90° ou gancho de 180° na ponta embutida no concreto.").When(p => !anySteel(p)),
                FieldDef.Pick("Apoios", "insTipo", "Chapa de apoio sobre o concreto", () => InsertTypes, "Passantes: a treliça é parafusada (apoio móvel = furo oblongo). Insert: chapa embutida, treliça soldada em obra.").When(p => !anySteel(p) && !lat(p)),
                FieldDef.Num("Apoios", "insB", "Chapa de apoio: largura (0 = automático)", "mm", "Na direção das treliças (X).").When(p => !anySteel(p) && !lat(p)),
                FieldDef.Num("Apoios", "insL", "Chapa de apoio: comprimento (0 = automático)", "mm", "Na direção do vão.").When(p => !anySteel(p) && !lat(p)),
                FieldDef.Check("Apoios", "insNerv", "Enrijecedores sob o banzo (nervuras na chapa de apoio)", "Duas nervuras perpendiculares ao vão, sob as abas do banzo inferior.").When(p => !lat(p)),

                FieldDef.Pick("Ligação no montante", "engTipo", "Ligação pelo montante extremo", () => EndTypes,
                    "Chapa contínua: uma chapa única soldada em toda a ponta da treliça (banzos + montante), parafusada no pilar ou chumbada no concreto. Duas chapas: uma em cada banzo.").When(lat),
                FieldDef.Num("Ligação no montante", "engW", "Chapa: largura", "mm", "Na direção das treliças. Usual: largura do banzo + 2 × 40.").When(lat),
                FieldDef.Pick("Ligação no montante", "engT", "Chapa: espessura", Thick, "Engaste: usual ≥ 16 mm.").When(lat),
                FieldDef.Num("Ligação no montante", "engExt", "Chapa: sobra acima e abaixo dos banzos", "mm", "Espaço para os parafusos de fora dos banzos.").When(lat),
                FieldDef.Pick("Ligação no montante", "engParaf", "Parafusos (apoio metálico)", () => Catalog.Bolts.Select(b => b.Name).ToArray(), "Também usados quando a treliça senta sobre a viga metálica.").When(p => (lat(p) && anySteel(p)) || SteelBeam(p)),
                FieldDef.Pick("Ligação no montante", "engCol", "Colunas de parafusos/chumbadores", () => new[] { "2", "4" }, "2: dentro do U do montante (porca por dentro). 4: mais duas por fora do banzo, se a chapa for larga o bastante.").When(lat),
                FieldDef.Num("Ligação no montante", "engLin", "Linhas de parafusos (0 = automático)", "", "Automático: espaçamento máximo abaixo.").When(lat),
                FieldDef.Num("Ligação no montante", "engPasso", "Espaçamento máximo entre linhas", "mm", "NBR 8800: ≥ 3d; usual 75 a 200 mm.").When(lat),
                FieldDef.Num("Ligação no montante", "engE", "Borda dos furos", "mm", "").When(lat),
                FieldDef.Check("Ligação no montante", "engNerv", "Nervuras (enrijecedores) na altura dos banzos", "Chapas horizontais soldadas na chapa contínua, alinhadas com os banzos.").When(p => lat(p) && p["engTipo"].StartsWith("Chapa cont")),

                FieldDef.Pick("Treliça", "trel", "Tipo de treliça", () => TrussTypes, "Pratt e Howe invertem as diagonais no meio do vão. Sentido único: todas as diagonais para o mesmo lado (usual em treliça de uma água)."),
                FieldDef.Check("Treliça", "postApoio", "Montante sobre os apoios com o perfil dos banzos", "No nó em cima de cada apoio (quando não é a ponta da treliça) o montante sai em U, como os banzos, em vez da cantoneira dupla.").When(p => !(p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada"))),
                FieldDef.Check("Treliça", "h0Fora", "Altura medida fora a fora dos banzos", "Marcado: a altura acima é a da treliça pronta (face de fora do banzo inferior à face de fora do superior). Desmarcado: entre eixos."),
                FieldDef.Num("Treliça", "recuoNo", "Distância da chapa de apoio ao primeiro nó", "mm", "Apoio pelo montante: os banzos passam do fechamento e seguem até a chapa na face do apoio. 0 = fechamento encostado na chapa.").When(p => p["apoioPor"].StartsWith("Montante") && !p["sistema"].StartsWith("Engastada")),
                FieldDef.Pick("Treliça", "aco", "Aço dos perfis da treliça", () => Steels, "Automático: A36 para laminados e U dobrado, ZAR 345 para Ue. Escolha o aço do cálculo para gravar nas peças e na lista."),
                FieldDef.Num("Treliça", "h0", "Altura da treliça (entre eixos dos banzos) no apoio", "mm", ""),
                FieldDef.Num("Treliça", "painel", "Comprimento aproximado do painel", "mm", "Usual 1000 a 1500 mm; os apoios sempre caem num nó."),
                FieldDef.Prof("Treliça", "bs", "Banzo superior", "U/Ue: alma por fora, abas para dentro."),
                FieldDef.Prof("Treliça", "bi", "Banzo inferior", ""),
                FieldDef.Prof("Treliça", "diag", "Diagonais", "Cantoneira: dupla, encostada nas abas. U/Ue: encaixado entre as abas, alma atravessando o plano."),
                FieldDef.Check("Treliça", "montIgual", "Montantes com o mesmo perfil das diagonais", "Padrão. Desmarque para escolher outro perfil para os montantes."),
                FieldDef.Prof("Treliça", "mont", "Montantes", "").When(p => !p.Bool("montIgual")),
                FieldDef.Num("Treliça", "folga", "Folga da ponta das cantoneiras à alma do banzo", "mm", ""),
                FieldDef.Num("Treliça", "folgaNo", "Folga entre diagonal e montante no nó", "mm", "Nó soldado direto: o montante vai inteiro até a alma do banzo e a diagonal é cortada antes dele. Padrão 12 mm."),
                FieldDef.Num("Treliça", "contraflecha", "Contraflecha no meio do vão (0 = sem)", "mm", "Vai indicada no desenho da treliça e nas notas. O modelo 3D continua reto: a contraflecha é dada na fabricação."),
                FieldDef.Check("Treliça", "emenda", "Emendar os banzos na fábrica (barra comercial)", "Banzo mais comprido que a barra é emendado com tala soldada por dentro da alma, no meio de um painel. A treliça sai da fábrica em peça única."),
                FieldDef.Num("Treliça", "barra", "Comprimento da barra comercial dos banzos", "mm", "Usual: 6000 mm (perfil dobrado) ou 12000 mm (laminado).").When(p => p["emenda"] != "0"),
                FieldDef.Check("Treliça", "presilhas", "Presilhas entre as cantoneiras duplas", "Só as necessárias (NBR 8800)."),
                FieldDef.Pick("Treliça", "presN", "Presilhas por barra", () => ShedDef.TieOptions, "Automático: nenhuma em barra curta (até 450 mm), 1 no meio até 900 mm, 2 nos terços acima disso.").When(p => p.Bool("presilhas")),
                FieldDef.Check("Treliça", "postBanzo", "Fechar as extremidades da treliça com o perfil do banzo", "Padrão HN: o montante de cada ponta sai com o mesmo U/Ue do banzo superior."),

                FieldDef.Prof("Cobertura", "terca", "Terças", "").When(full),
                FieldDef.Num("Cobertura", "smax", "Espaçamento máximo entre terças", "mm", "Ao longo da água.").When(full),
                FieldDef.Pick("Cobertura", "telha", "Telha", () => new[] { "Não desenhar" }.Concat(Catalog.RoofSheets.Select(r => r.Name)).ToArray(), "").When(full),
                FieldDef.Check("Cobertura", "lCleat", "Suportes de terça", "").When(full),
                FieldDef.Pick("Cobertura", "corr", "Correntes entre terças", () => new[] { "Automático", "Nenhuma", "1 linha", "2 linhas" }, "").When(full),
                FieldDef.Prof("Cobertura", "barraCorr", "Barra das correntes", "").When(p => full(p) && (p["corr"] != "Nenhuma")),
                FieldDef.Pick("Cobertura", "maof", "Mãos-francesas no banzo inferior", () => new[] { "Nenhuma", "Todas as terças", "Terça sim, terça não" }, "").When(full),
                FieldDef.Prof("Cobertura", "perfilMaof", "Perfil das mãos-francesas", "").When(p => full(p) && (p["maof"] != "Nenhuma")),
                FieldDef.Check("Cobertura", "cvCob", "Contraventamento da cobertura em X", "").When(full),
                FieldDef.Pick("Cobertura", "cvVaos", "Vãos contraventados", () => ShedDef.BracingPatterns, "").When(p => full(p) && (p.Bool("cvCob"))),
                FieldDef.Num("Cobertura", "cvN", "N (a cada quantos vãos)", "vãos", "").When(p => full(p) && (p.Bool("cvCob") && p["cvVaos"].StartsWith("A cada"))),
                new FieldDef { Group = "Cobertura", Key = "cvLista", Label = "Vãos (lista)", Kind = FieldKind.Text, Help = "Ex.: 1, 4" }.When(p => full(p) && p.Bool("cvCob") && p["cvVaos"].StartsWith("Lista")),
                FieldDef.Prof("Cobertura", "barraCv", "Barra dos contraventos", "").When(p => full(p) && (p.Bool("cvCob"))),
            };
            fl.Add(FieldDef.Pick("Ligações", "varTerca", "Suporte de terça: tipo", () => ConnectionDefs.CleatVars, ""));
            fl.Add(FieldDef.Pick("Ligações", "varCap", "Apoio no pilar metálico: tipo", () => ConnectionDefs.CapVars, "").When(steel));
            fl.Add(FieldDef.Pick("Ligações", "varCorr", "Correntes: fixação na terça", () => ConnectionDefs.RodWebVars, ""));
            fl.Add(FieldDef.Pick("Ligações", "tipoMaof", "Mão-francesa: solução no banzo", () => ConnectionDefs.KneeTypes, ""));
            fl.AddRange(SupportDef.Fields("Placa de base", steel));
            return fl;
        }

        static string[] Thick() => Catalog.PlateThicknesses.Select(t => t.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"))).ToArray();

        public static ConnParams Defaults()
        {
            var p = new ConnParams();
            p["escopo"] = Scopes[0]; p.Set("apGerar", true); p["vigaMet"] = "W310x28,3"; p["chTipo"] = ConnectionDefs.AnchorShapes[1]; p["insTipo"] = InsertTypes[0];
            p["sistema"] = Systems[0]; p["vaos"] = "15000"; p.Set("balE", 0); p.Set("balD", 0);
            p.Set("ntrel", 6); p.Set("esp", 5000); p["forma"] = "2 águas"; p.Set("incl", 10); p.Set("flecha", 0); p.Set("zApoio", 5000);
            p.Set("eixos", true); p.Set("agrupar", true);
            p["apoio"] = Supports[1]; p["apoioPor"] = "Banzo inferior (sobre o apoio)"; p["pilar"] = "W200x35,9";
            p.Set("concB", 200); p.Set("concH", 400); p.Set("consProj", 250); p.Set("consAlt", 400); p.Set("vigaB", 200); p.Set("vigaH", 500);
            p["fixo"] = "Um fixo e os outros móveis (furo oblongo)"; p.Set("tApoio", 12.5); p["chumb"] = Settings.LastAnchor;
            p["trel"] = "Pratt"; p.Set("h0", 600);   // 600 mm no apoio, igual ao HN_GALPAO: decisão do dono (17/12/2026)
             p.Set("painel", 1250);
            p["bs"] = "U 150x60x3"; p["bi"] = "U 150x60x3"; p["diag"] = "L 1 1/2\" x 3/16\""; p["mont"] = "L 1 1/2\" x 3/16\""; p.Set("folga", 5); p.Set("folgaNo", 12); p.Set("contraflecha", 0); p.Set("postApoio", false); p.Set("h0Fora", false); p.Set("recuoNo", 0); p["aco"] = Steels[0]; p.Set("emenda", true); p.Set("barra", 6000); p.Set("presilhas", true); p["presN"] = ShedDef.TieOptions[0]; p.Set("postBanzo", true);
            p["terca"] = "Ue 150x60x20x2,65"; p.Set("smax", 1700);
            p["telha"] = Catalog.RoofSheets.FirstOrDefault(r => r.Name.StartsWith("TP 40/980 #0,50"))?.Name ?? "Não desenhar";
            p.Set("lCleat", true); p["corr"] = "Automático"; p["barraCorr"] = "BR 3/8\"";
            p["maof"] = "Terça sim, terça não"; p["perfilMaof"] = "L 2\" x 3/16\"";
            p.Set("cvCob", true); p["cvVaos"] = "Vãos extremos"; p.Set("cvN", 3); p["cvLista"] = "1"; p["barraCv"] = "BR 5/8\"";
            p.Set("montIgual", true);
            p.Set("insB", 0); p.Set("insL", 0); p["insN"] = "4"; p.Set("insNerv", false);
            p["engTipo"] = EndTypes[0]; p.Set("engW", 220); p.Set("engT", 16); p.Set("engExt", 80);
            p["engParaf"] = Catalog.Bolts.FirstOrDefault(b => b.Name.StartsWith("A325 5/8"))?.Name ?? Settings.LastBolt;
            p["engCol"] = "2"; p.Set("engLin", 0); p.Set("engPasso", 150); p.Set("engE", 40); p.Set("engNerv", true);
            p["varTerca"] = ConnectionDefs.CleatStd; p["varCap"] = ConnectionDefs.CapVars[0]; p["varCorr"] = ConnectionDefs.RodWebVars[0];
            p["tipoMaof"] = ConnectionDefs.KneeTypes[0];
            SupportDef.Defaults(p);
            return p;
        }

        /// <summary>Espessura da chapa entre o pilar metálico e a ponta da treliça (contínua no montante ou chapa de apoio).</summary>
        public static double SteelPlateT(ConnParams p) => AnySteel(p) && !SteelCol(p) && !(p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada")) ? p.Num("tApoio") : SteelPlateT0(p);
        static double SteelPlateT0(ConnParams p) =>
            (p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada")) && p["engTipo"].StartsWith("Chapa cont") ? p.Num("engT") : p.Num("tApoio");

        /// <summary>Montante = diagonal quando "montIgual" está marcado.</summary>
        public static string Mont(ConnParams p) => p.Bool("montIgual") ? p["diag"] : p["mont"];

        /// <summary>Furação da chapa contínua no montante: linhas e espaçamento.</summary>
        public static void EndBolts(ConnParams p, double h, out int rows, out double pitch)
        {
            double e = Math.Max(25, p.Num("engE", 40));
            rows = p.Int("engLin");
            if (rows < 2) rows = Math.Max(2, (int)Math.Ceiling((h - 2 * e) / Math.Max(60, p.Num("engPasso", 150))) + 1);
            pitch = (h - 2 * e) / Math.Max(1, rows - 1);
        }

        static List<CheckItem> CheckEnd(ConnParams p)
        {
            var r = new List<CheckItem>();
            bool steel = AnySteel(p);
            double d = steel ? (Catalog.FindBolt(p["engParaf"])?.D ?? 16) : (Catalog.FindAnchor(p["chumb"])?.D ?? 19);
            double t = p.Num("engT"), e = p.Num("engE"), w = p.Num("engW");
            var bs = Catalog.Find(p["bs"]);
            double bw = bs == null ? 150 : bs.D;   // largura do banzo (U com alma horizontal = altura do perfil)
            Nbr8800.CheckEdge(r, "Chapa contínua: borda", e, d, t);
            int cols = p.Int("engCol", 2);
            double g = cols == 4 ? (w - 2 * e) / 3 : w - 2 * e;
            if (p["engTipo"].StartsWith("Chapa cont"))
            {
                double h = p.Num("h0") + 2 * p.Num("engExt");
                EndBolts(p, h, out int rows, out double pitch);
                Nbr8800.CheckSpacing(r, "Chapa contínua: entre linhas", pitch, d, t, false);
                r.Add(new CheckItem(CheckLevel.Ok, $"Chapa contínua {t:0.#} × {w:0} × {h:0} mm · {cols} × {rows} = {cols * rows} {(steel ? "parafusos" : "chumbadores")} (passo {pitch:0} mm)"));
            }
            if (w < bw + 2 * e) r.Add(new CheckItem(CheckLevel.Atencao, $"Chapa de {w:0} mm estreita para o banzo de {bw:0} mm + bordas."));
            return r;
        }

        public static List<double> Spans(ConnParams p)
        {
            var r = new List<double>();
            foreach (var tok in (p["vaos"] ?? "").Split(new[] { ' ', ';', '+', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (Catalog.TryNum(tok, out double v) && v > 0) r.Add(v);
            if (!p["sistema"].StartsWith("Contínua") && r.Count > 1) r = r.Take(1).ToList();
            return r;
        }

        public static List<CheckItem> Check(ConnParams p)
        {
            var r = new List<CheckItem>();
            void need(string key, string label) { if (Catalog.Find(p[key]) == null) r.Add(new CheckItem(CheckLevel.Erro, $"{label}: perfil \"{p[key]}\" não está nas bibliotecas ativas.")); }
            need("bs", "Banzo superior"); need("bi", "Banzo inferior"); need("diag", "Diagonais"); if (!p.Bool("montIgual")) need("mont", "Montantes"); if (!OnlyTrusses(p)) need("terca", "Terças");
            if (p["apoio"].StartsWith("Pilar met")) need("pilar", "Pilar");
            if (SteelBeam(p)) need("vigaMet", "Viga metálica de apoio");
            bool fullScope = !OnlyTrusses(p);
            if (fullScope && p["corr"] != "Nenhuma") need("barraCorr", "Correntes");
            if (fullScope && p["maof"] != "Nenhuma") need("perfilMaof", "Mãos-francesas");
            if (fullScope && p.Bool("cvCob")) need("barraCv", "Contraventos");
            var spans = Spans(p);
            if (spans.Count == 0) r.Add(new CheckItem(CheckLevel.Erro, "Informe o vão (mm)."));
            if (p["sistema"].StartsWith("Contínua") && spans.Count < 2) r.Add(new CheckItem(CheckLevel.Erro, "Contínua: informe 2 ou mais vãos (ex.: 10000 10000)."));
            if (spans.Any(v => v < 1500)) r.Add(new CheckItem(CheckLevel.Erro, "Vão menor que 1,5 m: confira (mm)."));
            if (p.Int("ntrel") < 1) r.Add(new CheckItem(CheckLevel.Erro, "Pelo menos 1 treliça."));
            if (p.Int("ntrel") == 1 && fullScope) r.Add(new CheckItem(CheckLevel.Atencao, "Uma treliça só: terças, correntes, contraventos e telha precisam de 2 ou mais. Saem só a treliça e os apoios."));
            var lay = new CoverLayout(p);
            foreach (var w in lay.Warnings) r.Add(new CheckItem(CheckLevel.Atencao, w));
            if (RoofArc.Is(p["forma"]))
            {
                if (p["sistema"].StartsWith("Engastada")) r.Add(new CheckItem(CheckLevel.Erro, "Marquise não sai em arco: escolha 1 água ou banzos paralelos.") { Block = true });
                else if (RoofArc.IsParallel(p["forma"]) && !p["sistema"].Equals(Systems[0])) r.Add(new CheckItem(CheckLevel.Erro, "Arco com banzos paralelos só em treliça biapoiada: com balanço ou vários vãos, use o arco com banzo inferior reto.") { Block = true });
                else if (p.Num("flecha") < 0 || spans.Count > 0 && p.Num("flecha") > spans.Sum() / 2) r.Add(new CheckItem(CheckLevel.Erro, "Flecha do arco fora do possível: use de 0 até metade do vão.") { Block = true });
                else if (lay.Arc != null) RoofArc.Check(r, lay.Arc, lay.ArcBottom, fullScope && p["telha"] != "Não desenhar", p["fixo"].StartsWith("Um fixo"));
            }
            if (p.Num("h0") < 300) r.Add(new CheckItem(CheckLevel.Atencao, "Treliça baixa no apoio (< 30 cm)."));
            double L = spans.Sum();
            if (!p["sistema"].StartsWith("Engastada") && spans.Count > 0 && p.Num("h0") < spans.Max() / 25)
                r.Add(new CheckItem(CheckLevel.Atencao, $"Altura da treliça baixa para o vão (usual ≥ vão/20 a vão/15 → {spans.Max() / 20:0} mm)."));
            if (p["sistema"].StartsWith("Engastada") && p.Num("h0") < L / 10)
                r.Add(new CheckItem(CheckLevel.Atencao, $"Marquise: altura no engaste usual ≥ balanço/8 a /10 → {L / 10:0} mm."));
            // "Não desenhar": nenhuma telha escolhida, não há vão de telha para conferir (FindRoof devolvia a primeira do catálogo
            // e saía um erro falso, com pedido de confirmação; visto no ZWCAD em 18/12/2026)
            var roof = p["telha"] == "Não desenhar" ? null : Catalog.FindRoof(p["telha"]);
            if (fullScope && roof != null && roof.MaxSpan > 0 && p.Num("smax") > roof.MaxSpan)
                r.Add(new CheckItem(CheckLevel.Erro, $"Espaçamento das terças ({p.Num("smax"):0} mm) maior que o vão estimado da telha {roof.Name} ({roof.MaxSpan:0} mm)."));
            var bs = Catalog.Find(p["bs"]); var dg = Catalog.Find(p["diag"]);
            if (bs != null && dg != null && dg.Shape == ShapeKind.L && (bs.Shape == ShapeKind.U || bs.Shape == ShapeKind.UE || bs.Shape == ShapeKind.UD))
            {
                double tf = bs.Shape == ShapeKind.U ? bs.Tf : bs.T, gap = bs.D - 2 * tf, leg = Math.Max(dg.Bf, dg.D);
                if (gap < 2 * leg + 2) r.Add(new CheckItem(CheckLevel.Atencao, $"{dg.Name} dupla não cabe entre as abas do {bs.Name}: sai simples."));
            }
            if (p["apoio"].StartsWith("Pilar met")) r.AddRange(SupportDef.Check(p, Catalog.Find(p["pilar"]), "Placa de base: "));
            if (p["apoioPor"].StartsWith("Montante") || p["sistema"].StartsWith("Engastada")) r.AddRange(CheckEnd(p));
            if (p["apoio"].StartsWith("Pilar de c") && p.Num("concB") < 150) r.Add(new CheckItem(CheckLevel.Atencao, "Pilar de concreto estreito para a chapa de apoio."));
            if (spans.Count > 0)
                r.Add(new CheckItem(CheckLevel.Ok, $"{p.Int("ntrel")} treliça(s) · comprimento total {(L + (p["sistema"].StartsWith("Biapoiada com") ? p.Num("balE") + p.Num("balD") : 0)) / 1000:0.00} m · {spans.Count + (p["sistema"].StartsWith("Engastada") ? 0 : 1)} linha(s) de apoio"));
            return r;
        }
    }
}
