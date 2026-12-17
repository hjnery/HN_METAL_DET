using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    /// <summary>Um item do navegador do projeto.</summary>
    public class NavNode
    {
        public string Title = "", Count = "", Icon = "", Family = "";
        /// <summary>-1 = sem estado · 0 = atende · 1 = atenção · 2 = erro.</summary>
        public int State = -1;
        public bool Open;
        public string Command;                               // comando ao dar duplo clique (quando não há peças)
        public List<string> Handles = new List<string>();    // peças do item (duplo clique seleciona)
        public List<NavNode> Children = new List<NavNode>();
        public NavNode Add(NavNode c) { Children.Add(c); return c; }
    }

    /// <summary>Etapa de trabalho da paleta.</summary>
    public enum Stage { Projeto = 0, Modelo = 1, Ligacoes = 2, Conferir = 3, Pranchas = 4 }

    /// <summary>Monta a árvore do navegador e o resumo do modelo a partir do retrato do desenho (sem CAD).</summary>
    public static class ProjectTree
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        // categoria de cada função: título, ícone, família
        static readonly (string Title, string Icon, string Fam, string[] Roles)[] Cats =
        {
            ("Pilares", "pilar", "Modelar", new[] { Roles.Pilar, Roles.PilarTrel, Roles.PilarOitao }),
            ("Vigas", "viga", "Modelar", new[] { Roles.Viga }),
            ("Treliças", "cobertura", "Assistente", new[] { Roles.BanzoSup, Roles.BanzoInf, Roles.Diagonal, Roles.Montante }),
            ("Terças e frechais", "longarina", "Travar", new[] { Roles.Terca, Roles.Frechal }),
            ("Longarinas", "longarina", "Travar", new[] { Roles.Longarina }),
            ("Travamentos", "contravento", "Travar", new[] { Roles.Corrente, Roles.Tirante, Roles.Agulha, Roles.Contravento, Roles.MaoFrancesa }),
        };

        /// <summary>Peso das barras (kg), pelo peso linear do catálogo. Perfil fora do catálogo conta zero.</summary>
        public static double MembersKg(ModelSnapshot s)
        {
            double kg = 0;
            foreach (var m in s.Members)
            {
                var p = Catalog.Find(m.Data.Profile);
                if (p != null) kg += p.KgM * m.Data.Length / 1000.0;
            }
            return kg;
        }

        public static double PartsKg(ModelSnapshot s) => s.Parts.Sum(p => p.Data.WeightKg);

        /// <summary>"412 peças · 18,4 t" (ou kg abaixo de 1 t).</summary>
        public static string Summary(ModelSnapshot s)
        {
            if (s.Members.Count == 0) return "modelo vazio";
            double kg = MembersKg(s) + PartsKg(s);
            string peso = kg >= 1000 ? (kg / 1000).ToString("0.0", Br) + " t" : kg.ToString("0", Br) + " kg";
            return s.Members.Count + (s.Members.Count == 1 ? " peça · " : " peças · ") + peso;
        }

        /// <summary>Ligações distintas (uma por ConnId).</summary>
        public static int ConnectionCount(ModelSnapshot s) =>
            s.Parts.Where(p => !string.IsNullOrEmpty(p.Data.ConnId)).Select(p => p.Data.ConnId).Distinct().Count();

        /// <summary>Estado de um resumo de verificação ("1 erro(s), 2 atenção"): 2 erro, 1 atenção, 0 atende, -1 vazio.</summary>
        public static int StateOf(string checks)
        {
            if (string.IsNullOrWhiteSpace(checks)) return -1;
            int Num(string word)
            {
                int i = checks.IndexOf(word, StringComparison.OrdinalIgnoreCase);
                if (i <= 0) return 0;
                int j = i - 1; while (j >= 0 && checks[j] == ' ') j--;
                int e = j; while (j >= 0 && char.IsDigit(checks[j])) j--;
                return e > j && int.TryParse(checks.Substring(j + 1, e - j), out int n) ? n : 0;
            }
            return Num("erro") > 0 ? 2 : Num("aten") > 0 ? 1 : 0;
        }

        /// <summary>Etapa em que o projeto está: a primeira que ainda tem o que fazer.</summary>
        public static Stage CurrentStage(ModelSnapshot s)
        {
            var p = s.Project;
            if (p.Grid.IsEmpty || p.Levels.Count == 0) return s.Members.Count > 0 ? Stage.Modelo : Stage.Projeto;
            if (s.Members.Count == 0) return Stage.Modelo;
            if (ConnectionCount(s) == 0) return Stage.Ligacoes;
            if (string.IsNullOrEmpty(p.ApprovedSignature)) return Stage.Conferir;
            return Stage.Pranchas;
        }

        /// <summary>Etapas já concluídas (para o ✓ no topo da paleta).</summary>
        public static bool[] StagesDone(ModelSnapshot s)
        {
            var p = s.Project;
            return new[]
            {
                p.Info.IsFilled && !p.Grid.IsEmpty && p.Levels.Count > 0,
                s.Members.Count > 0,
                ConnectionCount(s) > 0,
                s.Members.Count > 0 && !string.IsNullOrEmpty(p.ApprovedSignature),
                p.SheetsApproved
            };
        }

        public static NavNode Build(ModelSnapshot s)
        {
            var p = s.Project;
            var root = new NavNode { Title = string.IsNullOrWhiteSpace(p.Info.Obra) ? "Obra sem nome" : p.Info.Obra, Icon = "obra", Family = "Projeto", Open = true, Command = "HN_OBRA", Count = Summary(s) };

            // eixos e níveis
            string ax = p.Grid.IsEmpty ? "sem eixos" : p.Grid.AxesX.Count + " × " + p.Grid.AxesY.Count;
            var grid = root.Add(new NavNode { Title = "Eixos e níveis", Icon = "eixos", Family = "Projeto", Count = ax, Command = "HN_EIXOS" });
            foreach (var lv in p.LevelsSorted) grid.Add(new NavNode { Title = lv.ToString(), Icon = "niveis", Family = "Projeto", Command = "HN_NIVEIS" });

            // peças por função e, dentro, por marca (ou perfil quando ainda não há marca)
            var pecas = root.Add(new NavNode { Title = "Peças", Icon = "pilar", Family = "Modelar", Count = s.Members.Count.ToString(), Open = true });
            var used = new HashSet<MemberSnap>();
            void Cat(string title, string icon, string fam, IEnumerable<MemberSnap> ms)
            {
                var list = ms.ToList();
                if (list.Count == 0) return;
                var n = pecas.Add(new NavNode { Title = title, Icon = icon, Family = fam, Count = list.Count.ToString(), Handles = list.Select(m => m.Handle).ToList() });
                foreach (var g in list.GroupBy(m => string.IsNullOrWhiteSpace(m.Data.Mark) ? m.Data.Profile : m.Data.Mark + " · " + m.Data.Profile).OrderBy(g => g.Key, StringComparer.CurrentCulture))
                    n.Add(new NavNode { Title = g.Key, Family = fam, Count = "×" + g.Count(), Handles = g.Select(m => m.Handle).ToList() });
            }
            foreach (var c in Cats)
            {
                var ms = s.Members.Where(m => c.Roles.Contains(m.Data.Role)).ToList();
                foreach (var m in ms) used.Add(m);
                Cat(c.Title, c.Icon, c.Fam, ms);
            }
            Cat("Outras barras", "barra", "Modelar", s.Members.Where(m => !used.Contains(m)));

            // ligações por tipo, com o pior estado das verificações
            var conns = s.Parts.Where(x => !string.IsNullOrEmpty(x.Data.ConnId)).GroupBy(x => x.Data.ConnType).OrderBy(g => ConnectionDefs.TitleOf(g.Key), StringComparer.CurrentCulture).ToList();
            var lig = root.Add(new NavNode { Title = "Ligações", Icon = "ligacoes", Family = "Ligar", Count = ConnectionCount(s).ToString(), Open = true, Command = "HN_LIGACAO" });
            foreach (var g in conns)
            {
                int n = g.Select(x => x.Data.ConnId).Distinct().Count();
                int st = g.Select(x => StateOf(x.Data.Checks)).DefaultIfEmpty(-1).Max();
                lig.Add(new NavNode { Title = ConnectionDefs.TitleOf(g.Key), Icon = IconOfConn(g.Key), Family = "Ligar", Count = n.ToString(), State = st, Handles = g.Select(x => x.Handle).ToList() });
            }
            if (lig.Children.Count > 0) lig.State = lig.Children.Max(c => c.State);

            // marcas
            var marks = s.Members.Where(m => !string.IsNullOrWhiteSpace(m.Data.Mark)).GroupBy(m => m.Data.Mark).OrderBy(g => g.Key, StringComparer.CurrentCulture).ToList();
            var mk = root.Add(new NavNode { Title = "Marcas", Icon = "marcas", Family = "Conferir", Count = marks.Count.ToString(), Command = "HN_MARCAS" });
            foreach (var g in marks)
                mk.Add(new NavNode { Title = g.Key + " · " + g.First().Data.Profile, Family = "Conferir", Count = "×" + g.Count(), Handles = g.Select(m => m.Handle).ToList() });
            return root;
        }

        public static string IconOfConn(string type) =>
            type == ConnectionDefs.BasePlate ? "placabase" : type == ConnectionDefs.CapPlate ? "chapatopo" : type == ConnectionDefs.EndPlate ? "vigapilar"
            : type == ConnectionDefs.Ridge ? "cumeeira" : type == ConnectionDefs.PurlinCleat || type == ConnectionDefs.GirtCleat ? "suporteterca"
            : type == ConnectionDefs.Stiffener ? "enrijecedor" : type == ConnectionDefs.Turnbuckle ? "esticador" : type == ConnectionDefs.RodPlate ? "chapacontravento"
            : type == ConnectionDefs.KneeBrace ? "maofrancesa" : type == ConnectionDefs.BeamBeam ? "vigaviga" : type == ConnectionDefs.Gusset ? "gusset"
            : type == ConnectionDefs.RodWeb ? "correntes" : type == ConnectionDefs.Strut ? "agulha"
            : type == ConnectionDefs.Splice || type == ConnectionDefs.SpliceL || type == ConnectionDefs.SpliceTube ? "emenda"
            : type == ConnectionDefs.ContourPlate ? "chapacontorno" : type == ConnectionDefs.TaperBeam ? "vigavariavel" : type == ConnectionDefs.LoosePlate ? "chapa" : type == ConnectionDefs.Studs ? "conectores" : type == ConnectionDefs.FlangePlates ? "talasmesa" : type == ConnectionDefs.XPlate ? "contraventox"
            : type == ConnectionDefs.Bracket || type == ConnectionDefs.StubBracket ? "consolo" : type == ConnectionDefs.BeamOnConcrete ? "vigaconcreto" : type == ConnectionDefs.Flange ? "flange" : type == ConnectionDefs.Batten ? "travejamento" : type == ConnectionDefs.Stair ? "escada" : type == ConnectionDefs.Rail ? "guardacorpo" : type == ConnectionDefs.TubePlate ? "tubochapa" : type == ConnectionDefs.Insert ? "inserto" : "ligacoes";

        /// <summary>Procura no texto do item e dos filhos (busca do navegador).</summary>
        public static bool Matches(NavNode n, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (n.Title.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            return n.Children.Any(c => Matches(c, text));
        }
    }
}
