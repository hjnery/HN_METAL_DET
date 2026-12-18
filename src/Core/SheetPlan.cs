using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HnMetal.Core
{
    public enum ViewKind { Locacao, Cobertura, Portico, Fila, Iso, Detalhe }

    /// <summary>Uma vista na prancha: o que mostrar do modelo (direção, alvo, corte) e onde/escala na folha.</summary>
    public class SheetView
    {
        public string Title = "";
        public ViewKind Kind;
        public V3 Target, Dir;            // alvo (centro da janela no modelo) e direção da câmera (do alvo para o olho)
        public bool Clip;
        public double FrontClip, BackClip; // distâncias a partir do alvo (+ para o olho)
        public double ModelW, ModelH;      // janela no modelo (mm), no plano da vista
        public double Scale = 50;          // denominador (1:Scale)
        public double PaperX, PaperY;      // centro da janela na folha (mm, origem no canto inferior esquerdo do papel)
        public List<string> Freeze = new List<string>();
        public List<string> Info = new List<string>();      // tabela de parâmetros (detalhes)
        public List<double[]> Lines = new List<double[]>(); // segmentos 2D (mm no plano da vista, relativos ao alvo) para a pré-visualização
        public List<Tuple<string, double>> AxesH = new List<Tuple<string, double>>();   // eixos cortando a vista (rótulo, posição horizontal)
        public List<Tuple<string, double>> Levels = new List<Tuple<string, double>>();  // níveis (nome, posição vertical)
        public string ConnType = "";
        public List<Tuple<double, double, double, string>> Labels = new List<Tuple<double, double, double, string>>(); // x, y (mm no plano da vista), ângulo, texto
        // ---- vistas 2D próprias (v0.7): primitivas já projetadas, com preenchimento/hachura
        public List<Prim2D> Prims;                          // null = vista 3D por viewport (modo antigo)
        public HashSet<string> OnlyMembers, OnlyParts;      // vistas de peça: só estes handles
        public bool HasRight; public V3 RightOv;            // eixo "direita" escolhido (ex.: planta de treliça com o vão na horizontal)
        public List<double[]> Dims = new List<double[]>();  // cotas: x1, y1, x2, y2, posição da linha, 0 = horizontal / 1 = vertical
        public List<Tuple<double, double, string>> Callouts = new List<Tuple<double, double, string>>();   // chamadas: ponto (x, y) e texto
        public List<double[]> Welds = new List<double[]>();  // solda: x, y (ponto na junta), perna (mm), 1 = todo o contorno
        public List<double[]> Angles = new List<double[]>(); // cota angular: vértice (x, y), ponto no 1º lado, ponto no 2º lado
        public List<Tuple<double, double, string>> Marks = new List<Tuple<double, double, string>>(); // textos soltos (ex.: "CORTE A-A", "C = 1.234")
        // espaço ocupado fora da janela pelas cotas (mm de papel, NBR 10126: 1ª linha a 10 mm, depois a cada 7 mm)
        public double DimB, DimL, DimT, DimR;
        public double CallW;                                // largura da coluna de chamadas à direita (mm de papel)
        public List<string[]> PieceTable;                   // quadro de peças da vista (marca, qtd., perfil/chapa, comprimento, peso)
        public DrawingKind DKind = DrawingKind.Ligacao;     // tipo de desenho (escala padrão e lista do HN_DESENHO)
        public bool AxesOnly;                               // planta só com a malha de eixos (sem peças)
        // vista interrompida (peça longa): eixo do corte (-1 = não há), posição do corte na vista e comprimento retirado (mm)
        public int BreakAxis = -1; public double BreakAt, BreakCut;
        bool Plan => Kind == ViewKind.Locacao || Kind == ViewKind.Cobertura;
        /// <summary>Refaz cotas e chamadas (quando a escala é trocada depois de planejar). Definido por quem anotou a vista.</summary>
        public Action Reannotate;
        public void ClearAnnotations()
        {
            Dims.Clear(); Callouts.Clear(); Welds.Clear(); Angles.Clear(); Marks.Clear();
            DimB = DimL = DimT = DimR = 0; CallW = 0;
        }
        /// <summary>Troca a escala e refaz as anotações no tamanho novo.</summary>
        public void Rescale(double s)
        {
            Scale = s;
            if (Reannotate == null) return;
            ClearAnnotations();
            try { Reannotate(); } catch { }
        }
        public double PaperW => ModelW / Scale;
        /// <summary>Espaço na folha abaixo da janela (cotas, balões, título) e à esquerda (níveis).</summary>
        public double ReserveBottom => Kind == ViewKind.Portico || Kind == ViewKind.Fila ? 46 + DrawStd.TxTitulo + DrawStd.TxEscala : Math.Max(24, DimB + 4 + DrawStd.TxTitulo + DrawStd.TxEscala + 6) + (Plan ? 24 : 0);   // planta: balões dos eixos embaixo
        /// <summary>Linha de base do título da vista (abaixo das cotas e balões; a escala fica embaixo dele).</summary>
        public double TitleBase => PaperY - PaperH / 2 - ReserveBottom + DrawStd.TxEscala + 4.5;
        public double ReserveLeft => Kind == ViewKind.Portico || Kind == ViewKind.Fila ? 40 : DimL + (Plan ? 24 : 0);
        /// <summary>Espaço acima da janela: cotas de cima e, se a pilha de chamadas for mais alta que a vista, o que falta para ela não descer sobre o título.</summary>
        public double ReserveTop => DimT + Math.Max(0, Callouts.Count * DrawStd.CallStep + 4 - PaperH - Math.Max(0, DimB));
        /// <summary>Espaço à direita da janela: cotas, coluna de chamadas e tabela de dados.</summary>
        public double ExtraRight => (CallW > 0 ? DimR + CallW + 6 : DimR) + (Info.Count > 0 ? 95 : 0);
        public double SlotW => Math.Max(ReserveLeft + PaperW + ExtraRight, DrawStd.TextW(Title ?? "", DrawStd.TxTitulo) + 4) + 10;   // o título (10 mm) não invade a vista vizinha
        public double SlotH => ReserveTop + PaperH + ReserveBottom;
        public double PaperH => ModelH / Scale;

        /// <summary>Base da vista considerando o eixo "direita" escolhido.</summary>
        public void BasisOf(out V3 right, out V3 up)
        {
            if (HasRight)
            {
                var d = Dir.Unit;
                right = (RightOv - d * RightOv.Dot(d)).Unit;
                up = d.Cross(right).Unit;
                return;
            }
            Basis(Dir, out right, out up);
        }

        /// <summary>Base da vista: direita e cima na tela, para a direção dada (mesma convenção do CAD).</summary>
        public static void Basis(V3 dir, out V3 right, out V3 up)
        {
            var f = dir * -1;
            if (Math.Abs(dir.Unit.Z) > 0.999) { right = new V3(1, 0, 0); up = new V3(0, 1, 0); return; }
            right = f.Cross(new V3(0, 0, 1)).Unit;
            up = right.Cross(f).Unit;
        }
    }

    public class SheetPage
    {
        public string Number = "", Title = "", Format = "A1";
        public double W, H;
        public List<SheetView> Views = new List<SheetView>();
        public bool Bom;
        public int Index, Total;
    }

    /// <summary>Dados do carimbo (padrão HN Engenharia — Henrique Nery Engenharia e Consultoria).</summary>
    public class TitleBlock
    {
        public string Obra = "", Cliente = "", Local = "", Projeto = "EXECUTIVO";
        public string Responsavel = "HENRIQUE JORGE NERY DE LIMA", Titulo = "ENGENHEIRO CIVIL", Crea = "CREA 20495/D-DF";
        public string Desenho = "HENRIQUE NERY", Disciplina = "PROJETO ESTRUTURAL", Assunto = "METÁLICA";
        public string Prefixo = "ESTMET", Revisao = "00", Data = DateTime.Today.ToString("dd/MM/yyyy");
        public string RevDescricao = "EMISSÃO INICIAL";
        public string Direitos = "PROIBIDA A REPRODUÇÃO TOTAL OU PARCIAL DESTE DESENHO SEM AUTORIZAÇÃO DOS AUTORES. (LEI 9.610/1998)";

        /// <summary>"R00" a partir de "00" ou "R00".</summary>
        public string Rev => "R" + (Revisao ?? "00").Trim().TrimStart('R', 'r');

        /// <summary>Nome padrão HN: "01 - ESTMET - TÍTULO DO DESENHO - R00".</summary>
        public string SheetName(string number, string title) => $"{number} - {Prefixo} - {title} - {Rev}";
    }

    public class SheetSet
    {
        public List<SheetPage> Pages = new List<SheetPage>();
        /// <summary>Desenhos que não entram nas pranchas automáticas, mas ficam disponíveis no HN_DESENHO (ex.: planta de eixos).</summary>
        public List<SheetView> Extras = new List<SheetView>();
        public TitleBlock Carimbo = new TitleBlock();
        public List<string> Notes = new List<string>();
        public string Format = "A1";
    }

    /// <summary>Formatos NBR 16752 e área útil (moldura, coluna de notas e carimbo à direita, no padrão HN).</summary>
    public static class SheetFormats
    {
        public static readonly string[] Names = { "A0", "A1", "A2", "A3" };
        public static void Size(string f, out double w, out double h)
        {
            switch (f) { case "A0": w = 1189; h = 841; break; case "A2": w = 594; h = 420; break; case "A3": w = 420; h = 297; break; default: w = 841; h = 594; break; }
        }
        public static double MarginLeft => 25;
        public static double Margin(string f) => f == "A3" || f == "A2" ? 7 : 10;
        public static double RightColumn(string f) => 175;                 // notas + carimbo (largura do carimbo HN)
        public static double CarimboH(string f) => f == "A3" ? 140 : 161.5;

        /// <summary>Retângulo útil para desenhos: x0, y0, x1, y1.</summary>
        public static double[] Usable(string f)
        {
            Size(f, out double w, out double h);
            double m = Margin(f);
            return new[] { MarginLeft + 6, m + 8, w - m - RightColumn(f) - 8, h - m - 6 };
        }
    }

    /// <summary>
    /// Notas da prancha no padrão HN. Linhas começando com "# " são títulos, "## " subtítulos sublinhados,
    /// "[TABELA_SOLDA]" desenha a tabela de filete mínimo; o resto é texto (numerado automaticamente dentro de NOTAS).
    /// </summary>
    public static class ProjectNotes
    {
        public const string WeldTable = "[TABELA_SOLDA]";

        public static List<string> Build(ModelSnapshot s)
        {
            var n = new List<string>();
            string MatOf(Func<Profile, bool> f) => string.Join(" / ", s.Members.Where(m => { var p = Catalog.Find(m.Data.Profile); return p != null && f(p); })
                .Select(m => m.Data.Material).Where(x => !string.IsNullOrEmpty(x)).Distinct());

            n.Add("# ESPECIFICAÇÕES PARA SOLDA DE FILETE — ELETRODO E70XX");
            n.Add(WeldTable);
            n.Add("# ESPECIFICAÇÕES");
            n.Add("## 1) SOLDAS:");
            n.Add("AS SOLDAS DEVERÃO SER EXECUTADAS E INSPECIONADAS CONFORME AWS D1.1, ÚLTIMA EDIÇÃO. EXCETO ANOTAÇÃO CONTRÁRIA, UTILIZAR SOLDA DE FILETE EM TODO O CONTORNO DAS PEÇAS DE CONTATO; A DIMENSÃO NOMINAL MÍNIMA (PERNA DO FILETE) DEVERÁ SER IGUAL À MENOR ESPESSURA DOS ELEMENTOS DE LIGAÇÃO OU CONFORME A TABELA ACIMA.");
            n.Add("LIGAÇÕES PRINCIPAIS: CONFORME ESPECIFICADO. DEMAIS LIGAÇÕES: SOLDA DE CONTORNO 3 MM. ELETRODOS AWS E70XX.");
            n.Add("## 2) MATERIAIS:");
            string dob = MatOf(p => p.Shape == ShapeKind.UE || p.Shape == ShapeKind.UD);
            string lam = MatOf(p => p.Shape == ShapeKind.I || p.Shape == ShapeKind.U || (p.Shape == ShapeKind.L && !p.Name.Contains("x2,") && !p.Name.Contains("x3,")));
            string tub = MatOf(p => p.Shape == ShapeKind.TR || p.Shape == ShapeKind.TC);
            string bar = MatOf(p => p.Shape == ShapeKind.BR);
            n.Add("PERFIS DOBRADOS: " + (dob != "" ? dob : "ASTM A36 / ZAR 345") + " (NBR 6355 / NBR 14762).");
            n.Add("PERFIS LAMINADOS: " + (lam != "" ? lam : "ASTM A572 GR.50") + ".");
            if (tub != "") n.Add($"TUBOS: {tub} (NBR 16239).");
            n.Add("CHAPAS: ASTM A36.");
            if (bar != "") n.Add($"BARRAS REDONDAS (CORRENTES, TIRANTES E CONTRAVENTOS): {bar}, ROSCADAS NAS PONTAS, COM ARRUELA E PORCA/CONTRAPORCA.");
            var bolts = s.Parts.Where(p => p.Data.Kind == PartKind.Parafuso && p.Data.Spec.StartsWith("A")).Select(p => p.Data.Material).Distinct().ToList();
            if (bolts.Count > 0) n.Add($"PARAFUSOS: {string.Join(" / ", bolts)}. FUROS PADRÃO = DIÂMETRO + 1,5 MM (NBR 8800 TAB. 12).");
            if (s.Parts.Any(p => p.Data.Kind == PartKind.Chumbador)) n.Add("CHUMBADORES: SAE 1020 / ASTM F1554 GR.36, POSICIONADOS COM GABARITO ANTES DA CONCRETAGEM.");
            if (s.Parts.Any(p => p.Data.Kind == PartKind.Graute)) n.Add("GRAUTE: NÃO RETRÁTIL, APLICADO APÓS O PRUMO E O NIVELAMENTO.");
            n.Add("## 3) PINTURA:");
            n.Add("TIPO DE SUPERFÍCIE: AÇO CARBONO. PREPARAÇÃO: LIMPEZA POR JATEAMENTO ABRASIVO PADRÃO SA 2½.");
            n.Add("FUNDO: 2 DEMÃOS DE PRIMER ETIL SILICATO DE ZINCO (75 µm/DEMÃO). INTERMEDIÁRIA: 2 DEMÃOS EPÓXI POLIAMIDA (TIE-COAT, 40 µm/DEMÃO). ACABAMENTO: 3 DEMÃOS ESMALTE POLIURETANO (40 µm/DEMÃO). ESPESSURA TOTAL: 350 µm.");
            n.Add("RECOMENDA-SE QUE A PINTURA SEJA EXECUTADA EM ÁREA TOTALMENTE ABRIGADA. RETOCAR APÓS A MONTAGEM.");
            n.Add("# NOTAS");
            n.Add("DIMENSÕES EM MILÍMETROS, EXCETO ONDE INDICADO. NÍVEIS EM METROS.");
            n.Add("CONFERIR MEDIDAS E NÍVEIS NA OBRA.");
            n.Add("ESCALAS INDICADAS.");
            n.Add("NBR 8800 (ABNT) — PROJETO DE ESTRUTURAS DE AÇO E DE ESTRUTURAS MISTAS DE AÇO E CONCRETO DE EDIFÍCIOS; NBR 14762 — PERFIS FORMADOS A FRIO.");
            n.Add("TODOS OS APARELHOS DE FIXAÇÃO (CHAPAS + CHUMBADORES) DEVERÃO ESTAR CORRETAMENTE POSICIONADOS E FIXADOS ANTES DA CONCRETAGEM, QUE SÓ DEVE SER LIBERADA PELO ENGENHEIRO DA OBRA APÓS ESSA VERIFICAÇÃO.");
            n.Add("ANTES DA MONTAGEM DA ESTRUTURA METÁLICA, OS RESPONSÁVEIS PELA FABRICAÇÃO E MONTAGEM DEVERÃO VERIFICAR IN LOCO TODAS AS MEDIDAS E NÍVEIS DOS APARELHOS DE FIXAÇÃO, PARA EVENTUAIS AJUSTES.");
            var types = s.Parts.Select(p => p.Data.ConnType).Distinct().ToList();
            var tl = new List<string>();
            if (types.Contains(ConnectionDefs.EndPlate)) tl.Add("VIGA × PILAR COM CHAPA DE EXTREMIDADE");
            if (types.Contains(ConnectionDefs.Ridge)) tl.Add("EMENDA DE CUMEEIRA PARAFUSADA");
            if (types.Contains(ConnectionDefs.BasePlate)) tl.Add("PLACAS DE BASE COM CHUMBADORES");
            if (types.Contains(ConnectionDefs.PurlinCleat)) tl.Add("TERÇAS EM SUPORTES PARAFUSADOS");
            if (types.Contains(ConnectionDefs.CapPlate)) tl.Add("TRELIÇAS APOIADAS EM CHAPA DE TOPO");
            if (types.Contains(ConnectionDefs.RodPlate)) tl.Add("CONTRAVENTOS EM CHAPA SOLDADA NO APOIO, BARRA ROSCADA COM PORCA E CONTRAPORCA");
            if (tl.Count > 0) n.Add("LIGAÇÕES: " + string.Join("; ", tl) + ".");
            n.Add("APLICAR CONTRAFLECHAS NOS CENTROS DOS VÃOS DAS VIGAS, CONFORME INDICAÇÃO EM PLANTA.");
            n.Add("MONTAR COM CONTRAVENTAMENTOS PROVISÓRIOS ATÉ A INSTALAÇÃO DOS DEFINITIVOS.");
            n.Add("QUAISQUER CARGAS NÃO PREVISTAS DEVEM SER IMEDIATAMENTE COMUNICADAS AO PROJETISTA.");
            return n;
        }
    }

    /// <summary>Monta o conjunto de pranchas a partir do modelo: vistas, escalas e posições.</summary>
    public static partial class SheetPlanner
    {
        /// <summary>Série de escalas (NBR 8196 + 1:25 e 1:75) — ver <see cref="ScaleStd"/>.</summary>
        public static double[] Scales => ScaleStd.Series;

        public static double FitScale(double modelW, double modelH, double areaW, double areaH, double minScale = 10) =>
            ScaleStd.Fit(modelW, modelH, areaW, areaH, minScale);

        /// <summary>
        /// Escala comum das elevações: duas por folha se ficar legível (até 1:75); senão uma por folha, maior.
        /// </summary>
        static double ElevScale(List<SheetView> vs, double uw, double uh)
        {
            double w = vs.Max(f => f.ModelW), h = vs.Max(f => f.ModelH), rl = vs[0].ReserveLeft + vs.Max(f => f.ExtraRight), rb = vs[0].ReserveBottom;   // as chamadas à direita também ocupam a folha
            ScaleStd.Range(DrawingKind.Elevacao, out _, out double mn, out _);
            double two = FitScale(w, h, uw - rl - 12, uh / 2 - rb - 10, mn);
            double one = FitScale(w, h, uw - rl - 12, uh - rb - 10, mn);
            // elevação é desenho de 1:50 (1:25 a 1:100); só em galpão muito comprido aceita 1:200 — nunca 1:500
            return Math.Min(two <= 75 ? two : one, 200);
        }

        /// <summary>
        /// Une as vistas de várias pranchas em menos folhas (mesma escala de cada vista), na ordem.
        /// Pranchas com lista de material ficam como estão. Devolve quantas pranchas sobraram.
        /// </summary>
        public static int Optimize(SheetSet set)
        {
            var u = SheetFormats.Usable(set.Format);
            var keep = set.Pages.Where(p => p.Bom).ToList();
            var all = set.Pages.Where(p => !p.Bom).SelectMany(p => p.Views.Select(v => Tuple.Create(p.Title, v))).ToList();
            var pages = new List<SheetPage>();
            var cur = new SheetPage(); var titles = new List<string>();
            double x = u[0], yTop = u[3], rowH = 0;
            foreach (var tv in all)
            {
                var v = tv.Item2;
                double w = v.SlotW, h = v.SlotH;
                if (x + w > u[2] && x > u[0]) { x = u[0]; yTop -= rowH + 8; rowH = 0; }
                if (yTop - h < u[1] && cur.Views.Count > 0)
                {
                    cur.Title = string.Join(" E ", titles.Distinct());
                    pages.Add(cur); cur = new SheetPage(); titles = new List<string>();
                    x = u[0]; yTop = u[3]; rowH = 0;
                }
                v.PaperX = x + v.ReserveLeft + v.PaperW / 2 + 5;
                v.PaperY = yTop - v.ReserveTop - v.PaperH / 2 - 4;
                x += w; rowH = Math.Max(rowH, h);
                cur.Views.Add(v);
                titles.Add(tv.Item1.Replace(" (CONT.)", ""));
            }
            if (cur.Views.Count > 0) { cur.Title = string.Join(" E ", titles.Distinct()); pages.Add(cur); }
            pages.AddRange(keep);
            Renumber(set, pages);
            return pages.Count;
        }

        /// <summary>Nome do perfil no meio de cada peça que aparece na elevação (só uma vez por perfil e direção, para não poluir).</summary>
        static readonly string[] RoleOrder =
        {
            Roles.Pilar, Roles.PilarTrel, Roles.PilarOitao, Roles.Viga, Roles.BanzoSup, Roles.BanzoInf, Roles.Diagonal, Roles.Montante,
            Roles.Terca, Roles.Frechal, Roles.Longarina, Roles.MaoFrancesa, Roles.Agulha, Roles.Corrente, Roles.Tirante, Roles.Contravento, Roles.Barra
        };

        static string RolePlural(string r) =>
            r == Roles.Pilar ? "PILARES" : r == Roles.PilarTrel ? "PILAR TRELIÇADO" : r == Roles.PilarOitao ? "PILARES DE OITÃO" : r == Roles.Viga ? "VIGAS"
            : r == Roles.BanzoSup ? "BANZO SUPERIOR" : r == Roles.BanzoInf ? "BANZO INFERIOR" : r == Roles.Diagonal ? "DIAGONAIS" : r == Roles.Montante ? "MONTANTES"
            : r == Roles.Terca ? "TERÇAS" : r == Roles.Frechal ? "FRECHAL" : r == Roles.Longarina ? "LONGARINAS" : r == Roles.Corrente ? "CORRENTES"
            : r == Roles.Tirante ? "TIRANTES" : r == Roles.Agulha ? "AGULHAS" : r == Roles.Contravento ? "CONTRAVENTOS" : r == Roles.MaoFrancesa ? "MÃOS-FRANCESAS" : "BARRAS";

        /// <summary>Barra que atravessa o plano de uma elevação na diagonal (contravento, corrente...): não entra na vista.</summary>
        public static bool ObliqueToView(MemberSnap m, SheetView v)
        {
            if (v.Kind != ViewKind.Portico && v.Kind != ViewKind.Fila) return false;
            string r = Roles.Of(m.Data);
            if (r != Roles.Contravento && r != Roles.Corrente && r != Roles.Tirante && r != Roles.Agulha) return false;
            var d = new V3(m.X2 - m.X1, m.Y2 - m.Y1, m.Z2 - m.Z1);
            if (d.Len < 1) return false;
            double c = Math.Abs(d.Unit.Dot(v.Dir.Unit));
            return c > 0.15 && c < 0.97;
        }

        /// <summary>
        /// Identificação dos perfis na elevação: UMA chamada por função e perfil (ex.: "DIAGONAIS — 2L 2\" x 3/16\""),
        /// apontando para a peça mais comprida do grupo, na coluna à direita — em vez de um texto sobre cada barra.
        /// </summary>
        static void AddLabels(SheetView v, ModelSnapshot snap, double depth)
        {
            SheetView.Basis(v.Dir, out V3 r, out V3 u);
            var cand = new Dictionary<string, List<Tuple<double, double, double, string, string>>>();   // chave → (x, y, comprimento, função, perfil)
            var pairs = new Dictionary<string, int>();
            foreach (var m in snap.Members)
            {
                if (ObliqueToView(m, v)) continue;
                var a = new V3(m.X1, m.Y1, m.Z1) - v.Target; var b = new V3(m.X2, m.Y2, m.Z2) - v.Target;
                // trecho da barra dentro da fatia da vista (terças e longarinas atravessam a fatia: aparecem em corte)
                double da = a.Dot(v.Dir), db = b.Dot(v.Dir);
                if ((da > depth && db > depth) || (da < -depth && db < -depth)) continue;
                if (Math.Abs(da - db) > 1e-6)
                {
                    double ta = Math.Max(0, Math.Min(1, (Math.Max(-depth, Math.Min(depth, da)) - da) / (db - da)));
                    double tb = Math.Max(0, Math.Min(1, (Math.Max(-depth, Math.Min(depth, db)) - da) / (db - da)));
                    var a2 = a + (b - a) * ta; var b2 = a + (b - a) * tb; a = a2; b = b2;
                }
                double ax = a.Dot(r), ay = a.Dot(u), bx = b.Dot(r), by = b.Dot(u);
                double mx = (ax + bx) / 2, my = (ay + by) / 2;
                if (Math.Abs(mx) > v.ModelW / 2 || Math.Abs(my) > v.ModelH / 2) continue;
                double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                string role = Roles.Of(m.Data), key = role + "|" + m.Data.Profile;
                // peças de treliça/viga vistas de topo (pórtico visto de lado): não ganham chamada nesta vista
                double real = new V3(m.X2 - m.X1, m.Y2 - m.Y1, m.Z2 - m.Z1).Len;
                if (len < 0.3 * real && (role == Roles.BanzoSup || role == Roles.BanzoInf || role == Roles.Diagonal || role == Roles.Montante || role == Roles.Viga || role == Roles.MaoFrancesa)) continue;
                // cantoneira dupla: duas barras quase no mesmo lugar na vista
                string pk = key + "|" + Math.Round(mx / 60) + "|" + Math.Round(my / 60);
                pairs[pk] = pairs.TryGetValue(pk, out int pc) ? pc + 1 : 1;
                if (!cand.TryGetValue(key, out var l)) cand[key] = l = new List<Tuple<double, double, double, string, string>>();
                l.Add(Tuple.Create(mx, my, len, role, m.Data.Profile));
            }
            // de cada grupo, aponta para a peça mais à direita entre as compridas (a chamada fica curta e não cruza o desenho)
            var best = new Dictionary<string, Tuple<double, double, double, string, string>>();
            foreach (var kv in cand)
            {
                double lmax = kv.Value.Max(t => t.Item3);
                best[kv.Key] = kv.Value.Where(t => t.Item3 >= 0.6 * lmax - 1).OrderByDescending(t => t.Item1).ThenByDescending(t => t.Item2).First();
            }
            foreach (var kv in best.OrderBy(k => { int i = Array.IndexOf(RoleOrder, k.Value.Item4); return i < 0 ? 99 : i; }).ThenBy(k => k.Value.Item5))
            {
                var t = kv.Value;
                string pk = kv.Key + "|" + Math.Round(t.Item1 / 60) + "|" + Math.Round(t.Item2 / 60);
                bool dbl = pairs.TryGetValue(pk, out int n) && n >= 2 && (Catalog.Find(t.Item5)?.Shape ?? ShapeKind.I) == ShapeKind.L;
                v.Callouts.Add(Tuple.Create(t.Item1, t.Item2, RolePlural(t.Item4) + " — " + (dbl ? "2" : "") + t.Item5.ToUpperInvariant()));
            }
            v.CallW = v.Callouts.Count == 0 ? 0 : 14 + v.Callouts.Max(c => DrawStd.TextW(c.Item3, DrawStd.TxChamada));
        }

        /// <summary>
        /// Ajusta a janela da elevação às peças que estão DENTRO da fatia da vista (e não ao modelo inteiro): uma peça
        /// perdida longe, ou outra estrutura no mesmo desenho, não aumenta a vista nem estraga a escala.
        /// </summary>
        static void FitElevation(SheetView v, List<V3[]> segs, double marginW = 1600, double marginH = 1200)
        {
            SheetView.Basis(v.Dir, out V3 right, out V3 up);
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
            foreach (var s in segs)
            {
                double da = (s[0] - v.Target).Dot(v.Dir), db = (s[1] - v.Target).Dot(v.Dir);
                if ((da > v.FrontClip && db > v.FrontClip) || (da < v.BackClip && db < v.BackClip)) continue;
                // só o trecho dentro da fatia
                for (int k = 0; k < 2; k++)
                {
                    double d = k == 0 ? da : db, o = k == 0 ? db : da;
                    V3 q = s[k];
                    if (d > v.FrontClip || d < v.BackClip)
                    {
                        double lim = d > v.FrontClip ? v.FrontClip : v.BackClip;
                        double t = Math.Abs(d - o) < 1e-9 ? 0 : (lim - o) / (d - o);
                        q = s[1 - k] + (s[k] - s[1 - k]) * t;
                    }
                    double x = (q - v.Target).Dot(right), y = (q - v.Target).Dot(up);
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                }
            }
            if (x0 > x1) return;
            v.Target = v.Target + right * ((x0 + x1) / 2) + up * ((y0 + y1) / 2);
            v.ModelW = (x1 - x0) + marginW; v.ModelH = (y1 - y0) + marginH;
            v.Lines.Clear();
            Project(v, segs);
        }

        /// <summary>Junta a prancha i com a seguinte (as vistas são reorganizadas; podem sobrar fora se não couberem).</summary>
        public static void MergeWithNext(SheetSet set, int i)
        {
            if (i < 0 || i + 1 >= set.Pages.Count) return;
            var a = set.Pages[i]; var b = set.Pages[i + 1];
            a.Views.AddRange(b.Views);
            a.Bom = a.Bom || b.Bom;
            if (!a.Title.Contains(b.Title)) a.Title = a.Title + " E " + b.Title.Replace(" (CONT.)", "");
            set.Pages.RemoveAt(i + 1);
            Pack(a, set.Format);
            Renumber(set, set.Pages);
        }

        public static void Renumber(SheetSet set, List<SheetPage> pages)
        {
            SheetFormats.Size(set.Format, out double W, out double H);
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Index = i + 1; pages[i].Total = pages.Count; pages[i].Format = set.Format; pages[i].W = W; pages[i].H = H;
                pages[i].Number = $"{i + 1:00}";
            }
            set.Pages = pages;
        }

        static readonly string[] CommonFreeze = { "HN_REF_NIVEIS", "HN_REF_VERTICAIS", "HN_REF_TEXTO", "HN_UNIFILAR" };
        static List<V3[]> Segs(ModelSnapshot snap) => snap.Members.Select(m => new[] { new V3(m.X1, m.Y1, m.Z1), new V3(m.X2, m.Y2, m.Z2) }).ToList();

        /// <summary>Desenho por solicitação: o detalhe DESTA ligação (e não o típico do tipo). Vazio se o tipo não tem detalhe próprio.</summary>
        public static List<SheetView> ConnectionViews(ModelSnapshot snap, string connId, string format = "A1")
        {
            var part = snap.Parts.FirstOrDefault(p => p.Data.ConnId == connId && p.Data.Params.Length > 3 && p.Data.Hosts.Length > 0) ?? snap.Parts.FirstOrDefault(p => p.Data.ConnId == connId);
            if (part == null) return new List<SheetView>();
            var u = SheetFormats.Usable(format);
            var vs = Details(snap, Segs(snap), part.Data.ConnType, CommonFreeze.ToList(), u[2] - u[0], u[3] - u[1], connId);
            if (vs.Count == 0)
            {
                // tipo sem detalhe pronto (presilha, corrente, esticador...): desenha as peças da ligação e os perfis onde ela está
                var parts = snap.Parts.Where(p => p.Data.ConnId == connId).Select(p => p.Handle).ToList();
                var hosts = snap.Parts.Where(p => p.Data.ConnId == connId).SelectMany(p => (p.Data.Hosts ?? "").Split(',')).Select(h => h.Trim()).Where(h => h.Length > 0).Distinct().ToList();
                vs = SelectionViews(snap, hosts, parts, ConnectionDefs.TitleOf(part.Data.ConnType).ToUpperInvariant(), true);
            }
            return vs;
        }

        /// <summary>
        /// Desenho por solicitação: elevação cortada pela linha a–b (pontos em planta), olhando para o lado de "eye"
        /// (ponto do lado do observador), pegando o que está até "depth" mm de cada lado da linha.
        /// </summary>
        public static SheetView CutElevation(ModelSnapshot snap, string title, V3 a, V3 b, V3 eye, double depth = 600)
        {
            var segs = Segs(snap);
            if (segs.Count == 0) return null;
            V3 along = new V3(b.X - a.X, b.Y - a.Y, 0);
            if (along.Len < 1) return null;
            along = along.Unit;
            V3 dir = new V3(-along.Y, along.X, 0);
            if ((new V3(eye.X - a.X, eye.Y - a.Y, 0)).Dot(dir) < 0) dir = dir * -1;
            double z0 = segs.Min(s => Math.Min(s[0].Z, s[1].Z)), z1 = segs.Max(s => Math.Max(s[0].Z, s[1].Z));
            var mid = new V3((a.X + b.X) / 2, (a.Y + b.Y) / 2, (z0 + z1) / 2);
            var grid = snap.Project.Grid;
            double ang = grid.AngleDeg * Math.PI / 180;
            var gx = new V3(Math.Cos(ang), Math.Sin(ang), 0);
            bool frame = Math.Abs(dir.Dot(gx)) >= 0.7;                    // olhando ao longo dos eixos numerados = pórtico
            var v = new SheetView { Title = title, Kind = frame ? ViewKind.Portico : ViewKind.Fila, DKind = DrawingKind.Elevacao, Target = mid, Dir = dir,
                ModelW = 1e7, ModelH = 1e7, Clip = true, FrontClip = depth, BackClip = -depth };
            v.Freeze.AddRange(CommonFreeze);
            if (!frame) v.Freeze.Add("HN_TELHAS");
            FitElevation(v, segs);
            if (v.Lines.Count == 0) return null;
            if (!grid.IsEmpty) AddAxesAndLevels(v, grid, snap.Project.LevelsSorted, frame);
            AddLabels(v, snap, depth);
            v.Scale = ScaleStd.Pick(DrawingKind.Elevacao, v.ModelW, v.ModelH);
            v.Prims = Draw2D.Render(snap, v);
            return v;
        }

        /// <summary>Desenho por solicitação: elevação de UM eixo (rótulo "3", "B"...), sem agrupar com os iguais.</summary>
        public static SheetView AxisElevation(ModelSnapshot snap, string label, double depth = 600)
        {
            var g = snap.Project.Grid;
            if (g.IsEmpty || snap.Members.Count == 0) return null;
            double ang = g.AngleDeg * Math.PI / 180;
            var gx = new V3(Math.Cos(ang), Math.Sin(ang), 0); var gy = new V3(-Math.Sin(ang), Math.Cos(ang), 0);
            var o = new V3(g.OriginX, g.OriginY, 0);
            string lb = (label ?? "").Trim();
            var ax = g.AxesX.FirstOrDefault(q => string.Equals(q.Label, lb, StringComparison.OrdinalIgnoreCase));
            var ay = ax == null ? g.AxesY.FirstOrDefault(q => string.Equals(q.Label, lb, StringComparison.OrdinalIgnoreCase)) : null;
            if (ax == null && ay == null) return null;
            if (ax != null)
            {
                var p = o + gx * ax.Position;
                double sp = g.AxesX.Count > 1 ? g.AxesX.Zip(g.AxesX.Skip(1), (q, w) => w.Position - q.Position).Min() : 3000;
                return CutElevation(snap, $"PÓRTICO DO EIXO {ax.Label}", p, p + gy * 1000, p + gx * 1000, Math.Min(depth, sp / 2 - 50));
            }
            var p2 = o + gy * ay.Position;
            bool last = ay == g.AxesY.Last() && g.AxesY.Count > 1;
            return CutElevation(snap, $"ELEVAÇÃO DA FILA {ay.Label}", p2, p2 + gx * 1000, p2 + gy * (last ? 1000 : -1000), depth);
        }

        /// <summary>
        /// Desenho por solicitação: só as peças escolhidas (barras e/ou peças de ligação), em vista frontal (plano do
        /// conjunto) e lateral, justas ao desenho, cotadas e com chamadas. byPlane = true também gera a vista de cima.
        /// </summary>
        public static List<SheetView> SelectionViews(ModelSnapshot snap, IEnumerable<string> memberHandles, IEnumerable<string> partHandles, string title, bool small = false, V3? dirOverride = null, IEnumerable<string> contextParts = null, double pad = 400, int maxCallouts = 40, IEnumerable<V3> chainPoints = null, bool partialY = true, V3? sideOverride = null)
        {
            var res = new List<SheetView>();
            var hm = new HashSet<string>(memberHandles ?? new string[0]); var hp = new HashSet<string>(partHandles ?? new string[0]);
            var ms = snap.Members.Where(m => hm.Contains(m.Handle)).ToList();
            // as ligações das barras escolhidas entram junto quando TODAS as barras hospedeiras estão na seleção
            if (!small)
                foreach (var p in snap.Parts)
                {
                    var hs = (p.Data.Hosts ?? "").Split(',').Select(h => h.Trim()).Where(h => h.Length > 0).ToList();
                    if (hs.Count > 0 && hs.All(hm.Contains)) hp.Add(p.Handle);
                }
            var ps = snap.Parts.Where(p => hp.Contains(p.Handle)).ToList();
            if (ms.Count == 0 && ps.Count == 0) return res;
            V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1); V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);

            // centro e plano do conjunto
            V3 ctr;
            if (ps.Count > 0 && (small || ms.Count == 0)) { ConnBox(ps, out V3 lo, out V3 hi); ctr = (lo + hi) * 0.5; }
            else
            {
                double x0 = ms.Min(m => Math.Min(m.X1, m.X2)), x1 = ms.Max(m => Math.Max(m.X1, m.X2)), y0 = ms.Min(m => Math.Min(m.Y1, m.Y2)), y1 = ms.Max(m => Math.Max(m.Y1, m.Y2));
                double z0 = ms.Min(m => Math.Min(m.Z1, m.Z2)), z1 = ms.Max(m => Math.Max(m.Z1, m.Z2));
                ctr = new V3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            }
            V3 front = new V3(0, -1, 0), side = new V3(1, 0, 0);
            if (ms.Count > 0)
            {
                var main = ms.OrderByDescending(m => A(m).Dist(B(m))).First();
                V3 ax = (B(main) - A(main)).Unit;
                V3 bestD = new V3(0, 0, 1); double bs = -1;
                foreach (var m in ms) { var d = (B(m) - A(m)).Unit; double sn = ax.Cross(d).Len; if (sn > bs) { bs = sn; bestD = d; } }
                if (bs > 0.05) front = ax.Cross(bestD).Unit;
                else
                {
                    Draw2D.MemberFrame(A(main), B(main), main.Data.RotationDeg, out V3 fx, out V3 fy, out V3 fz);
                    front = Math.Abs(fx.Z) > 0.9 ? new V3(0, -1, 0) : fx;
                }
                if (front.X - 0.5 * front.Y + 0.1 * front.Z < 0) front = front * -1;
                side = Math.Abs(ax.Z) > 0.9 ? front.Cross(new V3(0, 0, 1)).Unit : ax;
                if (side.Len < 0.5) side = new V3(1, 0, 0);
            }
            if (dirOverride.HasValue && dirOverride.Value.Len > 0.5)
            {
                front = dirOverride.Value.Unit;
                side = Math.Abs(front.Z) > 0.9 ? new V3(1, 0, 0) : front.Cross(new V3(0, 0, 1)).Unit;
            }

            if (sideOverride.HasValue && sideOverride.Value.Len > 0.5) side = sideOverride.Value.Unit;

            double size = 0;
            SheetView Mk(string t, V3 dir)
            {
                var v = new SheetView { Title = t, Kind = ViewKind.Detalhe, Target = ctr, Dir = dir.Unit, OnlyMembers = new HashSet<string>(ms.Select(m => m.Handle)), OnlyParts = new HashSet<string>(ps.Select(p => p.Handle).Concat(contextParts ?? new string[0])) };
                v.Freeze.AddRange(CommonFreeze); v.Freeze.Add("HN_TELHAS"); v.Freeze.Add(Roles.LyTelhasFech);
                if (small && ps.Count > 0)
                {
                    // ligação: os perfis hospedeiros aparecem só em volta dela
                    ConnBox(ps, out V3 lo, out V3 hi);
                    double ext = Math.Max(300, (hi - lo).Len) + pad;
                    v.ModelW = ext; v.ModelH = ext; v.Clip = true; v.FrontClip = ext; v.BackClip = -ext;
                }
                else { v.ModelW = 1e7; v.ModelH = 1e7; }
                v.Prims = Draw2D.Render(snap, v, null, null, Settings.HiddenLines2D);
                if (v.Prims == null || v.Prims.Count == 0) return null;
                var bb = Draw2D.Bounds(v.Prims);
                size = Math.Max(size, Math.Max(bb[2] - bb[0], bb[3] - bb[1]));
                return v;
            }
            var vf = Mk(title + " — VISTA FRONTAL", front);
            var vs2 = Mk(title + " — VISTA LATERAL", side);
            foreach (var v in new[] { vf, vs2 })
            {
                if (v == null) continue;
                var bb = Draw2D.Bounds(v.Prims);
                v.DKind = size > 2500 ? DrawingKind.Peca : DrawingKind.Ligacao;
                v.Scale = ScaleStd.Pick(v.DKind, bb[2] - bb[0], bb[3] - bb[1]);
                res.Add(v);
            }
            // mesma escala nas duas vistas (a maior delas), anotação e janela justa
            if (res.Count > 0)
            {
                double sc = res.Max(v => v.Scale);
                foreach (var v in res)
                {
                    v.Scale = sc;
                    Annot2D.Tighten(v);
                    var vv = v;
                    List<Annot2D.Chain> Chains()
                    {
                        // cotas gerais: nós das barras (parciais, se forem poucos) e totais
                        var ch = new List<Annot2D.Chain>();
                        if (ms.Count == 0 || vv.Prims == null) return ch;
                        vv.BasisOf(out V3 r, out V3 u);
                        var bb = Draw2D.Bounds(vv.Prims);
                        List<double> Distinct(IEnumerable<double> src)
                        {
                            var o = new List<double>();
                            foreach (var q in src.OrderBy(q => q)) if (o.Count == 0 || q - o.Last() > 40) o.Add(q);
                            return o;
                        }
                        var xs = Distinct(ms.SelectMany(m => new[] { (A(m) - vv.Target).Dot(r), (B(m) - vv.Target).Dot(r) }).Where(q => q > bb[0] + 80 && q < bb[2] - 80));
                        var ys = Distinct(ms.SelectMany(m => new[] { (A(m) - vv.Target).Dot(u), (B(m) - vv.Target).Dot(u) }).Where(q => q > bb[1] + 80 && q < bb[3] - 80));
                        if (chainPoints != null)
                        {
                            // pontos de cota dados por quem pediu a vista (nós da treliça): a cadeia sai inteira sempre que
                            // o texto da cota couber entre as linhas de chamada no papel (9 mm), não importa quantos nós
                            xs = Distinct(chainPoints.Select(q => (q - vv.Target).Dot(r)).Where(q => q > bb[0] + 5 && q < bb[2] - 5));
                            double minGap = xs.Count > 1 ? xs.Zip(xs.Skip(1), (a, b) => b - a).Min() : double.MaxValue;
                            if (xs.Count >= 1 && minGap / vv.Scale >= 9) { xs.Insert(0, bb[0]); xs.Add(bb[2]); ch.Add(new Annot2D.Chain(0, xs, bb[1], false)); }
                        }
                        else if (xs.Count >= 1 && xs.Count <= 14) { xs.Insert(0, bb[0]); xs.Add(bb[2]); ch.Add(new Annot2D.Chain(0, xs, bb[1], false)); }
                        if (partialY && ys.Count >= 1 && ys.Count <= 4) { ys.Insert(0, bb[1]); ys.Add(bb[3]); ch.Add(new Annot2D.Chain(1, ys, bb[0], false)); }
                        ch.Add(new Annot2D.Chain(0, new List<double> { bb[0], bb[2] }, bb[1], true));
                        ch.Add(new Annot2D.Chain(1, new List<double> { bb[1], bb[3] }, bb[0], true));
                        return ch;
                    }
                    Annot2D.Build(snap, vv, maxCallouts, Chains());
                    vv.Reannotate = () => Annot2D.Build(snap, vv, maxCallouts, Chains());
                    // perfis: uma identificação por função e perfil
                    if (ms.Count > 0)
                    {
                        vv.BasisOf(out V3 r2, out V3 u2);
                        var seen = new HashSet<string>();
                        var wb = Draw2D.Bounds(vv.Prims);          // detalhe recortado: só identifica o que aparece na janela
                        foreach (var m in ms.OrderByDescending(x => A(x).Dist(B(x))))
                        {
                            V3 a = A(m) - vv.Target, b = B(m) - vv.Target;
                            double axx = a.Dot(r2), ay = a.Dot(u2), bx = b.Dot(r2), by = b.Dot(u2);
                            double len = Math.Sqrt((bx - axx) * (bx - axx) + (by - ay) * (by - ay));
                            if (len < 12 * sc) continue;                      // não cabe o texto ao longo da barra
                            double ang = Math.Atan2(by - ay, bx - axx);
                            if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
                            double lx = (axx + bx) / 2, ly = (ay + by) / 2;
                            if (lx < wb[0] || lx > wb[2] || ly < wb[1] || ly > wb[3])
                            {
                                // meio da barra fora da janela: identifica no trecho visível, se houver
                                if (!small) continue;
                                double t0 = 0, t1 = 1; bool any = false;
                                for (int q = 0; q <= 20; q++)
                                {
                                    double tx = axx + (bx - axx) * q / 20.0, ty = ay + (by - ay) * q / 20.0;
                                    if (tx < wb[0] || tx > wb[2] || ty < wb[1] || ty > wb[3]) continue;
                                    if (!any) { t0 = q / 20.0; any = true; }
                                    t1 = q / 20.0;
                                }
                                if (!any || (t1 - t0) * len < 10 * sc) continue;
                                lx = axx + (bx - axx) * (t0 + t1) / 2; ly = ay + (by - ay) * (t0 + t1) / 2;
                            }
                            if (!seen.Add(m.Data.Profile + "|" + Roles.Of(m.Data))) continue;
                            vv.Labels.Add(Tuple.Create(lx, ly, ang, m.Data.Profile.ToUpperInvariant().Replace(" ", "")));
                        }
                    }
                }
            }
            return res;
        }

        // ------------------------------------------------------------------ treliça: vista frontal + detalhe dos apoios

        static double SegDist(V3 p, V3 a, V3 b)
        {
            V3 d = b - a; double l2 = d.Dot(d);
            double t = l2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (p - a).Dot(d) / l2));
            return p.Dist(a + d * t);
        }

        static bool TrussRole(MemberSnap m)
        {
            string r = Roles.Of(m.Data);
            return r == Roles.BanzoSup || r == Roles.BanzoInf || r == Roles.Diagonal || r == Roles.Montante;
        }

        /// <summary>
        /// Barras da treliça à qual pertence a barra "handle": banzos, diagonais e montantes no mesmo plano vertical e
        /// ligados entre si (as treliças vizinhas e a continuação em outro vão apoiado separado não entram).
        /// "normal" = direção horizontal perpendicular ao plano.
        /// </summary>
        public static List<MemberSnap> TrussOf(ModelSnapshot snap, string handle, out V3 normal)
        {
            normal = new V3(1, 0, 0);
            var pick = snap.Members.FirstOrDefault(m => m.Handle == handle);
            if (pick == null || !TrussRole(pick)) return new List<MemberSnap>();
            V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1); V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);
            var cand = snap.Members.Where(TrussRole).ToList();
            // plano: da própria barra se ela não for vertical; senão, do banzo mais próximo
            V3 ax = B(pick) - A(pick); V3 h = new V3(ax.X, ax.Y, 0);
            if (h.Len < 0.05 * ax.Len)
            {
                var near = cand.Where(m => { var d = B(m) - A(m); return new V3(d.X, d.Y, 0).Len > 0.3 * d.Len; })
                               .OrderBy(m => Math.Min(SegDist(A(pick), A(m), B(m)), SegDist(B(pick), A(m), B(m)))).FirstOrDefault();
                if (near == null) return new List<MemberSnap> { pick };
                var d2 = B(near) - A(near); h = new V3(d2.X, d2.Y, 0);
            }
            h = h.Unit;
            V3 n = new V3(-h.Y, h.X, 0);
            if (n.X - 0.5 * n.Y < 0) n = n * -1;
            normal = n;
            V3 o = A(pick);
            var inPlane = cand.Where(m => Math.Abs((A(m) - o).Dot(n)) < 150 && Math.Abs((B(m) - o).Dot(n)) < 150).ToList();
            // ligadas: ponta de uma a menos de 450 mm do eixo de outra
            var got = new List<MemberSnap> { pick }; var left = inPlane.Where(m => m != pick).ToList();
            bool grew = true;
            while (grew && left.Count > 0)
            {
                grew = false;
                for (int i = left.Count - 1; i >= 0; i--)
                {
                    var m = left[i];
                    if (!got.Any(g => Math.Min(Math.Min(SegDist(A(m), A(g), B(g)), SegDist(B(m), A(g), B(g))), Math.Min(SegDist(A(g), A(m), B(m)), SegDist(B(g), A(m), B(m)))) < 450)) continue;
                    got.Add(m); left.RemoveAt(i); grew = true;
                }
            }
            return got;
        }

        /// <summary>
        /// Desenho por solicitação (HN_DES_TRELICA): vista frontal da treliça inteira (cotas dos painéis, alturas,
        /// inclinação, perfis) e o detalhe de cada ligação de apoio (frontal; lateral no primeiro apoio).
        /// </summary>
        public static List<SheetView> TrussViews(ModelSnapshot snap, string handle, out string msg)
        {
            msg = "";
            var res = new List<SheetView>();
            var ms = TrussOf(snap, handle, out V3 n);
            if (ms.Count < 3) { msg = "Clique um banzo, diagonal ou montante de uma treliça gerada pelo HN METAL DET."; return res; }
            V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1); V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);
            V3 along = new V3(0, 0, 1).Cross(n).Unit;
            V3 o = A(ms[0]);
            double s0 = ms.Min(m => Math.Min((A(m) - o).Dot(along), (B(m) - o).Dot(along))), s1 = ms.Max(m => Math.Max((A(m) - o).Dot(along), (B(m) - o).Dot(along)));
            double z0 = ms.Min(m => Math.Min(m.Z1, m.Z2)), z1 = ms.Max(m => Math.Max(m.Z1, m.Z2));
            string grp = ms.Select(m => (m.Data.Group ?? "").Split('·')[0].Trim()).FirstOrDefault(g => g.Length > 0 && g.Length <= 8) ?? "";
            string name = "TRELIÇA" + (grp.Length > 0 ? " " + grp : "");
            var hm = new HashSet<string>(ms.Select(m => m.Handle));

            // peças de apoio: ligações sem barra hospedeira da treliça... ou com hospedeira fora dela, junto das pontas
            // e dos apoios intermediários (qualquer peça a até 250 mm do plano e encostada na treliça por baixo/na ponta)
            bool Near(PartSnap p, double tol)
            {
                ConnBox(new[] { p }, out V3 lo, out V3 hi);
                V3 c = (lo + hi) * 0.5;
                if (Math.Abs((c - o).Dot(n)) > 260) return false;
                double sc = (c - o).Dot(along);
                return sc > s0 - tol && sc < s1 + tol && c.Z > z0 - tol && c.Z < z1 + tol;
            }
            bool IsCtx(PartSnap p) => p.Data.Kind == PartKind.Bloco || p.Data.ConnType == "CONCRETO";
            var sup = snap.Parts.Where(p => !IsCtx(p) && (p.Data.ConnType ?? "").StartsWith("APOIO_") && Near(p, 500)).ToList();
            // chapa de topo de pilar sob a treliça (galpão e cobertura sobre pilar metálico)
            sup.AddRange(snap.Parts.Where(p => p.Data.ConnType == ConnectionDefs.CapPlate && Near(p, 400) && !sup.Contains(p)));
            var supIds = new HashSet<string>(sup.Select(p => p.Data.ConnId));
            sup = snap.Parts.Where(p => supIds.Contains(p.Data.ConnId)).ToList();

            // ---- vista frontal da treliça inteira
            // cotas de painel: eixo de cada montante (as duas cantoneiras do montante dão o mesmo ponto)
            var nodePts = ms.Where(m => Roles.Of(m.Data) == Roles.Montante).Select(m => A(m).Z < B(m).Z ? A(m) : B(m)).ToList();
            var fv = SelectionViews(snap, hm, sup.Select(p => p.Handle), name, false, n, null, 400, 0, nodePts, false).FirstOrDefault();
            if (fv != null)
            {
                fv.Title = name + " — VISTA FRONTAL";
                var br = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
                var baseRe = fv.Reannotate;
                void Extras()
                {
                    fv.BasisOf(out V3 r, out V3 u);
                    double S = fv.Scale;
                    // inclinação do banzo superior (uma marca por água)
                    var seenS = new HashSet<int>();
                    var tops = ms.Where(m => Roles.Of(m.Data) == Roles.BanzoSup).OrderByDescending(m => A(m).Dist(B(m))).ToList();
                    foreach (var m in tops)
                    {
                        V3 a = A(m) - fv.Target, b = B(m) - fv.Target;
                        double ax = a.Dot(r), ay = a.Dot(u), bx = b.Dot(r), by = b.Dot(u);
                        if (Math.Abs(bx - ax) < 500) continue;
                        double sl = (by - ay) / (bx - ax);
                        if (Math.Abs(sl) < 0.005 || !seenS.Add(Math.Sign(sl))) continue;
                        fv.Marks.Add(Tuple.Create(ax + (bx - ax) * 0.3, ay + (by - ay) * 0.3 + 12 * S, "i = " + (Math.Abs(sl) * 100).ToString("0.#", br) + " %"));
                    }
                    // alturas entre eixos dos banzos: na ponta esquerda e no ponto mais alto
                    var bots = ms.Where(m => Roles.Of(m.Data) == Roles.BanzoInf).ToList();
                    if (tops.Count > 0 && bots.Count > 0)
                    {
                        var tp = tops.SelectMany(m => new[] { A(m) - fv.Target, B(m) - fv.Target }).Select(q => new[] { q.Dot(r), q.Dot(u) }).ToList();
                        double yb = bots.Average(m => ((A(m) + B(m)) * 0.5 - fv.Target).Dot(u));
                        var left = tp.OrderBy(q => q[0]).First(); var high = tp.OrderByDescending(q => q[1]).First();
                        fv.Dims.Add(new[] { left[0], yb, left[0], left[1], left[0] - 9 * S, 1.0 });
                        // fora a fora dos banzos, na ponta direita
                        double Depth(MemberSnap m) { var q = Catalog.Find(m.Data.Profile); return q == null ? 0 : (q.Shape == ShapeKind.U || q.Shape == ShapeKind.UD || q.Shape == ShapeKind.UE) ? q.Bf : q.D; }
                        var right = tp.OrderByDescending(q => q[0]).First();
                        double dT = Depth(tops[0]) / 2, dB = Depth(bots[0]) / 2;
                        fv.Dims.Add(new[] { right[0], yb - dB, right[0], right[1] + dT, right[0] + 9 * S, 1.0 });
                        if (Math.Abs(high[0] - left[0]) > 800 && high[1] - left[1] > 30)
                            fv.Dims.Add(new[] { high[0], yb, high[0], high[1], high[0] - 7 * S, 1.0 });
                    }
                }
                Extras();
                fv.Reannotate = () => { baseRe?.Invoke(); Extras(); };
                res.Add(fv);
            }

            // ---- nó típico (banzo × montante × diagonal), em cima e embaixo: solda e excentricidade
            res.AddRange(NodeDetails(snap, ms, n, name));
            if (fv != null)
            {
                var notes = TrussNotes(ms);
                // emendas de fábrica dos banzos: marca em cada tala e nota com a solução
                var talas = snap.Parts.Where(p => p.Data.ConnType == ChordSplice.ConnType && hm.Contains((p.Data.Hosts ?? "").Trim())).ToList();
                if (talas.Count > 0)
                {
                    notes.Add($"EMENDAS DE FÁBRICA DOS BANZOS ({talas.Count}): TOPO DO BANZO SOLDADO E {talas[0].Data.Spec.Split('—')[0].Trim().ToUpperInvariant()} POR DENTRO DA ALMA, FILETE EM TODO O CONTORNO.");
                    void AddSplices()
                    {
                        fv.BasisOf(out V3 r, out V3 u);
                        foreach (var t in talas)
                        {
                            if (!Draw2D.PartBox(t, out V3 lo, out V3 hi)) continue;
                            V3 c = (lo + hi) * 0.5 - fv.Target;
                            bool upper = c.Dot(u) > 0;
                            fv.Marks.Add(Tuple.Create(c.Dot(r) - 9 * fv.Scale, c.Dot(u) + (upper ? -11 : 6) * fv.Scale, "EMENDA"));
                        }
                    }
                    AddSplices();
                    var oldS = fv.Reannotate; fv.Reannotate = () => { oldS?.Invoke(); AddSplices(); };
                }
                if (notes.Count > 0)
                {
                    void AddNotes()
                    {
                        var bb = Draw2D.Bounds(fv.Prims);
                        double y = bb[3] + (18 + 7 * notes.Count) * fv.Scale;
                        foreach (var t in notes) { fv.Marks.Add(Tuple.Create(bb[0], y, t)); y -= 7 * fv.Scale; }
                    }
                    AddNotes();
                    var old = fv.Reannotate; fv.Reannotate = () => { old?.Invoke(); AddNotes(); };
                }
            }

            // ---- detalhes dos apoios, da esquerda para a direita na vista
            if (sup.Count == 0) { msg = "Não achei peças de apoio (chapa, chumbadores) junto desta treliça: saíram a vista frontal e os nós típicos, sem o detalhe do apoio."; return res; }
            V3 right = fv != null ? RightOf(fv) : along;
            var groups = sup.GroupBy(p => p.Data.ConnId).Select(g => { ConnBox(g, out V3 lo, out V3 hi); return new { Parts = g.ToList(), C = (lo + hi) * 0.5, Lo = lo, Hi = hi }; }).ToList();
            // ligações do mesmo apoio (ex.: duas chapas laterais) ficam no mesmo detalhe
            var clusters = new List<List<int>>();
            for (int i = 0; i < groups.Count; i++)
            {
                var cl = clusters.FirstOrDefault(c => c.Any(j => Math.Abs((groups[j].C - groups[i].C).Dot(along)) < 700));
                if (cl == null) clusters.Add(new List<int> { i }); else cl.Add(i);
            }
            clusters = clusters.OrderBy(c => (groups[c[0]].C - o).Dot(right)).ToList();
            for (int k = 0; k < clusters.Count; k++)
            {
                var ps = clusters[k].SelectMany(j => groups[j].Parts).ToList();
                ConnBox(ps, out V3 lo, out V3 hi);
                V3 c = (lo + hi) * 0.5;
                double rad = Math.Max(500, (hi - lo).Len * 0.75);
                // contexto: concreto e barras de apoio (pilar, viga) encostados
                var ctx = snap.Parts.Where(p => IsCtx(p)).Where(p =>
                {
                    ConnBox(new[] { p }, out V3 l2, out V3 h2);
                    return l2.X < hi.X + 60 && h2.X > lo.X - 60 && l2.Y < hi.Y + 60 && h2.Y > lo.Y - 60 && l2.Z < hi.Z + 60 && h2.Z > lo.Z - 60;
                }).Select(p => p.Handle).ToList();
                var mem = new HashSet<string>(hm);
                foreach (var m in snap.Members)
                {
                    if (hm.Contains(m.Handle)) continue;
                    string role = Roles.Of(m.Data);
                    bool supRole = role.StartsWith("Pilar") || role == Roles.Viga;
                    if (supRole && SegDist(c, A(m), B(m)) < rad) mem.Add(m.Handle);
                }
                string letter = ((char)('A' + k)).ToString();
                if (fv != null)
                {
                    fv.BasisOf(out V3 fr, out V3 fu);
                    // acima do banzo superior, na ponta do apoio (área livre do desenho)
                    double sc0 = (c - o).Dot(along);
                    var nearTop = ms.SelectMany(m => new[] { A(m), B(m) }).Where(q => Math.Abs((q - o).Dot(along) - sc0) < 700).ToList();
                    double yTop = nearTop.Count > 0 ? nearTop.Max(q => (q - fv.Target).Dot(fu)) : (hi - fv.Target).Dot(fu);
                    var mk = Tuple.Create((c - fv.Target).Dot(fr) - 12 * fv.Scale, yTop + 10 * fv.Scale, "APOIO " + letter);
                    fv.Marks.Add(mk);
                    var oldRe = fv.Reannotate; fv.Reannotate = () => { oldRe?.Invoke(); fv.Marks.Add(mk); };
                }
                // vista lateral: o observador fica DENTRO do vão, olhando para o apoio (a chapa aparece na frente do concreto)
                double mid = (s0 + s1) / 2;
                V3 eye = (c - o).Dot(along) < mid ? along : along * -1;
                var dv = SelectionViews(snap, mem, ps.Select(p => p.Handle), $"{name} — DETALHE DO APOIO {letter}", true, n, ctx, 350, 40, null, true, eye);
                for (int q = 0; q < dv.Count; q++)
                {
                    if (q == 1 && k > 0) break;                   // vista lateral só no primeiro apoio
                    dv[q].DKind = DrawingKind.Ligacao;
                    res.Add(dv[q]);
                }
            }
            return res;
        }

        static V3 RightOf(SheetView v) { v.BasisOf(out V3 r, out V3 u); return r; }

        /// <summary>Notas da treliça para o desenho: solda dos nós e contraflecha.</summary>
        public static List<string> TrussNotes(List<MemberSnap> ms)
        {
            var r = new List<string>();
            var chord = ms.FirstOrDefault(m => Roles.Of(m.Data) == Roles.BanzoInf) ?? ms.FirstOrDefault(m => Roles.Of(m.Data) == Roles.BanzoSup);
            var web = ms.FirstOrDefault(m => Roles.Of(m.Data) == Roles.Diagonal && Catalog.Find(m.Data.Profile)?.Shape == ShapeKind.L)
                      ?? ms.FirstOrDefault(m => Roles.Of(m.Data) == Roles.Montante && Catalog.Find(m.Data.Profile)?.Shape == ShapeKind.L);
            if (chord != null && web != null)
            {
                var w = TrussWeld.For(Catalog.Find(chord.Data.Profile), Catalog.Find(web.Data.Profile), Math.PI / 2, 5);
                r.Add($"NÓS: DIAGONAIS E MONTANTES SOLDADOS NAS ABAS DOS BANZOS, FILETE {w.Leg:0.#} mm EM TODO O CONTORNO DO CONTATO (TÍP.). VER DETALHE DO NÓ.");
            }
            double cf = ms.Select(m => m.Data.Camber).DefaultIfEmpty(0).Max();
            if (cf > 0) r.Add($"CONTRAFLECHA: {cf:0} mm NO MEIO DO VÃO (PARÁBOLA), DADA NA FABRICAÇÃO. AS COTAS SÃO DA TRELIÇA RETA.");
            return r;
        }

        /// <summary>
        /// Detalhe do nó típico soldado direto, um no banzo superior e um no inferior: montante inteiro até a alma do
        /// banzo, diagonal deslocada (excentricidade cotada), símbolo de solda em cada barra.
        /// </summary>
        static List<SheetView> NodeDetails(ModelSnapshot snap, List<MemberSnap> ms, V3 n, string name)
        {
            var res = new List<SheetView>();
            V3 A(MemberSnap m) => new V3(m.X1, m.Y1, m.Z1); V3 B(MemberSnap m) => new V3(m.X2, m.Y2, m.Z2);
            // montante comum (cantoneira ou Ue); os fechamentos e montantes com o perfil do banzo ficam de fora
            var chordProfs = new HashSet<string>(ms.Where(m => Roles.Of(m.Data) == Roles.BanzoSup || Roles.Of(m.Data) == Roles.BanzoInf).Select(m => m.Data.Profile));
            bool IsL(MemberSnap m) => !chordProfs.Contains(m.Data.Profile);
            var monts = ms.Where(m => Roles.Of(m.Data) == Roles.Montante && IsL(m)).ToList();
            var diags = ms.Where(m => Roles.Of(m.Data) == Roles.Diagonal).ToList();
            if (monts.Count == 0 || diags.Count == 0) return res;
            V3 along = new V3(0, 0, 1).Cross(n).Unit;
            // montante "do meio do primeiro quarto": nó comum, longe do apoio e da cumeeira
            var ordered = monts.OrderBy(m => A(m).Dot(along)).ToList();
            var mont = ordered[Math.Min(ordered.Count - 1, Math.Max(0, ordered.Count / 4))];
            V3 mLo = A(mont).Z < B(mont).Z ? A(mont) : B(mont), mHi = A(mont).Z < B(mont).Z ? B(mont) : A(mont);
            foreach (bool top in new[] { true, false })
            {
                V3 node = top ? mHi : mLo;
                string role = top ? Roles.BanzoSup : Roles.BanzoInf;
                var chord = ms.Where(m => Roles.Of(m.Data) == role).OrderBy(m => SegDist(node, A(m), B(m))).FirstOrDefault();
                // diagonal que chega neste nó: a ponta mais próxima, do mesmo lado (em cima / embaixo)
                var dg = diags.Select(d => new { d, e = A(d).Dist(node) < B(d).Dist(node) ? A(d) : B(d), o = A(d).Dist(node) < B(d).Dist(node) ? B(d) : A(d) })
                              .Where(x => Math.Abs((x.e - node).Dot(n)) < 200).OrderBy(x => x.e.Dist(node)).FirstOrDefault();
                if (chord == null || dg == null || dg.e.Dist(node) > 400) continue;
                var cp = Catalog.Find(chord.Data.Profile); var wp = Catalog.Find(dg.d.Data.Profile);
                double depth = cp == null ? 50 : (cp.Shape == ShapeKind.U || cp.Shape == ShapeKind.UD || cp.Shape == ShapeKind.UE) ? cp.Bf : cp.D;
                // eixo do banzo no nó e ponto de trabalho da diagonal sobre ele
                V3 ca = A(chord), cd = (B(chord) - A(chord)).Unit;
                V3 onChord = ca + cd * (node - ca).Dot(cd);
                V3 dd = (dg.o - dg.e).Unit;
                V3 nz = cd.Cross(n).Unit;                                  // perpendicular ao banzo, no plano
                double den = dd.Dot(nz);
                V3 wpnt = Math.Abs(den) < 1e-6 ? dg.e : dg.e + dd * ((onChord - dg.e).Dot(nz) / den);
                double ecc = Math.Abs((wpnt - onChord).Dot(cd));
                double theta = Math.Acos(Math.Max(-1, Math.Min(1, Math.Abs(dd.Dot(cd)))));

                var v = new SheetView { Title = $"{name} — NÓ TÍPICO DO BANZO {(top ? "SUPERIOR" : "INFERIOR")}", Kind = ViewKind.Detalhe, Target = onChord + (wpnt - onChord) * 0.5 + nz * ((top ? -1 : 1) * Math.Sign(nz.Z == 0 ? 1 : nz.Z) * 110),
                    Dir = n.Unit, ModelW = 620, ModelH = 480, Clip = true, FrontClip = 320, BackClip = -320,
                    OnlyMembers = new HashSet<string>(ms.Select(m => m.Handle)), OnlyParts = new HashSet<string>(), DKind = DrawingKind.Ligacao };
                v.Freeze.AddRange(CommonFreeze);
                v.Prims = Draw2D.Render(snap, v, null, null, Settings.HiddenLines2D);
                if (v.Prims == null || v.Prims.Count == 0) continue;
                v.Scale = 5;
                Annot2D.Tighten(v);
                var vv = v; var wMont = TrussWeld.For(cp, Catalog.Find(mont.Data.Profile), Math.PI / 2, 5); var wDiag = TrussWeld.For(cp, wp, theta, 5);
                void Build()
                {
                    vv.BasisOf(out V3 r, out V3 u);
                    var bb = Draw2D.Bounds(vv.Prims);
                    double X(V3 q) => (q - vv.Target).Dot(r); double Y(V3 q) => (q - vv.Target).Dot(u);
                    double xm = X(onChord), xw = X(wpnt), yc = Y(onChord);
                    // borda das abas do banzo (lado de dentro da treliça): onde começa o cordão
                    double yEdge = yc + (top ? -1 : 1) * depth / 2;
                    var chains = new List<Annot2D.Chain> { new Annot2D.Chain(0, new List<double> { Math.Min(xm, xw), Math.Max(xm, xw) }, top ? bb[3] : bb[1], false) };
                    Annot2D.Build(snap, vv, 0, chains);
                    // excentricidade: cota entre o eixo do montante e o ponto de trabalho da diagonal, do lado de fora do banzo
                    double yDim = yc + (top ? 1 : -1) * (depth / 2 + 9 * vv.Scale);
                    vv.Dims.RemoveAll(d => d[5] < 0.5 && Math.Abs(Math.Abs(d[2] - d[0]) - Math.Abs(xw - xm)) < 0.5);
                    vv.Dims.Add(new[] { Math.Min(xm, xw), yc, Math.Max(xm, xw), yc, yDim, 0.0 });
                    vv.Welds.Add(new[] { xm, yEdge, wMont.Leg, 1.0 });
                    vv.Welds.Add(new[] { xw + (xw - xm > 0 ? 1 : -1) * 0.0, yEdge, wDiag.Leg, 1.0 });
                    double ty = top ? bb[1] - 10 * vv.Scale : bb[3] + 22 * vv.Scale;
                    vv.Marks.Add(Tuple.Create(bb[0], ty, $"e = {ecc:0} mm (EXCENTRICIDADE DA DIAGONAL NO BANZO)"));
                    vv.Marks.Add(Tuple.Create(bb[0], ty - 7 * vv.Scale, "MONTANTE: " + wMont.Text));
                    vv.Marks.Add(Tuple.Create(bb[0], ty - 14 * vv.Scale, "DIAGONAL: " + wDiag.Text));
                }
                Build();
                v.Reannotate = Build;
                res.Add(v);
            }
            return res;
        }

        public static SheetSet Plan(ModelSnapshot snap, string format)
        {
            var set = new SheetSet { Format = format };
            var info = snap.Project.Info;
            set.Carimbo = new TitleBlock { Obra = info.Obra, Cliente = info.Cliente, Local = info.Local, Responsavel = info.Responsavel, Crea = info.Crea, Projeto = info.Numero };
            set.Notes = ProjectNotes.Build(snap);
            if (snap.Members.Count == 0) return set;

            var segs = snap.Members.Select(m => new[] { new V3(m.X1, m.Y1, m.Z1), new V3(m.X2, m.Y2, m.Z2) }).ToList();
            double x0 = segs.Min(s => Math.Min(s[0].X, s[1].X)), x1 = segs.Max(s => Math.Max(s[0].X, s[1].X));
            double y0 = segs.Min(s => Math.Min(s[0].Y, s[1].Y)), y1 = segs.Max(s => Math.Max(s[0].Y, s[1].Y));
            double z0 = segs.Min(s => Math.Min(s[0].Z, s[1].Z)), z1 = segs.Max(s => Math.Max(s[0].Z, s[1].Z));
            var grid = snap.Project.Grid;
            // estrutura principal: se há malha de eixos, as plantas e a perspectiva se limitam às peças na região dela
            // (uma peça perdida longe, ou outro modelo no mesmo desenho, não encolhe os desenhos)
            if (!grid.IsEmpty && grid.AxesX.Count > 0 && grid.AxesY.Count > 0)
            {
                double ga = grid.AngleDeg * Math.PI / 180;
                var ggx = new V3(Math.Cos(ga), Math.Sin(ga), 0); var ggy = new V3(-Math.Sin(ga), Math.Cos(ga), 0);
                var go = new V3(grid.OriginX, grid.OriginY, 0);
                double ax0 = grid.AxesX.Min(q => q.Position), ax1 = grid.AxesX.Max(q => q.Position), ay0 = grid.AxesY.Min(q => q.Position), ay1 = grid.AxesY.Max(q => q.Position);
                double mg = Math.Max(6000, 0.25 * Math.Max(ax1 - ax0, ay1 - ay0));
                var inl = segs.Where(sg =>
                {
                    var md = (sg[0] + sg[1]) * 0.5 - go;
                    double u_ = md.Dot(ggx), w_ = md.Dot(ggy);
                    return u_ >= ax0 - mg && u_ <= ax1 + mg && w_ >= ay0 - mg && w_ <= ay1 + mg;
                }).ToList();
                if (inl.Count >= 0.5 * segs.Count && inl.Count < segs.Count)
                {
                    x0 = inl.Min(q => Math.Min(q[0].X, q[1].X)); x1 = inl.Max(q => Math.Max(q[0].X, q[1].X));
                    y0 = inl.Min(q => Math.Min(q[0].Y, q[1].Y)); y1 = inl.Max(q => Math.Max(q[0].Y, q[1].Y));
                    z0 = inl.Min(q => Math.Min(q[0].Z, q[1].Z)); z1 = inl.Max(q => Math.Max(q[0].Z, q[1].Z));
                }
            }
            double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, cz = (z0 + z1) / 2;
            double gm = grid.IsEmpty ? 1500 : grid.Extension + grid.BubbleDiameter * 1.5;
            var usable = SheetFormats.Usable(format);
            double uw = usable[2] - usable[0], uh = usable[3] - usable[1];
            var common = new List<string> { "HN_REF_NIVEIS", "HN_REF_VERTICAIS", "HN_REF_TEXTO", "HN_UNIFILAR" };
            var levels = snap.Project.LevelsSorted;

            SheetView MakeView(string title, ViewKind k, V3 target, V3 dir, double w, double h, bool clip = false, double front = 0, double back = 0)
            {
                var v = new SheetView { Title = title, Kind = k, Target = target, Dir = dir.Unit, ModelW = w, ModelH = h, Clip = clip, FrontClip = front, BackClip = back };
                v.Freeze.AddRange(common);
                Project(v, segs);
                return v;
            }

            // ---------------- 1. locação + detalhes de base
            var pages = new List<SheetPage>();
            var loc = MakeView("PLANTA DE LOCAÇÃO DOS PILARES E CHUMBADORES", ViewKind.Locacao, new V3(cx, cy, z0), new V3(0, 0, 1),
                x1 - x0 + 2 * gm, y1 - y0 + 2 * gm, true, 1200, -1500);
            loc.Freeze.Add("HN_TELHAS");
            loc.DKind = DrawingKind.Locacao;
            loc.Scale = ScaleStd.Pick(DrawingKind.Locacao, loc.ModelW, loc.ModelH, uw * 0.62, uh * 0.88);
            if (Settings.Views2D)
            {
                // desenho e anotações antes de arrumar a folha (a coluna de chamadas ocupa espaço à direita)
                try { loc.Prims = Draw2D.Render(snap, loc); Annot2D.Build(snap, loc, 12); loc.Reannotate = () => Annot2D.Build(snap, loc, 12); } catch { loc.Prims = null; }
            }
            var p1 = new SheetPage { Title = "LOCAÇÃO DOS PILARES E DETALHES DE BASE" };
            p1.Views.Add(loc);
            p1.Views.AddRange(Details(snap, segs, ConnectionDefs.BasePlate, common, uw, uh));
            // modelo sem pilar nem placa de base (só vigas, uma escada, uma treliça solta): não há o que locar
            if (snap.Members.Any(m => m.Data.Kind == MemberKind.Pilar) || p1.Views.Count > 1) pages.Add(p1);

            // ---------------- 2. cobertura
            var cob = MakeView("PLANTA DE COBERTURA", ViewKind.Cobertura, new V3(cx, cy, z1), new V3(0, 0, 1), x1 - x0 + 2 * gm, y1 - y0 + 2 * gm);
            cob.Freeze.Add("HN_TELHAS");
            cob.DKind = DrawingKind.Planta;
            cob.Scale = ScaleStd.Pick(DrawingKind.Planta, cob.ModelW, cob.ModelH, uw * 0.95, uh * 0.95);
            // planta de eixos: só a malha cotada (disponível no HN_DESENHO)
            if (!grid.IsEmpty)
            {
                var ex = new SheetView { Title = "PLANTA DE EIXOS", Kind = ViewKind.Locacao, DKind = DrawingKind.Eixos, AxesOnly = true, Target = new V3(cx, cy, z0), Dir = new V3(0, 0, 1),
                    ModelW = x1 - x0 + 2 * gm, ModelH = y1 - y0 + 2 * gm, Prims = new List<Prim2D>() };
                ex.Scale = ScaleStd.Pick(DrawingKind.Eixos, ex.ModelW, ex.ModelH, uw * 0.95, uh * 0.95);
                set.Extras.Add(ex);
            }
            pages.Add(new SheetPage { Title = "PLANTA DE COBERTURA", Views = { cob } });

            // ---------------- 3. pórticos (eixos numerados), agrupando os iguais
            var frames = new List<SheetView>();
            if (!grid.IsEmpty && grid.AxesX.Count > 0)
            {
                double ang = grid.AngleDeg * Math.PI / 180;
                var gx = new V3(Math.Cos(ang), Math.Sin(ang), 0);
                var spacing = grid.AxesX.Count > 1 ? grid.AxesX.Zip(grid.AxesX.Skip(1), (a, b) => b.Position - a.Position).Min() : 3000;
                double half = Math.Min(600, spacing / 2 - 50);
                var groups = new List<Tuple<string, List<string>, SheetView>>();
                foreach (var ax in grid.AxesX)
                {
                    var t = new V3(grid.OriginX, grid.OriginY, 0) + gx * ax.Position;
                    var target = new V3(t.X, t.Y, cz) + new V3(-gx.Y, gx.X, 0) * ((y0 + y1) / 2 - (t.Y));
                    var v = MakeView("", ViewKind.Portico, new V3(t.X, cy, cz), gx, y1 - y0 + 1600, z1 - z0 + 1200, true, half, -half);
                    FitElevation(v, segs);
                    if (v.Lines.Count == 0) continue;            // eixo sem estrutura (outra parte do desenho)
                    string sig = string.Join("|", v.Lines.Select(l => $"{Math.Round(l[0] / 10)},{Math.Round(l[1] / 10)},{Math.Round(l[2] / 10)},{Math.Round(l[3] / 10)}").OrderBy(s => s));
                    var g = groups.FirstOrDefault(x => x.Item1 == sig);
                    if (g == null) groups.Add(Tuple.Create(sig, new List<string> { ax.Label }, v));
                    else g.Item2.Add(ax.Label);
                }
                foreach (var g in groups)
                {
                    var v = g.Item3;
                    v.Title = g.Item2.Count == 1 ? $"PÓRTICO DO EIXO {g.Item2[0]}" : $"PÓRTICO DOS EIXOS {string.Join(", ", g.Item2)} (TÍPICO)";
                    AddAxesAndLevels(v, grid, levels, true);
                    AddLabels(v, snap, half);
                    frames.Add(v);
                }
            }
            if (frames.Count > 0)
            {
                double s = ElevScale(frames, uw, uh);
                foreach (var f in frames) f.Scale = s;
                pages.AddRange(Pack("PÓRTICOS", frames, usable));
            }

            // ---------------- 4. filas (eixos com letra)
            var rows = new List<SheetView>();
            if (!grid.IsEmpty && grid.AxesY.Count > 0)
            {
                double ang = grid.AngleDeg * Math.PI / 180;
                var gy = new V3(-Math.Sin(ang), Math.Cos(ang), 0);
                for (int i = 0; i < grid.AxesY.Count; i++)
                {
                    var ay = grid.AxesY[i];
                    var t = new V3(grid.OriginX, grid.OriginY, 0) + gy * ay.Position;
                    bool last = i == grid.AxesY.Count - 1 && grid.AxesY.Count > 1;
                    var dir = last ? gy : gy * -1;
                    var v = MakeView($"ELEVAÇÃO DA FILA {ay.Label}", ViewKind.Fila, new V3(cx, t.Y, cz), dir, x1 - x0 + 1600, z1 - z0 + 1200, true, 600, -600);
                    FitElevation(v, segs);
                    if (v.Lines.Count == 0) continue;
                    v.Freeze.Add("HN_TELHAS");
                    AddAxesAndLevels(v, grid, levels, false);
                    AddLabels(v, snap, 600);
                    rows.Add(v);
                }
                double s = ElevScale(rows, uw, uh);
                foreach (var f in rows) f.Scale = s;
                pages.AddRange(Pack("ELEVAÇÕES LATERAIS", rows, usable));
            }

            // ---------------- 5. detalhes de ligações
            var det = new List<SheetView>();
            foreach (var t in new[] { ConnectionDefs.EndPlate, ConnectionDefs.BeamBeam, ConnectionDefs.Ridge, ConnectionDefs.CapPlate, ConnectionDefs.PurlinCleat, ConnectionDefs.KneeBrace, ConnectionDefs.GirtCleat, ConnectionDefs.Gusset,
                                     ConnectionDefs.Splice, ConnectionDefs.SpliceL, ConnectionDefs.SpliceTube, ConnectionDefs.Bracket, ConnectionDefs.TubePlate, ConnectionDefs.Insert, ConnectionDefs.FlangePlates,
                                     ConnectionDefs.StubBracket, ConnectionDefs.BeamOnConcrete, ConnectionDefs.Flange, ConnectionDefs.RodWeb })
                det.AddRange(Details(snap, segs, t, common, uw, uh));
            if (det.Count > 0) pages.AddRange(Pack("DETALHES DE LIGAÇÕES", det, usable));

            // ---------------- 6. isométrica + lista de material
            var iso = MakeView("PERSPECTIVA ISOMÉTRICA", ViewKind.Iso, new V3(cx, cy, cz), new V3(-1, -1, 1), 0, 0);
            double minx = iso.Lines.Count > 0 ? iso.Lines.Min(l => Math.Min(l[0], l[2])) : -1000, maxx = iso.Lines.Count > 0 ? iso.Lines.Max(l => Math.Max(l[0], l[2])) : 1000;
            double miny = iso.Lines.Count > 0 ? iso.Lines.Min(l => Math.Min(l[1], l[3])) : -1000, maxy = iso.Lines.Count > 0 ? iso.Lines.Max(l => Math.Max(l[1], l[3])) : 1000;
            iso.ModelW = (maxx - minx) * 1.1 + 1000; iso.ModelH = (maxy - miny) * 1.1 + 1000;
            iso.Freeze.Add("HN_EIXOS"); iso.Freeze.Add("HN_EIXOS_TEXTO");
            iso.DKind = DrawingKind.Perspectiva;
            iso.Scale = FitScale(iso.ModelW, iso.ModelH, uw * 0.55, uh * 0.9, 50);
            iso.PaperX = usable[0] + uw * 0.28; iso.PaperY = usable[1] + uh / 2;
            pages.Add(new SheetPage { Title = "PERSPECTIVA E LISTA DE MATERIAL", Views = { iso }, Bom = true });

            // ---------------- 7. peças: cada treliça, pilar e viga em planta (pano superior), frente e lateral
            if (Settings.Views2D)
            {
                var iso2 = pages.Last();
                pages.Remove(iso2);
                pages.AddRange(Pieces(snap, usable, common));
                try { var pl = PlateSketches(snap); if (pl.Count > 0) pages.AddRange(Pack("CROQUIS DE CHAPAS", pl, usable)); } catch { }
                pages.Add(iso2);
            }

            // posições das vistas que ainda não têm
            foreach (var p in pages.Where(p => p.Views.Any(v => v.PaperX == 0)).ToList())
            {
                var sobra = Layout(p, usable);
                // o que não coube ao lado da vista principal vai para uma folha de continuação (nunca sobre as notas)
                if (sobra.Count > 0)
                {
                    foreach (var v in sobra) p.Views.Remove(v);
                    var cont = Pack(p.Title + " (CONT.)", sobra, usable);
                    for (int i = 1; i < cont.Count; i++) cont[i].Title = p.Title + " (CONT.)";
                    pages.InsertRange(pages.IndexOf(p) + 1, cont);
                }
            }

            // vistas 2D próprias (projeção + hachura) para todas as vistas
            if (Settings.Views2D)
                foreach (var v in pages.SelectMany(p => p.Views))
                    if (v.Prims == null)
                    {
                        try
                        {
                            v.Prims = Draw2D.Render(snap, v);
                            if (v.Kind == ViewKind.Detalhe || v.Kind == ViewKind.Locacao)
                            {
                                Annot2D.Build(snap, v, v.Kind == ViewKind.Locacao ? 12 : 40);
                                var vv = v; vv.Reannotate = () => Annot2D.Build(snap, vv, vv.Kind == ViewKind.Locacao ? 12 : 40);
                            }
                        }
                        catch { v.Prims = null; }
                    }

            // tipo de desenho das vistas gerais (escala padrão e grupo no HN_DESENHO)
            foreach (var v in pages.SelectMany(p => p.Views))
            {
                if (v.Kind == ViewKind.Portico || v.Kind == ViewKind.Fila) v.DKind = DrawingKind.Elevacao;
                else if (v.Kind == ViewKind.Cobertura) v.DKind = DrawingKind.Planta;
                else if (v.Kind == ViewKind.Iso) v.DKind = DrawingKind.Perspectiva;
            }
            // numeração
            SheetFormats.Size(format, out double W, out double H);
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].Index = i + 1; pages[i].Total = pages.Count; pages[i].Format = format; pages[i].W = W; pages[i].H = H;
                pages[i].Number = $"{i + 1:00}";
            }
            set.Pages = pages;
            return set;
        }

        /// <summary>Caixa (mundo) das peças de uma ligação, a partir da origem e da caixa local de cada peça.</summary>
        static void ConnBox(IEnumerable<PartSnap> ps, out V3 lo, out V3 hi)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
            void Acc(double x, double y, double z) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); z0 = Math.Min(z0, z); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); z1 = Math.Max(z1, z); }
            foreach (var p in ps)
            {
                // forma gravada: caixa exata (a origem da peça pode estar longe do sólido)
                if (Draw2D.PartBox(p, out V3 bl, out V3 bh)) { Acc(bl.X, bl.Y, bl.Z); Acc(bh.X, bh.Y, bh.Z); continue; }
                Acc(p.X, p.Y, p.Z);
                if (p.M == null || p.M.Length < 12 || p.LocalMin == null || p.LocalMax == null) continue;
                for (int i = 0; i < 8; i++)
                {
                    double lx = (i & 1) == 0 ? p.LocalMin[0] : p.LocalMax[0], ly = (i & 2) == 0 ? p.LocalMin[1] : p.LocalMax[1], lz = (i & 4) == 0 ? p.LocalMin[2] : p.LocalMax[2];
                    Acc(p.M[0] * lx + p.M[1] * ly + p.M[2] * lz + p.M[3], p.M[4] * lx + p.M[5] * ly + p.M[6] * lz + p.M[7], p.M[8] * lx + p.M[9] * ly + p.M[10] * lz + p.M[11]);
                }
            }
            lo = new V3(x0, y0, z0); hi = new V3(x1, y1, z1);
        }

        /// <summary>
        /// Detalhe típico de cada tipo de ligação, em escala grande (1/5 ou 1/10), sempre com vista complementar:
        /// elevação + corte pela barra (chapa de frente com a furação), planta + duas elevações na placa de base.
        /// Os eixos das vistas seguem as barras da ligação (não os eixos do mundo).
        /// </summary>
        static List<SheetView> Details(ModelSnapshot snap, List<V3[]> segs, string type, List<string> common, double uw = 700, double uh = 500, string onlyConn = null)
        {
            var list = new List<SheetView>();
            var main = snap.Parts.FirstOrDefault(p => p.Data.ConnType == type && p.Data.Params.Length > 3 && p.Data.Hosts.Length > 0 && (onlyConn == null || p.Data.ConnId == onlyConn));
            if (main == null) return list;
            int count = onlyConn != null ? 1 : snap.Parts.Where(p => p.Data.ConnType == type && p.Data.Params.Length > 3 && p.Data.Hosts.Length > 0).Select(p => p.Data.ConnId).Distinct().Count();
            var prm = ConnParams.Parse(main.Data.Params);
            var o = new V3(main.X, main.Y, main.Z);
            string name = ConnectionDefs.TitleOf(type).ToUpperInvariant();
            string qty = count > 1 ? $" — {count} UNID. (TÍPICO)" : "";
            var infoLines = DetailInfo(type, prm);
            var members = snap.Members.ToDictionary(m => m.Handle);
            var hosts = main.Data.Hosts.Split(',').Select(h => h.Trim()).Where(members.ContainsKey).Select(h => members[h]).ToList();
            var connParts = snap.Parts.Where(p => p.Data.ConnId == main.Data.ConnId).ToList();
            ConnBox(connParts, out V3 lo, out V3 hi);
            V3 ctr = (lo + hi) * 0.5;
            double ext = Math.Max(300, (hi - lo).Len) + 500;
            var onlyP = new HashSet<string>(connParts.Select(p => p.Handle));
            var onlyM = new HashSet<string>(hosts.Select(m => m.Handle));
            bool Vert(MemberSnap m) => Math.Abs(m.Z2 - m.Z1) > 0.9 * new V3(m.X2 - m.X1, m.Y2 - m.Y1, m.Z2 - m.Z1).Len;
            void Frame(MemberSnap m, out V3 x, out V3 y, out V3 z) => Draw2D.MemberFrame(new V3(m.X1, m.Y1, m.Z1), new V3(m.X2, m.Y2, m.Z2), m.Data.RotationDeg, out x, out y, out z);

            SheetView V(string t, V3 dir, double w, double h, double depth)
            {
                if (dir.Len < 0.5) dir = new V3(1, 0, 0);
                var v = new SheetView { Title = t, Kind = ViewKind.Detalhe, Target = ctr, Dir = dir.Unit, ModelW = w, ModelH = h, Clip = true, FrontClip = depth, BackClip = -depth, ConnType = type, OnlyParts = onlyP, OnlyMembers = onlyM };
                v.Freeze.AddRange(common); v.Freeze.Add("HN_TELHAS"); v.Freeze.Add("HN_EIXOS"); v.Freeze.Add("HN_EIXOS_TEXTO");
                Project(v, segs);
                return v;
            }
            var views = new List<SheetView>();
            switch (type)
            {
                case ConnectionDefs.BasePlate:
                {
                    var col = hosts.FirstOrDefault(Vert) ?? hosts.FirstOrDefault();
                    V3 cx = new V3(1, 0, 0), cy = new V3(0, 1, 0);
                    if (col != null) { Frame(col, out V3 fx, out V3 fy, out V3 fz); cx = new V3(fx.X, fx.Y, 0); cy = new V3(fy.X, fy.Y, 0); if (cx.Len < 0.5) cx = new V3(1, 0, 0); if (cy.Len < 0.5) cy = new V3(0, 1, 0); }
                    double B = prm.Num("B", 300), L = prm.Num("L", 400);
                    double wp = Math.Max(B, L) + 250;
                    var vp = V($"{name} — PLANTA{qty}", new V3(0, 0, 1), wp, wp, ext);
                    vp.Target = new V3(o.X, o.Y, o.Z + prm.Num("t", 20));
                    vp.FrontClip = 150; vp.BackClip = -ext;              // corta o pilar logo acima da placa
                    var e1 = V($"{name} — ELEVAÇÃO FRONTAL", cx.Unit, wp, (hi.Z - lo.Z) + 500, ext);
                    var e2 = V($"{name} — ELEVAÇÃO LATERAL", cy.Unit, wp, (hi.Z - lo.Z) + 500, ext);
                    e1.Target = e2.Target = new V3(o.X, o.Y, (lo.Z + hi.Z) / 2 + 150);
                    vp.Info = infoLines;
                    views.Add(vp); views.Add(e1); views.Add(e2);
                    break;
                }
                case ConnectionDefs.EndPlate:
                case ConnectionDefs.BeamBeam:
                case ConnectionDefs.Ridge:
                case ConnectionDefs.CapPlate:
                case ConnectionDefs.Splice: case ConnectionDefs.SpliceL: case ConnectionDefs.SpliceTube:      // 2.2: elevação + corte pela peça
                case ConnectionDefs.Bracket: case ConnectionDefs.TubePlate: case ConnectionDefs.Insert: case ConnectionDefs.FlangePlates:
                case ConnectionDefs.StubBracket: case ConnectionDefs.BeamOnConcrete: case ConnectionDefs.Flange:      // 2.11
                {
                    var beam = hosts.FirstOrDefault(m => !Vert(m)) ?? hosts.FirstOrDefault();
                    if (beam == null) return list;
                    Frame(beam, out V3 bx, out V3 by, out V3 bz);
                    if (Math.Abs(bx.Z) > 0.7) bx = by;                          // garante olhar a alma na horizontal
                    // corte: câmera do lado da viga, olhando a chapa
                    V3 far = new V3(beam.X1, beam.Y1, beam.Z1).Dist(o) > new V3(beam.X2, beam.Y2, beam.Z2).Dist(o) ? new V3(beam.X1, beam.Y1, beam.Z1) : new V3(beam.X2, beam.Y2, beam.Z2);
                    V3 toBeam = (far - o); toBeam = new V3(toBeam.X, toBeam.Y, type == ConnectionDefs.CapPlate ? 0 : toBeam.Z);
                    var v1 = V($"{name} — ELEVAÇÃO{qty}", bx, ext, ext, ext);
                    var v2 = V($"{name} — CORTE A-A", toBeam.Len > 1 ? toBeam : bz, ext, ext, ext);
                    v2.FrontClip = 120; v2.BackClip = -ext;
                    v1.Info = infoLines;
                    views.Add(v1); views.Add(v2);
                    break;
                }
                case ConnectionDefs.PurlinCleat:
                case ConnectionDefs.GirtCleat:
                case ConnectionDefs.KneeBrace:
                case ConnectionDefs.Gusset:
                case ConnectionDefs.RodWeb:          // corrente na alma da terça: entrou na lista na 2.15.2, mas faltava aqui
                {
                    // barra apoiada (terça/longarina) e apoio (banzo/viga/pilar)
                    var sup = hosts.FirstOrDefault(m => { var r = Roles.Of(m.Data); return r == Roles.Terca || r == Roles.Longarina || r == Roles.Frechal; }) ?? hosts.LastOrDefault();
                    if (sup == null) return list;
                    Frame(sup, out V3 sx, out V3 sy, out V3 sz);
                    if (Math.Abs(sx.Z) > 0.7) sx = new V3(sz.Y, -sz.X, 0);
                    string t1 = type == ConnectionDefs.KneeBrace ? "VISTA FRONTAL" : "VISTA PELA TERÇA";
                    string t2 = type == ConnectionDefs.KneeBrace ? "VISTA LATERAL (CHAPA NO BANZO)" : "VISTA LATERAL";
                    var v1 = V($"{name} — {t1}{qty}", type == ConnectionDefs.KneeBrace ? sx : sz, ext, ext, ext);
                    var v2 = V($"{name} — {t2}", type == ConnectionDefs.KneeBrace ? sz : sx, ext, ext, ext);
                    if (type == ConnectionDefs.PurlinCleat || type == ConnectionDefs.GirtCleat) { v1.FrontClip = 200; v1.BackClip = -200; }
                    v1.Info = infoLines;
                    views.Add(v1); views.Add(v2);
                    break;
                }
            }
            if (views.Count == 0) return list;
            // render, janela justa, escala grande comum às vistas do detalhe e anotação
            foreach (var v in views) { v.Prims = Draw2D.Render(snap, v); }
            views.RemoveAll(v => v.Prims == null || v.Prims.Count == 0);
            if (views.Count == 0) return list;
            double mw = views.Max(v => { var b = Draw2D.Bounds(v.Prims); return b[2] - b[0]; });
            double mh = views.Max(v => { var b = Draw2D.Bounds(v.Prims); return b[3] - b[1]; });
            double sc = ScaleStd.Pick(DrawingKind.Ligacao, mw, mh, uw * 0.40, uh * 0.42);
            foreach (var v in views)
            {
                v.Scale = sc; v.DKind = DrawingKind.Ligacao;
                Annot2D.Tighten(v);
                if (type == ConnectionDefs.BasePlate && Math.Abs(v.Dir.Z) < 0.3)
                {
                    // níveis: base da placa e topo do bloco (cota real do projeto)
                    v.Levels.Add(Tuple.Create("BASE DA PLACA", o.Z - v.Target.Z));
                    double gr = prm.Num("graute");
                    if (gr > 1) v.Levels.Add(Tuple.Create("TOPO DO BLOCO", o.Z - gr - v.Target.Z));
                }
                Annot2D.Build(snap, v, 40);
                var vv = v; vv.Reannotate = () => Annot2D.Build(snap, vv, 40);
            }
            list.AddRange(views);
            if (type == ConnectionDefs.BasePlate)
            {
                var g = AnchorTemplate(snap, connParts, prm, o, sc);
                if (g != null) list.Add(g);
            }
            return list;
        }

        /// <summary>
        /// Gabarito de montagem dos chumbadores (chapa fina com os furos na posição exata e entalhes nos eixos do
        /// pilar), desenhado em planta na escala do detalhe. Não existe no modelo: as primitivas são geradas aqui.
        /// </summary>
        static SheetView AnchorTemplate(ModelSnapshot snap, List<PartSnap> connParts, ConnParams prm, V3 o, double sc)
        {
            var anchors = connParts.Where(p => p.Data.Kind == PartKind.Chumbador).ToList();
            if (anchors.Count == 0) return null;
            var a = Catalog.FindAnchor(prm["chumb"]);
            double dA = a?.D ?? 19.05, hole = Math.Ceiling(dA + 3);
            var v = new SheetView { Title = "GABARITO DOS CHUMBADORES (MONTAGEM)", Kind = ViewKind.Detalhe, Target = o, Dir = new V3(0, 0, 1), Scale = sc };
            v.BasisOf(out V3 r, out V3 u);
            var pts = anchors.Select(p => { var d = new V3(p.X, p.Y, o.Z) - o; return new[] { Math.Round(d.Dot(r), 1), Math.Round(d.Dot(u), 1) }; })
                             .GroupBy(q => q[0] + "|" + q[1]).Select(gq => gq.First()).ToList();
            double ex = Math.Max(90, prm.Num("ex") + 30);
            double x0 = pts.Min(q => q[0]) - ex, x1 = pts.Max(q => q[0]) + ex, y0 = pts.Min(q => q[1]) - ex, y1 = pts.Max(q => q[1]) + ex;
            x0 = Math.Min(x0, -prm.Num("L") / 2 - 30); x1 = Math.Max(x1, prm.Num("L") / 2 + 30);
            y0 = Math.Min(y0, -prm.Num("B") / 2 - 30); y1 = Math.Max(y1, prm.Num("B") / 2 + 30);
            byte[] gray = { 150, 150, 150 };
            v.Prims = new List<Prim2D>
            {
                new Prim2D { Kind = 0, Pts = new[] { x0, y0, x1, y0, x1, y1, x0, y1 }, Fill = Fill2D.Tint, Rgb = gray, Src = "gabarito" },
            };
            foreach (var q in pts) v.Prims.Add(new Prim2D { Kind = 2, Pts = new[] { q[0], q[1] }, R = hole / 2, Rgb = gray, Src = "gabarito" });
            // entalhes nos eixos do pilar (alinham o gabarito com os eixos da obra)
            double nk = 15;
            foreach (var l in new[] { new[] { 0, y1, 0, y1 - nk }, new[] { 0, y0, 0, y0 + nk }, new[] { x0, 0, x0 + nk, 0 }, new[] { x1, 0, x1 - nk, 0 } })
                v.Prims.Add(new Prim2D { Kind = 1, Pts = l, Rgb = new byte[] { 30, 30, 30 } });
            double gw = Math.Round(x1 - x0), gh = Math.Round(y1 - y0);
            v.ModelW = gw + 8 * sc; v.ModelH = gh + 8 * sc;
            var xs = new List<double> { x0, x1 }; xs.AddRange(pts.Select(q => q[0]));
            var ys = new List<double> { y0, y1 }; ys.AddRange(pts.Select(q => q[1]));
            var chains = new List<Annot2D.Chain>
            {
                new Annot2D.Chain(0, xs, y0, false), new Annot2D.Chain(1, ys, x0, false),
                new Annot2D.Chain(0, new List<double> { x0, x1 }, y0, true), new Annot2D.Chain(1, new List<double> { y0, y1 }, x0, true),
            };
            var ci = CultureInfo.GetCultureInfo("pt-BR");
            // pontos das chamadas fora das linhas de centro e das bordas (a linha de chamada não some sobre elas)
            var hq = pts.OrderByDescending(q => q[0] + q[1]).First();
            v.Callouts.Add(Tuple.Create(x1 - 60, y0 + 60, $"GABARITO CH 6,3 × {gw.ToString("0", ci)} × {gh.ToString("0", ci)}"));
            v.Callouts.Add(Tuple.Create(hq[0] + hole * 0.35, hq[1] + hole * 0.35, $"{pts.Count} × FURO Ø{hole.ToString("0", ci)} (Ø CHUMB. + 3)"));
            v.Callouts.Add(Tuple.Create(3.0, y1 - nk * 0.8, "ENTALHE = EIXO DO PILAR"));
            v.Info.Add("Fixar os chumbadores com porca dos dois lados antes da concretagem.");
            v.Info.Add("Conferir eixos e nível; retirar após a cura (reaproveitável).");
            Annot2D.Build(snap, v, 0, chains);
            return v;
        }

        static List<string> DetailInfo(string type, ConnParams p)
        {
            var ci = CultureInfo.GetCultureInfo("pt-BR");
            string N(string k) => p.Num(k).ToString("0.#", ci);
            switch (type)
            {
                case ConnectionDefs.BasePlate:
                    var a = Catalog.FindAnchor(p["chumb"]);
                    bool std = p["furo"].StartsWith("Padr");
                    return new List<string>
                    {
                        $"Placa {N("B")} × {N("L")} × {N("t")} mm (ASTM A36)",
                        $"{ConnectionDefs.AnchorCount(p)} chumbadores Ø {p["chumb"]} tipo {p["tipo"]}, L = {N("comp")} mm (ASTM F1554 Gr.36)",
                        $"Bordas: ex = {N("ex")} · ey = {N("ey")} mm",
                        std ? $"Furos Ø {(a != null ? (a.D + 1.5).ToString("0.#", ci) : "?")} mm" : $"Furos Ø {a?.HoleInPlate.ToString("0", ci)} mm + arruela de chapa {a?.WasherSide.ToString("0", ci)} × {a?.WasherT.ToString("0.#", ci)} soldada após nivelamento",
                        ConnectionDefs.RibCode(p) != "0" ? $"Nervuras {(string.IsNullOrEmpty(p["nervTipo"]) ? p["nerv"] : p["nervTipo"])}: h = {N("hn")} × {N("tn")} mm" : "Sem nervuras",
                        $"Graute não retrátil e = {N("graute")} mm",
                        $"Solda pilar × placa: filete {Nbr8800.MinFillet(p.Num("t")):0} mm mín. contorno total"
                    };
                case ConnectionDefs.EndPlate:
                case ConnectionDefs.BeamBeam:
                case ConnectionDefs.Ridge:
                    if ((p["var"] ?? "").StartsWith("Soldada"))
                    {
                        // solução soldada: soldas, entalhes de acesso e recortes
                        var w = new List<string> { p.Bool("campo") ? "Ligação soldada em obra (solda de campo)" : "Ligação soldada na oficina" };
                        if (type == ConnectionDefs.BeamBeam)
                        {
                            w.Add($"Alma: filete {N("soldaAlma")} mm dos dois lados (E70XX)");
                            if (!(p["recorte"] ?? "").StartsWith("Sem")) w.Add($"Recorte ({p["recorte"].ToLowerInvariant()}): {N("recC")} × {N("recH")} mm, canto R {N("recR")} mm");
                        }
                        else if ((p["soldaMesa"] ?? "").StartsWith("Penetr"))
                        {
                            w.Add("Mesas: solda de penetração total (E70XX), com cobre-junta");
                            w.Add($"Entalhe de acesso na alma: {N("entL")} × {N("entH")} mm, R {N("entR")} mm, junto a cada mesa");
                            w.Add($"Alma: filete {N("soldaAlma")} mm dos dois lados");
                        }
                        else w.Add($"Mesas e alma: filete dos dois lados (alma {N("soldaAlma")} mm)");
                        w.Add("Cantos reentrantes arredondados, sem entalhe de maçarico");
                        return w;
                    }
                    int rows = p.Int("nint", 1) + (p.Bool("extsup") ? 1 : 0) + (p.Bool("extinf") ? 1 : 0);
                    return new List<string>
                    {
                        $"Chapa de extremidade e = {N("t")} mm (ASTM A36)",
                        $"{2 * rows} parafusos {p["paraf"]} · gabarito g = {N("g")} mm",
                        $"Furos padrão (d + 1,5 mm) · distância à mesa {N("pf")} mm",
                        $"Solda viga × chapa: filete contínuo nas mesas e na alma (mín. NBR 8800 Tab. 10)"
                    };
                case ConnectionDefs.CapPlate:
                    return new List<string> { $"Chapa {N("B")} × {N("L")} × {N("t")} mm (ASTM A36)", $"{p["n"]} parafusos {p["paraf"]}", "Solda pilar × chapa: filete contínuo" };
                case ConnectionDefs.RodWeb:
                    return new List<string> { p["var"] ?? "", $"Rosca de {N("rosca")} mm na ponta da corrente", $"Sobra de {N("sobra")} mm além da porca" + (p.Bool("porca2") ? "; porca dos dois lados da alma" : "") };
                case ConnectionDefs.PurlinCleat:
                    return new List<string> { $"Suporte: chapa e = {N("t")} mm, altura {N("h")} mm", $"{p["n"]} parafuso(s) {p["paraf"]} por terça", $"Furos a {N("yfuro")} mm do topo da viga", "Solda suporte × viga: filete contínuo" };
            }
            return new List<string>();
        }

        static void AddAxesAndLevels(SheetView v, AxisGrid g, List<Level> levels, bool frame)
        {
            SheetView.Basis(v.Dir, out V3 right, out V3 up);
            double ang = g.AngleDeg * Math.PI / 180;
            var gx = new V3(Math.Cos(ang), Math.Sin(ang), 0); var gy = new V3(-Math.Sin(ang), Math.Cos(ang), 0);
            var o = new V3(g.OriginX, g.OriginY, 0);
            foreach (var ax in frame ? g.AxesY : g.AxesX)
            {
                var p = o + (frame ? gy : gx) * ax.Position;
                double h = (p - v.Target).Dot(right);
                if (Math.Abs(h) < v.ModelW / 2) v.AxesH.Add(Tuple.Create(ax.Label, h));
            }
            foreach (var l in levels) v.Levels.Add(Tuple.Create(l.Name, l.Elevation - v.Target.Z));
        }

        /// <summary>Projeta os eixos das barras na vista (com corte), para a pré-visualização.</summary>
        static void Project(SheetView v, List<V3[]> segs)
        {
            SheetView.Basis(v.Dir, out V3 right, out V3 up);
            foreach (var s in segs)
            {
                double da = (s[0] - v.Target).Dot(v.Dir), db = (s[1] - v.Target).Dot(v.Dir);
                if (v.Clip)
                {
                    if ((da > v.FrontClip && db > v.FrontClip) || (da < v.BackClip && db < v.BackClip)) continue;
                }
                double ax = (s[0] - v.Target).Dot(right), ay = (s[0] - v.Target).Dot(up);
                double bx = (s[1] - v.Target).Dot(right), by = (s[1] - v.Target).Dot(up);
                if (v.ModelW > 0 && Math.Max(ax, bx) < -v.ModelW / 2 || v.ModelW > 0 && Math.Min(ax, bx) > v.ModelW / 2) continue;
                if (v.ModelH > 0 && Math.Max(ay, by) < -v.ModelH / 2 || v.ModelH > 0 && Math.Min(ay, by) > v.ModelH / 2) continue;
                v.Lines.Add(new[] { ax, ay, bx, by });
            }
        }

        /// <summary>Distribui as vistas em linhas (prateleiras); abre prancha nova quando não cabe.</summary>
        /// <summary>
        /// Arruma as vistas em fileiras e as fileiras em folhas; em cada folha distribui a sobra de espaço entre as
        /// fileiras e entre as vistas (aproveita a folha sem mudar a escala). Devolve folhas → fileiras → vistas.
        /// </summary>
        static List<List<List<SheetView>>> Arrange(List<SheetView> views, double[] u)
        {
            double uw = u[2] - u[0], uh = u[3] - u[1];
            var rows = new List<List<SheetView>>();
            var row = new List<SheetView>(); double rw = 0;
            foreach (var v in views)
            {
                if (row.Count > 0 && rw + v.SlotW > uw) { rows.Add(row); row = new List<SheetView>(); rw = 0; }
                row.Add(v); rw += v.SlotW;
            }
            if (row.Count > 0) rows.Add(row);
            var pages = new List<List<List<SheetView>>>();
            var pg = new List<List<SheetView>>(); double ph = 0;
            foreach (var r in rows)
            {
                double h = r.Max(v => v.SlotH) + 8;
                if (pg.Count > 0 && ph + h > uh) { pages.Add(pg); pg = new List<List<SheetView>>(); ph = 0; }
                pg.Add(r); ph += h;
            }
            if (pg.Count > 0) pages.Add(pg);
            foreach (var p in pages)
            {
                double sumH = p.Sum(r => r.Max(v => v.SlotH));
                double gy = Math.Min(30, Math.Max(4, (uh - sumH) / (p.Count + 1)));
                double yTop = u[3] - gy * 0.5;
                foreach (var r in p)
                {
                    double sumW = r.Sum(v => v.SlotW);
                    double gx = r.Count > 1 ? Math.Min(40, Math.Max(0, (uw - sumW) / (r.Count - 1))) : 0;
                    double x = u[0];
                    foreach (var v in r)
                    {
                        v.PaperX = x + v.ReserveLeft + v.PaperW / 2 + 5;
                        v.PaperY = yTop - v.ReserveTop - v.PaperH / 2 - 4;
                        x += v.SlotW + gx;
                    }
                    yTop -= r.Max(v => v.SlotH) + gy;
                }
            }
            return pages;
        }

        static List<SheetPage> Pack(string title, List<SheetView> views, double[] u)
        {
            var pages = new List<SheetPage>();
            foreach (var p in Arrange(views, u))
                pages.Add(new SheetPage { Title = pages.Count == 0 ? title : title + " (CONT.)", Views = p.SelectMany(r => r).ToList() });
            return pages;
        }

        /// <summary>Reorganiza as vistas de uma prancha em fileiras (botão da pré-visualização).</summary>
        public static void Pack(SheetPage page, string format)
        {
            var u = SheetFormats.Usable(format);
            var arr = Arrange(page.Views, u);
            // o que não couber na folha fica empilhado abaixo (o usuário vê na pré-visualização e divide a prancha)
            double drop = 0;
            for (int i = 1; i < arr.Count; i++)
            {
                drop += u[3] - u[1];
                foreach (var v in arr[i].SelectMany(r => r)) v.PaperY -= drop;
            }
        }

        static List<SheetView> Layout(SheetPage p, double[] u)
        {
            var sobra = new List<SheetView>();
            var main = p.Views[0];
            if (main.PaperX == 0) { main.PaperX = u[0] + main.ReserveLeft + main.PaperW / 2 + 5; main.PaperY = u[3] - main.ReserveTop - main.PaperH / 2 - 6; }
            double x = main.PaperX + main.PaperW / 2 + main.ExtraRight + 15, yTop = u[3], colW = 0;
            foreach (var v in p.Views.Skip(1).Where(v => v.PaperX == 0))
            {
                if (yTop - v.SlotH < u[1] && yTop < u[3]) { x += colW + 10; yTop = u[3]; colW = 0; }
                if (x + v.SlotW - 10 > u[2]) { sobra.Add(v); continue; }
                v.PaperX = x + v.ReserveLeft + v.PaperW / 2; v.PaperY = yTop - v.ReserveTop - v.PaperH / 2 - 4;
                yTop -= v.SlotH + 6;
                colW = Math.Max(colW, v.SlotW);
            }
            return sobra;
        }
    }
}
