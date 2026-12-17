using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Macros da 2.12 (proposta aprovada em 17/12/2026): escada reta, em L e em U, e guarda-corpo. Peças soldadas de
    /// fábrica. Os avisos usam as medidas da NR-12 confirmadas pelo dono: corrimão de 1100 a 1200 mm, travessa a 700,
    /// rodapé de 200, escada de 20° a 45°, largura mínima de 600, espelho até 250, piso mínimo de 150 e patamar a cada
    /// 3,00 m de desnível. São avisos de atenção: não impedem de gerar.
    /// </summary>
    public static partial class ConnectionDefs
    {
        public const string Stair = "ESCADA";
        public const string Rail = "GUARDA_CORPO";

        public static readonly string[] StairTypes = { "Reta", "Em L", "Em U" };
        public static readonly string[] StairTurns = { "Esquerda", "Direita" };
        public static readonly string[] StairRails = { "Nos dois lados", "Só à esquerda", "Só à direita", "Sem guarda-corpo" };
        public static readonly string[] RailFeet = { "Soldado na estrutura", "Chapa de pé parafusada" };
        public static readonly string[] RailMids = { "1", "2", "0" };

        // limites da NR-12 confirmados pelo dono em 17/12/2026
        public const double NrCorrMin = 1100, NrCorrMax = 1200, NrTravessa = 700, NrRodape = 200,
                            NrAngMin = 20, NrAngMax = 45, NrLargMin = 600, NrEspelhoMax = 250, NrPisoMin = 150, NrPatamar = 3000;

        static ConnDef Get212(string type) => type == Stair ? StairDef() : type == Rail ? RailDef() : Get213(type);
        static string Title212(string type) => type == Stair ? "Escada" : type == Rail ? "Guarda-corpo" : Title213(type);

        // ================================================================ GUARDA-CORPO

        static IEnumerable<FieldDef> RailFields(string sec, Func<ConnParams, bool> quando)
        {
            bool Um(ConnParams p) => quando(p) && p["gcNtrav"] == "1";
            bool Rod(ConnParams p) => quando(p) && p.Bool("gcRodape");
            bool Pe(ConnParams p) => quando(p) && (p["gcPe"] ?? "").StartsWith("Chapa");
            return new[]
            {
                FieldDef.Prof(sec, "gcMont", "Montante", "Tubo quadrado ou redondo.").When(quando),
                FieldDef.Prof(sec, "gcCorr", "Corrimão", "Tubo redondo, por cima dos montantes.").When(quando),
                FieldDef.Prof(sec, "gcTrav", "Travessa intermediária", "Entre os montantes.").When(p => quando(p) && p["gcNtrav"] != "0"),
                FieldDef.Num(sec, "gcH", "Altura do corrimão", "mm", "Do piso (ou da linha dos degraus) ao topo do corrimão. NR-12: 1100 a 1200.").When(quando),
                FieldDef.Pick(sec, "gcNtrav", "Travessas intermediárias", () => RailMids, "Com 2, ficam nos terços da altura.").When(quando),
                FieldDef.Num(sec, "gcHtrav", "Altura da travessa", "mm", "NR-12: 700.").When(Um),
                FieldDef.Num(sec, "gcVao", "Distância máxima entre montantes", "mm", "Cada trecho é dividido em vãos iguais, não maiores que isso.").When(quando),
                FieldDef.Check(sec, "gcRodape", "Rodapé", "Chapa em pé nos trechos horizontais. Em escada não é criado (a longarina faz o papel).").When(quando),
                FieldDef.Num(sec, "gcHrod", "Altura do rodapé", "mm", "NR-12: 200.").When(Rod),
                FieldDef.Pick(sec, "gcTrod", "Espessura do rodapé", Thick, "").When(Rod),
                FieldDef.Pick(sec, "gcPe", "Pé do montante", () => RailFeet, "Chapa de pé: 100 × 100 com 2 furos Ø 14, para parafusar.").When(quando),
                FieldDef.Pick(sec, "gcTpe", "Espessura da chapa de pé", Thick, "").When(Pe),
                FieldDef.Num(sec, "gcModulo", "Módulo máximo (transporte)", "mm", "O corrimão é dividido em peças até esse comprimento, sempre sobre um montante.").When(quando),
            };
        }

        static void RailChecks(List<CheckItem> r, ConnParams p)
        {
            foreach (var k in new[] { "gcMont", "gcCorr" }.Concat(p["gcNtrav"] != "0" ? new[] { "gcTrav" } : new string[0]))
                if (Catalog.Find(p[k]) == null) r.Add(new CheckItem(CheckLevel.Erro, $"Guarda-corpo: perfil \"{p[k]}\" não está nas bibliotecas ativas."));
            double h = p.Num("gcH");
            if (h < 300) { r.Add(new CheckItem(CheckLevel.Erro, "Guarda-corpo: altura do corrimão muito pequena (mm).")); return; }
            if (p.Num("gcVao") < 200) r.Add(new CheckItem(CheckLevel.Erro, "Guarda-corpo: distância entre montantes muito pequena (mm)."));
            if (h < NrCorrMin - 0.01 || h > NrCorrMax + 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Corrimão a {h:0} mm: a NR-12 pede de {NrCorrMin:0} a {NrCorrMax:0} mm.", "NR-12 Anexo III"));
            else r.Add(new CheckItem(CheckLevel.Ok, $"Corrimão a {h:0} mm ({NrCorrMin:0} a {NrCorrMax:0})", "NR-12"));
            if (p["gcNtrav"] == "0") r.Add(new CheckItem(CheckLevel.Atencao, $"Sem travessa intermediária: a NR-12 pede uma a {NrTravessa:0} mm.", "NR-12 Anexo III"));
            else if (p["gcNtrav"] == "1" && Math.Abs(p.Num("gcHtrav") - NrTravessa) > 0.5) r.Add(new CheckItem(CheckLevel.Atencao, $"Travessa a {p.Num("gcHtrav"):0} mm: a NR-12 pede {NrTravessa:0} mm.", "NR-12 Anexo III"));
            else if (p["gcNtrav"] == "1") r.Add(new CheckItem(CheckLevel.Ok, $"Travessa intermediária a {NrTravessa:0} mm", "NR-12"));
            if (!p.Bool("gcRodape")) r.Add(new CheckItem(CheckLevel.Atencao, $"Sem rodapé: a NR-12 pede rodapé de {NrRodape:0} mm.", "NR-12 Anexo III"));
            else if (p.Num("gcHrod") < NrRodape - 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Rodapé de {p.Num("gcHrod"):0} mm: a NR-12 pede {NrRodape:0} mm.", "NR-12 Anexo III"));
            else r.Add(new CheckItem(CheckLevel.Ok, $"Rodapé de {p.Num("gcHrod"):0} mm", "NR-12"));
        }

        /// <summary>Alturas (do piso ao eixo) das travessas intermediárias.</summary>
        public static List<double> RailMidHeights(ConnParams p)
        {
            double h = p.Num("gcH");
            switch (p["gcNtrav"])
            {
                case "0": return new List<double>();
                case "2": return new List<double> { h / 3, 2 * h / 3 };
                default: return new List<double> { p.Num("gcHtrav", NrTravessa) };
            }
        }

        static ConnDef RailDef()
        {
            var d = new ConnDef
            {
                Type = Rail, Title = "Guarda-corpo", Subtitle = "Montantes, corrimão, travessa intermediária e rodapé ao longo do caminho clicado",
                Tip = "Tudo soldado de fábrica. O rodapé fica do lado esquerdo do sentido em que você clicou. Resistência do guarda-corpo: conferir fora do programa."
            };
            d.Fields.AddRange(RailFields("Guarda-corpo", p => true));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                RailChecks(r, p);
                if (p.Num("_comp") > 0) r.Add(new CheckItem(CheckLevel.Ok, $"Caminho de {(p.Num("_comp") / 1000).ToString("0.00", Br)} m em {p.Int("_trechos", 1)} trecho(s)"));
                return r;
            };
            return d;
        }

        static void RailDefaults(ConnParams p)
        {
            var mont = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TR && x.D >= 40 && Math.Abs(x.D - x.Bf) < 0.5).OrderBy(x => x.T >= 2 ? 0 : 1).ThenBy(x => x.D).ThenBy(x => x.KgM).FirstOrDefault()
                       ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.TR) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.TC);
            var corr = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TC && x.D >= 42).OrderBy(x => x.D).ThenBy(x => x.KgM).FirstOrDefault() ?? mont;
            var trav = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TC && x.D >= 26).OrderBy(x => x.D).ThenBy(x => x.KgM).FirstOrDefault() ?? corr;
            p["gcMont"] = mont?.Name ?? ""; p["gcCorr"] = corr?.Name ?? ""; p["gcTrav"] = trav?.Name ?? "";
            p.Set("gcH", NrCorrMin); p["gcNtrav"] = "1"; p.Set("gcHtrav", NrTravessa); p.Set("gcVao", 1500);
            p.Set("gcRodape", true); p.Set("gcHrod", NrRodape); p.Set("gcTrod", CommercialOr(3));
            p["gcPe"] = RailFeet[0]; p.Set("gcTpe", CommercialOr(6.3)); p.Set("gcModulo", 6000);
        }

        public static ConnParams DefaultsRail() { var p = new ConnParams(); RailDefaults(p); return p; }

        // ================================================================ ESCADA

        /// <summary>Contas da escada: número de espelhos, espelho e piso reais e divisão entre os lances.</summary>
        public class StairCalc
        {
            public int N, N1, N2;              // espelhos no total e em cada lance (N2 = 0 na reta)
            public double E, G, Ang;           // espelho, piso (avanço por degrau) e ângulo, mm e graus
            public bool Ok;
            public StairCalc(ConnParams p)
            {
                double H = p.Num("H"), alvo = Math.Max(50, p.Num("espelho", 180));
                Ang = p.Num("ang", 38);
                if (H < 300 || Ang < 5 || Ang > 80) return;
                N = Math.Max(2, (int)Math.Round(H / alvo));
                bool reta = (p["tipo"] ?? "").StartsWith("Reta");
                if (!reta && N < 4) N = 4;
                E = H / N; G = E / Math.Tan(Ang * Math.PI / 180);
                N1 = reta ? N : (N + 1) / 2; N2 = N - N1;
                Ok = true;
            }
        }

        static ConnDef StairDef()
        {
            bool Dobra(ConnParams p) => !(p["tipo"] ?? "").StartsWith("Reta");
            bool Gc(ConnParams p) => !(p["gc"] ?? "").StartsWith("Sem");
            var d = new ConnDef
            {
                Type = Stair, Title = "Escada", Subtitle = "Escada reta, em L ou em U — longarinas, degraus de chapa dobrada, patamar e guarda-corpo",
                Tip = "Degraus soldados nas longarinas. As pontas das longarinas saem sem corte em ângulo: ajuste na fabricação. Resistência: conferir fora do programa."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Geometria", "tipo", "Tipo", () => StairTypes, "Em L e em U têm patamar intermediário com pilaretes."),
                FieldDef.Pick("Geometria", "giro", "Giro no patamar", () => StairTurns, "Para quem sobe.").When(Dobra),
                FieldDef.Num("Geometria", "H", "Desnível", "mm", "Do piso de baixo ao piso de cima."),
                FieldDef.Num("Geometria", "ang", "Ângulo", "graus", "NR-12: 20° a 45°."),
                FieldDef.Num("Geometria", "larg", "Largura útil", "mm", "Entre as longarinas. NR-12: mínimo 600."),
                FieldDef.Num("Geometria", "espelho", "Espelho desejado", "mm", "O programa ajusta para um número inteiro de degraus. NR-12: até 250."),
                FieldDef.Num("Geometria", "patamar", "Comprimento do patamar", "mm", "No sentido de chegada do primeiro lance.").When(Dobra),
                FieldDef.Num("Geometria", "vaoU", "Vão entre os lances", "mm", "").When(p => (p["tipo"] ?? "").EndsWith("U")),
                FieldDef.Check("Geometria", "patTopo", "Patamar no topo", "Plataforma na chegada, na continuação do último lance. Sem pilaretes: ligue à estrutura."),
                FieldDef.Num("Geometria", "patTopoL", "Comprimento do patamar do topo", "mm", "").When(p => p.Bool("patTopo")),
                FieldDef.Prof("Peças", "long", "Longarinas e vigas do patamar", "Perfil U."),
                FieldDef.Pick("Peças", "tDeg", "Chapa do degrau (xadrez)", Thick, "Dobrada, com aba na frente."),
                FieldDef.Num("Peças", "abaDeg", "Aba do degrau", "mm", ""),
                FieldDef.Pick("Peças", "tPiso", "Chapa do patamar (xadrez)", Thick, "").When(p => Dobra(p) || p.Bool("patTopo")),
                FieldDef.Prof("Peças", "pilarete", "Pilaretes do patamar", "").When(Dobra),
                FieldDef.Check("Peças", "chapas", "Chapas de base e de topo", "Com 2 furos Ø 18 cada, para chumbador ou parafuso (não criados)."),
                FieldDef.Pick("Guarda-corpo", "gc", "Guarda-corpo", () => StairRails, "Esquerda e direita de quem sobe."),
            });
            d.Fields.AddRange(RailFields("Guarda-corpo", Gc));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var c = new StairCalc(p);
                if (!c.Ok) { r.Add(new CheckItem(CheckLevel.Erro, "Desnível (mínimo 300 mm) ou ângulo fora do possível.")); return r; }
                var lg = Catalog.Find(p["long"]);
                if (lg == null) r.Add(new CheckItem(CheckLevel.Erro, $"Longarina: perfil \"{p["long"]}\" não está nas bibliotecas ativas."));
                if (Dobra(p) && Catalog.Find(p["pilarete"]) == null) r.Add(new CheckItem(CheckLevel.Erro, $"Pilarete: perfil \"{p["pilarete"]}\" não está nas bibliotecas ativas."));
                double larg = p.Num("larg");
                if (larg < 300) r.Add(new CheckItem(CheckLevel.Erro, "Largura útil muito pequena (mm)."));
                r.Add(new CheckItem(CheckLevel.Ok, $"{c.N} espelhos de {(c.E).ToString("0.#", Br)} mm, piso de {(c.G).ToString("0.#", Br)} mm" + (c.N2 > 0 ? $" ({c.N1} + {c.N2} por lance)" : "")));
                if (c.Ang < NrAngMin - 0.01 || c.Ang > NrAngMax + 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Ângulo de {(c.Ang).ToString("0.#", Br)}°: a NR-12 pede de {NrAngMin:0}° a {NrAngMax:0}° para escada de degraus.", "NR-12 Anexo III"));
                if (larg < NrLargMin - 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Largura útil de {larg:0} mm: a NR-12 pede no mínimo {NrLargMin:0} mm.", "NR-12 Anexo III"));
                if (c.E > NrEspelhoMax + 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Espelho de {(c.E).ToString("0.#", Br)} mm: a NR-12 pede até {NrEspelhoMax:0} mm.", "NR-12 Anexo III"));
                if (c.G < NrPisoMin - 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Piso de {(c.G).ToString("0.#", Br)} mm: a NR-12 pede no mínimo {NrPisoMin:0} mm.", "NR-12 Anexo III"));
                double lance = Math.Max(c.N1, c.N2) * c.E;
                if (lance > NrPatamar + 0.5) r.Add(new CheckItem(CheckLevel.Atencao, $"Lance com {(lance / 1000).ToString("0.00", Br)} m de desnível sem patamar: a NR-12 pede patamar a cada {(NrPatamar / 1000).ToString("0.00", Br)} m." + (Dobra(p) ? "" : " Use a escada em L ou em U."), "NR-12 Anexo III"));
                if (lg != null && lg.D / Math.Cos(c.Ang * Math.PI / 180) < c.E + 60) r.Add(new CheckItem(CheckLevel.Atencao, "Longarina baixa para o degrau: a chapa do degrau passa da altura do perfil."));
                if (Dobra(p) && p.Num("patamar") < larg - 0.01) r.Add(new CheckItem(CheckLevel.Atencao, "Patamar mais curto que a largura da escada."));
                if (Gc(p)) RailChecks(r, p); else r.Add(new CheckItem(CheckLevel.Atencao, "Escada sem guarda-corpo."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsStair(double desnivel = 3000)
        {
            var p = new ConnParams();
            var u = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.U && x.D >= 200).OrderBy(x => x.D).ThenBy(x => x.KgM).FirstOrDefault() ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.U);
            var pil = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.TR && x.D >= 80 && Math.Abs(x.D - x.Bf) < 0.5).OrderBy(x => x.D).ThenBy(x => x.KgM).FirstOrDefault()
                      ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.TR) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.I);
            p["tipo"] = StairTypes[0]; p["giro"] = StairTurns[0];
            p.Set("H", desnivel); p.Set("ang", 38); p.Set("larg", 800); p.Set("espelho", 180); p.Set("patamar", 800); p.Set("vaoU", 100);
            p.Set("patTopo", false); p.Set("patTopoL", 800);
            p["long"] = u?.Name ?? ""; p.Set("tDeg", CommercialOr(4.75)); p.Set("abaDeg", 30); p.Set("tPiso", CommercialOr(4.75)); p["pilarete"] = pil?.Name ?? "";
            p.Set("chapas", true);
            p["gc"] = StairRails[0];
            RailDefaults(p);
            return p;
        }
    }
}
