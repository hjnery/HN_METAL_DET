using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum Severity { Info, Atencao, Erro }

    /// <summary>Aviso mostrado na paleta: o que está errado + o que fazer.</summary>
    public class Warning
    {
        public Severity Severity;
        public string Title;
        public string Action;        // o que o usuário deve fazer
        public string Command;       // comando que resolve (opcional)
        public List<string> Handles = new List<string>(); // peças envolvidas (para selecionar)
    }

    /// <summary>Retrato do desenho usado pelas verificações (montado pela camada do CAD).</summary>
    public class ModelSnapshot
    {
        public bool UnitsAreMm = true;
        public string UnitsName = "";
        public ProjectData Project = new ProjectData();
        public List<MemberSnap> Members = new List<MemberSnap>();
        public List<PartSnap> Parts = new List<PartSnap>();
    }

    public class PartSnap
    {
        public string Handle;
        public PartData Data;
        public double X, Y, Z;    // origem da peça no modelo
        public double[] M;        // sistema local → mundo (4×4, por linhas), para as vistas 2D
        public double[] LocalMin, LocalMax;   // caixa do sólido no sistema local (quando não há forma gravada)
    }

    public class MemberSnap
    {
        public string Handle;
        public MemberData Data;
        public double X1, Y1, Z1, X2, Y2, Z2;
        public bool Distorted;   // escalada ou espelhada à mão
    }

    /// <summary>Estado de cada etapa do roteiro.</summary>
    public class StepState
    {
        public string Title, Status;
        public bool Done;
        public string Command;
        public string Tip;
    }

    public static class Advice
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        public static List<StepState> Steps(ModelSnapshot s)
        {
            var p = s.Project;
            int nPil = s.Members.Count(m => m.Data.Kind == MemberKind.Pilar);
            int nVig = s.Members.Count(m => m.Data.Kind == MemberKind.Viga);
            int nBar = s.Members.Count(m => m.Data.Kind == MemberKind.Barra);
            double kg = s.Members.Sum(m => m.Data.WeightKg) + s.Parts.Where(x => x.Data.Kind != PartKind.Telha).Sum(x => x.Data.WeightKg);

            return new List<StepState>
            {
                new StepState {
                    Title = "Dados da obra", Command = "HN_OBRA",
                    Done = p.Info.IsFilled,
                    Status = p.Info.IsFilled ? p.Info.Obra : "Obra, cliente e responsável",
                    Tip = "Os dados da obra vão para o carimbo das pranchas e para as listas. Preencha uma vez por projeto." },
                new StepState {
                    Title = "Eixos", Command = "HN_EIXOS",
                    Done = !p.Grid.IsEmpty,
                    Status = p.Grid.IsEmpty ? "Malha de eixos em planta"
                        : $"{p.Grid.AxesX.Count} numerados × {p.Grid.AxesY.Count} com letras",
                    Tip = "Digite os vãos em mm, ex.: 5000 3x6000. Os eixos viram referência para clicar pilares e vigas (use o OSNAP Interseção)." },
                new StepState {
                    Title = "Níveis", Command = "HN_NIVEIS",
                    Done = p.Levels.Count >= 2,
                    Status = p.Levels.Count == 0 ? "Base, mezanino, cobertura..."
                        : string.Join(" · ", p.LevelsSorted.Select(l => l.Name)),
                    Tip = "Com eixos e níveis definidos, o HN METAL DET desenha uma malha 3D de referência: nas elevações você clica direto nos cruzamentos." },
                new StepState {
                    Title = "Pilares", Command = "HN_PILAR",
                    Done = nPil > 0,
                    Status = nPil == 0 ? "Clique nos cruzamentos dos eixos" : $"{nPil} pilar(es)",
                    Tip = "Na planta, clique nos cruzamentos. A opção Interseções lança um pilar em cada cruzamento dentro de uma janela." },
                new StepState {
                    Title = "Vigas e barras", Command = "HN_VIGA",
                    Done = nVig + nBar > 0,
                    Status = nVig + nBar == 0 ? "Lance em planta ou em elevação" : $"{nVig} viga(s), {nBar} barra(s)",
                    Tip = "Vigas entram com o topo na linha clicada (alinhamento Topo). Em elevação, clique nos cruzamentos de nível × eixo." },
                new StepState {
                    Title = "Ligações e detalhes", Command = "HN_PLACABASE",
                    Done = s.Parts.Any(x => x.Data.Kind != PartKind.Telha),
                    Status = s.Parts.Count == 0 ? "Placas de base, chapas, suportes de terça..."
                        : $"{s.Parts.Select(x => x.Data.ConnId).Distinct().Count()} ligação(ões) · {s.Parts.Count} peças",
                    Tip = "Cada ligação abre com desenho e confere a NBR 8800 enquanto você digita. O assistente de galpão já cria as ligações padrão." },
                new StepState {
                    Title = "Conferir e listar", Command = "HN_LISTA",
                    Done = false,
                    Status = s.Members.Count == 0 ? "Lista de material e avisos"
                        : string.Format(Br, "{0} peças · {1:N0} kg", s.Members.Count, kg),
                    Tip = "A lista agrupa por perfil e material, com comprimento total e peso. Exporta para Excel." }
            };
        }

        public static List<Warning> Check(ModelSnapshot s)
        {
            var w = new List<Warning>();
            var p = s.Project;

            if (!s.UnitsAreMm)
                w.Add(new Warning
                {
                    Severity = Severity.Erro,
                    Title = $"Unidades do desenho em {s.UnitsName}, não em milímetros",
                    Action = "O HN METAL DET trabalha em mm. Digite UNITS e escolha Milímetros antes de modelar.",
                    Command = "UNITS"
                });

            if (Catalog.Families.Count == 0)
                w.Add(new Warning
                {
                    Severity = Severity.Erro,
                    Title = "Catálogo de perfis vazio",
                    Action = "Confira a pasta C:\\HN_METAL\\catalogo\\perfis (arquivos .csv)."
                });

            if (!p.Info.IsFilled)
                w.Add(new Warning { Severity = Severity.Info, Title = "Dados da obra não preenchidos", Action = "Preencha obra e cliente (vão para carimbos e listas).", Command = "HN_OBRA" });

            if (p.Grid.IsEmpty)
                w.Add(new Warning { Severity = Severity.Info, Title = "Sem malha de eixos", Action = "Comece pelos eixos: eles guiam o lançamento das peças.", Command = "HN_EIXOS" });

            if (p.Levels.Count < 2)
                w.Add(new Warning { Severity = Severity.Info, Title = "Menos de 2 níveis definidos", Action = "Defina ao menos Base e Cobertura para lançar pilares entre níveis.", Command = "HN_NIVEIS" });

            var unknown = s.Members.Where(m => Catalog.Find(m.Data.Profile) == null).ToList();
            if (unknown.Count > 0)
                w.Add(new Warning
                {
                    Severity = Severity.Erro,
                    Title = $"{unknown.Count} peça(s) com perfil fora do catálogo",
                    Action = "Selecione-as e escolha um perfil válido em Propriedades. Elas não entram no peso.",
                    Command = "HN_PROPRIEDADES",
                    Handles = unknown.Select(m => m.Handle).ToList()
                });

            var distorted = s.Members.Where(m => m.Distorted).ToList();
            if (distorted.Count > 0)
                w.Add(new Warning
                {
                    Severity = Severity.Atencao,
                    Title = $"{distorted.Count} peça(s) escaladas ou deformadas à mão",
                    Action = "Peças do HN METAL DET não devem ser escaladas (SCALE). Use Atualizar peças para refazê-las com a seção certa.",
                    Command = "HN_ATUALIZAR",
                    Handles = distorted.Select(m => m.Handle).ToList()
                });

            var shortOnes = s.Members.Where(m => m.Data.Length < 50).ToList();
            if (shortOnes.Count > 0)
                w.Add(new Warning
                {
                    Severity = Severity.Atencao,
                    Title = $"{shortOnes.Count} peça(s) com menos de 5 cm",
                    Action = "Provavelmente cliques repetidos no mesmo ponto. Confira e apague.",
                    Handles = shortOnes.Select(m => m.Handle).ToList()
                });

            var dups = FindDuplicates(s.Members);
            if (dups.Count > 0)
                w.Add(new Warning
                {
                    Severity = Severity.Atencao,
                    Title = $"{dups.Count} peça(s) duplicadas no mesmo lugar",
                    Action = "Mesmo perfil e mesmas pontas: costuma ser cópia acidental. Elas dobram o peso na lista.",
                    Handles = dups
                });

            // esbeltez (NBR 8800 5.2.8 / 5.3.4)
            var slender = s.Members.Select(m => new { m, c = Nbr8800.Slenderness(m.Data, Catalog.Find(m.Data.Profile)) }).Where(x => x.c != null).ToList();
            var sErr = slender.Where(x => x.c.Level == CheckLevel.Erro).ToList();
            var sWarn = slender.Where(x => x.c.Level == CheckLevel.Atencao).ToList();
            if (sErr.Count > 0)
                w.Add(new Warning { Severity = Severity.Erro, Title = $"{sErr.Count} barra(s) com L/r > 300", Action = "Esbeltez acima do limite da NBR 8800 (5.2.8). Troque o perfil ou divida a barra.", Command = "HN_PROPRIEDADES", Handles = sErr.Select(x => x.m.Handle).ToList() });
            if (sWarn.Count > 0)
                w.Add(new Warning { Severity = Severity.Atencao, Title = $"{sWarn.Count} peça(s) com L/r > 200", Action = "Só podem trabalhar à tração ou precisam de travamentos (NBR 8800 5.3.4). Verificação com K = 1 e comprimento total.", Handles = sWarn.Select(x => x.m.Handle).ToList() });

            // ligações com erro nas verificações
            var bad = s.Parts.Where(x => x.Data.Checks.Length > 0 && !x.Data.Checks.StartsWith("0 erro")).ToList();
            if (bad.Count > 0)
                w.Add(new Warning { Severity = Severity.Erro, Title = $"{bad.Count} ligação(ões) com erro na NBR 8800", Action = "Bordas, espaçamentos ou folgas fora do limite. Veja o detalhe com HN_VERIFICAR e corrija com Editar ligação.", Command = "HN_VERIFICAR", Handles = bad.Select(x => x.Handle).ToList() });

            // pilares sem placa de base (quando o modelo já tem ligações)
            if (s.Parts.Count > 0)
            {
                var withBase = new HashSet<string>(s.Parts.Where(x => x.Data.ConnType == ConnectionDefs.BasePlate && x.Data.Hosts.Length > 0).Select(x => x.Data.Hosts.Split(',')[0]));
                var cols = s.Members.Where(m => m.Data.Kind == MemberKind.Pilar && !withBase.Contains(m.Handle)).ToList();
                if (cols.Count > 0)
                    w.Add(new Warning { Severity = Severity.Info, Title = $"{cols.Count} pilar(es) sem placa de base", Action = "Selecione e use Placa de base.", Command = "HN_PLACABASE", Handles = cols.Select(c => c.Handle).ToList() });
            }

            return w.OrderByDescending(x => x.Severity).ToList();
        }

        static List<string> FindDuplicates(List<MemberSnap> ms)
        {
            var seen = new Dictionary<string, string>();
            var dups = new List<string>();
            foreach (var m in ms)
            {
                string a = Key(m.X1, m.Y1, m.Z1), b = Key(m.X2, m.Y2, m.Z2);
                string key = m.Data.Profile + "|" + (string.CompareOrdinal(a, b) < 0 ? a + b : b + a);
                if (seen.ContainsKey(key)) dups.Add(m.Handle); else seen[key] = m.Handle;
            }
            return dups;
        }

        static string Key(double x, double y, double z) =>
            $"{Math.Round(x):0},{Math.Round(y):0},{Math.Round(z):0};";

        /// <summary>Dicas gerais de modelagem, mostradas em rodízio na paleta.</summary>
        public static readonly string[] GeneralTips =
        {
            "Trabalhe sempre numa vista de trabalho (Planta ou Elevação): os cliques caem no plano certo, na cota certa.",
            "Ligue o OSNAP Interseção e Extremidade (F3) para clicar nos cruzamentos da malha de referência.",
            "Escolha o perfil na paleta antes de lançar. Durante o comando, a opção Perfil troca sem sair.",
            "MOVER, COPIAR e GIRAR funcionam normalmente nas peças. Evite ESCALAR e EXPLODIR.",
            "Para trocar o perfil de várias peças de uma vez: selecione todas e use Propriedades.",
            "Vigas entram com o topo no nível clicado. Para outra posição, mude o Alinhamento.",
            "Em Elevação, a malha de referência mostra os níveis como linhas e os eixos como verticais.",
            "Use Copiar propriedades para passar perfil, material e giro de uma peça para outras.",
            "Antes de gerar listas, abra os Avisos: peças duplicadas dobram o peso.",
            "Os perfis vêm de C:\\HN_METAL\\catalogo\\perfis. Dá para editar os .csv no Excel (separador ;).",
            "Ctrl+Z desfaz o último comando do HN METAL DET inteiro, como qualquer comando do ZWCAD.",
            "Para um galpão, comece pelo Assistente de galpão: ele cria eixos, níveis, pórticos, terças, contraventos e ligações de uma vez.",
            "Editar ligação reabre a janela com os valores usados; ao gravar, a ligação é refeita no lugar.",
            "As verificações conferem a NBR 8800 (bordas, espaçamentos, esbeltez). Os esforços continuam no programa de cálculo.",
            "Bibliotecas: Gerdau por padrão e Comercial onde a Gerdau não tem. Crie a sua a partir delas em Bibliotecas."
        };
    }
}
