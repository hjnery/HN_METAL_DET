using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Campos, valores iniciais e verificações do assistente de galpão.</summary>
    public static class ShedDef
    {
        static string[] Thick() => Catalog.PlateThicknesses.Select(t => t.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"))).ToArray();

        public static List<FieldDef> Fields()
        {
            Func<ConnParams, bool> alma = p => p["tipo"].StartsWith("Alma");
            Func<ConnParams, bool> trel = p => !p["tipo"].StartsWith("Alma");
            Func<ConnParams, bool> anyF = p => p.Bool("fechLat") || p.Bool("fechFrente") || p.Bool("fechFundo");
            var fl = new List<FieldDef>
            {
                FieldDef.Num("Geometria", "vao", "Vão (largura entre eixos de pilares)", "mm", "Direção dos eixos com letra (A, B)."),
                FieldDef.Num("Geometria", "npor", "Número de vãos entre pórticos", "", "Pórticos = vãos + 1."),
                FieldDef.Num("Geometria", "esp", "Espaçamento entre pórticos", "mm", "Usual: 5000 a 7500 mm."),
                FieldDef.Num("Geometria", "altura", "Altura no pilar (topo de aço no beiral)", "mm", ""),
                FieldDef.Num("Geometria", "incl", "Inclinação da cobertura", "%", "Telha trapezoidal: geralmente ≥ 5% (conferir com o fabricante).").When(p => !RoofArc.Is(p["aguas"])),
                FieldDef.Pick("Geometria", "aguas", "Águas", () => new[] { "2 águas", "1 água", RoofArc.StraightBottom, RoofArc.ParallelBottom }, "Arco: só com treliça. O banzo é feito de segmentos retos de nó a nó, soldados no nó (sem calandra)."),
                FieldDef.Num("Geometria", "flecha", "Flecha do arco (0 = vão/8)", "mm", "Altura do meio do banzo superior acima das pontas dele. O raio sai da flecha e do vão.").When(p => RoofArc.Is(p["aguas"])),
                FieldDef.Check("Geometria", "eixos", "Criar eixos e níveis do galpão", "Substitui a malha de eixos atual do desenho."),
                FieldDef.Check("Geometria", "agrupar", "Agrupar peças iguais", "Treliças iguais, pilares, terças... ficam em grupos: ao alterar uma peça, o programa pergunta se aplica ao grupo todo."),

                FieldDef.Pick("Pórtico", "tipo", "Tipo de pórtico", () => new[] { "Alma cheia (viga I)", "Treliça (tesoura)" }, ""),
                FieldDef.Pick("Pórtico", "pilarTipo", "Pilar", () => new[] { "Perfil simples", "Pilar treliçado" }, "Treliçado: 2 banzos U com abas para dentro, cantoneira dupla e placa de base única."),
                FieldDef.Prof("Pórtico", "pilar", "Perfil do pilar", "Alma no plano do pórtico.").When(p => !p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Num("Pórtico", "ptLarg", "Pilar treliçado: distância entre eixos dos banzos", "mm", "No plano do pórtico. Usual: 300 a 600 mm.").When(p => p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Prof("Pórtico", "ptBanzo", "Pilar treliçado: banzos", "U ou Ue (abas para dentro).").When(p => p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Prof("Pórtico", "ptDiag", "Pilar treliçado: diagonais", "Cantoneira: sai dupla, encostada nas abas.").When(p => p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Check("Pórtico", "ptMontIgual", "Pilar treliçado: montantes iguais às diagonais", "").When(p => p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Prof("Pórtico", "ptMont", "Pilar treliçado: montantes", "").When(p => p["pilarTipo"].StartsWith("Pilar tre") && !p.Bool("ptMontIgual")),
                FieldDef.Num("Pórtico", "ptPasso", "Pilar treliçado: passo dos montantes", "mm", "Usual: igual à largura (diagonais a ~45°).").When(p => p["pilarTipo"].StartsWith("Pilar tre")),
                FieldDef.Prof("Pórtico", "viga", "Viga de cobertura", "").When(alma),
                FieldDef.Pick("Pórtico", "trel", "Tipo de treliça", () => CoverDef.TrussTypes, "Pratt: diagonais tracionadas para carga de gravidade. Sentido único: todas para o mesmo lado.").When(trel),
                FieldDef.Check("Pórtico", "emenda", "Emendar os banzos na fábrica (barra comercial)", "Banzo mais comprido que a barra é emendado com tala soldada por dentro da alma, longe dos nós.").When(trel),
                FieldDef.Num("Pórtico", "barra", "Comprimento da barra comercial dos banzos", "mm", "Usual: 6000 mm (dobrado) ou 12000 mm (laminado).").When(p => trel(p) && p["emenda"] != "0"),
                FieldDef.Pick("Pórtico", "aco", "Aço dos perfis da treliça", () => CoverDef.Steels, "").When(trel),
                FieldDef.Num("Pórtico", "h0", "Altura da treliça no apoio", "mm", "Distância entre eixos dos banzos sobre o pilar.").When(trel),
                FieldDef.Num("Pórtico", "paineis", "Número de painéis (0 = automático)", "", "Automático: painéis de cerca de 1,5 m.").When(trel),
                FieldDef.Prof("Pórtico", "bs", "Banzo superior", "").When(trel),
                FieldDef.Prof("Pórtico", "bi", "Banzo inferior", "").When(trel),
                FieldDef.Prof("Pórtico", "diag", "Diagonais", "Cantoneira: dupla, encostada nas abas. U/Ue: encaixado entre as abas, alma atravessando o plano.").When(trel),
                FieldDef.Check("Pórtico", "montIgual", "Montantes com o mesmo perfil das diagonais", "Padrão. Desmarque para escolher outro perfil.").When(trel),
                FieldDef.Prof("Pórtico", "mont", "Montantes", "").When(p => trel(p) && !p.Bool("montIgual")),
                FieldDef.Check("Pórtico", "postBanzo", "Fechar as extremidades da treliça com o perfil do banzo", "Padrão HN: o montante de cada ponta (sobre o pilar) sai com o mesmo U/Ue do banzo superior, alma por fora.").When(trel),
                FieldDef.Num("Pórtico", "folga", "Folga da ponta das diagonais à alma do banzo", "mm", "Cantoneiras param essa distância antes da alma (padrão 5 mm)."),
                FieldDef.Num("Pórtico", "folgaNo", "Folga entre diagonal e montante no nó", "mm", "Nó soldado direto: o montante vai inteiro até a alma do banzo e a diagonal é cortada antes dele. Padrão 12 mm."),
                FieldDef.Num("Pórtico", "contraflecha", "Contraflecha no meio do vão (0 = sem)", "mm", "Vai indicada no desenho da treliça e nas notas. O modelo 3D continua reto: a contraflecha é dada na fabricação."),
                FieldDef.Check("Pórtico", "presilhas", "Presilhas entre as cantoneiras duplas", "Só as necessárias: esbeltez de cada cantoneira entre presilhas ≤ metade da esbeltez da barra (NBR 8800)."),
                FieldDef.Pick("Pórtico", "presN", "Presilhas por barra", () => TieOptions, "Automático: nenhuma em barra curta (até 450 mm), 1 no meio até 900 mm, 2 nos terços acima disso (mais só se a norma pedir).").When(p => p.Bool("presilhas")),

                FieldDef.Prof("Cobertura", "terca", "Terças", "Usual: Ue dobrado."),
                FieldDef.Num("Cobertura", "smax", "Espaçamento máximo entre terças", "mm", "Medido ao longo da água. Confira o vão admissível da telha."),
                FieldDef.Pick("Cobertura", "telha", "Telha", () => new[] { "Não desenhar" }.Concat(Catalog.RoofSheets.Select(r => r.Name)).ToArray(), "Tabela comercial (catalogo\\telhas.csv). Entra na lista em m² e kg."),
                FieldDef.Num("Cobertura", "beiral", "Beiral lateral (balanço além do eixo do pilar)", "mm", "0 = sem beiral. Treliça: o banzo superior avança em balanço. Alma cheia: toco da viga soldado na mesa do pilar. Entram terças e telha no balanço."),
                FieldDef.Num("Cobertura", "beiralOitao", "Beiral no oitão (além do primeiro e do último pórtico)", "mm", "0 = sem beiral. As terças e a telha avançam em balanço nas duas pontas do galpão."),
                FieldDef.Check("Cobertura", "frechalOn", "Frechal (viga de beiral)", ""),
                FieldDef.Prof("Cobertura", "frechal", "Perfil do frechal", "").When(p => p.Bool("frechalOn")),
                FieldDef.Pick("Cobertura", "corr", "Correntes entre terças", () => new[] { "Automático", "Nenhuma", "1 linha", "2 linhas", "3 linhas" }, "Automático: 1 linha até 6,5 m de vão da terça; 2 linhas acima."),
                FieldDef.Prof("Cobertura", "barraCorr", "Barra das correntes", "").When(p => p["corr"] != "Nenhuma"),
                FieldDef.Check("Cobertura", "lCorr", "Correntes presas na alma das terças (arruela + porca)", "").When(p => p["corr"] != "Nenhuma"),
                FieldDef.Check("Cobertura", "tirante", "Tirante entre as terças da cumeeira", "Liga as correntes das duas águas.").When(p => !p["aguas"].StartsWith("1") && p["corr"] != "Nenhuma"),
                FieldDef.Pick("Cobertura", "maof", "Mãos-francesas", () => new[] { "Nenhuma", "Todas as terças", "Terça sim, terça não" }, "Alma cheia: travam a mesa inferior da viga. Treliça: cantoneira do banzo inferior à terça, dos dois lados."),
                FieldDef.Prof("Cobertura", "perfilMaof", "Perfil das mãos-francesas", "").When(p => p["maof"] != "Nenhuma"),
                FieldDef.Check("Cobertura", "lKneeB", "Ligações das mãos-francesas (chapa no banzo + parafusos)", "").When(p => p["maof"] != "Nenhuma"),
                FieldDef.Pick("Cobertura", "tipoMaof", "Solução da mão-francesa no banzo/viga", () => ConnectionDefs.KneeTypes, "A cantoneira encosta a aba na alma da terça; embaixo, chapa transversal (padrão) ou cantoneira com nervura.").When(p => p["maof"] != "Nenhuma" && p.Bool("lKneeB")),

                FieldDef.Check("Fechamento", "fechLat", "Fechamento lateral (paredes compridas)", "Longarinas por fora dos pilares + telhas."),
                FieldDef.Check("Fechamento", "fechFrente", "Fechamento frontal (eixo 1)", "Pilares de oitão + longarinas + telhas."),
                FieldDef.Check("Fechamento", "fechFundo", "Fechamento de fundo (último eixo)", ""),
                FieldDef.Pick("Fechamento", "fechAltura", "Altura do fechamento", () => new[] { "Toda a altura", "Faixa (de/até, a partir do piso)" }, "Faixa: quando há alvenaria embaixo ou o fechamento não vai até o beiral.").When(anyF),
                FieldDef.Num("Fechamento", "fechDe", "Fechamento a partir de", "mm", "Altura em relação ao piso (ex.: 2000 = sobre alvenaria de 2 m).").When(p => anyF(p) && p["fechAltura"].StartsWith("Faixa")),
                FieldDef.Num("Fechamento", "fechAte", "Fechamento até (0 = beiral)", "mm", "").When(p => anyF(p) && p["fechAltura"].StartsWith("Faixa")),
                FieldDef.Prof("Fechamento", "perfilLong", "Perfil das longarinas", "Ue: lançada com a abertura para baixo.").When(anyF),
                FieldDef.Num("Fechamento", "smaxLong", "Espaçamento máximo entre longarinas", "mm", "").When(anyF),
                FieldDef.Check("Fechamento", "lGirt", "Suportes de longarina (chapa soldada no pilar + 2 parafusos)", "").When(anyF),
                FieldDef.Pick("Fechamento", "telhaFech", "Telha do fechamento", () => new[] { "Não desenhar" }.Concat(Catalog.RoofSheets.Select(r => r.Name)).ToArray(), "").When(anyF),
                FieldDef.Check("Fechamento", "oitao", "Pilares de oitão (tapamento) na frente/fundo", "").When(p => p.Bool("fechFrente") || p.Bool("fechFundo")),
                FieldDef.Prof("Fechamento", "perfilOitao", "Perfil dos pilares de oitão", "Alma perpendicular à parede (resiste ao vento no oitão).").When(p => (p.Bool("fechFrente") || p.Bool("fechFundo")) && p.Bool("oitao")),
                FieldDef.Num("Fechamento", "espOitao", "Espaçamento máximo dos pilares de oitão", "mm", "").When(p => (p.Bool("fechFrente") || p.Bool("fechFundo")) && p.Bool("oitao")),

                FieldDef.Check("Contraventos", "cvCob", "Contraventamento da cobertura em X", ""),
                FieldDef.Check("Contraventos", "cvLat", "Contraventamento das paredes em X", ""),
                FieldDef.Pick("Contraventos", "cvVaos", "Vãos contraventados", () => BracingPatterns, "Extremos: o usual. Alternado: liga um vão, salta o outro (pórticos travados dois a dois). A cada N: um vão travado a cada N. Lista: digite os vãos (1 = primeiro)."),
                FieldDef.Num("Contraventos", "cvN", "N (a cada quantos vãos)", "vãos", "Ex.: 3 → vãos 1, 4, 7... e sempre o último.").When(p => p["cvVaos"].StartsWith("A cada")),
                new FieldDef { Group = "Contraventos", Key = "cvLista", Label = "Vãos (lista)", Help = "Números dos vãos separados por vírgula ou espaço. Ex.: 1, 4, 8", Kind = FieldKind.Text }.When(p => p["cvVaos"].StartsWith("Lista")),
                FieldDef.Prof("Contraventos", "barraCv", "Barra dos contraventos", "Barras redondas trabalham só à tração; use esticadores."),
                FieldDef.Check("Contraventos", "estic", "Esticadores nas barras", ""),
                FieldDef.Check("Contraventos", "chapaCv", "Chapas de contravento nos pilares e vigas", "Chapa soldada no apoio, perpendicular à barra; barra roscada com arruela e porca/contraporca."),

                FieldDef.Check("Ligações", "lBase", "Placas de base com chumbadores em todos os pilares", "Dimensões, tipo de apoio, nervuras e chumbadores na aba Apoios."),
                FieldDef.Check("Ligações", "lKnee", "Ligação viga × pilar com chapa de extremidade", "").When(alma),
                FieldDef.Check("Ligações", "lRidge", "Emenda de cumeeira", "").When(p => alma(p) && p["aguas"].StartsWith("2")),
                FieldDef.Check("Ligações", "lCap", "Chapa de apoio da treliça sobre os pilares", "").When(trel),
                FieldDef.Check("Ligações", "lCleat", "Suportes de terça", ""),
                FieldDef.Pick("Ligações", "varTerca", "Suporte de terça: tipo", () => ConnectionDefs.CleatVars, "").When(p => p.Bool("lCleat")),
                FieldDef.Pick("Ligações", "varCap", "Apoio da treliça no pilar: tipo", () => ConnectionDefs.CapVars, "").When(p => p.Bool("lCap")),
                FieldDef.Pick("Ligações", "varKnee", "Viga × pilar (alma cheia): tipo", () => ConnectionDefs.EndVars, "").When(p => p.Bool("lKnee") && p["tipo"].StartsWith("Alma")),
                FieldDef.Pick("Ligações", "misula", "Viga × pilar: mísula", () => ConnectionDefs.Haunches, "").When(p => p.Bool("lKnee") && p["tipo"].StartsWith("Alma")),
                FieldDef.Pick("Ligações", "varCorr", "Correntes: fixação na terça", () => ConnectionDefs.RodWebVars, ""),
                FieldDef.Pick("Ligações", "varCv", "Contraventos: chapa", () => ConnectionDefs.RodPlateVars, ""),
                FieldDef.Pick("Ligações", "varLong", "Suporte de longarina: tipo", () => ConnectionDefs.GirtVars, "").When(p => p.Bool("fechLat") || p.Bool("fechFrente") || p.Bool("fechFundo")),
            };
            fl.AddRange(SupportDef.Fields("Apoios", p => p.Bool("lBase")));
            return fl;
        }

        public static readonly string[] TieOptions = { "Automático (NBR 8800)", "1 no meio", "2 nos terços", "3" };
        /// <summary>-1 = automático; senão a quantidade fixa de presilhas por barra.</summary>
        public static int TiesForced(ConnParams p)
        {
            string t = p["presN"] ?? "";
            return t.StartsWith("1") ? 1 : t.StartsWith("2") ? 2 : t.StartsWith("3") ? 3 : -1;
        }

        public static readonly string[] BracingPatterns =
        {
            "Vãos extremos", "Extremos e central", "Alternado (liga, salta, liga)", "Todos os vãos", "A cada N vãos", "Lista de vãos"
        };

        /// <summary>Vãos (0 = primeiro) que recebem contravento, conforme o padrão escolhido. n = número de vãos.</summary>
        public static List<int> BracedBays(string pattern, string list, int every, int n)
        {
            var r = new List<int>();
            if (n <= 0) return r;
            pattern = pattern ?? "";
            if (pattern.StartsWith("Todos")) for (int i = 0; i < n; i++) r.Add(i);
            else if (pattern.StartsWith("Alternado")) { for (int i = 0; i < n; i += 2) r.Add(i); r.Add(n - 1); }
            else if (pattern.StartsWith("A cada")) { int k = Math.Max(1, every); for (int i = 0; i < n; i += k) r.Add(i); r.Add(n - 1); }
            else if (pattern.StartsWith("Lista"))
            {
                foreach (var tok in (list ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(tok.Trim(), out int v) && v >= 1 && v <= n) r.Add(v - 1);
                if (r.Count == 0) r.Add(0);
            }
            else
            {
                r.Add(0); r.Add(n - 1);
                if (pattern.StartsWith("Extremos e") && n >= 5) r.Add(n / 2);
            }
            return r.Distinct().OrderBy(x => x).ToList();
        }

        /// <summary>Montante = diagonal quando "montIgual" está marcado.</summary>
        public static string Mont(ConnParams p) => p.Bool("montIgual") ? p["diag"] : p["mont"];
        public static string LatticeMont(ConnParams p) => p.Bool("ptMontIgual") ? p["ptDiag"] : p["ptMont"];

        public static ConnParams Defaults()
        {
            var p = new ConnParams();
            p.Set("vao", 20000); p.Set("npor", 8); p.Set("esp", 5000); p.Set("altura", 6000); p.Set("incl", 10); p.Set("flecha", 0);
            p["aguas"] = "2 águas"; p.Set("eixos", true);
            p["tipo"] = "Alma cheia (viga I)"; p["pilar"] = "W310x38,7"; p["viga"] = "W310x32,7";
            p["trel"] = "Pratt"; p.Set("h0", 600); p.Set("paineis", 0);   // 600 mm no apoio: decisão do Henrique (16/12/2026); com 1000 os banzos ficavam afastados demais
            p["bs"] = "U 150x60x3"; p["bi"] = "U 150x60x3"; p["diag"] = "L 2\" x 3/16\""; p["mont"] = "L 2\" x 3/16\"";
            p["terca"] = "Ue 150x60x20x2,65"; p.Set("smax", 1700);
            p["telha"] = Catalog.RoofSheets.FirstOrDefault(r => r.Name.StartsWith("TP 40/980 #0,50"))?.Name ?? "Não desenhar";
            p.Set("beiral", 0); p.Set("beiralOitao", 0); p.Set("frechalOn", true); p["frechal"] = "Ue 150x60x20x3,00";
            p["corr"] = "Automático"; p["barraCorr"] = "BR 3/8\""; p.Set("tirante", true); p.Set("lCorr", true);
            p["maof"] = "Terça sim, terça não"; p["perfilMaof"] = "L 2\" x 3/16\"";
            p.Set("agrupar", true); p["pilarTipo"] = "Perfil simples";
            p.Set("ptLarg", 400); p["ptBanzo"] = "U 150x60x3"; p["ptDiag"] = "L 1 1/2\" x 3/16\""; p["ptMont"] = "L 1 1/2\" x 3/16\""; p.Set("ptPasso", 400);
            p.Set("postBanzo", true); p.Set("folga", 5); p.Set("folgaNo", 12); p.Set("contraflecha", 0); p.Set("emenda", true); p.Set("barra", 6000); p["aco"] = CoverDef.Steels[0]; p.Set("presilhas", true); p["presN"] = TieOptions[0]; p.Set("lKneeB", true);
            p.Set("fechLat", true); p.Set("fechFrente", false); p.Set("fechFundo", false); p["fechAltura"] = "Toda a altura"; p.Set("fechDe", 0); p.Set("fechAte", 0);
            p["perfilLong"] = "Ue 150x60x20x2,25"; p.Set("smaxLong", 1800); p.Set("lGirt", true); p["telhaFech"] = "Não desenhar";
            p.Set("oitao", true); p["perfilOitao"] = "W150x13,0"; p.Set("espOitao", 6000);
            p.Set("cvCob", true); p.Set("cvLat", true); p["cvVaos"] = "Vãos extremos"; p["barraCv"] = "BR 5/8\""; p.Set("estic", true); p.Set("chapaCv", true); p.Set("cvN", 3); p["cvLista"] = "1";
            p.Set("lBase", true); p["chumb"] = Settings.LastAnchor; p["nchumb"] = "4";
            p.Set("lKnee", true); p.Set("lRidge", true); p.Set("lCap", true); p.Set("lCleat", true);
            p.Set("montIgual", true); p.Set("ptMontIgual", true); p["tipoMaof"] = ConnectionDefs.KneeTypes[0];
            p["varTerca"] = ConnectionDefs.CleatStd; p["varCap"] = ConnectionDefs.CapVars[0]; p["varKnee"] = ConnectionDefs.EndVars[0];
            p["misula"] = ConnectionDefs.Haunches[0]; p["varCorr"] = ConnectionDefs.RodWebVars[0]; p["varCv"] = ConnectionDefs.RodPlateVars[0];
            p["varLong"] = ConnectionDefs.GirtVars[0];
            SupportDef.Defaults(p);
            return p;
        }

        public static List<CheckItem> Check(ConnParams p)
        {
            var r = new List<CheckItem>();
            void need(string key, string label)
            {
                if (Catalog.Find(p[key]) == null) r.Add(new CheckItem(CheckLevel.Erro, $"{label}: perfil \"{p[key]}\" não está nas bibliotecas ativas."));
            }
            bool alma = p["tipo"].StartsWith("Alma");
            bool lattice = p["pilarTipo"].StartsWith("Pilar tre");
            if (lattice) { need("ptBanzo", "Banzos do pilar treliçado"); need("ptDiag", "Diagonais do pilar treliçado"); if (!p.Bool("ptMontIgual")) need("ptMont", "Montantes do pilar treliçado"); }
            else need("pilar", "Pilar");
            need("terca", "Terças");
            if (alma) need("viga", "Viga de cobertura");
            else { need("bs", "Banzo superior"); need("bi", "Banzo inferior"); need("diag", "Diagonais"); if (!p.Bool("montIgual")) need("mont", "Montantes"); }
            if (p.Bool("frechalOn")) need("frechal", "Frechal");
            if (p["corr"] != "Nenhuma") need("barraCorr", "Correntes");
            if (p["maof"] != "Nenhuma") need("perfilMaof", "Mãos-francesas");
            bool anyFech = p.Bool("fechLat") || p.Bool("fechFrente") || p.Bool("fechFundo");
            if (anyFech) need("perfilLong", "Longarinas");
            if ((p.Bool("fechFrente") || p.Bool("fechFundo")) && p.Bool("oitao")) need("perfilOitao", "Pilares de oitão");
            if (lattice)
            {
                var bz = Catalog.Find(p["ptBanzo"]); var dg = Catalog.Find(p["ptDiag"]);
                if (bz != null && dg != null && dg.Shape == ShapeKind.L && (bz.Shape == ShapeKind.U || bz.Shape == ShapeKind.UE || bz.Shape == ShapeKind.UD))
                {
                    double tf = bz.Shape == ShapeKind.U ? bz.Tf : bz.T, gap = bz.D - 2 * tf, leg = Math.Max(dg.Bf, dg.D);
                    if (gap < 2 * leg + 2) r.Add(new CheckItem(CheckLevel.Atencao, $"Pilar treliçado: {dg.Name} dupla não cabe entre as abas do {bz.Name} (vão {gap:0} mm) — sai simples."));
                }
                if (p.Num("ptLarg") < 200) r.Add(new CheckItem(CheckLevel.Erro, "Pilar treliçado com menos de 200 mm entre banzos: confira (mm)."));
            }
            if (!alma)
            {
                var bs = Catalog.Find(p["bs"]); var dg = Catalog.Find(p["diag"]);
                if (bs != null && dg != null && dg.Shape == ShapeKind.L && (bs.Shape == ShapeKind.U || bs.Shape == ShapeKind.UE || bs.Shape == ShapeKind.UD))
                {
                    double tf = bs.Shape == ShapeKind.U ? bs.Tf : bs.T, gap = bs.D - 2 * tf, leg = Math.Max(dg.Bf, dg.D);
                    if (gap < 2 * leg + 2) r.Add(new CheckItem(CheckLevel.Atencao, $"Treliça: {dg.Name} dupla não cabe entre as abas do {bs.Name} (vão livre {gap:0} mm < {2 * leg:0} mm) — sai simples. Aumente o banzo ou reduza a cantoneira."));
                    else r.Add(new CheckItem(CheckLevel.Ok, $"Cantoneira dupla {dg.Name} encostada nas abas do {bs.Name}: sobra {gap - 2 * leg:0} mm entre as pernas."));
                }
            }
            if (p["fechAltura"].StartsWith("Faixa") && p.Num("fechAte") > 0 && p.Num("fechAte") <= p.Num("fechDe"))
                r.Add(new CheckItem(CheckLevel.Erro, "Fechamento: altura final menor que a inicial."));
            if (p.Bool("cvCob") || p.Bool("cvLat")) need("barraCv", "Contraventos");
            if (p.Bool("lBase"))
            {
                Profile colP = lattice ? null : Catalog.Find(p["pilar"]);
                if (colP != null) r.AddRange(SupportDef.Check(p, colP, "Placa de base: "));
            }

            double vao = p.Num("vao"), esp = p.Num("esp"), h = p.Num("altura"), incl = p.Num("incl");
            int n = p.Int("npor");
            if (vao < 3000) r.Add(new CheckItem(CheckLevel.Erro, "Vão menor que 3 m: confira (valores em mm)."));
            if (n < 1) r.Add(new CheckItem(CheckLevel.Erro, "Pelo menos 1 vão entre pórticos."));
            if (esp < 2000) r.Add(new CheckItem(CheckLevel.Erro, "Espaçamento entre pórticos menor que 2 m: confira (mm)."));
            if (h < 2500) r.Add(new CheckItem(CheckLevel.Erro, "Altura menor que 2,5 m: confira (mm)."));
            bool arco = RoofArc.Is(p["aguas"]);
            if (arco && alma) r.Add(new CheckItem(CheckLevel.Erro, "Cobertura em arco só com treliça: mude o tipo de pórtico para Treliça (tesoura).") { Block = true });
            if (arco && (p.Num("flecha") < 0 || p.Num("flecha") > vao / 2)) r.Add(new CheckItem(CheckLevel.Erro, "Flecha do arco fora do possível: use de 0 até metade do vão.") { Block = true });
            if (!arco && incl < 3) r.Add(new CheckItem(CheckLevel.Atencao, $"Inclinação de {incl:0.#}%: abaixo do mínimo usual das telhas trapezoidais (confira o fabricante)."));
            if (!arco && incl > 40) r.Add(new CheckItem(CheckLevel.Atencao, "Inclinação acima de 40%: confira."));
            if (esp > 7500) r.Add(new CheckItem(CheckLevel.Atencao, $"Terças com {esp / 1000:0.0} m de vão: perfis dobrados ficam pesados; avalie treliças ou vigas de terça."));
            if (p.Num("smax") > 2500) r.Add(new CheckItem(CheckLevel.Atencao, "Terças a mais de 2,5 m: confira o vão admissível da telha."));
            // "Não desenhar": nenhuma telha escolhida, não há vão de telha para conferir (FindRoof devolvia a primeira do catálogo
            // e saía um erro falso, com pedido de confirmação; visto no ZWCAD em 18/12/2026)
            var roof = p["telha"] == "Não desenhar" ? null : Catalog.FindRoof(p["telha"]);
            if (roof != null && roof.MaxSpan > 0 && p.Num("smax") > roof.MaxSpan)
                r.Add(new CheckItem(CheckLevel.Erro, $"Espaçamento das terças ({p.Num("smax"):0} mm) maior que o vão estimado da telha {roof.Name} ({roof.MaxSpan:0} mm). Sugestão: espaçamento ≤ {roof.MaxSpan:0} mm.", "Catálogo do fabricante"));
            double bl = p.Num("beiral"), bo = p.Num("beiralOitao");
            if (bl < 0 || bo < 0) r.Add(new CheckItem(CheckLevel.Erro, "Beiral negativo: use 0 para não ter beiral."));
            if (bl > 0 && bl < 300) r.Add(new CheckItem(CheckLevel.Atencao, "Beiral lateral menor que 300 mm: não entra terça no balanço (só a telha avança)."));
            if (bl > 1500) r.Add(new CheckItem(CheckLevel.Atencao, $"Beiral lateral de {bl / 1000:0.00} m em balanço: verifique o banzo/viga no balanço e preveja mão-francesa ou escora no pilar."));
            if (bo > esp / 3) r.Add(new CheckItem(CheckLevel.Atencao, $"Beiral de oitão de {bo / 1000:0.00} m: balanço da terça maior que 1/3 do vão ({esp / 3000:0.00} m). Verifique a terça."));
            else if (bl > 0 || bo > 0) r.Add(new CheckItem(CheckLevel.Ok, $"Beiral: {bl:0} mm lateral · {bo:0} mm no oitão"));
            if (!alma && p.Num("h0") < 400) r.Add(new CheckItem(CheckLevel.Atencao, "Treliça com menos de 40 cm no apoio: ligação difícil de executar."));
            if (alma && vao > 30000) r.Add(new CheckItem(CheckLevel.Atencao, "Vão acima de 30 m em alma cheia: avalie pórtico treliçado ou mísulas."));
            if (!p.Bool("cvCob") || !p.Bool("cvLat"))
                r.Add(new CheckItem(CheckLevel.Atencao, "Sem contraventamento em X em algum plano: garanta a estabilidade longitudinal de outra forma."));
            var corr = SagRodLines(p);
            if (corr == 0 && esp > 4500) r.Add(new CheckItem(CheckLevel.Atencao, "Terças acima de 4,5 m sem correntes: mesa livre muito longa."));

            // esbeltez das terças (eixo fraco travado pelas correntes)
            var t = Catalog.Find(p["terca"]);
            if (t != null)
            {
                var sp = SectionGeometry.Props(t);
                double lb = esp / (corr + 1);
                if (sp.rmin > 0 && lb / sp.rmin > 200)
                    r.Add(new CheckItem(CheckLevel.Atencao, $"Terça com L/r = {lb / sp.rmin:0} entre correntes (> 200): aumente as correntes.", "NBR 8800 5.3.4"));
            }
            var lay = new ShedLayout(p);
            if (lay.Arc != null) RoofArc.Check(r, lay.Arc, lay.ArcBottom, p["telha"] != "Não desenhar", false);
            if (lay.Valid)
                r.Add(new CheckItem(CheckLevel.Ok, $"{n + 1} pórticos · {lay.PurlinLinesTotal} linhas de terças · {(lay.Arc != null ? "topo do arco" : "cumeeira")} a {lay.RidgeZ / 1000:0.00} m"));
            return r;
        }

        public static int SagRodLines(ConnParams p)
        {
            string c = p["corr"];
            if (c == "Nenhuma") return 0;
            if (c.StartsWith("1")) return 1;
            if (c.StartsWith("2")) return 2;
            if (c.StartsWith("3")) return 3;
            double esp = p.Num("esp");
            return esp < 3500 ? 0 : esp <= 6500 ? 1 : 2;
        }
    }

    /// <summary>Geometria do galpão (sem CAD): usada pela pré-visualização e pela construção.</summary>
    public class ShedLayout
    {
        public bool Valid, TwoWaters, Truss, LatticeColumn;
        public double W, Lb, H, S, Alpha;    // vão, espaçamento, altura, inclinação (razão), ângulo (rad)
        public int N;                        // vãos entre pórticos
        public double DC, DR, DT, TKnee, TRidge, H0, DBS, DBI, TCap;
        public int Panels;
        /// <summary>Banzo superior em arco (segmentos retos de nó a nó); null = cobertura reta.</summary>
        public RoofArc Arc;
        /// <summary>Arco com o banzo inferior paralelo ao superior.</summary>
        public bool ArcBottom;
        double seat;                          // meio comprimento da chapa de apoio sobre o pilar
        public double Eave, Gable;            // beiral lateral (além do eixo do pilar) e de oitão (além do 1º/último pórtico)
        public List<double> PurlinYLeft = new List<double>(), PurlinYRight = new List<double>();

        public ShedLayout(ConnParams p)
        {
            W = p.Num("vao"); Lb = p.Num("esp"); H = p.Num("altura"); S = p.Num("incl") / 100.0; N = p.Int("npor");
            Truss = !p["tipo"].StartsWith("Alma");
            bool arco = Truss && RoofArc.Is(p["aguas"]);
            TwoWaters = p["aguas"].StartsWith("2") || arco;      // no arco, terças e travamentos seguem as duas metades
            if (RoofArc.Is(p["aguas"])) S = 0;
            Alpha = Math.Atan(S);
            LatticeColumn = (p["pilarTipo"] ?? "").StartsWith("Pilar tre");
            DC = LatticeColumn ? p.Num("ptLarg", 400) + (Catalog.Find(p["ptBanzo"])?.Bf ?? 60) : Catalog.Find(p["pilar"])?.D ?? 300;
            DR = Catalog.Find(p["viga"])?.D ?? 300;
            DT = Catalog.Find(p["terca"])?.D ?? 150;
            DBS = InPlane(Catalog.Find(p["bs"]));     // banzo U/Ue com alma horizontal: ocupa a largura da aba
            DBI = InPlane(Catalog.Find(p["bi"]));
            H0 = p.Num("h0");
            TKnee = !Truss && p.Bool("lKnee") ? Catalog.CommercialThickness(DR >= 400 ? 19 : 16) : 0;
            TRidge = !Truss && TwoWaters && p.Bool("lRidge") ? Catalog.CommercialThickness(DR >= 400 ? 19 : 16) : 0;
            TCap = Truss && p.Bool("lCap") ? Catalog.CommercialThickness(16) : 0;
            Valid = W > 1000 && Lb > 1000 && H > 1000 && N >= 1;
            if (!Valid) return;
            int pan = p.Int("paineis");
            if (pan <= 0) pan = (int)Math.Max(4, Math.Round(W / 1500.0));
            if (TwoWaters && pan % 2 == 1) pan++;
            Panels = pan;
            if (arco)
            {
                Arc = new RoofArc(0, W, RoofArc.RiseOf(p.Num("flecha"), W), pan);
                ArcBottom = RoofArc.IsParallel(p["aguas"]);
                seat = Math.Min((LatticeColumn ? DC : ConnectionDefs.DefaultsCapPlate(Catalog.Find(p["pilar"])).Num("L")) / 2, (Arc.Y[1] - Arc.Y[0]) / 2);
            }

            double yEnd = TwoWaters ? W / 2 : W;
            double y0 = Truss ? 150 : DC / 2 + TKnee + FirstPurlinGap(p, Alpha);
            double y1 = yEnd - (TwoWaters ? 150 : y0);
            double smaxH = Math.Max(500, p.Num("smax")) * Math.Cos(Alpha);
            int m = Math.Max(1, (int)Math.Ceiling((y1 - y0) / smaxH));
            Eave = Math.Max(0, p.Num("beiral")); Gable = Math.Max(0, p.Num("beiralOitao"));
            if (Eave >= 300)
            {
                // terças do beiral: da ponta do balanço (100 mm antes) até a primeira terça sobre o pórtico
                double yE = -Eave + 100;
                int me = Math.Max(1, (int)Math.Ceiling((y0 - yE) / smaxH));
                for (int i = 0; i < me; i++) PurlinYLeft.Add(yE + (y0 - yE) * i / me);
            }
            if (Arc != null) PurlinYLeft.AddRange(Arc.Purlins(y0, y1, Math.Max(500, p.Num("smax"))));
            else for (int i = 0; i <= m; i++) PurlinYLeft.Add(y0 + (y1 - y0) * i / m);
            if (TwoWaters) PurlinYRight = PurlinYLeft.Select(y => W - y).ToList();
            else if (Eave >= 300)
            {
                // 1 água: beiral também no lado alto
                double yE = W + Eave - 100, yl = PurlinYLeft.Last();
                int me = Math.Max(1, (int)Math.Ceiling((yE - yl) / smaxH));
                for (int i = 1; i <= me; i++) PurlinYLeft.Add(yl + (yE - yl) * i / me);
            }
        }

        /// <summary>2.20.12: distância da face da chapa de extremidade viga × pilar até a 1ª terça (alma cheia).
        /// Era sempre 100 mm; a aba deitada do suporte de terça entrava na chapa de extremidade (visto no ZWCAD:
        /// 18 cruzamentos de ~4.000 mm³). Agora 100 mm ou, se não couber, o preciso para a aba passar a 10 mm da chapa.</summary>
        public static double FirstPurlinGap(ConnParams p, double alpha)
        {
            double gap = 100;
            if (!p.Bool("lCleat")) return gap;
            var t = Catalog.Find(p["terca"]);
            if (t == null) return gap;
            var cp = ConnectionDefs.DefaultsCleat(t);
            if (!string.IsNullOrEmpty(p["varTerca"])) cp["var"] = p["varTerca"];
            string vr = cp["var"] ?? "";
            bool bolted = ConnectionDefs.CleatBolted(cp);
            double aba = bolted ? Math.Max(30, cp.Num("aba", 75)) : vr.StartsWith("Cantoneira") || vr.StartsWith("Chapa dobrada") ? Math.Max(30, cp.Num("aba", 50)) : cp.Num("t", 6);
            double alcance = (t.Bf / 2 + aba) * Math.Cos(alpha) + 10;
            return Math.Max(gap, Math.Ceiling(alcance / 5) * 5);
        }

        /// <summary>2.20.12: quanto o nó do contravento de cobertura sai da linha da terça, ao longo da viga, para a chapa
        /// de contravento não entrar no suporte de terça nem na terça (visto no ZWCAD: até 4.337 mm³). Meia largura da
        /// terça + aba do suporte + meia chapa + 10 mm, de 5 em 5. 0 quando o contravento não é barra redonda com chapa.</summary>
        public static double BraceNodeShift(ConnParams p, bool comChapa)
        {
            var rod = Catalog.Find(p["barraCv"]);
            var t = Catalog.Find(p["terca"]);
            if (!comChapa || rod == null || rod.Shape != ShapeKind.BR || t == null) return 0;
            double aba = 0;
            if (p.Bool("lCleat"))
            {
                var cp = ConnectionDefs.DefaultsCleat(t);
                if (!string.IsNullOrEmpty(p["varTerca"])) cp["var"] = p["varTerca"];
                string vr = cp["var"] ?? "";
                aba = ConnectionDefs.CleatBolted(cp) ? Math.Max(30, cp.Num("aba", 75)) : vr.StartsWith("Cantoneira") || vr.StartsWith("Chapa dobrada") ? Math.Max(30, cp.Num("aba", 50)) : cp.Num("t", 6);
            }
            double b = ConnectionDefs.DefaultsRodPlate(rod).Num("b");
            return Math.Ceiling((t.Bf / 2 + aba + b / 2 + 10) / 5) * 5;
        }

        /// <summary>Leva as duas pontas do contravento para dentro do painel, <paramref name="s"/> mm cada (se o painel comportar).</summary>
        public static void ShiftBraceNodes(ref double ya, ref double yb, double s)
        {
            if (s <= 0 || Math.Abs(yb - ya) < 4 * s) return;
            double sg = Math.Sign(yb - ya);
            ya += sg * s; yb -= sg * s;
        }

        static double InPlane(Profile pr) => pr == null ? 150 : (pr.Shape == ShapeKind.U || pr.Shape == ShapeKind.UE || pr.Shape == ShapeKind.UD) ? pr.Bf : pr.D;

        public int PurlinLinesTotal => PurlinYLeft.Count + PurlinYRight.Count;
        /// <summary>A terça está sobre o pórtico (entre os pilares), e não no balanço do beiral.</summary>
        public bool OverFrame(double y) => y > 1 && y < W - 1;
        public double RidgeY => TwoWaters ? W / 2 : W;

        /// <summary>Linha de apoio das terças (topo da viga ou do banzo superior).</summary>
        public double RoofZ(double y)
        {
            if (Arc != null) { double g = Arc.Slope(y); return TopChordZ(y) + DBS / 2 * Math.Sqrt(1 + g * g); }
            double yy = TwoWaters && y > W / 2 ? W - y : y;
            return Truss ? BottomChordZ + H0 + S * yy + DBS / 2 : H + S * yy;
        }

        /// <summary>Eixo do banzo inferior (treliça apoiada sobre a chapa de topo do pilar).</summary>
        public double BottomChordZ => H + TCap + DBI / 2;

        /// <summary>Eixo do banzo superior em y.</summary>
        public double TopChordZ(double y)
        {
            if (Arc != null) return BottomChordZ + H0 + Arc.At(y);
            double yy = TwoWaters && y > W / 2 ? W - y : y;
            return BottomChordZ + H0 + S * yy;
        }

        public double RidgeZ => RoofZ(RidgeY);

        /// <summary>Inclinação (dz/dy) da cobertura em y.</summary>
        public double Slope(double y) => Arc != null ? Arc.Slope(y) : TwoWaters && y > W / 2 ? -S : S;

        /// <summary>Vértices do banzo superior entre as pontas dadas (o banzo é reto entre dois vértices).</summary>
        public List<P2> TopPath(double ya, double yb)
        {
            var ys = new List<double> { ya };
            if (Arc != null) ys.AddRange(Arc.Y.Skip(1).Take(Arc.Y.Count - 2));
            else if (TwoWaters) ys.Add(W / 2);
            ys.Add(yb);
            return ys.Select(y => new P2(y, TopChordZ(y))).ToList();
        }

        /// <summary>Vértices do banzo inferior. Em arco, começa com um trecho horizontal sobre a chapa de topo do pilar.</summary>
        public List<P2> BotPath()
        {
            double zb = BottomChordZ;
            if (Arc == null || !ArcBottom) return new List<P2> { new P2(0, zb), new P2(W, zb) };
            var r = new List<P2> { new P2(0, zb), new P2(seat, zb) };
            for (int k = 1; k + 1 < Arc.Y.Count; k++) r.Add(new P2(Arc.Y[k], zb + Arc.Z[k]));
            r.Add(new P2(W - seat, zb)); r.Add(new P2(W, zb));
            return r;
        }

        /// <summary>Eixo do banzo inferior em y.</summary>
        public double BotZ(double y)
        {
            if (Arc == null || !ArcBottom) return BottomChordZ;
            var v = BotPath();
            int k = 0; while (k + 2 < v.Count && y > v[k + 1].X) k++;
            return v[k].Y + (v[k + 1].Y - v[k].Y) / (v[k + 1].X - v[k].X) * (y - v[k].X);
        }

        /// <summary>Topo do pilar no lado y = 0 (side = 0) ou y = W (side = 1).</summary>
        public double ColumnTop(int side)
        {
            if (Truss) return H;
            double y = side == 0 ? DC / 2 : W - DC / 2;
            return RoofZ(y);
        }

        /// <summary>Normal (y, z) do plano da água em y.</summary>
        public void Normal(double y, out double ny, out double nz)
        {
            if (Arc != null) { double g = Arc.Slope(y), l = Math.Sqrt(1 + g * g); ny = -g / l; nz = 1 / l; return; }
            bool right = TwoWaters && y > W / 2;
            ny = (right ? 1 : -1) * Math.Sin(Alpha);
            nz = Math.Cos(Alpha);
        }

        /// <summary>Nós da treliça: y dos nós (painéis iguais).</summary>
        public List<double> TrussNodes()
        {
            if (Arc != null) return Arc.Y.ToList();
            var l = new List<double>();
            for (int k = 0; k <= Panels; k++) l.Add(W * k / Panels);
            return l;
        }
    }
}
