using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Janela da macro de terças (HN_TERCAS): campos, valores iniciais e conferência.</summary>
    public static class PurlinDef
    {
        public static readonly string[] Origens = { "Ponta de baixo (beiral)", "Ponta de cima (cumeeira)" };
        public static readonly string[] Aberturas = { "Para a cumeeira", "Para o beiral" };
        public static readonly string[] Almas = { "Perpendicular ao telhado", "No prumo" };

        public static List<FieldDef> Fields() => new List<FieldDef>
        {
            FieldDef.Prof("Terça", "perfil", "Perfil da terça", "Ue, U ou Z do catálogo."),
            FieldDef.Pick("Terça", "material", "Material", () => Catalog.Materials.Select(m => m.Name).ToArray(), ""),
            new FieldDef { Group = "Posição na água", Key = "esp", Label = "Espaços ao longo da água (mm)", Kind = FieldKind.Text,
                Help = "A partir da ponta escolhida abaixo. Ex.: 300; 6*1500; 800 · 280; 2*; 100 (2* = duas partes iguais do que sobra; o último número é a distância até a outra ponta) · 0 no início ou no fim = terça na ponta · negativo no início = terça antes da ponta." },
            FieldDef.Pick("Posição na água", "origem", "Contar a partir da", () => Origens, "De apoio a apoio, a mesma distância da ponta de cada apoio. Em apoios em leque, a ponta de baixo é a de fora; a de cima, a de dentro."),
            FieldDef.Pick("Posição na água", "abertura", "Abertura do perfil", () => Aberturas, "Para onde ficam as abas do Ue ou U."),
            FieldDef.Pick("Posição na água", "alma", "Alma", () => Almas, "Perpendicular: a terça deita na mesa do apoio. No prumo: alma vertical."),
            FieldDef.Num("Comprimento", "balEsq", "Balanço no primeiro apoio", "mm", "Quanto a terça passa do eixo do primeiro apoio selecionado."),
            FieldDef.Num("Comprimento", "balDir", "Balanço no último apoio", "mm", "Quanto passa do eixo do último apoio."),
            FieldDef.Num("Comprimento", "folga", "Folga entre terças sobre o apoio", "mm", "Uma terça por vão; as pontas ficam separadas por esta folga sobre cada apoio do meio. Usual 5 mm."),
            FieldDef.Check("Comprimento", "soCabe", "Só onde os dois apoios alcançam", "Não lança a terça no vão em que um dos apoios é mais curto que a posição dela."),
            FieldDef.Check("Ligação", "suportes", "Criar suporte de terça em cada apoio", "Usa o suporte padrão (HN_SUPORTETERCA) com os valores propostos; edite depois se precisar."),
        };

        public static ConnParams Defaults()
        {
            var p = new ConnParams();
            var ue = Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.UE && x.D >= 150 && x.T >= 2.6) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.UE);
            p["perfil"] = ue?.Name ?? "";
            p["material"] = (Catalog.Materials.FirstOrDefault(m => m.Name.Contains("A36")) ?? Catalog.Materials.FirstOrDefault())?.Name ?? "";
            p["esp"] = "150; 1*; 150";
            p["origem"] = Origens[0]; p["abertura"] = Aberturas[0]; p["alma"] = Almas[0];
            p.Set("balEsq", 0); p.Set("balDir", 0); p.Set("folga", 5);
            p.Set("soCabe", true); p.Set("suportes", false);
            return p;
        }

        /// <summary>Valores iniciais com a água medida: propõe partes iguais de até 1500 mm entre duas terças a 150 mm das pontas.</summary>
        public static ConnParams Defaults(double water, string vaos, double incl)
        {
            var p = Defaults();
            p.Set("_agua", water); p["_vaos"] = vaos ?? ""; p.Set("_incl", incl);
            if (water > 600) p["esp"] = $"150; {Math.Max(1, (int)Math.Ceiling((water - 300) / 1500.0))}*; 150";
            else if (water > 0) p["esp"] = "0; 1*; 0";
            return p;
        }

        public static List<double> Spans(ConnParams p) =>
            (p["_vaos"] ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0).Where(v => v > 0).ToList();

        public static List<CheckItem> Check(ConnParams p)
        {
            var r = new List<CheckItem>();
            var prof = Catalog.Find(p["perfil"]);
            if (prof == null) r.Add(new CheckItem(CheckLevel.Erro, "Escolha o perfil da terça.") { Block = true });
            double water = p.Num("_agua");
            var sp = PurlinSpacing.Parse(p["esp"], water);
            if (!sp.Ok) { r.Add(new CheckItem(CheckLevel.Erro, sp.Error ?? "Nenhuma terça.") { Block = true }); return r; }
            r.Add(new CheckItem(CheckLevel.Ok, sp.Summary()));
            var vaos = Spans(p);
            if (vaos.Count > 0)
            {
                var pt = CultureInfo.GetCultureInfo("pt-BR");
                r.Add(new CheckItem(CheckLevel.Ok, $"{vaos.Count + 1} apoios · {vaos.Count} vão(s): {string.Join(" + ", vaos.Select(v => v.ToString("0.#", pt)))} mm · inclinação {p.Num("_incl").ToString("0.#", pt)} % · {sp.Pos.Count * vaos.Count} terça(s)"));
                if (prof != null && vaos.Max() > 0 && prof.D > 0 && vaos.Max() / prof.D > 60)
                    r.Add(new CheckItem(CheckLevel.Atencao, $"Vão de {vaos.Max().ToString("0", pt)} mm para terça de {prof.D.ToString("0", pt)} mm de altura (vão/altura acima de 60): confira no cálculo."));
            }
            var lq = (p["_leque"] ?? "").Split(';');
            if (lq.Length == 2 && double.TryParse(lq[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double v0) && double.TryParse(lq[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v1))
            {
                var pt = CultureInfo.GetCultureInfo("pt-BR");
                r.Add(new CheckItem(CheckLevel.Ok, $"Apoios em leque ou em sequência: o vão das terças vai de {v0.ToString("0", pt)} a {v1.ToString("0", pt)} mm conforme a posição. Na emenda, cada terça é cortada paralela ao apoio, com a folga dividida ao meio; duas terças em ângulo recebem o suporte dobrado."));
            }
            if (sp.Pos.Any(v => v < -0.5 || v > water + 0.5)) r.Add(new CheckItem(CheckLevel.Atencao, "Há terça fora dos apoios (antes do beiral ou além da ponta de cima)."));
            if (p.Num("folga") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Folga negativa."));
            return r;
        }
    }
}
