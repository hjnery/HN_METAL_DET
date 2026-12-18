using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>2.20: telhas planas sobre terças selecionadas (HN_TELHAS). Só geometria: nenhum cálculo de telha.</summary>
    public static partial class ConnectionDefs
    {
        public const string FlatSheets = "TELHAS_TERCAS";

        static ConnDef Get220(string type) => type == FlatSheets ? FlatSheetsDef() : null;
        static string Title220(string type) => type == FlatSheets ? "Telhas sobre terças" : null;

        static ConnDef FlatSheetsDef()
        {
            var d = new ConnDef
            {
                Type = FlatSheets, Title = "Telhas sobre terças", Subtitle = "Panos de telha sobre as terças selecionadas",
                Tip = "Terças paralelas: um pano por água, do beiral à cumeeira. Terças em leque: um pano por vão, cortado em chanfro na divisa do apoio. A telha entra na lista em m². O programa só cria a geometria: vão entre terças e fixação ficam por sua conta."
            };
            d.Fields.Add(FieldDef.Pick("Telha", "telha", "Telha", () => Catalog.RoofSheets.Select(t => t.Name).ToArray(), "A mesma tabela dos assistentes (catalogo\\telhas.csv)."));
            d.Fields.Add(FieldDef.Num("Telha", "compMax", "Comprimento máximo da peça", "mm", "Acima disso o pano é dividido em peças iguais no sentido da água, com transpasse."));
            d.Fields.Add(FieldDef.Num("Telha", "transp", "Transpasse longitudinal", "mm", "Sobreposição entre duas peças seguidas, no sentido da água."));
            d.Fields.Add(FieldDef.Num("Beirais", "beiralBaixo", "Abaixo da primeira fileira", "mm", "Quanto a telha passa da fileira de terças mais baixa, medido no plano da telha."));
            d.Fields.Add(FieldDef.Num("Beirais", "beiralCima", "Acima da última fileira", "mm", "Quanto a telha passa da fileira de terças mais alta, medido no plano da telha."));
            d.Fields.Add(FieldDef.Num("Beirais", "lateral", "Além das pontas das terças", "mm", "Beiral lateral, medido ao longo da terça. Não vale na divisa entre dois vãos."));
            d.Fields.Add(FieldDef.Check("Beirais", "pararPontas", "Parar nas pontas das terças", "No lado sem vão vizinho, a borda da telha acompanha a linha das pontas da primeira e da última fileira, mais o beiral lateral. Desmarcado, a borda é reta, pela ponta mais saliente. Em leque a telha sempre acompanha as pontas."));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var t = Catalog.RoofSheets.FirstOrDefault(x => x.Name == p["telha"]);
                if (t == null) r.Add(new CheckItem(CheckLevel.Erro, "Escolha a telha."));
                double max = p.Num("compMax"), lap = p.Num("transp");
                if (max < 500) r.Add(new CheckItem(CheckLevel.Erro, "Comprimento máximo menor que 500 mm."));
                if (lap < 0 || (max > 0 && lap >= max / 2)) r.Add(new CheckItem(CheckLevel.Erro, "Transpasse negativo ou maior que metade do comprimento máximo."));
                if (p.Num("beiralBaixo") < 0 || p.Num("beiralCima") < 0 || p.Num("lateral") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Beiral negativo."));
                int panos = p.Int("_panos");
                if (panos > 0)
                    r.Add(new CheckItem(CheckLevel.Ok, p["_leque"] == "1"
                        ? $"Terças em leque: {panos} vão(s), um pano por vão ({p.Int("_fileiras")} fileiras de terças)"
                        : (panos == 1 ? "Uma água" : panos + " águas") + $", um pano por água ({p.Int("_fileiras")} fileiras de terças)"));
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsFlatSheets()
        {
            var p = new ConnParams();
            p["telha"] = Catalog.RoofSheets.FirstOrDefault()?.Name ?? "";
            p.Set("compMax", 12000); p.Set("transp", 200); p.Set("beiralBaixo", 100); p.Set("beiralCima", 0); p.Set("lateral", 0); p.Set("pararPontas", false);
            return p;
        }
    }
}
