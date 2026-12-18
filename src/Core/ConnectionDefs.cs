using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum FieldKind { Number, Choice, Bool, Profile, Text }

    /// <summary>Campo de uma janela gerada por esquema (ligações e assistentes).</summary>
    public class FieldDef
    {
        public string Key, Label, Help = "", Unit = "", Group = "Geral";
        public FieldKind Kind = FieldKind.Number;
        public Func<string[]> Options;           // escolhas (calculadas na hora: bibliotecas podem mudar)
        public Func<ConnParams, bool> Visible;   // mostra só quando faz sentido

        public static FieldDef Num(string g, string k, string label, string unit, string help) =>
            new FieldDef { Group = g, Key = k, Label = label, Unit = unit, Help = help, Kind = FieldKind.Number };
        public static FieldDef Pick(string g, string k, string label, Func<string[]> opts, string help) =>
            new FieldDef { Group = g, Key = k, Label = label, Help = help, Kind = FieldKind.Choice, Options = opts };
        public static FieldDef Check(string g, string k, string label, string help) =>
            new FieldDef { Group = g, Key = k, Label = label, Help = help, Kind = FieldKind.Bool };
        public static FieldDef Prof(string g, string k, string label, string help) =>
            new FieldDef { Group = g, Key = k, Label = label, Help = help, Kind = FieldKind.Profile };

        public FieldDef When(Func<ConnParams, bool> f) { Visible = f; return this; }

        /// <summary>Valor usado quando o campo chega vazio (campo novo numa ligação gravada por versão anterior, ou esquecido nos valores iniciais).</summary>
        public string Empty;
        public FieldDef Or(string v) { Empty = v; return this; }

        /// <summary>Preenche os campos vazios que têm valor de reserva. Um número vazio trava o OK da janela.</summary>
        public static void FillEmpty(IEnumerable<FieldDef> fields, ConnParams p)
        {
            foreach (var f in fields) if (f.Empty != null && string.IsNullOrWhiteSpace(p[f.Key])) p[f.Key] = f.Empty;
        }
    }

    /// <summary>Definição de um tipo de ligação: título, campos, valores iniciais e verificações.</summary>
    public class ConnDef
    {
        public string Type, Title, Subtitle, Tip;
        public List<FieldDef> Fields = new List<FieldDef>();
        public Func<ConnParams, List<CheckItem>> Check;
    }

    public static partial class ConnectionDefs
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        static string[] Thick() => Catalog.PlateThicknesses.Select(t => t.ToString("0.##", Br)).ToArray();
        static string[] AnchorNames() => Catalog.Anchors.Select(a => a.Name).ToArray();
        static string[] BoltNames() => Catalog.Bolts.Select(b => b.Name).ToArray();
        static double R5(double v) => Math.Ceiling(v / 5.0) * 5;
        static double R10(double v) => Math.Ceiling(v / 10.0) * 10;

        public const string BasePlate = "PLACA_BASE";
        public const string CapPlate = "CHAPA_TOPO";
        public const string EndPlate = "CHAPA_EXTREMIDADE";
        public const string Ridge = "CUMEEIRA";
        public const string PurlinCleat = "SUPORTE_TERCA";
        public const string Stiffener = "ENRIJECEDOR";
        public const string Turnbuckle = "ESTICADOR";
        public const string RodPlate = "CHAPA_CONTRAVENTO";
        public const string GirtCleat = "SUPORTE_LONGARINA";
        public const string KneeBrace = "MAO_FRANCESA";
        public const string RodWeb = "CORRENTE_ALMA";
        public const string Strut = "AGULHA";
        public const string BeamBeam = "VIGA_VIGA";
        public const string Gusset = "GUSSET";

        public static ConnDef Get(string type)
        {
            switch (type)
            {
                case BasePlate: return BasePlateDef();
                case CapPlate: return CapPlateDef();
                case EndPlate: return Welded(EndPlateDef(false));
                case Ridge: return EndPlateDef(true);
                case PurlinCleat: return CleatDef();
                case Stiffener: return StiffenerDef();
                case RodPlate: return RodPlateDef();
                case GirtCleat: return GirtCleatDef();
                case KneeBrace: return KneeBraceDef();
                case RodWeb: return RodWebDef();
                case Strut: return StrutDef();
                case BeamBeam: return BeamBeamDef();
                case Gusset: return GussetDef();
                default: return GetNew(type);
            }
        }

        public static string TitleOf(string type) => TitleNew(type) ?? (
            type == BasePlate ? "Placa de base" : type == CapPlate ? "Chapa de topo / apoio" : type == EndPlate ? "Ligação viga × pilar"
            : type == Ridge ? "Emenda de cumeeira" : type == PurlinCleat ? "Suporte de terça" : type == Stiffener ? "Enrijecedores"
            : type == Turnbuckle ? "Esticador" : type == RodPlate ? "Chapa de contravento"
            : type == GirtCleat ? "Suporte de longarina" : type == KneeBrace ? "Mão-francesa (banzo × terça)"
            : type == BeamBeam ? "Ligação viga × viga" : type == Gusset ? "Chapa gusset" : type == RodWeb ? "Corrente na alma da terça" : type == Strut ? "Agulha / escora parafusada" : type == "PRESILHA" ? "Presilhas de cantoneira dupla" : type);

        /// <summary>Guarda as medidas do perfil hospedeiro nos parâmetros (para desenho e verificações fora do CAD).</summary>
        public static void PutHost(ConnParams p, Profile h, string prefix = "_")
        {
            if (h == null) return;
            p[prefix + "perfil"] = h.Name;
            p.Set(prefix + "d", h.D); p.Set(prefix + "bf", h.Bf);
            p.Set(prefix + "tw", h.Shape == ShapeKind.I || h.Shape == ShapeKind.U ? h.Tw : h.T);
            p.Set(prefix + "tf", h.Shape == ShapeKind.I || h.Shape == ShapeKind.U ? h.Tf : h.T);
        }

        // ================================================================ PLACA DE BASE

        static ConnDef BasePlateDef()
        {
            var d = new ConnDef
            {
                Type = BasePlate, Title = "Placa de base", Subtitle = "Pilar × placa × chumbadores × fundação",
                Tip = "A face de cima da placa fica na cota da base do pilar. Placa e chumbadores vêm do dimensionamento; o HN METAL DET confere bordas, espaçamentos, folga da porca e embutimento."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Num("Placa", "B", "Largura B (ao longo das mesas)", "mm", "Direção da largura das mesas do pilar."),
                FieldDef.Num("Placa", "L", "Comprimento L (ao longo da alma)", "mm", "Direção da altura do perfil."),
                FieldDef.Pick("Placa", "t", "Espessura", Thick, "Espessuras comerciais de chapa (mm)."),
                FieldDef.Pick("Chumbadores", "chumb", "Bitola", AnchorNames, "Tabela de chumbadores (catalogo\\fixacao)."),
                FieldDef.Pick("Chumbadores", "n", "Quantidade", () => new[] { "2", "4", "6", "8" }, "2: rotulado, no eixo (um de cada lado da alma). 4: nos cantos. 6: + 2 no meio do lado L. 8: + 2 no meio do lado B.").When(p => !AnchorCustom(p)),
                FieldDef.Pick("Chumbadores", "arranjo", "Arranjo", () => AnchorArrangements, "Padrão: usa a quantidade acima. Personalizado: você escolhe quantos chumbadores em cada direção (ficam no contorno da placa)."),
                FieldDef.Num("Chumbadores", "nx", "Chumbadores na largura B (nx)", "", "Quantos em cada fila ao longo da largura B (mínimo 2).").When(AnchorCustom),
                FieldDef.Num("Chumbadores", "ny", "Chumbadores no comprimento L (ny)", "", "Quantos em cada fila ao longo do comprimento L (mínimo 2). Total = 2·nx + 2·ny − 4.").When(AnchorCustom),
                FieldDef.Num("Chumbadores", "ex", "Borda ex (até a borda B)", "mm", "Centro do furo até a borda, na direção da largura."),
                FieldDef.Num("Chumbadores", "ey", "Borda ey (até a borda L)", "mm", "Centro do furo até a borda, na direção do comprimento."),
                FieldDef.Pick("Chumbadores", "tipo", "Ponta do chumbador (dobra)", () => AnchorShapes, "Dobra de 90° (L) ou gancho de 180° (J) na ponta embutida; ou reto com placa / roscado com porca."),
                FieldDef.Num("Chumbadores", "angL", "Ângulo da dobra", "°", "90° = L em esquadro. Outro valor (30 a 150) para dobra aberta ou fechada.").When(p => AnchorKind(p["tipo"]) == "L"),
                FieldDef.Num("Chumbadores", "perna", "Comprimento da perna dobrada (0 = automático)", "mm", "Automático: 4 diâmetros na dobra de 90°; no gancho de 180°, 3 diâmetros de afastamento e 4 de ponta reta.").When(p => AnchorKind(p["tipo"]) == "L" || AnchorKind(p["tipo"]) == "J"),
                FieldDef.Num("Chumbadores", "comp", "Comprimento total", "mm", "Inclui a parte acima da placa (arruela, porca e sobra de rosca)."),
                FieldDef.Pick("Chumbadores", "furo", "Furo na placa", () => new[] { "Alargado (AISC DG1)", "Padrão (d + 1,5)" }, "Furo alargado + arruela de chapa facilita a montagem sobre chumbadores já concretados."),
                FieldDef.Pick("Nervuras", "nervTipo", "Nervuras", () => BaseRibs, "Lateral: no plano da alma, fora das mesas. Cruz: + 2 entre as mesas. Mesas: em continuação das mesas até a borda. Quadro: mesas + alma."),
                FieldDef.Num("Nervuras", "hn", "Altura das nervuras", "mm", "").When(p => !RibsNone(p)),
                FieldDef.Pick("Nervuras", "tn", "Espessura das nervuras", Thick, "").When(p => !RibsNone(p)),
                FieldDef.Pick("Nervuras", "cis", "Barra de cisalhamento (sob a placa)", () => ShearKeys, "Transmite a força horizontal ao concreto sem depender dos chumbadores (nicho preenchido com graute)."),
                FieldDef.Num("Nervuras", "cisH", "Altura da barra de cisalhamento", "mm", "").When(p => !p["cis"].StartsWith("Nenh") && p["cis"] != ""),
                FieldDef.Num("Fundação", "graute", "Espessura do graute", "mm", "Usual: 25 a 50 mm."),
                FieldDef.Check("Fundação", "bloco", "Desenhar o bloco de concreto", "Bloco/pescoço sob a placa, para compatibilização e conferência do embutimento."),
                FieldDef.Num("Fundação", "bB", "Bloco: largura", "mm", "").When(p => p.Bool("bloco")),
                FieldDef.Num("Fundação", "bL", "Bloco: comprimento", "mm", "").When(p => p.Bool("bloco")),
                FieldDef.Num("Fundação", "bH", "Bloco: altura", "mm", "").When(p => p.Bool("bloco")),
            });
            d.Check = CheckBasePlate;
            return d;
        }

        /// <summary>Formas da ponta embutida do chumbador. Os nomes antigos ("J (gancho)", "L (dobrado)") continuam valendo.</summary>
        public static readonly string[] AnchorShapes = { "Gancho de 180° (J)", "Dobra de 90° (L)", "Reto com placa", "Reto roscado (porca + arruela embaixo)" };
        /// <summary>"J" (gancho 180°), "L" (dobra 90°), "Rosc" (reto roscado) ou "Reto" (com placa).</summary>
        public static string AnchorKind(string tipo)
        {
            string t = tipo ?? "";
            if (t.StartsWith("J") || t.Contains("180")) return "J";
            if (t.StartsWith("L") || t.Contains("90") || t.StartsWith("Dobra")) return "L";
            if (t.Contains("rosc")) return "Rosc";
            return "Reto";
        }

        public static readonly string[] AnchorArrangements = { "Padrão (2, 4, 6 ou 8)", "Personalizado (nx × ny)" };
        public static bool AnchorCustom(ConnParams p) => (p["arranjo"] ?? "").StartsWith("Pers");

        /// <summary>
        /// Posição dos chumbadores na placa (origem no centro; x ao longo de B, y ao longo de L).
        /// Padrão: 2 no eixo, 4 nos cantos, 6 (+2 no meio do lado L), 8 (+2 no meio do lado B).
        /// Personalizado: nx × ny no contorno da placa (os de dentro bateriam no pilar).
        /// </summary>
        public static List<P2> AnchorLayout(ConnParams p)
        {
            double xa = p.Num("B") / 2 - p.Num("ex"), ya = p.Num("L") / 2 - p.Num("ey");
            var pos = new List<P2>();
            if (AnchorCustom(p))
            {
                int nx = Math.Max(2, Math.Min(12, p.Int("nx", 2))), ny = Math.Max(2, Math.Min(12, p.Int("ny", 2)));
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < ny; j++)
                        if (i == 0 || i == nx - 1 || j == 0 || j == ny - 1)
                            pos.Add(new P2(-xa + 2 * xa * i / (nx - 1), -ya + 2 * ya * j / (ny - 1)));
                return pos;
            }
            int n = p.Int("n", 4);
            if (n == 2) { pos.Add(new P2(xa, 0)); pos.Add(new P2(-xa, 0)); return pos; }
            pos.Add(new P2(xa, ya)); pos.Add(new P2(-xa, ya)); pos.Add(new P2(xa, -ya)); pos.Add(new P2(-xa, -ya));
            if (n == 6 || n == 8) { pos.Add(new P2(xa, 0)); pos.Add(new P2(-xa, 0)); }
            if (n == 8) { pos.Add(new P2(0, ya)); pos.Add(new P2(0, -ya)); }
            return pos;
        }

        public static int AnchorCount(ConnParams p) => AnchorLayout(p).Count;

        static bool RibsNone(ConnParams p) => RibCode(p) == "0";

        /// <summary>Código das nervuras: 0, 2 (lateral), 4 (cruz), M (mesas), Q (quadro). Compatível com o campo antigo "nerv".</summary>
        public static string RibCode(ConnParams p)
        {
            string t = p["nervTipo"];
            if (string.IsNullOrEmpty(t)) return p.Int("nerv") == 4 ? "4" : p.Int("nerv") == 2 ? "2" : "0";
            return t.StartsWith("Lateral") ? "2" : t.StartsWith("Cruz") ? "4" : t.StartsWith("Mesas") ? "M" : t.StartsWith("Quadro") ? "Q" : "0";
        }

        public static ConnParams DefaultsBasePlate(Profile col)
        {
            var p = new ConnParams();
            PutHost(p, col);
            var a = Catalog.FindAnchor(Settings.LastAnchor);
            double dA = a?.D ?? 19.05, washer = a?.WasherSide ?? 50;
            double edge = R5(Math.Max(50, Nbr8800.MinEdge(dA) + 10));
            double clear = Math.Max(washer / 2 + 15, 1.5 * dA);
            double dC = col?.D ?? 200, bC = col?.Bf ?? 150;
            double L = R10(dC + 2 * (edge + clear));
            double B = R10(Math.Max(bC + 50, 2 * edge + 3 * dA + 20));
            double t = Catalog.CommercialThickness(Math.Max(dC, bC) <= 250 ? 19 : 25);
            p.Set("B", B); p.Set("L", L); p.Set("t", t);
            p["chumb"] = a?.Name ?? "3/4\""; p["n"] = "4"; p.Set("ex", edge); p.Set("ey", edge);
            p["arranjo"] = AnchorArrangements[0]; p.Set("nx", 2); p.Set("ny", 3);
            p["tipo"] = AnchorShapes[0]; p.Set("perna", 0);
            double graute = 30;
            double need = (a?.MinEmbed ?? 230) + graute + t + (a?.WasherT ?? 6.3) + dA + 25;
            double len = a?.Lengths.Where(x => x >= need).DefaultIfEmpty(a.Lengths.Count > 0 ? a.Lengths.Max() : 600).Min() ?? 600;
            p.Set("comp", len);
            p["furo"] = "Alargado (AISC DG1)";
            p["nerv"] = Math.Max(dC, bC) > 300 ? "2" : "0";
            p["nervTipo"] = Math.Max(dC, bC) > 300 ? BaseRibs[1] : BaseRibs[0];
            p["cis"] = ShearKeys[0]; p.Set("cisH", 100); p.Set("angL", 90);
            p.Set("hn", R10(Math.Max(100, (L - dC) / 2)));
            p.Set("tn", Catalog.CommercialThickness(9.5));
            p.Set("graute", graute);
            p.Set("bloco", false);
            p.Set("bB", R10(B + 300)); p.Set("bL", R10(L + 300)); p.Set("bH", 600);
            return p;
        }

        static List<CheckItem> CheckBasePlate(ConnParams p)
        {
            var r = new List<CheckItem>();
            var a = Catalog.FindAnchor(p["chumb"]);
            if (a == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de chumbadores vazia.")); return r; }
            double B = p.Num("B"), L = p.Num("L"), t = p.Num("t"), ex = p.Num("ex"), ey = p.Num("ey");
            double dC = p.Num("_d"), bC = p.Num("_bf"), tf = p.Num("_tf");
            int n = p.Int("n", 4);
            bool custom = AnchorCustom(p);
            if (custom)
            {
                int nx = Math.Max(2, p.Int("nx", 2)), ny = Math.Max(2, p.Int("ny", 2));
                n = -1;     // os testes por quantidade padrão não se aplicam
                r.Add(new CheckItem(CheckLevel.Ok, $"Arranjo personalizado: {nx} × {ny} no contorno = {AnchorCount(p)} chumbadores."));
                Nbr8800.CheckSpacing(r, "Chumbadores na largura", (B - 2 * ex) / (nx - 1), a.D, t, false);
                Nbr8800.CheckSpacing(r, "Chumbadores no comprimento", (L - 2 * ey) / (ny - 1), a.D, t, false);
                double tw0 = p.Num("_tw");
                foreach (var q in AnchorLayout(p))
                {
                    bool inFlange = Math.Abs(Math.Abs(q.Y) - (dC / 2 - tf / 2)) < tf / 2 + a.WasherSide / 2 && Math.Abs(q.X) < bC / 2 + a.WasherSide / 2;
                    bool inWeb = Math.Abs(q.X) < tw0 / 2 + a.WasherSide / 2 && Math.Abs(q.Y) < dC / 2;
                    if (dC > 0 && (inFlange || inWeb)) { r.Add(new CheckItem(CheckLevel.Erro, $"Chumbador em ({q.X:0}; {q.Y:0}) bate no pilar (arruela de {a.WasherSide:0} mm). Mude nx/ny, as bordas ou a placa.")); break; }
                }
            }
            if (B < bC || L < dC) r.Add(new CheckItem(CheckLevel.Erro, $"Placa {B:0} × {L:0} menor que o pilar ({bC:0} × {dC:0})."));
            Nbr8800.CheckEdge(r, "Chumbador × borda B", ex, a.D, t);
            Nbr8800.CheckEdge(r, "Chumbador × borda L", ey, a.D, t);
            if (!custom) Nbr8800.CheckSpacing(r, "Chumbadores na largura", B - 2 * ex, a.D, t, false);
            if (custom) { }
            else if (n != 2) Nbr8800.CheckSpacing(r, "Chumbadores no comprimento", n == 6 || n == 8 ? (L - 2 * ey) / 2 : L - 2 * ey, a.D, t, false);
            else
            {
                // rotulado: chumbadores entre as mesas, um de cada lado da alma
                double tw = p.Num("_tw"), between = dC - 2 * tf, side = (B / 2 - ex) - tw / 2 - a.WasherSide / 2;
                if (dC > 0 && a.WasherSide > between - 10) r.Add(new CheckItem(CheckLevel.Atencao, $"Arruela de {a.WasherSide:0} mm entre as mesas (vão {between:0} mm): pouco espaço para a chave."));
                if (side < 10) r.Add(new CheckItem(CheckLevel.Erro, $"Chumbador do rotulado muito perto da alma (folga {Nbr8800.Mm(side)}). Aumente B ou reduza a borda."));
                else r.Add(new CheckItem(CheckLevel.Ok, "Rotulado: 2 chumbadores no eixo, um de cada lado da alma."));
            }
            if (n == 8) Nbr8800.CheckSpacing(r, "Chumbadores (meio de B)", (B - 2 * ex) / 2, a.D, t, false);

            // folga da arruela/porca até a face do pilar (montagem com chave)
            double free = (L / 2 - ey) - dC / 2 - a.WasherSide / 2;
            if (n == 4 || n == 8)
            {
                if (free < 0) r.Add(new CheckItem(CheckLevel.Erro, $"Arruela de chapa bate na mesa do pilar ({Nbr8800.Mm(free)}). Aumente L ou reduza ey."));
                else if (free < 10) r.Add(new CheckItem(CheckLevel.Atencao, $"Folga arruela × mesa do pilar só {Nbr8800.Mm(free)}: pouco espaço para a chave."));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Folga arruela × mesa do pilar: {Nbr8800.Mm(free)}"));
            }
            if (n == 6 && (B / 2 - ex) - p.Num("_tw") / 2 - a.WasherSide / 2 < 0)
                r.Add(new CheckItem(CheckLevel.Erro, "Chumbadores do meio batem na alma do pilar: aumente B."));

            // embutimento
            double proj = a.WasherT + a.D + 25;   // arruela + porca + sobra de rosca
            double embed = p.Num("comp") - proj - t - p.Num("graute");
            if (embed + 1 < a.MinEmbed)
                r.Add(new CheckItem(CheckLevel.Erro, $"Embutimento {Nbr8800.Mm(embed)} < 12 d = {Nbr8800.Mm(a.MinEmbed)}. Aumente o comprimento.", "AISC DG1 / prática"));
            else r.Add(new CheckItem(CheckLevel.Ok, $"Embutimento no concreto: {Nbr8800.Mm(embed)} (mín. {Nbr8800.Mm(a.MinEmbed)})"));

            if (p.Bool("bloco"))
            {
                double cover = p.Num("bH") - embed;
                if (cover < 50) r.Add(new CheckItem(CheckLevel.Erro, $"Chumbador sai do bloco (cobrimento {Nbr8800.Mm(cover)}). Aumente a altura do bloco."));
                double edgeConc = Math.Min((p.Num("bB") - B) / 2 + ex, (p.Num("bL") - L) / 2 + ey);
                if (edgeConc < 6 * a.D) r.Add(new CheckItem(CheckLevel.Atencao, $"Chumbador a {Nbr8800.Mm(edgeConc)} da borda do bloco (< 6 d recomendado)."));
            }
            if (RibCode(p) != "0" && p.Num("hn") < 2 * p.Num("tn"))
                r.Add(new CheckItem(CheckLevel.Atencao, "Nervuras muito baixas para a espessura escolhida."));
            if (RibCode(p) != "0")
            {
                double bn = (L - dC) / 2, tn = p.Num("tn");
                double lim = 0.56 * Math.Sqrt(200000.0 / 250.0);
                if (tn > 0 && bn / tn > lim) r.Add(new CheckItem(CheckLevel.Atencao, $"Nervura com b/t = {bn / tn:0.0} > 0,56√(E/fy) = {lim:0.0} (aço A36): aumente a espessura."));
            }
            r.Add(new CheckItem(CheckLevel.Ok, $"Solda pilar × placa: filete mínimo {Nbr8800.MinFillet(Math.Min(t, Math.Max(tf, 1))):0} mm", "NBR 8800 Tab. 10"));
            double hole = p["furo"].StartsWith("Padr") ? a.D + 1.5 : a.HoleInPlate;
            r.Add(new CheckItem(CheckLevel.Ok, $"Furo na placa: Ø {hole:0.#} mm" + (p["furo"].StartsWith("Padr") ? "" : $" + arruela de chapa {a.WasherSide:0} × {a.WasherT:0.#}")));
            return r;
        }

        // ================================================================ CHAPA DE TOPO (apoio treliça/viga sobre pilar)

        static ConnDef CapPlateDef()
        {
            var d = new ConnDef
            {
                Type = CapPlate, Title = "Chapa de topo do pilar", Subtitle = "Apoio de treliça ou viga sobre o pilar",
                Tip = "A chapa fica sobre o topo do pilar. Os parafusos ficam fora da projeção do pilar para dar acesso à porca por baixo."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Solução", () => CapVars, "Com nervuras: chapas verticais sob a chapa de topo, no plano da alma (balanço grande ou carga concentrada)."),
                FieldDef.Num("Chapa", "B", "Largura B (ao longo das mesas)", "mm", ""),
                FieldDef.Num("Chapa", "L", "Comprimento L (ao longo da alma)", "mm", ""),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, ""),
                FieldDef.Num("Chapa", "hn", "Altura das nervuras", "mm", "").When(p => p["var"].Contains("nervura")),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Tabela de parafusos (catalogo\\fixacao).").When(p => !CapWelded(p)),
                FieldDef.Pick("Parafusos", "n", "Quantidade", () => new[] { "2", "4" }, "2: um de cada lado da alma. 4: nos cantos.").When(p => !CapWelded(p)),
                FieldDef.Num("Parafusos", "ex", "Borda ex", "mm", "").When(p => !CapWelded(p)),
                FieldDef.Num("Parafusos", "ey", "Borda ey", "mm", "").When(p => !CapWelded(p)),
                FieldDef.Num("Parafusos", "pega", "Espessura da peça apoiada", "mm", "Mesa do banzo/viga que senta na chapa (para o comprimento do parafuso e para o filete da solda)."),
                FieldDef.Num("Solda", "filete", "Solda peça apoiada × chapa: perna do filete (0 = mínimo da norma)", "mm", "Filete contínuo em todo o contorno do apoio.").When(CapWelded),
                FieldDef.Pick("Solda", "soldaOnde", "Onde é feita a solda", () => new[] { "Em obra (solda de campo)", "Na fábrica" }, "Solda de campo sai com a bandeira no símbolo.").When(CapWelded),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                double t = p.Num("t");
                if (CapWelded(p))
                {
                    double pg = Math.Max(p.Num("pega"), 1), wmin = Nbr8800.MinFillet(Math.Min(t, pg)), w = p.Num("filete") > 0 ? p.Num("filete") : wmin;
                    if (w + 0.01 < wmin) r.Add(new CheckItem(CheckLevel.Erro, $"Filete de {w:0.#} mm menor que o mínimo ({wmin:0} mm) para a chapa mais fina da junta.", "NBR 8800 Tab. 10"));
                    else if (w > pg && pg < 6.35) r.Add(new CheckItem(CheckLevel.Atencao, $"Filete de {w:0.#} mm maior que a espessura da peça apoiada ({pg:0.#} mm): limite a perna à espessura da peça.", "NBR 8800 6.2.6.2"));
                    else r.Add(new CheckItem(CheckLevel.Ok, $"Peça apoiada × chapa: filete de {w:0.#} mm em todo o contorno ({(p["soldaOnde"].StartsWith("Na f") ? "fábrica" : "campo")})", "NBR 8800 Tab. 10"));
                    if (p.Num("B") < p.Num("_bf") || p.Num("L") < p.Num("_d")) r.Add(new CheckItem(CheckLevel.Erro, "Chapa menor que o pilar."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Solda pilar × chapa: filete mínimo {Nbr8800.MinFillet(Math.Min(t, Math.Max(p.Num("_tf"), 1))):0} mm", "NBR 8800 Tab. 10"));
                    r.Add(new CheckItem(CheckLevel.Atencao, "Sem parafusos: prever fixação provisória de montagem (ponteamento ou grampo) até a solda final."));
                    return r;
                }
                Nbr8800.CheckEdge(r, "Parafuso × borda B", p.Num("ex"), b.D, t);
                Nbr8800.CheckEdge(r, "Parafuso × borda L", p.Num("ey"), b.D, t);
                Nbr8800.CheckSpacing(r, "Parafusos", p.Int("n") == 2 ? p.Num("L") - 2 * p.Num("ey") : Math.Min(p.Num("B") - 2 * p.Num("ex"), p.Num("L") - 2 * p.Num("ey")), b.D, t);
                double outside = (p.Num("L") / 2 - p.Num("ey")) - p.Num("_d") / 2 - b.D;
                if (outside < 0) r.Add(new CheckItem(CheckLevel.Erro, "Parafusos dentro da projeção do pilar: sem acesso à porca. Aumente L."));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Parafusos fora da projeção do pilar (folga {Nbr8800.Mm(outside)})"));
                b.LengthFor(t + p.Num("pega"), out string lab);
                r.Add(new CheckItem(CheckLevel.Ok, $"Parafuso: {b.Name} × {lab}"));
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda pilar × chapa: filete mínimo {Nbr8800.MinFillet(Math.Min(t, Math.Max(p.Num("_tf"), 1))):0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsCapPlate(Profile col)
        {
            var p = new ConnParams();
            PutHost(p, col);
            var b = Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 19.05, edge = R5(Nbr8800.MinEdge(db) + 5);
            double dC = col?.D ?? 200, bC = col?.Bf ?? 150;
            p.Set("B", R10(Math.Max(bC, 2 * edge + 3 * db) + 20));
            p.Set("L", R10(dC + 2 * (edge + 2 * db)));
            p.Set("t", Catalog.CommercialThickness(16));
            p["paraf"] = b?.Name ?? "A325 3/4\""; p["n"] = "4";
            p.Set("ex", edge); p.Set("ey", edge); p.Set("pega", 10); p.Set("filete", 0); p["soldaOnde"] = "Em obra (solda de campo)";
            p["var"] = CapVars[0]; p.Set("hn", 120);
            return p;
        }

        // ================================================================ CHAPA DE EXTREMIDADE (viga × pilar) e CUMEEIRA

        static ConnDef EndPlateDef(bool ridge)
        {
            var d = new ConnDef
            {
                Type = ridge ? Ridge : EndPlate,
                Title = ridge ? "Emenda de cumeeira" : "Ligação viga × pilar (chapa de extremidade)",
                Subtitle = ridge ? "Duas chapas de extremidade parafusadas no topo do pórtico" : "Chapa soldada na ponta da viga, parafusada na mesa do pilar",
                Tip = ridge ? "Escolha Vertical para vigas inclinadas que se encontram na cumeeira." : "Vertical: para vigas inclinadas apoiadas na mesa do pilar. Perpendicular: para vigas horizontais."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Tipo de ligação", () => EndVars, "Chapa de topo: rígida (estendida). Faceada: chapa só na altura da viga (semirrígida). Cantoneira dupla, aleta e assento + cantoneira de topo: flexíveis (só cortante). Soldada: rígida. Com o pilar selecionado, a viga pode chegar na mesa ou na alma do pilar."),
                FieldDef.Pick("Chapa", "misula", "Mísula (reforço sob/sobre a viga junto à chapa)", () => Haunches, "Mísula com comprimento ≈ vão/10 (manual Gerdau de galpões)."),
                FieldDef.Num("Chapa", "misL", "Mísula: comprimento", "mm", "").When(p => !p["misula"].StartsWith("Nenh") && p["misula"] != ""),
                FieldDef.Num("Chapa", "misH", "Mísula: altura na chapa", "mm", "").When(p => !p["misula"].StartsWith("Nenh") && p["misula"] != ""),
                FieldDef.Pick("Chapa", "modo", "Plano da chapa", () => new[] { "Vertical", "Perpendicular à viga" }, ""),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, ""),
                FieldDef.Num("Chapa", "lat", "Sobra lateral (cada lado da mesa)", "mm", "Quanto a chapa passa da largura da mesa da viga."),
                FieldDef.Num("Chapa", "sup", "Prolongamento acima da viga", "mm", "Chapa estendida: use com uma linha de parafusos externa."),
                FieldDef.Num("Chapa", "inf", "Prolongamento abaixo da viga", "mm", ""),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, ""),
                FieldDef.Num("Parafusos", "g", "Gabarito g (entre colunas de furos)", "mm", "Distância horizontal entre as duas colunas de parafusos."),
                FieldDef.Pick("Parafusos", "nint", "Linhas entre as mesas", () => new[] { "1", "2", "3", "4" }, ""),
                FieldDef.Check("Parafusos", "extsup", "Linha externa acima da mesa superior", ""),
                FieldDef.Check("Parafusos", "extinf", "Linha externa abaixo da mesa inferior", ""),
                FieldDef.Num("Parafusos", "pf", "Distância furo × face da mesa", "mm", "Espaço para a chave junto à mesa."),
                FieldDef.Num("Parafusos", "pega", ridge ? "Espessura da outra chapa" : "Espessura da mesa do pilar", "mm", "Para o comprimento do parafuso."),
            });
            if (ridge) d.Fields.RemoveAll(f => f.Key == "var");
            if (!ridge)
            {
                d.Fields.Add(FieldDef.Check("Opções", "encurtar", "Encurtar a viga pela espessura da chapa", "A viga termina na face da chapa."));
                d.Fields.Add(FieldDef.Check("Opções", "enrij", "Enrijecedores no pilar na altura das mesas da viga", "Só se o pilar for selecionado."));
            }
            d.Check = CheckEndPlate;
            return d;
        }

        public static ConnParams DefaultsEndPlate(Profile beam, Profile column, bool ridge, bool vertical)
        {
            var p = new ConnParams();
            PutHost(p, beam);
            var b = Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 19.05;
            double bf = beam?.Bf ?? 100;
            double edge = Math.Max(Nbr8800.MinEdge(db), 30);
            p["modo"] = vertical ? "Vertical" : "Perpendicular à viga";
            p.Set("t", Catalog.CommercialThickness(beam != null && beam.D >= 400 ? 19 : 16));
            p.Set("lat", 15);
            double width = bf + 30;
            double gMax = width - 2 * Nbr8800.MinEdge(db);
            p.Set("g", Math.Floor(Math.Min(gMax, Math.Max(3 * db, width - 2 * edge)) / 5) * 5);
            p["paraf"] = b?.Name ?? "A325 3/4\"";
            // ligação de momento: sempre uma linha junto de CADA mesa (o momento inverte com o vento); viga alta ganha uma no meio
            p["nint"] = beam == null || beam.D < 200 ? "1" : beam.D >= 400 ? "3" : "2";
            p.Set("extsup", true); p.Set("extinf", false);
            double pf = R5(Math.Max(1.5 * db + 10, 35));
            p.Set("pf", pf);
            p.Set("sup", R5(pf + Nbr8800.MinEdge(db) + 5));
            PutWeldDefaults(p, beam);
            p["var"] = EndVars[0]; p["misula"] = Haunches[0]; p.Set("misL", R10(Math.Max(300, (beam?.D ?? 300) * 1.5))); p.Set("misH", R10((beam?.D ?? 300) * 0.5));
            p.Set("inf", 10);
            p.Set("pega", ridge ? p.Num("t") : (column != null ? (column.Shape == ShapeKind.I ? column.Tf : column.T) : 10));
            p.Set("encurtar", true);
            p.Set("enrij", column != null && column.Shape == ShapeKind.I);
            return p;
        }

        static List<CheckItem> CheckEndPlate(ConnParams p)
        {
            var r = new List<CheckItem>();
            var b = Catalog.FindBolt(p["paraf"]);
            if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
            double t = p.Num("t"), bf = p.Num("_bf"), tw = p.Num("_tw"), d = p.Num("_d"), tf = p.Num("_tf");
            double width = bf + 2 * p.Num("lat"), g = p.Num("g"), pf = p.Num("pf");
            Nbr8800.CheckEdge(r, "Parafuso × borda lateral", (width - g) / 2, b.D, t);
            Nbr8800.CheckSpacing(r, "Gabarito g", g, b.D, t);
            if (g / 2 - tw / 2 < 1.5 * b.D)
                r.Add(new CheckItem(CheckLevel.Atencao, $"Parafusos muito perto da alma da viga (g/2 − tw/2 = {Nbr8800.Mm(g / 2 - tw / 2)}): pouco espaço para a chave."));
            if (pf < 1.5 * b.D) r.Add(new CheckItem(CheckLevel.Atencao, $"Furo a {Nbr8800.Mm(pf)} da mesa: pouco espaço para a chave (usual ≥ 1,5 d + solda)."));
            if (p.Bool("extsup")) Nbr8800.CheckEdge(r, "Linha externa × borda superior", p.Num("sup") - pf, b.D, t);
            if (p.Bool("extinf")) Nbr8800.CheckEdge(r, "Linha externa × borda inferior", p.Num("inf") - pf, b.D, t);
            int nint = p.Int("nint", 1);
            double clear = d - 2 * tf - 2 * pf;
            if (clear < 0) r.Add(new CheckItem(CheckLevel.Erro, "Viga baixa demais para linhas entre as mesas com essa distância à mesa."));
            else if (nint > 1) Nbr8800.CheckSpacing(r, "Linhas entre as mesas", clear / (nint - 1), b.D, t);
            b.LengthFor(t + p.Num("pega"), out string lab);
            int rows = nint + (p.Bool("extsup") ? 1 : 0) + (p.Bool("extinf") ? 1 : 0);
            r.Add(new CheckItem(CheckLevel.Ok, $"{2 * rows} parafusos {b.Name} × {lab}"));
            r.Add(new CheckItem(CheckLevel.Ok, $"Solda viga × chapa: filete mínimo {Nbr8800.MinFillet(Math.Min(t, Math.Max(tf, 1))):0} mm nas mesas, {Nbr8800.MinFillet(Math.Min(t, Math.Max(tw, 1))):0} mm na alma", "NBR 8800 Tab. 10"));
            return r;
        }

        // ================================================================ SUPORTE DE TERÇA

        static ConnDef CleatDef()
        {
            var d = new ConnDef
            {
                Type = PurlinCleat, Title = "Suporte de terça", Subtitle = "Chapa soldada na viga/banzo, parafusada na alma da terça",
                Tip = "Um suporte em cada cruzamento terça × viga. Quando duas terças chegam no mesmo suporte, cada uma recebe seus parafusos."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Tipo de suporte", () => CleatVars, "Chapa: o mais simples. Cantoneira/chapa dobrada: aba deitada soldada no apoio (melhor solda). Nervura: para terças altas ou apoio inclinado."),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, "Usual: 6,3 a 8 mm."),
                FieldDef.Num("Chapa", "h", "Altura", "mm", "A partir da face de cima da viga."),
                FieldDef.Num("Chapa", "aba", "Aba deitada (cantoneira/chapa dobrada)", "mm", "").When(p => p["var"].StartsWith("Cantoneira") || p["var"].StartsWith("Chapa dobrada")),
                FieldDef.Num("Chapa", "e", "Borda (furo × borda da chapa)", "mm", ""),
                FieldDef.Num("Chapa", "desl", "Deslocamento ao longo da terça", "mm", "Move o suporte inteiro ao longo da terça, a partir do eixo do apoio (negativo = para o outro lado). Com 0, quando a terça termina no apoio, o suporte recua sozinho para não passar da ponta, até onde o apoio deixa.").Or("0"),
                FieldDef.Pick("Chapa", "emAngulo", "Duas terças em ângulo (acima de 2°)", () => CleatAngled, "Quando duas terças chegam ao mesmo apoio em ângulo (apoios em leque). Chapa dobrada: uma peça, dobrada na divisa das terças. Duas chapas: uma por terça. Os furos são medidos a partir da dobra. Com terças alinhadas (até 2°) nada muda.").Or(CleatAngled[0]),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Usual em terças: ASTM A307 1/2\" ou 5/8\"."),
                FieldDef.Pick("Parafusos", "n", "Parafusos por terça", () => new[] { "1", "2" }, ""),
                FieldDef.Pick("Parafusos", "parafB", "Parafusos no banzo (2, um de cada lado do enrijecedor)", BoltNames, "Atravessam a aba deitada e a alma do banzo (ou a mesa da viga).").When(CleatBolted),
                FieldDef.Num("Parafusos", "s", "Espaçamento entre parafusos", "mm", "Ao longo da terça.").When(p => p.Int("n") == 2),
                FieldDef.Num("Parafusos", "yfuro", "Altura dos furos", "mm", "Medida da face de cima da viga até o centro do furo."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                double t = p.Num("t");
                Nbr8800.CheckEdge(r, "Furo × borda lateral", p.Num("e"), b.D, t);
                Nbr8800.CheckEdge(r, "Furo × borda superior", p.Num("h") - p.Num("yfuro"), b.D, t);
                if (p.Int("n") == 2) Nbr8800.CheckSpacing(r, "Parafusos", p.Num("s"), b.D, t);
                double dT = p.Num("_d"), tT = p.Num("_tw");
                if (p.Num("yfuro") < 1.5 * b.D + 5) r.Add(new CheckItem(CheckLevel.Atencao, "Furo muito perto da viga: sem espaço para a porca."));
                if (p.Num("yfuro") > dT - Nbr8800.MinEdge(b.D)) r.Add(new CheckItem(CheckLevel.Erro, "Furo acima da alma útil da terça."));
                b.LengthFor(t + Math.Max(tT, 1), out string lab);
                r.Add(new CheckItem(CheckLevel.Ok, $"Parafuso: {b.Name} × {lab}"));
                if (CleatBolted(p))
                {
                    var bb = Catalog.FindBolt(p["parafB"]) ?? b;
                    double aba = p.Num("aba", 75);
                    if (aba < t + 2 * Nbr8800.MinEdge(bb.D)) r.Add(new CheckItem(CheckLevel.Erro, $"Aba deitada de {aba:0} mm pequena para o parafuso {bb.Name}: use pelo menos {Math.Ceiling((t + 2 * Nbr8800.MinEdge(bb.D)) / 5) * 5:0} mm."));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Cantoneira parafusada no banzo: 2 × {bb.Name}, um de cada lado do enrijecedor (sem solda de campo)"));
                    r.Add(new CheckItem(CheckLevel.Ok, $"Enrijecedor × cantoneira: filete mínimo {Nbr8800.MinFillet(t):0} mm (fábrica)", "NBR 8800 Tab. 10"));
                    return r;
                }
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda chapa × viga: filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        // ---------------------------------------------------------------- contravento × pilar/viga

        static ConnDef RodPlateDef()
        {
            var d = new ConnDef
            {
                Type = RodPlate, Title = "Chapa de contravento", Subtitle = "Chapa soldada no pilar/viga, barra redonda roscada com porca e arruela",
                Tip = "A chapa fica perpendicular à barra (a porca assenta plana). A barra é cortada no comprimento certo: passa a chapa e sobra a rosca."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Solução", () => RodPlateVars, "Com nervura: para barras grossas ou chapa em balanço longo."),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, "Usual: 8 a 12,5 mm.").When(p => !RodAngle(p)),
                FieldDef.Num("Chapa", "b", "Lado da chapa", "mm", "Chapa quadrada; o furo fica no centro.").When(p => !RodAngle(p)),
                FieldDef.Prof("Chapa", "cant", "Cantoneira", "Cantoneira de abas iguais do catálogo. A barra passa pelo furo de uma aba; a outra aba é soldada no apoio.").When(RodAngle),
                FieldDef.Num("Chapa", "compCant", "Comprimento da cantoneira", "mm", "").When(RodAngle),
                FieldDef.Check("Chapa", "invCant", "Inverter cantoneira", "Desmarcado: a aba soldada fica do lado em que a barra chega. Marcado: fica do outro lado (o da porca).").When(RodAngle),
                FieldDef.Num("Chapa", "folga", "Folga do furo", "mm", "Furo = diâmetro da barra + folga. Usual 1,5 a 3 mm."),
                FieldDef.Pick("Fixação", "porcas", "Porcas", () => new[] { "Porca e contraporca do lado de fora", "Porca dos dois lados da chapa" }, ""),
                FieldDef.Num("Fixação", "rosca", "Comprimento da rosca", "mm", "Usual: 80 a 100 mm (permite o ajuste)."),
                FieldDef.Num("Fixação", "sobra", "Sobra além da porca", "mm", "Usual: metade da rosca ou 2 fios no mínimo."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double dr = p.Num("_d"), t = p.Num("t"), b = p.Num("b"), hole = dr + p.Num("folga");
                if (dr <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Barra sem diâmetro.")); return r; }
                if (RodAngle(p))
                {
                    var ca = Catalog.Find(p["cant"]);
                    if (ca == null || ca.Shape != ShapeKind.L) { r.Add(new CheckItem(CheckLevel.Erro, "Escolha uma cantoneira (perfil L) do catálogo.") { Block = true }); return r; }
                    t = ca.T; b = ca.Bf;
                    if (b / 2 - ca.T < 0.9 * dr + 3) r.Add(new CheckItem(CheckLevel.Atencao, $"Aba de {b:0.#} mm pequena para a porca da barra de {dr:0.#} mm: use cantoneira maior."));
                    if (p.Num("compCant") < hole + 2 * Nbr8800.MinEdge(dr)) r.Add(new CheckItem(CheckLevel.Atencao, "Cantoneira curta: o furo fica sem borda nas pontas."));
                }
                Nbr8800.CheckEdge(r, "Furo × borda da chapa", (b - hole) / 2 + hole / 2, dr, t);
                if (p.Num("folga") > 3) r.Add(new CheckItem(CheckLevel.Atencao, "Folga maior que 3 mm: use arruela especial."));
                if (p.Num("rosca") < 2.5 * dr) r.Add(new CheckItem(CheckLevel.Atencao, "Rosca curta para ajuste com esticador/porca."));
                if (t < dr / 2) r.Add(new CheckItem(CheckLevel.Atencao, "Chapa fina em relação à barra (t < d/2)."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Furo Ø{hole:0.#} mm; solda chapa × apoio: filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsRodPlate(Profile rod)
        {
            var p = new ConnParams();
            PutHost(p, rod);
            double d = rod?.D ?? 16;
            double t = CommercialOr(Math.Max(8, d * 0.6));
            p.Set("t", t);
            p.Set("b", R10(Math.Max(80, 2 * Nbr8800.MinEdge(d) + d + 3)));
            p.Set("folga", 2);
            p["porcas"] = "Porca e contraporca do lado de fora";
            p.Set("rosca", R10(Math.Max(80, 5 * d)));
            p.Set("sobra", R5(Math.Max(20, 1.5 * d)));
            p["var"] = RodPlateVars[0];
            var cant0 = Catalog.AllProfiles.Where(x => x.Shape == ShapeKind.L && Math.Abs(x.D - x.Bf) < 0.5 && x.T >= 6 && x.Bf / 2 - x.T >= 0.9 * d + 3 && x.Bf >= 2 * Nbr8800.MinEdge(d) + d).OrderBy(x => x.Bf).ThenBy(x => x.T).FirstOrDefault();
            p["cant"] = cant0?.Name ?? ""; p.Set("compCant", R10(Math.Max(80, 5 * d))); p.Set("invCant", false);
            return p;
        }

        // ---------------------------------------------------------------- longarina × pilar
        static ConnDef GirtCleatDef()
        {
            var d = new ConnDef
            {
                Type = GirtCleat, Title = "Suporte de longarina", Subtitle = "Chapa soldada no pilar, sobre a alma da longarina (Ue com abertura para baixo)",
                Tip = "A longarina encosta no pilar; a chapa sai do pilar por cima da alma e recebe parafusos verticais."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Tipo de suporte", () => GirtVars, "Cantoneira: aba vertical soldada na face do pilar (solda maior, mais rígida). Nervura: para longarinas pesadas."),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, "Usual: 6,3 a 8 mm."),
                FieldDef.Num("Chapa", "w", "Comprimento (ao longo da longarina)", "mm", ""),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Usual: ASTM A307 1/2\"."),
                FieldDef.Pick("Parafusos", "n", "Parafusos", () => new[] { "1", "2" }, ""),
                FieldDef.Num("Parafusos", "s", "Espaçamento", "mm", "Ao longo da longarina.").When(p => p.Int("n") == 2),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                double t = p.Num("t"), w = p.Num("w"), s = p.Int("n") == 2 ? p.Num("s") : 0;
                Nbr8800.CheckEdge(r, "Furo × borda (comprimento)", (w - s) / 2, b.D, t);
                if (p.Int("n") == 2) Nbr8800.CheckSpacing(r, "Parafusos", s, b.D, t);
                double dL = p.Num("_d");
                if (dL > 0) Nbr8800.CheckEdge(r, "Furo × borda (largura)", dL / 2, b.D, t);
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda chapa × pilar: filete mínimo {Nbr8800.MinFillet(t):0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsGirtCleat(Profile girt)
        {
            var p = new ConnParams();
            PutHost(p, girt);
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 12.7;
            p.Set("t", CommercialOr(6.3));
            p["paraf"] = b?.Name ?? "";
            p["n"] = "2";
            double s = R5(Math.Max(3 * db, 60));
            p.Set("s", s);
            p.Set("w", R10(s + 2 * (Nbr8800.MinEdge(db) + 5)));
            return p;
        }

        // ---------------------------------------------------------------- mão-francesa banzo inferior × terça
        // ---------------- variantes (catálogo inspirado nos manuais CBCA/Gerdau de ligações e nas tipologias usuais de galpão)
        public static readonly string[] CleatVars = { "Chapa soldada no apoio", "Cantoneira soldada no apoio", "Chapa dobrada (L) soldada", "Chapa com nervura", "Cantoneira parafusada no banzo + enrijecedor (padrão HN)" };
        /// <summary>Suporte de terça padrão do escritório (como nos projetos de referência): cantoneira parafusada na terça e no banzo, enrijecedor no meio.</summary>
        public static string CleatStd => CleatVars[4];
        /// <summary>2.18: o que fazer quando duas terças chegam em ângulo no mesmo apoio.</summary>
        public static readonly string[] CleatAngled = { "Chapa dobrada no ângulo", "Duas chapas" };
        public static bool CleatBolted(ConnParams p) => (p["var"] ?? "").Contains("enrijecedor");
        public static readonly string[] GirtVars = { "Chapa horizontal soldada no pilar", "Cantoneira soldada no pilar", "Cantoneira com nervura" };
        public static readonly string[] RodWebVars = { "Arruela + porca na alma", "Barra com chapa soldada na ponta (parafusada na alma)" };
        public static readonly string[] StrutVars = { "Parafusada direto na alma", "Chapa soldada na ponta (parafusada na alma)", "Chapa gusset soldada no apoio (2 parafusos)" };
        /// <summary>Opções da mão-francesa (o campo delas é "tipo", não "var").</summary>
        public static string[] KneeVars => KneeTypes;
        public static readonly string[] GussetVars = { "Gusset parafusada", "Gusset soldada (barra soldada em obra)" };
        public static readonly string[] BeamBeamVars = { "Chapa simples / aleta (flexível)", "Cantoneira dupla parafusada (flexível)", "Chapa de topo na alma da principal", "Assento + cantoneira de topo", "Soldada direta na alma (com recorte das mesas)" };
        public static readonly string[] FlangeWelds = { "Penetração total (com entalhe de acesso)", "Filete dos dois lados da mesa" };
        public static readonly string[] Copes = { "Mesa superior", "Sem recorte", "As duas mesas" };
        public static readonly string[] CapVars = { "Chapa de topo", "Chapa de topo com nervuras", "Chapa de topo soldada (treliça/viga soldada na chapa, sem parafusos)", "Chapa de topo soldada com nervuras" };
        public static bool CapWelded(ConnParams p) => (p["var"] ?? "").Contains("soldada");
        public static readonly string[] RodPlateVars = { "Chapa perpendicular soldada", "Chapa perpendicular com nervura", "Cantoneira de esticamento" };
        public static bool RodAngle(ConnParams p) => (p["var"] ?? "").StartsWith("Cantoneira");
        /// <summary>2.19: gusset por ponta de barra (como sempre) ou por nó, sem mexer nas barras.</summary>
        public static readonly string[] GussetPos = { "No apoio (ajusta a barra)", "Nas peças (não muda as barras)" };
        public static readonly string[] GussetComp = { "Automático (pelo vão entre os perfis)", "Uma chapa no centro", "Duas chapas por fora" };
        public static bool GussetAtBars(ConnParams p) => (p["pos"] ?? "").StartsWith("Nas");
        public static readonly string[] EndVars = { "Chapa de topo (soldada na viga, parafusada)", "Cantoneira dupla parafusada (flexível)", "Chapa simples / aleta (flexível)", "Soldada direta (sem chapa)", "Chapa de topo faceada (sem prolongamento)", "Assento + cantoneira de topo (flexível)", "Talas de mesa + chapa de alma (rígida parafusada)" };
        public static readonly string[] Haunches = { "Nenhuma", "Inferior", "Superior", "Ambas" };
        public static readonly string[] BaseRibs = { "Nenhuma", "Lateral (2, no plano da alma)", "Cruz (4)", "Mesas (4, continuação das mesas)", "Quadro (mesas + alma, 6)" };
        public static readonly string[] ShearKeys = { "Nenhuma", "Chapa (barra de cisalhamento)", "Perfil (toco de perfil)" };

        public static readonly string[] KneeTypes = { "Chapa transversal sob o banzo (uma para os dois lados)", "Cantoneira com nervura sob o banzo (como apoio de terça)" };

        static ConnDef KneeBraceDef()
        {
            var d = new ConnDef
            {
                Type = KneeBrace, Title = "Mão-francesa", Subtitle = "Cantoneira com a aba encostada na alma da terça e numa chapa sob o banzo — 2 parafusos em cada ponta",
                Tip = "Trava o banzo inferior fora do plano. Usual: terça sim, terça não, dos dois lados. A chapa fica no plano da alma da terça, perpendicular ao banzo; as cantoneiras são giradas para a aba ficar plana nela."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa no banzo", "tipo", "Solução no banzo", () => KneeTypes,
                    "Chapa transversal: padrão de galpões (fly brace). Cantoneira com nervura: quando o banzo é largo ou se quer solda só em cima (mesmo detalhe do apoio de terça)."),
                FieldDef.Pick("Chapa no banzo", "t", "Espessura", Thick, "Usual: 6,3 a 8 mm."),
                FieldDef.Num("Chapa no banzo", "u0", "Afastamento do furo ao eixo do banzo", "mm", "Cada mão-francesa fica de um lado. O programa usa no mínimo meia largura do banzo + meia aba + 10 mm, para a cantoneira subir por fora do banzo."),
                FieldDef.Num("Chapa no banzo", "vb", "Descida do furo abaixo do banzo", "mm", ""),
                FieldDef.Num("Chapa no banzo", "ep", "Borda do furo na chapa", "mm", "NBR 8800 Tab. 14."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Usual: ASTM A307 1/2\"."),
                FieldDef.Pick("Parafusos", "nparaf", "Parafusos em cada ponta", () => new[] { "2", "1" }, "2 parafusos (padrão HN): a ligação não gira em torno do parafuso. Espaçamento ≥ 3d ao longo da barra."),
                FieldDef.Num("Parafusos", "e", "Borda do furo na cantoneira", "mm", "Do furo até a ponta da cantoneira."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                double t = p.Num("t");
                Nbr8800.CheckEdge(r, "Furo × ponta da cantoneira", p.Num("e"), b.D, Math.Max(p.Num("_tw"), 3));
                Nbr8800.CheckEdge(r, "Furo × borda da chapa", p.Num("ep"), b.D, t);
                double leg = Math.Min(p.Num("_bf"), p.Num("_d"));
                if (leg > 0 && leg < 2 * Nbr8800.MinEdge(b.D)) r.Add(new CheckItem(CheckLevel.Erro, $"Aba da cantoneira ({leg:0} mm) pequena para o parafuso {b.Name}: use aba maior ou parafuso menor."));
                if (p.Num("u0") < 1.5 * b.D + 10) r.Add(new CheckItem(CheckLevel.Atencao, "Furos muito perto do eixo do banzo: as duas porcas podem se tocar."));
                if (t < Math.Max(p.Num("_tw"), 4.75)) r.Add(new CheckItem(CheckLevel.Atencao, "Chapa mais fina que a cantoneira: use pelo menos a mesma espessura."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsKneeBrace(Profile angle)
        {
            var p = new ConnParams();
            PutHost(p, angle);
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 12.7;
            p["tipo"] = KneeTypes[0];
            p.Set("t", CommercialOr(Math.Max(6.3, angle?.T ?? 0)));
            p.Set("u0", R5(Math.Max(35, 1.5 * db + 20)));
            p.Set("vb", R5(Math.Max(45, Nbr8800.MinEdge(db) + 25)));
            p.Set("ep", R5(Nbr8800.MinEdge(db) + 3));
            p["paraf"] = b?.Name ?? "";
            p["nparaf"] = "2";
            p.Set("e", R5(Nbr8800.MinEdge(db) + 3));
            return p;
        }

        // ---------------------------------------------------------------- corrente (barra redonda) atravessando a alma da terça
        static ConnDef RodWebDef()
        {
            var d = new ConnDef
            {
                Type = RodWeb, Title = "Corrente na alma da terça", Subtitle = "Barra redonda passando pelo furo da alma, com arruela e porca dos dois lados",
                Tip = "Furo na alma da terça = Ø da barra + folga. A barra é cortada para sobrar a rosca depois da porca."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Fixação", "var", "Solução", () => RodWebVars, "Chapa na ponta: a barra é soldada numa chapa que parafusa na alma (sem rosca na barra)."),
                FieldDef.Num("Fixação", "folga", "Folga do furo", "mm", "Usual 1,5 a 2 mm."),
                FieldDef.Num("Fixação", "rosca", "Comprimento da rosca", "mm", "Usual 60 mm."),
                FieldDef.Num("Fixação", "sobra", "Sobra além da porca", "mm", "Usual 30 mm."),
                FieldDef.Check("Fixação", "porca2", "Porca dos dois lados da alma", "Desmarcado: só do lado de fora."),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double dr = p.Num("_d");
                if (dr <= 0) { r.Add(new CheckItem(CheckLevel.Erro, "Barra sem diâmetro.")); return r; }
                double tw = p.Num("_tws", 2);
                if (p.Num("rosca") < tw + 2 * 0.9 * dr + 2 * 3 + 10) r.Add(new CheckItem(CheckLevel.Atencao, "Rosca curta para alma + arruelas + porcas."));
                double h = p.Num("_dw");
                if (h > 0 && h < 2 * Nbr8800.MinEdge(dr) + dr) r.Add(new CheckItem(CheckLevel.Atencao, "Alma da terça baixa para o furo da corrente (borda < mínima)."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Furo na alma Ø{dr + p.Num("folga"):0.#} mm."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsRodWeb(Profile rod)
        {
            var p = new ConnParams();
            PutHost(p, rod);
            p.Set("folga", 2); p.Set("rosca", R10(Math.Max(60, 4 * (rod?.D ?? 10)))); p.Set("sobra", 30); p.Set("porca2", true);
            p["var"] = RodWebVars[0];
            return p;
        }

        // ---------------------------------------------------------------- agulha / escora parafusada nas almas
        static ConnDef StrutDef()
        {
            var d = new ConnDef
            {
                Type = Strut, Title = "Agulha / escora", Subtitle = "Cantoneira ou barra rígida parafusada na alma da terça/viga em cada ponta",
                Tip = "Agulhas (correntes rígidas) trabalham à compressão: confira L/r ≤ 200."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Parafusos", "var", "Solução", () => StrutVars, "Chapa na ponta: para barras redondas/tubos ou quando a aba não encosta na alma. Gusset: chapa soldada no apoio, 2 parafusos."),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Usual: ASTM A307 1/2\"."),
                FieldDef.Num("Parafusos", "e", "Borda do furo (ponta da agulha)", "mm", ""),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var b = Catalog.FindBolt(p["paraf"]);
                if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                Nbr8800.CheckEdge(r, "Furo × ponta da agulha", p.Num("e"), b.D, Math.Max(p.Num("_tw"), 3));
                double leg = Math.Max(p.Num("_bf"), p.Num("_d"));
                if (leg > 0 && leg < 2 * Nbr8800.MinEdge(b.D)) r.Add(new CheckItem(CheckLevel.Erro, $"Aba ({leg:0} mm) pequena para o parafuso {b.Name}."));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsStrut(Profile strut)
        {
            var p = new ConnParams();
            PutHost(p, strut);
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            p["paraf"] = b?.Name ?? "";
            p.Set("e", R5(Nbr8800.MinEdge(b?.D ?? 12.7) + 3));
            p["var"] = StrutVars[0];
            return p;
        }

        // ================================================================ LIGAÇÕES SOLDADAS (campos e verificações comuns)

        static bool IsWelded(ConnParams p) => (p["var"] ?? "").StartsWith("Soldada");

        /// <summary>
        /// Acrescenta à ligação de viga os campos da solução soldada: solda das mesas (penetração total com entalhe de acesso,
        /// ou filete), dimensões do entalhe de acesso na alma, filete da alma e solda de oficina/campo — e as verificações.
        /// Entalhe de acesso (AWS D1.1 / AISC 360 J1.6): comprimento ≥ 1,5 tw e ≥ 38 mm; altura ≥ tw e ≥ 19 mm, até 50 mm; canto arredondado.
        /// </summary>
        static ConnDef Welded(ConnDef d)
        {
            // na solução soldada não há chapa nem parafuso: esses campos somem
            foreach (var f in d.Fields.Where(f => f.Group == "Parafusos" || f.Key == "t" || f.Key == "lat" || f.Key == "sup" || f.Key == "inf"))
            {
                var old = f.Visible;
                f.Visible = p => !IsWelded(p) && (old == null || old(p));
            }
            d.Fields.Add(FieldDef.Pick("Solda", "soldaMesa", "Solda das mesas", () => FlangeWelds, "Penetração total: desenvolve a mesa (ligação rígida) e pede o entalhe de acesso na alma. Filete: só para esforços pequenos.").When(IsWelded));
            d.Fields.Add(FieldDef.Num("Solda", "entL", "Entalhe de acesso: comprimento", "mm", "Ao longo da viga, a partir da face do apoio. Mínimo 1,5 tw e 38 mm.").When(p => IsWelded(p) && (p["soldaMesa"] ?? "").StartsWith("Penetr")));
            d.Fields.Add(FieldDef.Num("Solda", "entH", "Entalhe de acesso: altura", "mm", "A partir da face interna da mesa. Mínimo tw e 19 mm; máximo 50 mm.").When(p => IsWelded(p) && (p["soldaMesa"] ?? "").StartsWith("Penetr")));
            d.Fields.Add(FieldDef.Num("Solda", "entR", "Entalhe de acesso: raio", "mm", "Canto arredondado, sem entalhe de maçarico. Mínimo 10 mm.").When(p => IsWelded(p) && (p["soldaMesa"] ?? "").StartsWith("Penetr")));
            d.Fields.Add(FieldDef.Num("Solda", "soldaAlma", "Filete da alma (perna)", "mm", "Dos dois lados da alma. Mínimo pela Tabela 10 da NBR 8800.").When(IsWelded));
            d.Fields.Add(FieldDef.Check("Solda", "campo", "Solda de campo (em obra)", "Marca a solda com a bandeira de campo no detalhe.").When(IsWelded));
            var baseCheck = d.Check;
            d.Check = p =>
            {
                var r = baseCheck != null ? baseCheck(p) : new List<CheckItem>();
                if (!IsWelded(p)) return r;
                // as verificações de parafuso e chapa não valem para a solução soldada
                r.RemoveAll(c => c.Text.Contains("arafuso") || c.Text.Contains("Gabarito") || c.Text.Contains("Linha externa") || c.Text.Contains("chapa"));
                double tw = Math.Max(p.Num("_tw"), 1), tf = Math.Max(p.Num("_tf"), 1), a = p.Num("soldaAlma");
                double amin = Nbr8800.MinFillet(tw);
                if (a + 0.01 < amin) r.Add(new CheckItem(CheckLevel.Erro, $"Filete da alma {a:0.#} mm < mínimo {amin:0} mm", "NBR 8800 Tab. 10"));
                else if (a > tw + 0.01) r.Add(new CheckItem(CheckLevel.Atencao, $"Filete da alma {a:0.#} mm maior que a alma ({tw:0.#} mm)", "NBR 8800 6.2.6.2"));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Filete da alma {a:0.#} mm dos dois lados (mín. {amin:0} mm)", "NBR 8800 Tab. 10"));
                if (d.Fields.Any(f => f.Key == "soldaMesa"))
                {
                    if ((p["soldaMesa"] ?? "").StartsWith("Penetr"))
                    {
                        double L = p.Num("entL"), H = p.Num("entH"), R = p.Num("entR");
                        double Lmin = Math.Max(1.5 * tw, 38), Hmin = Math.Max(tw, 19);
                        r.Add(L + 0.01 < Lmin ? new CheckItem(CheckLevel.Erro, $"Entalhe de acesso: comprimento {L:0} mm < {Lmin:0} mm (1,5 tw e 38 mm)", "AWS D1.1 / AISC 360 J1.6")
                                              : new CheckItem(CheckLevel.Ok, $"Entalhe de acesso: comprimento {L:0} mm (mín. {Lmin:0} mm)", "AWS D1.1 / AISC 360 J1.6"));
                        r.Add(H + 0.01 < Hmin ? new CheckItem(CheckLevel.Erro, $"Entalhe de acesso: altura {H:0} mm < {Hmin:0} mm (tw e 19 mm)", "AWS D1.1 / AISC 360 J1.6")
                              : H > 50.01 ? new CheckItem(CheckLevel.Atencao, $"Entalhe de acesso: altura {H:0} mm > 50 mm", "AWS D1.1 / AISC 360 J1.6")
                              : new CheckItem(CheckLevel.Ok, $"Entalhe de acesso: altura {H:0} mm (mín. {Hmin:0} mm)", "AWS D1.1 / AISC 360 J1.6"));
                        if (R < 10) r.Add(new CheckItem(CheckLevel.Atencao, $"Entalhe de acesso: raio {R:0} mm < 10 mm", "AWS D1.1 / AISC 360 J1.6"));
                        r.Add(new CheckItem(CheckLevel.Ok, "Mesas: solda de penetração total, com cobre-junta ou goivagem da raiz", "NBR 8800 6.2 / AWS D1.1"));
                    }
                    else
                    {
                        double af = Nbr8800.MinFillet(tf);
                        r.Add(new CheckItem(CheckLevel.Atencao, $"Mesas com filete (mín. {af:0} mm, dos dois lados): não desenvolve a mesa — confirme o momento resistente no cálculo.", "NBR 8800 6.2.5"));
                    }
                }
                return r;
            };
            return d;
        }

        /// <summary>Valores iniciais da solução soldada, pela alma e mesa da viga que chega.</summary>
        public static void PutWeldDefaults(ConnParams p, Profile beam)
        {
            double tw = beam?.Tw ?? 6, tf = beam?.Tf ?? 10;
            p["soldaMesa"] = FlangeWelds[0];
            p.Set("entL", R5(Math.Max(1.5 * tw, 38)));
            p.Set("entH", R5(Math.Max(tw, 19) + 1));
            p.Set("entR", 10);
            p.Set("soldaAlma", Math.Max(Nbr8800.MinFillet(tw), Math.Min(Math.Ceiling(0.7 * tw), tw)));
            p["campo"] = "1";
        }

        // ================================================================ VIGA × VIGA

        /// <summary>Viga secundária na alma da principal: mesmos campos da viga × pilar flexível, mais o recorte das mesas.</summary>
        static ConnDef BeamBeamDef()
        {
            var d = Welded(EndPlateDef(false));
            // viga × viga soldada: só a alma é soldada (as mesas são recortadas), então não há entalhe de acesso
            d.Fields.RemoveAll(f => f.Key == "soldaMesa" || f.Key == "entL" || f.Key == "entH" || f.Key == "entR");
            d.Type = BeamBeam; d.Title = "Ligação viga × viga"; d.Subtitle = "Viga secundária chegando na alma da viga principal";
            d.Tip = "Ligação flexível (só cortante). Com os topos no mesmo nível, a mesa superior da secundária é recortada para passar sob a mesa da principal.";
            d.Fields.RemoveAll(f => f.Key == "var" || f.Key == "misula" || f.Key == "misL" || f.Key == "misH" || f.Key == "enrij");
            d.Fields.Insert(0, FieldDef.Pick("Chapa", "var", "Tipo de ligação", () => BeamBeamVars, "Aleta: a mais comum. Cantoneira dupla: sem solda de campo. Chapa de topo: soldada na secundária. Assento: para alturas bem diferentes."));
            d.Fields.Add(FieldDef.Pick("Recorte", "recorte", "Recorte da viga secundária", () => Copes, "Mesa superior: topos no mesmo nível. As duas: vigas da mesma altura. O recorte aparece no detalhe e na lista; o sólido 3D da viga não é cortado."));
            d.Fields.Add(FieldDef.Num("Recorte", "recC", "Comprimento do recorte", "mm", "Usual: meia mesa da principal + 15 mm.").When(p => !(p["recorte"] ?? "").StartsWith("Sem")));
            d.Fields.Add(FieldDef.Num("Recorte", "recH", "Altura do recorte", "mm", "Usual: mesa da principal + raio + 10 mm.").When(p => !(p["recorte"] ?? "").StartsWith("Sem")));
            d.Fields.Add(FieldDef.Num("Recorte", "recR", "Raio do canto do recorte", "mm", "Canto vivo concentra tensão: raio mínimo 12 mm, sem entalhe de maçarico.").When(p => !(p["recorte"] ?? "").StartsWith("Sem")));
            var baseCheck = d.Check;
            d.Check = p =>
            {
                var r = baseCheck != null ? baseCheck(p) : new List<CheckItem>();
                if (!(p["recorte"] ?? "").StartsWith("Sem"))
                {
                    double dv = p.Num("_d"), h = p.Num("recH"), rest = dv - h * ((p["recorte"] ?? "").StartsWith("As duas") ? 2 : 1);
                    if (dv > 0 && rest < 0.5 * dv) r.Add(new CheckItem(CheckLevel.Atencao, $"Recorte deixa só {rest:0} mm de alma ({rest / dv * 100:0} % da altura): verifique a seção recortada (flexão e bloco).", "NBR 8800 6.5"));
                    else if (dv > 0) r.Add(new CheckItem(CheckLevel.Ok, $"Recorte {p.Num("recC"):0} × {h:0} mm; alma restante {rest:0} mm"));
                    if (p.Num("recR") < 12) r.Add(new CheckItem(CheckLevel.Atencao, $"Raio do canto do recorte {p.Num("recR"):0} mm < 12 mm: canto reentrante deve ser arredondado.", "AISC 360 J1.6 / AWS D1.1"));
                }
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsBeamBeam(Profile sec, Profile main)
        {
            var p = DefaultsEndPlate(sec, main, false, true);
            p["var"] = BeamBeamVars[0];
            bool sameTop = true;
            p["recorte"] = sameTop ? Copes[0] : Copes[1];
            p.Set("recC", R5((main?.Bf ?? 150) / 2 + 15));
            p.Set("recH", R5((main?.Tf ?? 10) + 20));
            p.Set("recR", 15);
            p["misula"] = "";
            return p;
        }

        // ================================================================ GUSSET (cantoneira, U ou barra chata × estrutura)

        static ConnDef GussetDef()
        {
            var d = new ConnDef
            {
                Type = Gusset, Title = "Chapa gusset", Subtitle = "Chapa soldada no apoio, no plano da barra — contravento, agulha ou mão-francesa em cantoneira, U ou barra chata",
                Tip = "A chapa nasce na face do pilar/viga/banzo mais próximo da ponta da barra. Barra redonda usa a Chapa de contravento."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "var", "Solução", () => GussetVars, "Parafusada: montagem sem solda de campo. Soldada: a barra é soldada na chapa em obra."),
                FieldDef.Pick("Chapa", "pos", "Posição da chapa", () => GussetPos, "No apoio: uma chapa por ponta de barra; a barra é recuada pela folga. Nas peças: uma chapa por nó, que pega as pontas de todas as barras do nó como elas estão; nenhuma barra muda de comprimento."),
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, "Usual: 6,3 a 9,5 mm; não menor que a aba da barra."),
                FieldDef.Num("Chapa", "larg", "Largura (perpendicular à barra)", "mm", "Pelo menos a aba da barra + 2 bordas.").When(p => !GussetAtBars(p)),
                FieldDef.Num("Chapa", "folga", "Folga da ponta da barra até o apoio", "mm", "Espaço para a solda da chapa e para a montagem.").When(p => !GussetAtBars(p)),
                FieldDef.Pick("Chapa", "comp2", "Perfil composto (2 perfis)", () => GussetComp, "Automático: uma chapa no centro quando o vão entre os perfis é igual ou maior que a espessura da chapa; senão, duas chapas por fora.").When(GussetAtBars),
                FieldDef.Pick("Parafusos", "paraf", "Parafuso", BoltNames, "Usual: A325 1/2\" a 5/8\".").When(p => !(p["var"] ?? "").Contains("soldada")),
                FieldDef.Pick("Parafusos", "n", "Parafusos", () => new[] { "2", "3", "4" }, "Na linha do eixo da barra. Mínimo 2.").When(p => !(p["var"] ?? "").Contains("soldada")),
                FieldDef.Num("Parafusos", "s", "Espaçamento", "mm", "").When(p => !(p["var"] ?? "").Contains("soldada")),
                FieldDef.Num("Parafusos", "e", "Borda do furo", "mm", "Da ponta da barra e da borda da chapa.").When(p => !(p["var"] ?? "").Contains("soldada")),
                FieldDef.Num("Solda", "lsolda", "Comprimento de solda barra × chapa", "mm", "De cada lado da aba.").When(p => (p["var"] ?? "").Contains("soldada")),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double t = p.Num("t"), larg = p.Num("larg");
                bool welded = (p["var"] ?? "").Contains("soldada");
                if (!welded)
                {
                    var b = Catalog.FindBolt(p["paraf"]);
                    if (b == null) { r.Add(new CheckItem(CheckLevel.Erro, "Tabela de parafusos vazia.")); return r; }
                    Nbr8800.CheckEdge(r, "Furo × ponta da barra/chapa", p.Num("e"), b.D, t);
                    Nbr8800.CheckSpacing(r, "Parafusos", p.Num("s"), b.D, t);
                    if (!GussetAtBars(p)) Nbr8800.CheckEdge(r, "Furo × borda lateral da chapa", larg / 2, b.D, t);
                    double leg = Math.Max(p.Num("_bf"), p.Num("_d"));
                    if (leg > 0 && leg < 2 * Nbr8800.MinEdge(b.D)) r.Add(new CheckItem(CheckLevel.Erro, $"Aba da barra ({leg:0} mm) pequena para o parafuso {b.Name}.", "NBR 8800 Tab. 14"));
                    if (p.Int("n", 2) < 2) r.Add(new CheckItem(CheckLevel.Atencao, "Use pelo menos 2 parafusos por ligação.", "NBR 8800 6.3.1"));
                }
                else if (p.Num("lsolda") < 40) r.Add(new CheckItem(CheckLevel.Atencao, "Solda curta: comprimento mínimo de filete 40 mm (e 4 × a perna).", "NBR 8800 6.2.6.2"));
                double tb = Math.Max(p.Num("_tw"), 0);
                if (tb > 0 && t + 0.01 < tb) r.Add(new CheckItem(CheckLevel.Atencao, $"Chapa ({t:0.#} mm) mais fina que a aba da barra ({tb:0.#} mm)."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda chapa × apoio: filete mínimo {Nbr8800.MinFillet(t):0} mm, dos dois lados", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsGusset(Profile bar)
        {
            var p = new ConnParams();
            PutHost(p, bar);
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A325 1/2")) ?? Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 12.7, e = R5(Nbr8800.MinEdge(db) + 3);
            double leg = Math.Max(bar?.Bf ?? 50, bar?.D ?? 50), tb = bar != null ? (bar.T > 0 ? bar.T : bar.Tw) : 4.75;
            p["var"] = GussetVars[0]; p["pos"] = GussetPos[0]; p["comp2"] = GussetComp[0];
            p.Set("t", CommercialOr(Math.Max(6.3, tb)));
            p.Set("larg", R10(Math.Max(leg + 40, 2 * e + 20)));
            p.Set("folga", 20);
            p["paraf"] = b?.Name ?? "";
            p["n"] = "2";
            p.Set("s", R5(3 * db + 5));
            p.Set("e", e);
            p.Set("lsolda", R10(Math.Max(60, leg * 1.5)));
            return p;
        }

        static double CommercialOr(double t) { try { return Catalog.CommercialThickness(t); } catch { return Math.Ceiling(t); } }

        public static ConnParams DefaultsCleat(Profile purlin)
        {
            var p = new ConnParams();
            PutHost(p, purlin);
            var b = Catalog.Bolts.FirstOrDefault(x => x.Name.StartsWith("A307 1/2")) ?? Catalog.FindBolt(Settings.LastBolt);
            double db = b?.D ?? 12.7, e = R5(Nbr8800.MinEdge(db) + 3);
            double dT = purlin?.D ?? 150;
            double y = R5(dT / 2);
            p.Set("t", Catalog.CommercialThickness(6.3));
            p.Set("yfuro", y);
            p.Set("h", R10(y + e));
            p.Set("e", e);
            p["paraf"] = b?.Name ?? "A307 1/2\"";
            p["n"] = "2";
            p.Set("s", R5(3 * db + 5));
            p["var"] = CleatStd; p.Set("aba", 75); p["emAngulo"] = CleatAngled[0]; p.Set("desl", 0);
            p.Set("h", R10(Math.Max(y + e, Math.Min(dT, 150))));      // aba em pé com a altura da terça (até 150)
            p["parafB"] = b?.Name ?? "A307 1/2\"";
            return p;
        }

        // ================================================================ ENRIJECEDOR

        static ConnDef StiffenerDef()
        {
            var d = new ConnDef
            {
                Type = Stiffener, Title = "Enrijecedores", Subtitle = "Par de chapas entre as mesas de um perfil I",
                Tip = "Clique no ponto da peça onde vão os enrijecedores (cargas concentradas, apoios, alinhamento das mesas de uma viga ligada)."
            };
            d.Fields.AddRange(new[]
            {
                FieldDef.Pick("Chapa", "t", "Espessura", Thick, ""),
                FieldDef.Num("Chapa", "c", "Chanfro nos cantos", "mm", "Recorte para passar o raio/solda alma × mesa."),
                FieldDef.Pick("Chapa", "lados", "Lados", () => new[] { "Os dois lados da alma", "Só um lado" }, ""),
            });
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double bs = (p.Num("_bf") - p.Num("_tw")) / 2, t = p.Num("t");
                double lim = 0.56 * Math.Sqrt(200000.0 / 250.0);
                if (t <= 0) return r;
                if (bs / t > lim) r.Add(new CheckItem(CheckLevel.Erro, $"b/t = {bs / t:0.0} > 0,56√(E/fy) = {lim:0.0} (A36): aumente a espessura."));
                else r.Add(new CheckItem(CheckLevel.Ok, $"b/t = {bs / t:0.0} ≤ {lim:0.0}"));
                if (t < p.Num("_tw")) r.Add(new CheckItem(CheckLevel.Atencao, "Enrijecedor mais fino que a alma do perfil."));
                r.Add(new CheckItem(CheckLevel.Ok, $"Solda: filete mínimo {Nbr8800.MinFillet(Math.Min(t, Math.Max(p.Num("_tw"), 1))):0} mm", "NBR 8800 Tab. 10"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsStiffener(Profile m)
        {
            var p = new ConnParams();
            PutHost(p, m);
            double bs = ((m?.Bf ?? 150) - (m?.Tw ?? 6)) / 2;
            double tmin = bs / (0.56 * Math.Sqrt(200000.0 / 250.0));
            p.Set("t", Catalog.CommercialThickness(Math.Max(Math.Max(tmin, m?.Tw ?? 6), 6.3)));
            p.Set("c", 20);
            p["lados"] = "Os dois lados da alma";
            return p;
        }

        /// <summary>
        /// Botão direito numa chapa › Propagar: se tudo que está selecionado é peça de UMA ligação (a chapa clicada, ou a ligação
        /// inteira), devolve essa ligação para servir de modelo; com peça do modelo no meio, ou duas ligações, devolve null.
        /// </summary>
        public static string SingleConn(IEnumerable<string> connIds)
        {
            string id = null;
            foreach (string c in connIds ?? new string[0])
            {
                if (string.IsNullOrEmpty(c)) return null;
                if (id == null) id = c; else if (id != c) return null;
            }
            return id;
        }

        /// <summary>Lê de volta o resumo gravado na ligação ("2 erro(s), 1 atenção"); false se não estiver nesse formato.</summary>
        public static bool ParseSummary(string s, out int erros, out int atencao)
        {
            erros = atencao = 0;
            var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"(\d+) erro\(s\), (\d+) aten");
            return m.Success && int.TryParse(m.Groups[1].Value, out erros) && int.TryParse(m.Groups[2].Value, out atencao);
        }

        /// <summary>
        /// Avisos que só existem com as peças na mão (interferência, aba que não encosta, apoio longe): saem ao criar a ligação e
        /// não voltam ao reconferir só pelos parâmetros. Devolve quantos erros e atenções a ligação guardou a mais que a reconferência.
        /// </summary>
        public static void GeometryOnly(string gravado, List<CheckItem> refeito, out int erros, out int atencao)
        {
            erros = atencao = 0;
            if (!ParseSummary(gravado, out int e, out int a)) return;
            erros = Math.Max(0, e - refeito.Count(c => c.Level == CheckLevel.Erro));
            atencao = Math.Max(0, a - refeito.Count(c => c.Level == CheckLevel.Atencao));
        }

        public static string Summary(List<CheckItem> checks)
        {
            int e = checks.Count(c => c.Level == CheckLevel.Erro), a = checks.Count(c => c.Level == CheckLevel.Atencao);
            return $"{e} erro(s), {a} atenção";
        }
    }
}
