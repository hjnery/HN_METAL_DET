using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>
    /// Macros da 2.13 (proposta aprovada em 17/12/2026): beiral e telhas calandradas. O contravento de tirante e de
    /// escora não tem janela (é perguntado na linha de comando do HN_CONTRAVENTO). O beiral não avisa balanço grande:
    /// foi a escolha do dono. As janelas só conferem medidas construtivas.
    /// </summary>
    public static partial class ConnectionDefs
    {
        public const string Eave = "BEIRAL";
        public const string CurvedSheets = "TELHAS_CURVAS";

        public static readonly string[] EaveTypes = { "Prolongar a viga", "Toco (peça separada)", "Prolongar + mão-francesa" };
        /// <summary>Limite de esbeltez de peça comprimida: o mesmo que a auditoria já usa.</summary>
        public const double StrutSlender = 200;

        static ConnDef Get213(string type) => type == Eave ? EaveDef() : type == CurvedSheets ? CurvedSheetsDef() : Get214(type);
        static string Title213(string type) => type == Eave ? "Beiral" : type == CurvedSheets ? "Telhas calandradas" : Title214(type);

        static string Mm(double v) => Math.Round(v).ToString("0", Br);

        // ================================================================ BEIRAL

        static ConnDef EaveDef()
        {
            bool Mf(ConnParams p) => (p["estrutura"] ?? "").EndsWith("mão-francesa");
            var d = new ConnDef
            {
                Type = Eave, Title = "Beiral", Subtitle = "Prolonga as vigas ou banzos da borda além do apoio, com terças e testeira",
                Tip = "O balanço é medido na horizontal, a partir da ponta atual de cada viga. A resistência do balanço fica por sua conta: o programa só cria as peças."
            };
            d.Fields.Add(FieldDef.Num("Beiral", "balanco", "Balanço (na horizontal)", "mm", "Quanto a cobertura passa da ponta atual da viga."));
            d.Fields.Add(FieldDef.Pick("Beiral", "estrutura", "Estrutura", () => EaveTypes, "Prolongar: a própria viga cresce. Toco: peça separada, do mesmo perfil, na ponta. Mão-francesa: prolonga e escora a 45° até o prumo da ponta antiga."));
            d.Fields.Add(FieldDef.Prof("Beiral", "mfPerfil", "Perfil da mão-francesa", "").When(Mf));
            d.Fields.Add(FieldDef.Num("Beiral", "mfDist", "Mão-francesa pega a viga a", "mm", "Distância horizontal da ponta antiga até o ponto onde a mão-francesa pega a viga.").When(Mf));
            d.Fields.Add(FieldDef.Num("Terças no balanço", "nTer", "Quantidade de terças", "", "0 = nenhuma. São repartidas por igual entre a ponta do beiral e a ponta antiga."));
            d.Fields.Add(FieldDef.Num("Terças no balanço", "terPonta", "Primeira terça a", "mm", "Distância da ponta do beiral até a primeira terça.").When(p => p.Int("nTer") > 0));
            d.Fields.Add(FieldDef.Prof("Terças no balanço", "terPerfil", "Perfil das terças", "").When(p => p.Int("nTer") > 0));
            d.Fields.Add(FieldDef.Check("Testeira", "testeira", "Fechamento de testeira nas pontas", "Uma peça entre as pontas de cada par de vigas vizinhas."));
            d.Fields.Add(FieldDef.Prof("Testeira", "testPerfil", "Perfil da testeira", "").When(p => p.Bool("testeira")));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                double bal = p.Num("balanco");
                if (bal < 50) r.Add(new CheckItem(CheckLevel.Erro, "Balanço menor que 50 mm."));
                int n = p.Int("nTer");
                if (n < 0 || n > 20) r.Add(new CheckItem(CheckLevel.Erro, "Quantidade de terças: de 0 a 20."));
                if (n > 0 && (p.Num("terPonta") < 0 || p.Num("terPonta") >= bal)) r.Add(new CheckItem(CheckLevel.Erro, "A primeira terça tem de ficar dentro do balanço."));
                if (n > 0 && Catalog.Find(p["terPerfil"]) == null) r.Add(new CheckItem(CheckLevel.Erro, "Perfil das terças não está no catálogo."));
                if (Mf(p))
                {
                    if (Catalog.Find(p["mfPerfil"]) == null) r.Add(new CheckItem(CheckLevel.Erro, "Perfil da mão-francesa não está no catálogo."));
                    if (p.Num("mfDist") < 100 || p.Num("mfDist") > bal) r.Add(new CheckItem(CheckLevel.Erro, "A mão-francesa tem de pegar a viga dentro do balanço (de 100 mm até o balanço)."));
                }
                if (p.Bool("testeira") && Catalog.Find(p["testPerfil"]) == null) r.Add(new CheckItem(CheckLevel.Erro, "Perfil da testeira não está no catálogo."));
                if (p.Int("_n") > 0)
                {
                    string incl = p.Num("_incl") > 0.05 ? $" · inclinação {p.Num("_incl").ToString("0.#", Br)} % · balanço na inclinação {Mm(bal * Math.Sqrt(1 + Math.Pow(p.Num("_incl") / 100, 2)))} mm" : "";
                    r.Add(new CheckItem(CheckLevel.Ok, $"{p.Int("_n")} viga(s) selecionada(s){incl}"));
                    if (p.Int("_n") < 2 && (n > 0 || p.Bool("testeira"))) r.Add(new CheckItem(CheckLevel.Atencao, "Com uma viga só não há terças nem testeira: selecione pelo menos duas."));
                }
                if (n > 0 && bal > 0 && p.Num("terPonta") < bal)
                    r.Add(new CheckItem(CheckLevel.Ok, n == 1 ? $"1 terça a {Mm(p.Num("terPonta"))} mm da ponta" : $"{n} terças: a primeira a {Mm(p.Num("terPonta"))} mm da ponta, depois a cada {Mm(EaveStep(p))} mm (na horizontal)"));
                return r;
            };
            return d;
        }

        /// <summary>Passo horizontal entre as terças do balanço: o trecho entre a primeira terça e a ponta antiga, repartido por igual.</summary>
        public static double EaveStep(ConnParams p)
        {
            int n = Math.Max(1, p.Int("nTer"));
            return Math.Round((p.Num("balanco") - p.Num("terPonta")) / n);
        }

        public static ConnParams DefaultsEave()
        {
            var p = new ConnParams();
            p.Set("balanco", 1000); p["estrutura"] = EaveTypes[0];
            var l = Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.L && x.D >= 50 && x.T >= 4.5) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.L);
            p["mfPerfil"] = l?.Name ?? ""; p.Set("mfDist", 750);
            p.Set("nTer", 1); p.Set("terPonta", 100);
            p["terPerfil"] = PurlinDef.Defaults()["perfil"];
            p.Set("testeira", false);
            var u = Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.UD && x.D >= 150) ?? Catalog.AllProfiles.FirstOrDefault(x => x.Shape == ShapeKind.U && x.D >= 150);
            p["testPerfil"] = u?.Name ?? p["terPerfil"];
            return p;
        }

        // ================================================================ TELHAS CALANDRADAS

        /// <summary>Divide o comprimento desenvolvido em peças iguais que respeitam o máximo, contando o transpasse.</summary>
        public static int CurvedPieces(double dev, double max, double lap, out double each)
        {
            each = dev;
            if (dev <= 0 || max <= 0 || dev <= max) return 1;
            if (lap < 0) lap = 0;
            if (lap >= max) return 1;
            int n = (int)Math.Ceiling((dev - lap) / (max - lap) - 1e-9);
            each = (dev + (n - 1) * lap) / n;
            return n;
        }

        static ConnDef CurvedSheetsDef()
        {
            var d = new ConnDef
            {
                Type = CurvedSheets, Title = "Telhas calandradas", Subtitle = "Telha curva sobre as terças de uma cobertura em arco",
                Tip = "O raio sai do arco que passa pelo topo das terças selecionadas. A telha entra na lista com o raio de calandragem e o comprimento de cada peça."
            };
            d.Fields.Add(FieldDef.Pick("Telha", "telha", "Telha", () => Catalog.RoofSheets.Select(t => t.Name).ToArray(), "A mesma tabela dos assistentes (catalogo\\telhas.csv)."));
            d.Fields.Add(FieldDef.Num("Telha", "compMax", "Comprimento máximo da peça", "mm", "Acima disso a telha é dividida em peças iguais, com transpasse."));
            d.Fields.Add(FieldDef.Num("Telha", "transp", "Transpasse longitudinal", "mm", "Sobreposição entre duas peças seguidas, no sentido do arco."));
            d.Fields.Add(FieldDef.Num("Avanços", "avanco", "Além da primeira e da última terça", "mm", "Quanto a telha passa das terças das pontas, medido no arco."));
            d.Fields.Add(FieldDef.Num("Avanços", "lateral", "Além das pontas das terças", "mm", "Avanço lateral, no sentido das terças."));
            d.Check = p =>
            {
                var r = new List<CheckItem>();
                var t = Catalog.RoofSheets.FirstOrDefault(x => x.Name == p["telha"]);
                if (t == null) r.Add(new CheckItem(CheckLevel.Erro, "Escolha a telha."));
                double max = p.Num("compMax"), lap = p.Num("transp");
                if (max < 500) r.Add(new CheckItem(CheckLevel.Erro, "Comprimento máximo menor que 500 mm."));
                if (lap < 0 || (max > 0 && lap >= max / 2)) r.Add(new CheckItem(CheckLevel.Erro, "Transpasse negativo ou maior que metade do comprimento máximo."));
                if (p.Num("avanco") < 0 || p.Num("lateral") < 0) r.Add(new CheckItem(CheckLevel.Erro, "Avanço negativo."));
                double R = p.Num("_R");
                if (R > 0)
                {
                    r.Add(new CheckItem(CheckLevel.Ok, $"Raio do arco das terças: {(R / 1000).ToString("0.00", Br)} m ({p.Int("_n")} terças)"));
                    if (p.Num("_desvio") > 5) r.Add(new CheckItem(CheckLevel.Atencao, $"As terças não estão num arco só: desvio de até {Mm(p.Num("_desvio"))} mm do arco médio. A telha segue o arco médio."));
                    double dev = p.Num("_arco") + 2 * Math.Max(0, p.Num("avanco"));
                    if (max >= 500 && lap >= 0 && lap < max / 2)
                    {
                        int n = CurvedPieces(dev, max, lap, out double each);
                        r.Add(new CheckItem(CheckLevel.Ok, n == 1 ? $"Uma peça de {Mm(each)} mm no arco" : $"{n} peças de {Mm(each)} mm no arco, com {Mm(lap)} mm de transpasse"));
                    }
                    if (t != null && t.MinRadius > 0 && R < t.MinRadius)
                        r.Add(new CheckItem(CheckLevel.Atencao, $"Raio de {(R / 1000).ToString("0.00", Br)} m menor que o mínimo de calandragem informado para a telha ({(t.MinRadius / 1000).ToString("0.00", Br)} m)."));
                    else if (t != null && t.MinRadius <= 0)
                        r.Add(new CheckItem(CheckLevel.Ok, "Raio mínimo de calandragem não informado na tabela de telhas (coluna raio_min): confira com o fabricante."));
                }
                return r;
            };
            return d;
        }

        public static ConnParams DefaultsCurvedSheets()
        {
            var p = new ConnParams();
            p["telha"] = Catalog.RoofSheets.FirstOrDefault()?.Name ?? "";
            p.Set("compMax", 12000); p.Set("transp", 200); p.Set("avanco", 100); p.Set("lateral", 0);
            return p;
        }
    }
}
