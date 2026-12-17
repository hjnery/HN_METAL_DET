using System;
using System.Collections.Generic;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Primitiva de um croqui de ligação (coordenadas num quadro 220 × 150, y para baixo).</summary>
    public class Sk
    {
        public char K;            // 'L' linha/polilinha, 'P' polígono, 'C' círculo, 'T' texto
        public double[] P;        // pontos (círculo: cx, cy, r)
        public string S = "thin"; // main (peça de apoio), sec (peça que chega), plate, bolt, weld, conc, thin, dash, rod
        public string Text;
    }

    /// <summary>Uma opção de ligação mostrada na galeria: tipo, variante (valor do campo "var"), título e para que serve.</summary>
    public class ConnVariant
    {
        public string Type, Var, Title, Desc;
        public ConnVariant(string type, string v, string title, string desc) { Type = type; Var = v; Title = title; Desc = desc; }
    }

    /// <summary>
    /// Galeria de opções de cada ligação e o croqui de cada opção. O croqui é esquemático (mostra a ideia da solução:
    /// o que é soldado, o que é parafusado, onde fica a chapa); a figura cotada com os valores digitados continua
    /// sendo a pré-visualização da janela de parâmetros.
    /// </summary>
    public static partial class ConnSketch
    {
        public const double W = 220, H = 150;

        public static List<ConnVariant> Variants(string type)
        {
            var l = new List<ConnVariant>();
            void A(string v, string t, string d, string ty = null) => l.Add(new ConnVariant(ty ?? type, v, t, d));
            switch (type)
            {
                case ConnectionDefs.EndPlate:
                    A(ConnectionDefs.EndVars[0], "Chapa de topo estendida", "Rígida. Chapa soldada na viga e parafusada no pilar, passando das mesas. A mais usada em pórtico.");
                    A(ConnectionDefs.EndVars[4], "Chapa de topo faceada", "Semirrígida. Chapa só na altura da viga, sem prolongamento.");
                    A(ConnectionDefs.EndVars[6], "Talas de mesa + chapa de alma", "Rígida, toda parafusada em obra: talas soldadas no pilar pegam as mesas; a alma vai numa aleta.");
                    A(ConnectionDefs.EndVars[3], "Soldada direta", "Rígida, sem chapa. Mesas com penetração total e entalhe de acesso na alma; alma com filete dos dois lados.");
                    A(ConnectionDefs.EndVars[1], "Cantoneira dupla", "Flexível (só cortante). Duas cantoneiras parafusadas na alma da viga e no pilar.");
                    A(ConnectionDefs.EndVars[2], "Chapa simples (aleta)", "Flexível. Uma chapa soldada no pilar, parafusada na alma da viga.");
                    A(ConnectionDefs.EndVars[5], "Assento + cantoneira de topo", "Flexível. A viga apoia numa cantoneira de assento; outra em cima só estabiliza.");
                    break;
                case ConnectionDefs.BeamBeam:
                    A(ConnectionDefs.BeamBeamVars[0], "Chapa simples (aleta)", "A mais comum em mezanino: aleta soldada na alma da viga principal, parafusada na alma da secundária.");
                    A(ConnectionDefs.BeamBeamVars[1], "Cantoneira dupla", "Duas cantoneiras parafusadas nas duas almas. Não exige solda de campo.");
                    A(ConnectionDefs.BeamBeamVars[2], "Chapa de topo na alma", "Chapa soldada na ponta da secundária, parafusada na alma da principal.");
                    A(ConnectionDefs.BeamBeamVars[3], "Assento", "A secundária apoia numa cantoneira soldada na alma da principal (vigas de alturas bem diferentes).");
                    A(ConnectionDefs.BeamBeamVars[4], "Soldada direta na alma", "Sem chapa: a alma da secundária é soldada na alma da principal com filete dos dois lados; as mesas são recortadas, com o canto arredondado.");
                    break;
                case ConnectionDefs.KneeBrace:
                    A(ConnectionDefs.KneeVars[0], "Chapa transversal sob o banzo", "Uma chapa sob o banzo recebe as duas mãos-francesas; na terça, parafusos na alma.");
                    A(ConnectionDefs.KneeVars[1], "Cantoneira com nervura", "Cantoneira soldada no banzo com nervura; mão-francesa parafusada na aba.");
                    A(ConnectionDefs.GussetVars[0], "Chapa gusset no plano", "Chapa soldada sob o banzo no plano da mão-francesa, com 2 parafusos. Para mão-francesa já lançada.", ConnectionDefs.Gusset);
                    break;
                case ConnectionDefs.RodPlate:
                    A(ConnectionDefs.RodPlateVars[0], "Barra redonda: chapa perpendicular", "Chapa soldada no pilar/viga, perpendicular à barra; arruela, porca e contraporca.");
                    A(ConnectionDefs.RodPlateVars[1], "Barra redonda: chapa com nervura", "A mesma chapa, com nervuras atrás, para barra grossa ou balanço longo.");
                    A(ConnectionDefs.GussetVars[0], "Cantoneira ou U: gusset parafusada", "Chapa gusset soldada na estrutura, no plano do contravento; a barra chega com 2 ou mais parafusos.", ConnectionDefs.Gusset);
                    A(ConnectionDefs.GussetVars[1], "Cantoneira ou U: gusset soldada", "A mesma chapa, com a barra soldada em obra (sem furos).", ConnectionDefs.Gusset);
                    break;
                case ConnectionDefs.Gusset:
                    A(ConnectionDefs.GussetVars[0], "Gusset parafusada", "Chapa soldada no apoio, no plano da barra; a barra chega com 2 ou mais parafusos.");
                    A(ConnectionDefs.GussetVars[1], "Gusset soldada", "A mesma chapa, com a barra soldada em obra (sem furos).");
                    break;
                case ConnectionDefs.Strut:
                    A(ConnectionDefs.StrutVars[0], "Parafusada direto na alma", "A aba da agulha encosta na alma da terça ou viga e leva um parafuso em cada ponta.");
                    A(ConnectionDefs.StrutVars[1], "Chapa soldada na ponta", "Para barra redonda ou tubo: chapa soldada na ponta, parafusada na alma.");
                    A(ConnectionDefs.StrutVars[2], "Chapa gusset no apoio", "Chapa soldada na viga ou no pilar; a agulha chega com 2 parafusos.");
                    break;
                case ConnectionDefs.PurlinCleat:
                    A(ConnectionDefs.CleatVars[4], "Cantoneira parafusada + enrijecedor (padrão HN)", "Cantoneira parafusada na terça e no banzo, com enrijecedor no meio. Sem solda de campo.");
                    A(ConnectionDefs.CleatVars[0], "Chapa soldada", "O suporte mais simples: chapa em pé soldada na viga, parafusada na alma da terça.");
                    A(ConnectionDefs.CleatVars[1], "Cantoneira soldada", "Aba deitada soldada na viga: solda maior e mais fácil.");
                    A(ConnectionDefs.CleatVars[2], "Chapa dobrada (L)", "Como a cantoneira, feita de chapa dobrada na medida.");
                    A(ConnectionDefs.CleatVars[3], "Chapa com nervura", "Para terça alta ou apoio inclinado: a nervura trava a chapa.");
                    break;
                case ConnectionDefs.GirtCleat:
                    A(ConnectionDefs.GirtVars[0], "Chapa horizontal", "Chapa soldada no pilar, por cima da alma da longarina.");
                    A(ConnectionDefs.GirtVars[1], "Cantoneira no pilar", "Aba vertical soldada na face do pilar: solda maior, mais rígida.");
                    A(ConnectionDefs.GirtVars[2], "Cantoneira com nervura", "Para longarina pesada ou vão grande.");
                    break;
                case ConnectionDefs.CapPlate:
                    A(ConnectionDefs.CapVars[0], "Chapa de topo", "Chapa soldada no topo do pilar; a treliça ou viga apoia e é parafusada.");
                    A(ConnectionDefs.CapVars[1], "Chapa de topo com nervuras", "Nervuras sob a chapa, para balanço grande ou carga concentrada.");
                    A(ConnectionDefs.CapVars[2], "Chapa de topo soldada", "A treliça ou viga é soldada direto na chapa, sem parafusos (solda de campo).");
                    A(ConnectionDefs.CapVars[3], "Soldada com nervuras", "Soldada, com nervuras sob a chapa.");
                    break;
                case ConnectionDefs.RodWeb:
                    A(ConnectionDefs.RodWebVars[0], "Arruela e porca na alma", "A barra passa pelo furo da alma da terça, com arruela e porca dos dois lados.");
                    A(ConnectionDefs.RodWebVars[1], "Chapa soldada na ponta", "A barra é soldada numa chapa que parafusa na alma (sem rosca).");
                    break;
                default: VariantsNovas(type, (v, t, de, ty) => A(v, t, de, ty)); break;
            }
            return l;
        }

        /// <summary>Famílias de ligação da galeria principal (HN_LIGACAO): título, o que liga e o comando.</summary>
        public static readonly string[][] Families =
        {
            new[] { ConnectionDefs.EndPlate, "Viga × pilar", "7 soluções, rígidas e flexíveis", "HN_LIGVIGAPILAR" },
            new[] { ConnectionDefs.BeamBeam, "Viga × viga", "aleta, cantoneira dupla, chapa de topo, assento", "HN_LIGVIGAVIGA" },
            new[] { ConnectionDefs.Ridge, "Cumeeira", "emenda de topo com duas chapas", "HN_CUMEEIRA" },
            new[] { ConnectionDefs.BasePlate, "Placa de base", "rotulada ou engastada, com nervuras", "HN_PLACABASE" },
            new[] { ConnectionDefs.CapPlate, "Topo do pilar", "apoio de treliça ou viga", "HN_CHAPATOPO" },
            new[] { ConnectionDefs.PurlinCleat, "Terça × viga ou banzo", "5 suportes", "HN_SUPORTETERCA" },
            new[] { ConnectionDefs.GirtCleat, "Longarina × pilar", "3 suportes", "HN_LONGARINA" },
            new[] { ConnectionDefs.KneeBrace, "Mão-francesa × terça e banzo", "chapa, cantoneira ou gusset", "HN_MAOFRANCESA" },
            new[] { ConnectionDefs.RodPlate, "Contravento × estrutura", "barra redonda ou cantoneira", "HN_CHAPACONTRAVENTO" },
            new[] { ConnectionDefs.Gusset, "Gusset para cantoneira ou U", "contravento, agulha, mão-francesa", "HN_GUSSET" },
            new[] { ConnectionDefs.Strut, "Agulha × estrutura", "direto, chapa na ponta ou gusset", "HN_AGULHA" },
            new[] { ConnectionDefs.RodWeb, "Corrente × terça", "porca na alma ou chapa na ponta", "HN_CORRENTES" },
            new[] { ConnectionDefs.Stiffener, "Enrijecedores", "par de chapas entre as mesas", "HN_ENRIJECEDOR" },
            new[] { ConnectionDefs.FlangePlates, "Viga × pilar com talas de mesa", "rígida: talas nas mesas, chapa na alma, enrijecedores", "HN_LIGTALASMESA" },
            new[] { ConnectionDefs.XPlate, "Contravento em X de cantoneira", "chapa central e gusset nas 4 pontas", "HN_CONTRAVENTOX" },
            new[] { ConnectionDefs.Studs, "Conectores de cisalhamento", "pinos com cabeça na mesa da viga mista", "HN_CONECTORES" },
            new[] { ConnectionDefs.Splice, "Emenda de peça", "talas (I/H, U), cantoneira ou flanges de tubo", "HN_EMENDA" },
            new[] { ConnectionDefs.Bracket, "Consolo", "assento com nervura soldado no pilar", "HN_CONSOLO" },
            new[] { ConnectionDefs.TubePlate, "Tubo com chapa", "chapa de ponta no tubo e gusset no apoio", "HN_TUBOCHAPA" },
            new[] { ConnectionDefs.Insert, "Inserto em concreto", "chapa com barras de ancoragem", "HN_INSERTO" },
            new[] { ConnectionDefs.StubBracket, "Consolo em toco de perfil", "pedaço de perfil I soldado no pilar", "HN_CONSOLO" },
            new[] { ConnectionDefs.BeamOnConcrete, "Viga apoiada em concreto", "chapa de apoio, graute e chumbadores", "HN_VIGACONCRETO" },
            new[] { ConnectionDefs.Flange, "Flange", "chapa de flange na ponta, com furação", "HN_FLANGE" },
            new[] { ConnectionDefs.Batten, "Travejamento", "presilhas ou diagonais entre dois perfis", "HN_TRAVEJAMENTO" },
        };

        // ------------------------------------------------------------------ desenho
        class D
        {
            public List<Sk> L = new List<Sk>();
            public void Rect(double x, double y, double w, double h, string s) => L.Add(new Sk { K = 'P', P = new[] { x, y, x + w, y, x + w, y + h, x, y + h }, S = s });
            public void Poly(string s, params double[] p) => L.Add(new Sk { K = 'P', P = p, S = s });
            public void Line(string s, params double[] p) => L.Add(new Sk { K = 'L', P = p, S = s });
            public void Circ(double x, double y, double r, string s) => L.Add(new Sk { K = 'C', P = new[] { x, y, r }, S = s });
            public void Text(double x, double y, string t) => L.Add(new Sk { K = 'T', P = new[] { x, y }, Text = t, S = "thin" });
            public void Bolt(double x, double y) => Circ(x, y, 2.6, "bolt");
            /// <summary>Parafuso visto de lado, atravessando de x0 a x1 (horizontal) ou y0 a y1 (vertical).</summary>
            public void BoltH(double x0, double x1, double y) { Rect(x0 - 3, y - 3.2, 3, 6.4, "bolt"); Rect(x0, y - 1.3, x1 - x0, 2.6, "bolt"); Rect(x1, y - 3.2, 3, 6.4, "bolt"); }
            public void BoltV(double x, double y0, double y1) { Rect(x - 3.2, y0 - 3, 6.4, 3, "bolt"); Rect(x - 1.3, y0, 2.6, y1 - y0, "bolt"); Rect(x - 3.2, y1, 6.4, 3, "bolt"); }
            /// <summary>Filete de solda (triângulo cheio) no canto (x, y), abrindo para dx, dy.</summary>
            public void Weld(double x, double y, double dx, double dy) => Poly("weld", x, y, x + 5 * dx, y, x, y + 5 * dy);
            /// <summary>Perfil I em corte, centro em (cx, cy).</summary>
            public void ISec(double cx, double cy, double d, double bf, string s) { Rect(cx - bf / 2, cy - d / 2, bf, 4, s); Rect(cx - bf / 2, cy + d / 2 - 4, bf, 4, s); Rect(cx - 1.5, cy - d / 2 + 4, 3, d - 8, s); }
            /// <summary>Viga I em vista lateral de x0 a x1, topo em yt, altura d.</summary>
            public void Beam(double x0, double x1, double yt, double d, string s) { Rect(x0, yt, x1 - x0, 4, s); Rect(x0, yt + d - 4, x1 - x0, 4, s); Line(s, x0, yt + 4, x0, yt + d - 4); Line(s, x1, yt + 4, x1, yt + d - 4); }
            /// <summary>Terça Ue em corte (aberta para a direita), base em (x, yb).</summary>
            public void Ue(double x, double yb, double d, double b, string s) => Line(s, x + b, yb - 6, x + b, yb, x, yb, x, yb - d, x + b, yb - d, x + b, yb - d + 6);
        }

        public static List<Sk> For(string type, string variant)
        {
            var d = new D(); string v = variant ?? "";
            switch (type)
            {
                case ConnectionDefs.EndPlate: BeamToSupport(d, v, false); break;
                case ConnectionDefs.Ridge: Ridge(d); break;
                case ConnectionDefs.BeamBeam: BeamToSupport(d, v, true); break;
                case ConnectionDefs.KneeBrace: Knee(d, v); break;
                case ConnectionDefs.RodPlate: Rod(d, v); break;
                case ConnectionDefs.Gusset: Gusset(d, v, false); break;
                case ConnectionDefs.Strut: Strut(d, v); break;
                case ConnectionDefs.PurlinCleat: Cleat(d, v); break;
                case ConnectionDefs.GirtCleat: Girt(d, v); break;
                case ConnectionDefs.CapPlate: Cap(d, v); break;
                case ConnectionDefs.RodWeb: RodWeb(d, v); break;
                case ConnectionDefs.BasePlate: Base(d); break;
                case ConnectionDefs.Stiffener: Stiff(d); break;
                default: ForNovas(d, type, v); break;
            }
            return d.L;
        }

        static void BeamToSupport(D d, string v, bool onBeam)
        {
            double f;                                   // face do apoio
            if (onBeam) { d.ISec(46, 75, 110, 50, "main"); f = 47.5; }
            else { d.Rect(26, 8, 5, 134, "main"); d.Rect(57, 8, 5, 134, "main"); d.Line("main", 31, 8, 57, 8); d.Line("main", 31, 142, 57, 142); f = 62; }
            double yt = onBeam ? 34 : 40, dd = onBeam ? 76 : 70, x1 = 214;
            bool topo = v.StartsWith("Chapa de topo (") || v.StartsWith("Chapa de topo na alma"), faceada = v.StartsWith("Chapa de topo faceada");
            bool cant = v.StartsWith("Cantoneira"), aleta = v.StartsWith("Chapa simples"), solda = v.StartsWith("Soldada"), assento = v.StartsWith("Assento"), talas = v.StartsWith("Talas");
            double gap = topo || faceada ? 5 : solda ? 0 : 3, x0 = f + gap;
            bool cope = onBeam && !assento;             // recorte da mesa superior para passar sob a mesa da principal
            if (cope)
            {
                d.Rect(x0 + 24, yt, x1 - x0 - 24, 4, "sec"); d.Rect(x0, yt + dd - 4, x1 - x0, 4, "sec");
                d.Line("sec", x0, yt + 14, x0 + 24, yt + 14, x0 + 24, yt + 4); d.Line("sec", x0, yt + 14, x0, yt + dd - 4); d.Line("sec", x1, yt + 4, x1, yt + dd - 4);
            }
            else d.Beam(x0, x1, yt, dd, "sec");
            double ym = yt + dd / 2;
            if (topo || faceada)
            {
                double p0 = topo && !onBeam ? yt - 16 : yt + (onBeam ? 14 : -3), p1 = topo && !onBeam ? yt + dd + 16 : yt + dd + 3;
                d.Rect(f, p0, 5, p1 - p0, "plate");
                var rows = topo && !onBeam ? new[] { yt - 9, yt + 12, yt + dd - 12, yt + dd + 9 } : new[] { yt + 22, ym + 4, yt + dd - 12 };
                foreach (var y in rows) d.BoltH(onBeam ? f - 3 : f - 5, f + 5, y);
                d.Weld(f + 5, yt + dd, 1, 1); d.Weld(f + 5, cope ? yt + 14 : yt, 1, -1);
            }
            else if (cant || aleta || talas)
            {
                double w = cant ? 22 : 30;
                d.Rect(f, ym - 22, w, 44, "plate");
                foreach (var y in new[] { ym - 13, ym, ym + 13 }) d.Bolt(f + w - 9, y);
                if (cant) foreach (var y in new[] { ym - 13, ym + 13 }) d.BoltH(onBeam ? f - 3 : f - 5, f + 3, y);
                else { d.Weld(f, ym - 22, 1, -1); d.Weld(f, ym + 22, 1, 1); }
                if (talas)
                {
                    d.Rect(f, yt - 5, 62, 5, "plate"); d.Rect(f, yt + dd, 62, 5, "plate");
                    foreach (var x in new[] { f + 28, f + 48 }) { d.BoltV(x, yt - 5, yt + 4); d.BoltV(x, yt + dd - 4, yt + dd + 5); }
                    d.Weld(f, yt - 5, 1, -1); d.Weld(f, yt + dd + 5, 1, 1);
                }
            }
            else if (solda && onBeam)
            {
                // viga × viga: só a alma soldada (filete dos dois lados); mesa superior recortada com canto arredondado
                d.Line("weld", f + 1.5, yt + 16, f + 1.5, yt + dd - 6); d.Weld(f, yt + 14, 1, -1); d.Weld(f, yt + dd - 4, 1, 1);
                d.Circ(x0 + 24 - 3, yt + 14 - 3, 3, "thin");
                d.Text(x0 + 30, yt + 26, "recorte R ≥ 12");
            }
            else if (solda)
            {
                // mesas com penetração total (entalhe de acesso na alma, junto a cada mesa) e alma com filete
                d.Weld(f, yt, 1, -1); d.Weld(f, yt + dd, 1, 1);
                d.Poly("weld", f, yt, f + 5, yt, f + 2, yt + 4, f, yt + 4); d.Poly("weld", f, yt + dd, f + 5, yt + dd, f + 2, yt + dd - 4, f, yt + dd - 4);
                foreach (int sg in new[] { 1, -1 })
                {
                    double yf = sg > 0 ? yt + 4 : yt + dd - 4;
                    d.Poly("conc", f, yf, f + 14, yf, f + 13, yf + sg * 4, f + 9, yf + sg * 7, f + 4, yf + sg * 8, f, yf + sg * 8);
                }
                d.Line("weld", f + 1.5, yt + 13, f + 1.5, yt + dd - 13);
                d.Text(f + 18, yt + 16, "entalhe de acesso");
            }
            else if (assento)
            {
                d.Poly("plate", f, yt + dd, f + 40, yt + dd, f + 40, yt + dd + 4, f + 4, yt + dd + 4, f + 4, yt + dd + 28, f, yt + dd + 28);
                d.BoltV(f + 26, yt + dd - 4, yt + dd + 4); d.Weld(f, yt + dd + 28, 1, 1);
                d.Poly("plate", f, yt, f + 34, yt, f + 34, yt - 4, f + 4, yt - 4, f + 4, yt - 24, f, yt - 24);
                d.BoltV(f + 22, yt - 4, yt + 4); d.Weld(f, yt - 24, 1, -1);
            }
        }

        static void Ridge(D d)
        {
            d.Poly("sec", 10, 70, 106, 46, 106, 106, 10, 130); d.Poly("sec", 210, 70, 114, 46, 114, 106, 210, 130);
            d.Rect(106, 34, 4, 84, "plate"); d.Rect(110, 34, 4, 84, "plate");
            foreach (var y in new[] { 40, 60, 92, 112 }) d.BoltH(104, 116, y);
        }

        static void Knee(D d, string v)
        {
            d.Line("sec", 20, 30, 200, 30); d.Line("sec", 20, 36, 200, 36);            // viga/banzo superior (terças em cima)
            d.Ue(60, 30, 26, 12, "sec"); d.Ue(150, 30, 26, 12, "sec");
            d.Rect(60, 96, 100, 8, "main");                                              // banzo inferior
            d.Poly("sec", 64, 22, 70, 22, 110, 96, 104, 96); d.Poly("sec", 156, 22, 150, 22, 110, 96, 116, 96);
            d.Bolt(66, 20); d.Bolt(154, 20);
            if (v.StartsWith("Cantoneira")) { d.Poly("plate", 96, 96, 124, 96, 124, 92, 100, 92, 100, 78, 96, 78); d.Poly("plate", 100, 92, 112, 92, 100, 80); d.Bolt(106, 88); }
            else if (v.StartsWith("Gusset")) { d.Poly("plate", 92, 96, 128, 96, 122, 70, 98, 70); d.Bolt(104, 80); d.Bolt(116, 80); d.Weld(92, 96, -1, -1); d.Weld(128, 96, 1, -1); }
            else { d.Rect(90, 90, 40, 6, "plate"); d.Bolt(102, 86); d.Bolt(118, 86); d.Weld(90, 96, -1, -1); }
        }

        static void Rod(D d, string v)
        {
            d.Rect(20, 10, 6, 130, "main"); d.Rect(52, 10, 6, 130, "main"); d.Line("main", 26, 10, 52, 10);
            d.Poly("plate", 58, 96, 58, 104, 96, 66, 90, 60);                         // chapa inclinada (perpendicular à barra)
            d.Line("rod", 70, 92, 205, 20); d.Line("rod", 72, 95, 207, 23);
            d.Poly("bolt", 60, 92, 66, 98, 70, 94, 64, 88); d.Poly("bolt", 80, 79, 86, 85, 90, 81, 84, 75);
            d.Weld(58, 104, 1, 1);
            if (v.Contains("nervura")) d.Poly("plate", 58, 70, 58, 96, 84, 70);
        }

        static void Gusset(D d, string v, bool _)
        {
            d.Rect(20, 10, 6, 130, "main"); d.Rect(52, 10, 6, 130, "main"); d.Line("main", 26, 10, 52, 10);
            d.Poly("plate", 58, 60, 58, 124, 86, 124, 128, 82, 110, 60);
            d.Poly("sec", 84, 110, 96, 122, 208, 30, 196, 18);
            d.Weld(58, 60, 1, -1); d.Weld(58, 124, 1, 1);
            if (v.Contains("soldada")) d.Line("weld", 90, 106, 122, 74);
            else { d.Bolt(100, 100); d.Bolt(114, 86); }
        }

        static void Strut(D d, string v)
        {
            d.Ue(30, 120, 80, 22, "main"); d.Ue(168, 120, 80, 22, "main");
            if (v.StartsWith("Chapa gusset")) { d.Rect(30, 70, 40, 5, "plate"); d.Rect(62, 74, 106, 8, "sec"); d.BoltV(52, 68, 84); d.BoltV(62, 68, 84); d.Weld(30, 75, 1, 1); d.Text(40, 104, "gusset soldada no apoio"); }
            else if (v.StartsWith("Chapa soldada")) { d.Line("rod", 44, 76, 168, 76); d.Line("rod", 44, 80, 168, 80); d.Rect(30, 66, 14, 24, "plate"); d.BoltH(27, 33, 72); d.Weld(44, 76, 1, -1); }
            else { d.Rect(30, 74, 138, 8, "sec"); d.BoltH(27, 36, 78); d.BoltH(162, 171, 78); }
        }

        static void Cleat(D d, string v)
        {
            d.Rect(20, 100, 180, 6, "main"); d.Rect(106, 106, 6, 34, "main");            // mesa e alma da viga
            d.Ue(104, 100, 60, 26, "sec");
            if (v.StartsWith("Cantoneira") || v.StartsWith("Chapa dobrada")) d.Poly("plate", 99, 100, 99, 52, 95, 52, 95, 96, 72, 96, 72, 100);
            else d.Rect(98, 52, 5, 48, "plate");
            if (v.Contains("nervura")) d.Poly("plate", 98, 100, 74, 100, 98, 64);
            d.BoltH(95, 106, 64); d.BoltH(95, 106, 82); d.Weld(98, 100, -1, -1);
        }

        static void Girt(D d, string v)
        {
            d.Rect(30, 10, 6, 130, "main"); d.Rect(64, 10, 6, 130, "main"); d.Line("main", 36, 10, 64, 10);
            d.Line("sec", 70, 96, 70, 70, 130, 70, 130, 96);                              // Ue com abertura para baixo
            if (v.StartsWith("Chapa horizontal")) d.Rect(70, 64, 46, 5, "plate");
            else d.Poly("plate", 70, 44, 74, 44, 74, 64, 116, 64, 116, 69, 70, 69);
            if (v.Contains("nervura")) d.Poly("plate", 74, 64, 74, 46, 100, 64);
            d.BoltV(92, 62, 73); d.BoltV(106, 62, 73); d.Weld(70, 64, 1, -1);
        }

        static void Cap(D d, string v)
        {
            d.Rect(86, 60, 5, 84, "main"); d.Rect(129, 60, 5, 84, "main");
            d.Rect(66, 54, 88, 6, "plate"); d.Rect(40, 44, 140, 10, "sec");
            d.BoltV(76, 42, 62); d.BoltV(144, 42, 62);
            if (v.Contains("nervura")) { d.Poly("plate", 86, 60, 66, 60, 86, 86); d.Poly("plate", 134, 60, 154, 60, 134, 86); }
        }

        static void RodWeb(D d, string v)
        {
            d.Ue(96, 124, 96, 30, "main");
            if (v.StartsWith("Barra com chapa")) { d.Rect(84, 62, 12, 30, "plate"); d.BoltH(81, 99, 70); d.Line("rod", 20, 80, 84, 80); d.Line("rod", 20, 84, 84, 84); d.Weld(84, 84, -1, 1); }
            else { d.Line("rod", 20, 76, 116, 76); d.Line("rod", 20, 80, 116, 80); d.Rect(90, 72, 6, 12, "bolt"); d.Rect(97.5, 72, 6, 12, "bolt"); }
        }

        static void Base(D d)
        {
            d.Rect(40, 110, 140, 34, "conc"); d.Rect(60, 104, 100, 6, "plate");
            d.Rect(96, 20, 5, 84, "main"); d.Rect(119, 20, 5, 84, "main");
            d.BoltV(72, 98, 132); d.BoltV(148, 98, 132); d.Weld(96, 104, -1, -1); d.Weld(124, 104, 1, -1);
        }

        static void Stiff(D d)
        {
            d.Beam(20, 200, 40, 70, "main"); d.Rect(106, 44, 5, 62, "plate"); d.Weld(106, 44, -1, 1); d.Weld(106, 106, -1, -1);
        }
    }
}
