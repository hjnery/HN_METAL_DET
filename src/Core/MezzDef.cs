using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Campos, valores iniciais e verificações do assistente de mezanino.</summary>
    public static class MezzDef
    {
        public static readonly string[] Floors =
        {
            "Steel deck (laje mista, 140 mm)", "Painel wall / painel cimentício (40 mm)", "Chapa xadrez (6,3 mm)", "Laje treliçada / pré-moldada (não desenhar)", "Não desenhar"
        };
        public static readonly string[] Faces = { "Frente (Y = 0)", "Fundo (Y = largura)", "Esquerda (X = 0)", "Direita (X = comprimento)" };
        public static readonly string[] MainDirs = { "Vigas principais ao longo de X (comprimento)", "Vigas principais ao longo de Y (largura)" };
        public static readonly string[] ColTops = { "Viga principal passando sobre o pilar (chapa de topo)", "Pilar até o topo, viga chegando na face (chapa de extremidade)" };

        public static List<FieldDef> Fields()
        {
            Func<ConnParams, bool> cv = p => p.Bool("cv");
            var fl = new List<FieldDef>
            {
                FieldDef.Num("Geometria", "comp", "Comprimento (X)", "mm", "Entre eixos dos pilares de canto."),
                FieldDef.Num("Geometria", "larg", "Largura (Y)", "mm", "Entre eixos dos pilares de canto."),
                FieldDef.Num("Geometria", "altura", "Nível do topo das vigas (piso bruto)", "mm", "A partir da base dos pilares. O piso fica em cima."),
                FieldDef.Num("Geometria", "vaoX", "Distância máxima entre pilares em X", "mm", "O comprimento é dividido em vãos iguais, não maiores que isso."),
                FieldDef.Num("Geometria", "vaoY", "Distância máxima entre pilares em Y", "mm", ""),
                FieldDef.Check("Geometria", "eixos", "Criar eixos e nível do mezanino", "Substitui a malha de eixos atual do desenho. Desmarque para lançar dentro de um galpão que já tem eixos."),
                FieldDef.Check("Geometria", "agrupar", "Agrupar peças iguais", ""),

                FieldDef.Prof("Estrutura", "pilar", "Perfil dos pilares", "Alma na direção das vigas principais."),
                FieldDef.Pick("Estrutura", "dir", "Direção das vigas principais", () => MainDirs, "As principais ficam nas linhas de pilares; as secundárias apoiam nelas e recebem o piso."),
                FieldDef.Pick("Estrutura", "topo", "Encontro viga principal × pilar", () => ColTops, "Passando sobre o pilar: mais simples e viga contínua. Na face: quando o pilar segue para cima (guarda-corpo, 2º nível)."),
                FieldDef.Prof("Estrutura", "vigaP", "Vigas principais", ""),
                FieldDef.Prof("Estrutura", "vigaS", "Vigas secundárias", "Topo no mesmo nível das principais (com recorte da mesa)."),
                FieldDef.Num("Estrutura", "sSec", "Espaçamento máximo das vigas secundárias", "mm", "Conforme o piso: steel deck sem escoramento ~2000 a 2800; painel wall 40 mm ~1200; chapa xadrez ~600 a 1000."),
                FieldDef.Num("Estrutura", "pecaMax", "Comprimento máximo de peça (transporte)", "mm", "Viga principal contínua é dividida em peças até esse comprimento, emendando sobre pilar."),

                FieldDef.Pick("Piso", "piso", "Piso", () => Floors, "Entra na lista de material em m² e kg (peso próprio aproximado, para referência)."),
                FieldDef.Num("Piso", "balanco", "Avanço do piso além do eixo das vigas de borda", "mm", "Usual: meia largura da mesa da viga de borda."),

                FieldDef.Check("Travamento", "cv", "Contraventamento vertical em X", "Barras redondas com esticador entre pilares. Sem ele, a estabilidade depende de pórticos rígidos ou do travamento na estrutura existente."),
                FieldDef.Pick("Travamento", "cvOnde", "Onde contraventar", () => new[] { "Um vão em cada face", "Só nas faces ao longo de X", "Só nas faces ao longo de Y" }, "Sempre em vãos de borda.").When(cv),
                FieldDef.Prof("Travamento", "barraCv", "Barra dos contraventos", "").When(cv),
                FieldDef.Check("Travamento", "estic", "Esticadores nas barras", "").When(cv),

                FieldDef.Check("Ligações", "lBase", "Placas de base com chumbadores", "Dimensões e chumbadores na aba Apoios."),
                FieldDef.Check("Ligações", "lTopo", "Ligação viga principal × pilar", "Chapa de topo do pilar (viga por cima) ou chapa de extremidade (viga na face)."),
                FieldDef.Pick("Ligações", "varCap", "Chapa de topo do pilar: tipo", () => ConnectionDefs.CapVars, "").When(p => p.Bool("lTopo") && p["topo"].StartsWith("Viga principal passando")),
                FieldDef.Check("Ligações", "lSec", "Ligação viga secundária × principal", "Na alma da principal, com recorte da mesa."),
                FieldDef.Pick("Ligações", "varSec", "Viga × viga: tipo", () => ConnectionDefs.BeamBeamVars, "").When(p => p.Bool("lSec")),
            };
            // acessos (2.12): com tudo desmarcado o assistente gera exatamente o que gerava antes
            Func<ConnParams, bool> gc = p => p.Bool("acGc"), esc = p => p.Bool("acEscada");
            fl.AddRange(new[]
            {
                FieldDef.Check("Acessos", "acGc", "Guarda-corpo nas bordas", "Montantes, corrimão, travessa e rodapé com os valores iniciais do HN_GUARDACORPO (NR-12). Depois de gerar, ajuste com Editar ligação."),
                FieldDef.Check("Acessos", "acFrente", "Na frente (Y = 0)", "").When(gc),
                FieldDef.Check("Acessos", "acFundo", "No fundo (Y = largura)", "").When(gc),
                FieldDef.Check("Acessos", "acEsq", "À esquerda (X = 0)", "").When(gc),
                FieldDef.Check("Acessos", "acDir", "À direita (X = comprimento)", "").When(gc),
                FieldDef.Check("Acessos", "acEscada", "Escada", "Escada reta com os valores iniciais do HN_ESCADA, chegando de frente na face escolhida. O guarda-corpo fica aberto na chegada."),
                FieldDef.Pick("Acessos", "acFace", "Face onde a escada chega", () => Faces, "").When(esc),
                FieldDef.Num("Acessos", "acPos", "Posição do eixo da escada na face", "mm", "A partir do canto em X = 0 (frente e fundo) ou em Y = 0 (esquerda e direita).").When(esc),
            });
            fl.AddRange(SupportDef.Fields("Apoios", p => p.Bool("lBase")));
            return fl;
        }

        public static ConnParams Defaults()
        {
            var p = new ConnParams();
            p.Set("comp", 10000); p.Set("larg", 6000); p.Set("altura", 3000); p.Set("vaoX", 5000); p.Set("vaoY", 6000);
            p.Set("eixos", false); p.Set("agrupar", true);
            p["pilar"] = "W150x22,5"; p["dir"] = MainDirs[0]; p["topo"] = ColTops[0];
            p["vigaP"] = "W310x28,3"; p["vigaS"] = "W250x17,9"; p.Set("sSec", 1250); p.Set("pecaMax", 12000);
            p["piso"] = Floors[1]; p.Set("balanco", 50);
            p.Set("cv", false); p["cvOnde"] = "Um vão em cada face"; p["barraCv"] = "BR 5/8\""; p.Set("estic", true);
            p.Set("lBase", true); p.Set("lTopo", true); p["varCap"] = ConnectionDefs.CapVars[0]; p.Set("lSec", true); p["varSec"] = ConnectionDefs.BeamBeamVars[0];
            p.Set("acGc", false); p.Set("acFrente", true); p.Set("acFundo", true); p.Set("acEsq", true); p.Set("acDir", true);
            p.Set("acEscada", false); p["acFace"] = Faces[0]; p.Set("acPos", 5000);
            p["chumb"] = Settings.LastAnchor; p["nchumb"] = "4";
            SupportDef.Defaults(p);
            return p;
        }

        /// <summary>Espessura (mm) e peso (kg/m²) aproximados do piso, só para o desenho e a lista.</summary>
        public static void Floor(string name, out double t, out double kgm2, out bool steel)
        {
            name = name ?? ""; steel = false;
            if (name.StartsWith("Steel deck")) { t = 140; kgm2 = 250; }
            else if (name.StartsWith("Painel wall")) { t = 40; kgm2 = 32; }
            else if (name.StartsWith("Chapa xadrez")) { t = 6.3; kgm2 = 6.3 * 7.85 + 2; steel = true; }
            else { t = 0; kgm2 = 0; }
        }

        public static List<CheckItem> Check(ConnParams p)
        {
            var r = new List<CheckItem>();
            void need(string key, string label)
            {
                if (Catalog.Find(p[key]) == null) r.Add(new CheckItem(CheckLevel.Erro, $"{label}: perfil \"{p[key]}\" não está nas bibliotecas ativas."));
            }
            need("pilar", "Pilares"); need("vigaP", "Vigas principais"); need("vigaS", "Vigas secundárias");
            if (p.Bool("cv")) need("barraCv", "Contraventos");
            var L = new MezzLayout(p);
            if (p.Num("comp") < 1500 || p.Num("larg") < 1500) r.Add(new CheckItem(CheckLevel.Erro, "Comprimento e largura a partir de 1,5 m (valores em mm)."));
            if (p.Num("altura") < 2000) r.Add(new CheckItem(CheckLevel.Erro, "Nível do piso menor que 2 m: confira (mm)."));
            if (!L.Valid) return r;
            Profile vp = Catalog.Find(p["vigaP"]), vs = Catalog.Find(p["vigaS"]), col = Catalog.Find(p["pilar"]);
            double spanP = L.MainSpan, spanS = L.SecSpan;
            if (vp != null)
            {
                double k = spanP / vp.D;
                if (k > 24) r.Add(new CheckItem(CheckLevel.Atencao, $"Viga principal {vp.Name}: vão/altura = {k:0} (> 24). Para piso, o usual é L/20 a L/24 — verifique flecha e vibração."));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Viga principal: vão {spanP / 1000:0.00} m, L/d = {k:0}"));
            }
            if (vs != null)
            {
                double k = spanS / vs.D;
                if (k > 26) r.Add(new CheckItem(CheckLevel.Atencao, $"Viga secundária {vs.Name}: vão/altura = {k:0} (> 26). Verifique flecha e vibração do piso."));
                else r.Add(new CheckItem(CheckLevel.Ok, $"Viga secundária: vão {spanS / 1000:0.00} m a cada {L.SecStep:0} mm, L/d = {k:0}"));
                if (vp != null && vs.D > vp.D) r.Add(new CheckItem(CheckLevel.Atencao, "Viga secundária mais alta que a principal: a ligação na alma não cabe. Inverta os perfis ou a direção das principais."));
            }
            Floor(p["piso"], out double tf, out _, out _);
            string piso = p["piso"] ?? "";
            if (piso.StartsWith("Painel wall") && L.SecStep > 1250) r.Add(new CheckItem(CheckLevel.Atencao, $"Painel wall com apoios a {L.SecStep:0} mm: o usual é até 1.200–1.250 mm (confira o fabricante)."));
            if (piso.StartsWith("Chapa xadrez") && L.SecStep > 1000) r.Add(new CheckItem(CheckLevel.Atencao, $"Chapa xadrez com apoios a {L.SecStep:0} mm: prever nervuras ou reduzir o espaçamento."));
            if (piso.StartsWith("Steel deck") && L.SecStep > 3000) r.Add(new CheckItem(CheckLevel.Atencao, $"Steel deck com vão de {L.SecStep:0} mm: provavelmente exige escoramento na concretagem (confira a tabela do fabricante)."));
            double livre = p.Num("altura") - (vp?.D ?? 300);
            if (livre < 2300) r.Add(new CheckItem(CheckLevel.Atencao, $"Altura livre sob as vigas principais: {livre / 1000:0.00} m (menos de 2,30 m)."));
            else r.Add(new CheckItem(CheckLevel.Ok, $"Altura livre sob as vigas principais: {livre / 1000:0.00} m"));
            if (col != null)
            {
                var sp = SectionGeometry.Props(col);
                double lam = sp.rmin > 0 ? p.Num("altura") / sp.rmin : 0;
                if (lam > 200) r.Add(new CheckItem(CheckLevel.Erro, $"Pilar {col.Name}: esbeltez L/r = {lam:0} (> 200).", "NBR 8800 5.3.4"));
                else if (lam > 120) r.Add(new CheckItem(CheckLevel.Atencao, $"Pilar {col.Name}: esbeltez L/r = {lam:0} (K = 1). Sem contraventamento o comprimento de flambagem é maior — verifique."));
            }
            if (!p.Bool("cv")) r.Add(new CheckItem(CheckLevel.Atencao, "Sem contraventamento vertical: garanta a estabilidade por pórticos rígidos (ligações de momento) ou travando o mezanino na estrutura existente."));
            if (p.Bool("lBase") && col != null) r.AddRange(SupportDef.Check(p, col, "Placa de base: "));
            r.Add(new CheckItem(CheckLevel.Ok, $"{L.Xs.Count * L.Ys.Count} pilares · {L.MainLines} linhas de vigas principais · {L.SecCount} vigas secundárias · {L.Comp * L.Larg / 1e6:0.0} m² de piso"));
            return r;
        }
    }

    /// <summary>Geometria do mezanino (sem CAD): linhas de pilares e posição das vigas secundárias.</summary>
    public class MezzLayout
    {
        public bool Valid, MainAlongX;
        public double Comp, Larg, H;
        public List<double> Xs = new List<double>(), Ys = new List<double>();   // linhas de pilares
        public List<double> SecPos = new List<double>();                         // posição das secundárias ao longo das principais
        public double SecStep;

        public MezzLayout(ConnParams p)
        {
            Comp = p.Num("comp"); Larg = p.Num("larg"); H = p.Num("altura");
            MainAlongX = !(p["dir"] ?? "").Contains("ao longo de Y");
            Valid = Comp >= 1500 && Larg >= 1500 && H >= 1500;
            if (!Valid) return;
            int nx = Math.Max(1, (int)Math.Ceiling(Comp / Math.Max(1000, p.Num("vaoX", 5000)) - 1e-9));
            int ny = Math.Max(1, (int)Math.Ceiling(Larg / Math.Max(1000, p.Num("vaoY", 6000)) - 1e-9));
            for (int i = 0; i <= nx; i++) Xs.Add(Comp * i / nx);
            for (int j = 0; j <= ny; j++) Ys.Add(Larg * j / ny);
            // secundárias: divisão igual de cada vão da principal, sempre uma em cada linha de pilar
            var cols = MainAlongX ? Xs : Ys;
            double bay = cols[1] - cols[0];
            int m = Math.Max(1, (int)Math.Ceiling(bay / Math.Max(300, p.Num("sSec", 1250)) - 1e-9));
            SecStep = bay / m;
            for (int i = 0; i + 1 < cols.Count; i++)
                for (int k = 0; k < m; k++) SecPos.Add(cols[i] + SecStep * k);
            SecPos.Add(cols.Last());
        }

        /// <summary>Linhas de pilares que recebem viga principal (as transversais à direção principal).</summary>
        public List<double> MainAt => MainAlongX ? Ys : Xs;
        public int MainLines => MainAt.Count;
        public double MainSpan => MainAlongX ? Xs[1] - Xs[0] : Ys[1] - Ys[0];
        public double SecSpan => MainAlongX ? Ys[1] - Ys[0] : Xs[1] - Xs[0];
        public int SecCount => SecPos.Count * (MainAt.Count - 1);
    }
}
