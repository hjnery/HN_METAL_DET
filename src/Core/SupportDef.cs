using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Campos de apoio usados pelos assistentes (galpão e cobertura): tipo de apoio, chapa (B × L × t), nervuras
    /// (enrijecedores), quantidade e bitola dos chumbadores, bordas e graute. Os valores 0 em B/L significam
    /// "automático" (calculado a partir do perfil e do chumbador, como na janela de placa de base).
    /// </summary>
    public static class SupportDef
    {
        public static readonly string[] Types = { "Rotulado (2 chumbadores no eixo)", "Engastado (4 chumbadores)", "Engastado reforçado (6 ou 8 + nervuras)" };

        static string[] Thick() => Catalog.PlateThicknesses.Select(t => t.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"))).ToArray();

        public static List<FieldDef> Fields(string group, Func<ConnParams, bool> vis)
        {
            Func<ConnParams, bool> v = p => vis == null || vis(p);
            return new List<FieldDef>
            {
                FieldDef.Pick(group, "apTipo", "Tipo de apoio na fundação", () => Types,
                    "Rotulado: 2 chumbadores no eixo, um de cada lado da alma (não transmite momento). Engastado: chumbadores fora do perfil; reforçado com nervuras.").When(v),
                FieldDef.Num(group, "apB", "Placa: largura B (0 = automático)", "mm", "Na direção das mesas do pilar.").When(v),
                FieldDef.Num(group, "apL", "Placa: comprimento L (0 = automático)", "mm", "Na direção da alma (altura do perfil).").When(v),
                FieldDef.Pick(group, "apT", "Placa: espessura", Thick, "Chapas comerciais. Usual: 16 a 25 mm.").When(v),
                FieldDef.Pick(group, "chumb", "Chumbadores: diâmetro", () => Catalog.Anchors.Select(a => a.Name).ToArray(), "Tabela catalogo\\fixacao\\chumbadores.csv.").When(v),
                FieldDef.Pick(group, "nchumb", "Chumbadores: quantidade", () => new[] { "2", "4", "6", "8", "Personalizado (nx × ny)" }, "2 = rotulado. 4: cantos. 6: + 2 no meio do lado L. 8: + 2 no meio do lado B. Personalizado: quantos em cada direção, no contorno da placa.").When(v),
                FieldDef.Num(group, "apNx", "Chumbadores na largura B (nx)", "", "Mínimo 2.").When(p => v(p) && p["nchumb"].StartsWith("Pers")),
                FieldDef.Num(group, "apNy", "Chumbadores no comprimento L (ny)", "", "Mínimo 2. Total = 2·nx + 2·ny − 4.").When(p => v(p) && p["nchumb"].StartsWith("Pers")),
                FieldDef.Pick(group, "apChTipo", "Chumbadores: ponta (dobra)", () => ConnectionDefs.AnchorShapes, "Dobra de 90° (L) ou gancho de 180° (J).").When(v),
                FieldDef.Num(group, "apEx", "Borda dos furos (0 = automático)", "mm", "Centro do furo até a borda da placa (NBR 8800 tab. 14).").When(v),
                FieldDef.Pick(group, "apNervTipo", "Enrijecedores (nervuras)", () => ConnectionDefs.BaseRibs, "Lateral: plano da alma. Cruz: + entre as mesas. Mesas: em continuação das mesas. Quadro: mesas + alma.").When(v),
                FieldDef.Num(group, "apHn", "Altura das nervuras", "mm", "").When(p => v(p) && !p["apNervTipo"].StartsWith("Nenh")),
                FieldDef.Pick(group, "apTn", "Espessura das nervuras", Thick, "").When(p => v(p) && !p["apNervTipo"].StartsWith("Nenh")),
                FieldDef.Pick(group, "apCis", "Barra de cisalhamento", () => ConnectionDefs.ShearKeys, "").When(v),
                FieldDef.Num(group, "apAngL", "Ângulo da dobra do chumbador L", "°", "90° = esquadro.").When(p => v(p) && ConnectionDefs.AnchorKind(p["apChTipo"]) == "L"),
                FieldDef.Num(group, "apGraute", "Graute", "mm", "Usual: 25 a 50 mm.").When(v),
                FieldDef.Check(group, "apBloco", "Desenhar o bloco de concreto sob a placa", "Para compatibilizar com a fundação e conferir o embutimento.").When(v),
            };
        }

        public static void Defaults(ConnParams p)
        {
            p["apTipo"] = Types[1]; p.Set("apB", 0); p.Set("apL", 0); p.Set("apT", 19);
            if (string.IsNullOrEmpty(p["chumb"])) p["chumb"] = Settings.LastAnchor;
            if (string.IsNullOrEmpty(p["nchumb"])) p["nchumb"] = "4";
            p["apChTipo"] = ConnectionDefs.AnchorShapes[0]; p.Set("apEx", 0); p["apNerv"] = "0"; p["apNervTipo"] = ConnectionDefs.BaseRibs[0];
            p["apCis"] = ConnectionDefs.ShearKeys[0]; p.Set("apAngL", 90); p.Set("apHn", 150); p.Set("apTn", 9.5);
            p.Set("apGraute", 30); p.Set("apBloco", false); p.Set("apNx", 2); p.Set("apNy", 3);
        }

        /// <summary>Monta os parâmetros da placa de base (mesmos da janela HN_LIGACAO → Placa de base).</summary>
        public static ConnParams ToBasePlate(ConnParams p, Profile col)
        {
            string keep = Settings.LastAnchor;
            if (!string.IsNullOrEmpty(p["chumb"])) Settings.LastAnchor = p["chumb"];
            var bp = ConnectionDefs.DefaultsBasePlate(col);
            Settings.LastAnchor = keep;
            var a = Catalog.FindAnchor(p["chumb"]);
            int n = p.Int("nchumb", 4);
            if (p["apTipo"].StartsWith("Rotulado")) n = 2;
            else if (p["apTipo"].StartsWith("Engastado refor") && n < 6) n = 6;
            bp["n"] = n.ToString();
            if (p["nchumb"].StartsWith("Pers") && !p["apTipo"].StartsWith("Rotulado"))
            { bp["arranjo"] = ConnectionDefs.AnchorArrangements[1]; bp.Set("nx", Math.Max(2, p.Int("apNx", 2))); bp.Set("ny", Math.Max(2, p.Int("apNy", 3))); }
            if (p.Num("apEx") > 0) { bp.Set("ex", p.Num("apEx")); bp.Set("ey", p.Num("apEx")); }
            if (n == 2 && col != null)
            {
                // rotulado: placa justa ao perfil, chumbadores dos dois lados da alma, no eixo de menor inércia
                double ex = bp.Num("ex");
                double B = Math.Max(col.Bf + 40, 2 * ex + (a?.D ?? 19) * 3 + (col.Tw > 0 ? col.Tw : 6));
                bp.Set("B", Math.Ceiling(B / 10) * 10); bp.Set("L", Math.Ceiling((col.D + 40) / 10) * 10);
            }
            if (p.Num("apB") > 0) bp.Set("B", p.Num("apB"));
            if (p.Num("apL") > 0) bp.Set("L", p.Num("apL"));
            if (p.Num("apT") > 0) bp.Set("t", Catalog.CommercialThickness(p.Num("apT")));
            if (!string.IsNullOrEmpty(p["apChTipo"])) bp["tipo"] = p["apChTipo"];
            string nerv = p["apNerv"];
            if (p["apTipo"].StartsWith("Engastado refor") && (nerv == "" || nerv == "0")) nerv = "2";
            bp["nerv"] = string.IsNullOrEmpty(nerv) ? "0" : nerv;
            string nt = p["apNervTipo"];
            if (!string.IsNullOrEmpty(nt)) bp["nervTipo"] = nt.StartsWith("Nenh") && p["apTipo"].StartsWith("Engastado refor") ? ConnectionDefs.BaseRibs[1] : nt;
            if (!string.IsNullOrEmpty(p["apCis"])) bp["cis"] = p["apCis"];
            if (p.Num("apAngL") > 0) bp.Set("angL", p.Num("apAngL"));
            if (p.Num("apHn") > 0) bp.Set("hn", p.Num("apHn"));
            if (p.Num("apTn") > 0) bp.Set("tn", Catalog.CommercialThickness(p.Num("apTn")));
            if (p.Values.ContainsKey("apGraute")) bp.Set("graute", p.Num("apGraute"));
            bp.Set("bloco", p.Bool("apBloco"));
            bp.Set("bB", Math.Ceiling((bp.Num("B") + 300) / 10) * 10); bp.Set("bL", Math.Ceiling((bp.Num("L") + 300) / 10) * 10);
            return bp;
        }

        /// <summary>Verificações da placa (bordas, espaçamentos, embutimento) já no formulário do assistente.</summary>
        public static List<CheckItem> Check(ConnParams p, Profile col, string prefix)
        {
            var r = new List<CheckItem>();
            if (col == null) return r;
            foreach (var c in ConnectionDefs.Get(ConnectionDefs.BasePlate).Check(ToBasePlate(p, col)))
                if (c.Level != CheckLevel.Ok) r.Add(new CheckItem(c.Level, prefix + c.Text, c.Ref));
            return r;
        }
    }
}
