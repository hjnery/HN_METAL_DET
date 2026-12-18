using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>Ponte entre a interface e o CAD: a paleta e o navegador não conhecem o ZWCAD (podem ser abertos e fotografados fora dele).</summary>
    public static class Shell
    {
        public static Action<string> Runner;
        public static List<string> PendingSelection;
        public static Func<string> ViewLabel = () => "—";
        public static Func<Dictionary<string, bool?>> VisState = () => new Dictionary<string, bool?>();
        public static string Version = "";
        public static void Run(string command) => Runner?.Invoke(command);
        /// <summary>Seleciona no desenho as peças dos handles dados.</summary>
        public static void Select(List<string> handles)
        {
            if (handles == null || handles.Count == 0) return;
            PendingSelection = handles; Run("HN_SELECIONAR");
        }
    }

    /// <summary>
    /// Paleta lateral do HN METAL DET, organizada pelas cinco etapas do trabalho:
    /// 1 Projeto · 2 Modelo · 3 Ligações · 4 Conferir · 5 Pranchas (+ Vistas, pelo olho do cabeçalho).
    ///  - O topo mostra em que etapa a obra está e o que já foi feito (✓);
    ///  - cada comando tem o mesmo ícone e o mesmo nome da faixa de opções (tabela Cmds);
    ///  - passar o mouse mostra a dica no rodapé; os avisos ficam sempre à vista, com um clique para resolver.
    /// </summary>
    public class MainPalette : UserControl
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
        const int PgVistas = 5;

        readonly Panel header = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.DarkBand };
        readonly StageBar bar = new StageBar { Dock = DockStyle.Top };
        readonly Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        readonly List<Panel> scrolls = new List<Panel>();
        readonly List<FlowLayoutPanel> flows = new List<FlowLayoutPanel>();
        FlowLayoutPanel body;
        int _page = -1; bool _userChose;

        readonly Panel tipPanel = new Panel { Dock = DockStyle.Bottom, Height = 78, BackColor = Theme.TipBg };
        readonly Label tipTitle = new Label { Text = "DICA", Font = Theme.Section, ForeColor = Theme.Warn, AutoSize = true, Location = new Point(10, 6) };
        readonly Label tipText = new Label { Font = Theme.Small, ForeColor = Theme.Text, AutoSize = false, Location = new Point(10, 22) };
        readonly LinkLabel tipNext = new LinkLabel { Text = "próxima dica ›", Font = Theme.Small, AutoSize = true, LinkColor = Theme.Cyan };
        readonly WarnStrip warnStrip = new WarnStrip { Dock = DockStyle.Bottom, Visible = false };

        readonly List<StepRow> steps = new List<StepRow>();
        readonly List<StepRow> finish = new List<StepRow>();
        readonly ComboBox cLevel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        readonly ComboBox cAxis = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        readonly CheckBox chkRef = new CheckBox { Text = "Malha 3D de referência", AutoSize = true, Font = Theme.Small };
        readonly LinkLabel lnkCol = ProfileLink(), lnkBeam = ProfileLink(), lnkBar = ProfileLink();
        readonly ComboBox cMat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        readonly Label lWarnHead = new Label { AutoSize = true, Font = Theme.Bold };
        readonly FlowLayoutPanel warnList = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0) };
        readonly Label lView = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 2, 0, 0), MaximumSize = new Size(260, 0) };
        readonly Dictionary<string, CheckBox> visBoxes = new Dictionary<string, CheckBox>();
        string _viewLabel = "", _obra = "", _summary = "", _defaultTip = "";
        bool _loading;

        static LinkLabel ProfileLink() => new LinkLabel
        {
            AutoSize = true, Font = Theme.Mono, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Cyan,
            LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(0, 4, 0, 0)
        };

        public MainPalette()
        {
            Font = Theme.Base; BackColor = Theme.Bg; ForeColor = Theme.Text;
            HandleCreated += (s0, e0) => Theme.ApplyInputs(this);
            DoubleBuffered = true;

            header.Height = 62;
            header.Paint += PaintHeader;
            header.Resize += (s, e) => { header.Invalidate(); LayoutHeader(); };
            var eye = new HeaderIcon("visib", "Vistas de trabalho, estilo visual e mostrar / esconder peças.");
            var gear = new HeaderIcon("config", "Bibliotecas, navegador, faixa de opções e ajuda.");
            eye.Click += (s, e) => { _userChose = true; ShowPage(PgVistas); };
            var menu = new ContextMenuStrip { Font = Theme.Base };
            void Mi(string icon, Fam fam, string text, string cmd) { var it = menu.Items.Add(text, Icons.Bitmap(icon, fam, 16)); it.Click += (s, e) => Run(cmd); }
            Mi("bibliotecas", Fam.Projeto, "Bibliotecas de perfis…", "HN_BIBLIOTECAS");
            Mi("atualizar", Fam.Editar, "Recarregar catálogo", "HN_RECARREGARCATALOGO");
            menu.Items.Add(new ToolStripSeparator());
            Mi("navegador", Fam.Projeto, "Navegador do projeto", "HN_NAVEGADOR");
            Mi("paleta", Fam.Projeto, "Recriar a faixa de opções", "HN_FAIXA");
            menu.Items.Add(new ToolStripSeparator());
            Mi("ajuda", Fam.Projeto, "Ajuda (manual)", "HN_AJUDA");
            gear.Click += (s, e) => menu.Show(gear, new Point(0, gear.Height));
            foreach (var h in new[] { eye, gear }) { h.MouseEnter += (s, e) => ShowTip(h.Tip); h.MouseLeave += (s, e) => ShowTip(null); header.Controls.Add(h); }

            bar.Selected += i => { _userChose = true; ShowPage(i); };
            bar.Hovered += i => ShowTip(i < 0 ? null : StageBar.Tips[i]);

            tipPanel.Controls.Add(tipTitle); tipPanel.Controls.Add(tipText); tipPanel.Controls.Add(tipNext);
            tipPanel.Resize += (s, e) => LayoutTip();
            tipPanel.Paint += (s, e) => { using (var p = new Pen(Theme.WarnFill, 2)) e.Graphics.DrawLine(p, 0, 0, tipPanel.Width, 0); };
            tipNext.LinkClicked += (s, e) => NextTip();
            warnStrip.Click += (s, e) => { _userChose = true; ShowPage((int)Stage.Conferir); };

            for (int i = 0; i < 6; i++)
            {
                var sc = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Visible = false };
                var fl = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(10, 2, 10, 12) };
                sc.Controls.Add(fl); host.Controls.Add(sc); scrolls.Add(sc); flows.Add(fl);
                sc.Resize += (s, e) => FitWidth();
            }
            host.Resize += (s, e) => FitWidth();
            Controls.Add(host); Controls.Add(warnStrip); Controls.Add(tipPanel); Controls.Add(bar); Controls.Add(header);

            BuildBody();
            ShowPage(0);
            NextTip();
        }

        void LayoutHeader()
        {
            int x = header.Width - 34;
            foreach (Control c in header.Controls) { c.Location = new Point(x, 6); x -= 30; }
        }

        /// <summary>Abre a etapa (0 a 4) ou a página de vistas (5).</summary>
        public void ShowPage(int i)
        {
            if (i < 0 || i >= scrolls.Count) return;
            _page = i;
            for (int k = 0; k < scrolls.Count; k++) scrolls[k].Visible = k == i;
            bar.Index = i < 5 ? i : -1;
            FitWidth();
        }

        // ------------------------------------------------------------------ conteúdo das etapas

        void BuildBody()
        {
            StepRow Step(int n)
            {
                var row = new StepRow(n);
                row.Click += (s, e) => { if (row.Command != null) Run(row.Command); };
                row.MouseEnter += (s, e) => ShowTip(row.Tip);
                row.MouseLeave += (s, e) => ShowTip(null);
                return row;
            }
            for (int i = 0; i < 7; i++) steps.Add(Step(i + 1));

            // ===== 1 PROJETO
            body = flows[0];
            Sec("COMEÇAR A OBRA");
            for (int i = 0; i < 3; i++) body.Controls.Add(steps[i]);
            Sec("CATÁLOGO E IMPORTAÇÃO");
            Tiles("HN_BIBLIOTECAS", "HN_IMPORTAR_CYPE", "HN_MOVEREIXO", "HN_EXPORTARIFC");
            Sec("ASSISTENTES");
            Tiles("HN_GALPAO", "HN_COBERTURA", "HN_MEZANINO");
            Sec("ACESSOS");
            Tiles("HN_ESCADA", "HN_GUARDACORPO");
            Note("Os assistentes criam a estrutura inteira de uma vez; tudo vira peça comum, que você edita depois.");

            // ===== 2 MODELO
            body = flows[1];
            Sec("ROTEIRO");
            body.Controls.Add(steps[3]); body.Controls.Add(steps[4]);
            Sec("PERFIL ATIVO");
            body.Controls.Add(ProfileRow("Pilar", lnkCol, MemberKind.Pilar));
            body.Controls.Add(ProfileRow("Viga", lnkBeam, MemberKind.Viga));
            body.Controls.Add(ProfileRow("Barra", lnkBar, MemberKind.Barra));
            var lMat = new Label { Text = "Material", AutoSize = false, Width = 52, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 8, 6, 0) };
            cMat.SelectedIndexChanged += (s, e) => { if (!_loading && cMat.SelectedItem is string m) { Settings.Material = m; Settings.Save(); } };
            Hover(cMat, "Material aplicado às próximas peças lançadas. Para mudar peças existentes: selecione e use Propriedades.");
            body.Controls.Add(Row(lMat, cMat));
            Sec("LANÇAR");
            Tiles("HN_PILAR", "HN_VIGA", "HN_BARRA", "HN_PILAR Intersecoes", "HN_VIGAVARIAVEL", "HN_PERFILDOBRADO", "HN_COMPOSTO");
            Sec("CHAPAS");
            Tiles("HN_CHAPA", "HN_CHAPACONTORNO", "HN_PLANIFICAR", "HN_AUDITARCHAPAS", "HN_LISTACHAPAS");
            Sec("FUROS");
            Tiles("HN_FURO", "HN_COPIARFUROS", "HN_APAGARFUROS", "HN_LISTAFUROS", "HN_TABELAFUROS");
            Sec("USINAGEM");
            Tiles("HN_RECORTE", "HN_ENTALHE", "HN_APAGARRECORTES");
            Tiles("HN_CORTEPLANO", "HN_MEIAESQUADRIA", "HN_BOCADELOBO", "HN_APAGARCORTES");
            Sec("MACROS");
            Tiles("HN_TERCAS", "HN_LONGARINA", "HN_AGULHA", "HN_CORRENTES", "HN_CONTRAVENTO", "HN_CONTRAVENTOX", "HN_MAOFRANCESA", "HN_ESTICADOR", "HN_SECUNDARIAS", "HN_BEIRAL", "HN_TELHAS", "HN_TELHASCURVAS");
            Sec("EDITAR");
            Tiles("HN_PROPRIEDADES", "HN_AJUSTARPONTA", "HN_INVERTER", "HN_ESPELHAR", "HN_UNIR", "HN_QUEBRAR", "HN_COPIARVAOS", "HN_COPIARPROP", "HN_ATUALIZAR", "HN_ATUALIZARCAMADAS", "HN_GRUPOS", "HN_AGRUPAR", "HN_DESAGRUPAR", "HN_EIXOS");

            // ===== 3 LIGAÇÕES
            body = flows[2];
            Sec("ROTEIRO");
            body.Controls.Add(steps[5]);
            Sec("ESCOLHER PELA FIGURA");
            Tiles("HN_LIGACAO");
            Sec("LIGAÇÕES");
            Tiles("HN_LIGVIGAVIGA", "HN_LIGVIGAPILAR", "HN_PLACABASE", "HN_CHAPATOPO", "HN_CUMEEIRA", "HN_GUSSET", "HN_SUPORTETERCA", "HN_ENRIJECEDOR", "HN_CHAPACONTRAVENTO", "HN_ESTICADOR",
                  "HN_LIGTALASMESA", "HN_PLACABASEDUPLA", "HN_CONECTORES", "HN_EMENDA", "HN_CONSOLO", "HN_TUBOCHAPA", "HN_INSERTO", "HN_VIGACONCRETO", "HN_FLANGE", "HN_TRAVEJAMENTO");
            Sec("PARAFUSOS E SOLDAGEM");
            Tiles("HN_PARAFUSOSMONTAGEM", "HN_LISTAPARAFUSOS", "HN_TROCARPARAFUSO", "HN_SOLDAMONTAGEM", "HN_LISTASOLDAS", "HN_VEROBRA");
            Sec("REPETIR E ALTERAR");
            Tiles("HN_PROPAGARLIGACAO", "HN_COPIARLIGACAO", "HN_REFAZERLIGACOES", "HN_EDITARLIGACAO", "HN_APAGARLIGACAO");
            Note("Nas janelas de ligação, guarde as medidas que você repete em Modelo › Salvar: elas voltam com um clique na próxima obra.");

            // ===== 4 CONFERIR
            body = flows[3];
            Sec("ROTEIRO");
            body.Controls.Add(steps[6]);
            Sec("AUDITORIA");
            Tiles("HN_VERIFICAR", "HN_VERIFICAR_ESTRUTURA", "HN_COLISAO", "HN_AVISOS", "HN_RELATORIOAUDITORIA", "HN_FILTRAR", "HN_VISTAPECA", "HN_NAVEGADOR");
            Sec("MARCAÇÃO");
            Tiles("HN_MARCAS", "HN_TABELAMARCAS", "HN_COMPARAR");
            Sec("LISTAS");
            Tiles("HN_LISTA", "HN_LISTAPERSONALIZADA", "HN_LISTACOMPRAS", "HN_PLANOCORTE", "HN_NC1", "HN_CADERNOLIGACOES", "HN_TABELAFUROS");
            Sec("AVISOS DO MODELO");
            lWarnHead.Margin = new Padding(0, 2, 0, 4);
            body.Controls.Add(lWarnHead); body.Controls.Add(warnList);

            // ===== 5 PRANCHAS
            body = flows[4];
            Sec("DESENHOS");
            Tiles("HN_DESENHO", "HN_DES_VISTA", "HN_DES_TRELICA", "HN_DES_GERAIS", "HN_DES_PECAS", "HN_DES_LIGACOES", "HN_DES_CHAPAS", "HN_COTAR", "HN_LEGENDAS");
            Sec("FINALIZAR — PRANCHAS");
            string[] fc = { "HN_VERIFICAR_ESTRUTURA", "HN_PRANCHAS", "HN_AUDITAR_PRANCHAS", "HN_PLOTAR" };
            for (int i = 0; i < 4; i++)
            {
                var row = new StepRow(i + 1); string cmd = fc[i];
                row.Click += (s2, e2) => Run(cmd);
                row.MouseEnter += (s2, e2) => ShowTip(row.Tip);
                row.MouseLeave += (s2, e2) => ShowTip(null);
                finish.Add(row); body.Controls.Add(row);
            }

            // ===== VISTAS (olho do cabeçalho)
            body = flows[PgVistas];
            Sec("VISTA DE TRABALHO");
            body.Controls.Add(lView);
            body.Controls.Add(Row(cLevel, Btn("Planta", () => Run(cLevel.SelectedIndex >= 0 ? "HN_PLANTA " + (cLevel.SelectedIndex + 1) : "HN_PLANTA"),
                "Planta no nível escolhido: o plano de trabalho fica na cota do nível. Bom para pilares, vigas de piso e terças.", 90)));
            body.Controls.Add(Row(cAxis, Btn("Elevação", () => Run(cAxis.SelectedItem is string ax ? "HN_ELEVACAO " + ax : "HN_ELEVACAO"),
                "Elevação no eixo escolhido: o plano de trabalho fica no plano vertical do eixo. Bom para pórticos, tesouras e contraventos.", 90)));
            var b3d = Btn("Vista 3D", () => Run("HN_3D"), "Volta para a vista isométrica 3D e o UCS do mundo.", 120);
            chkRef.Margin = new Padding(8, 7, 0, 0);
            chkRef.CheckedChanged += (s, e) => { if (!_loading) Run("HN_REF3D"); };
            Hover(chkRef, "Liga/desliga a malha 3D (eixos repetidos em cada nível + verticais nos cruzamentos). Desligue para ver só as peças.");
            body.Controls.Add(Row(b3d, chkRef));
            Sec("OLHAR DE");
            body.Controls.Add(Grid4(
                Btn("Topo", () => Run("VT"), "Vista de topo (atalho VT)."),
                Btn("Frente", () => Run("VF"), "Vista frontal (atalho VF)."),
                Btn("Lateral", () => Run("VL"), "Vista lateral (atalho VL)."),
                Btn("Iso", () => Run("VI"), "Isométrica (atalho VI).")));
            Sec("ESTILO VISUAL");
            body.Controls.Add(Grid4(
                Btn("Arame", () => Run("HN_D1"), "Estilo arame (D1): o mais leve para editar."),
                Btn("Unifilar", () => Run("HN_D4"), "Só os eixos das peças (D4): navegação leve em modelos grandes. Clique de novo para voltar."),
                Btn("Conceitual", () => Run("HN_D2"), "Estilo conceitual (D2): cores por tipo de peça."),
                Btn("Realista", () => Run("HN_D3"), "Estilo realista (D3).")));
            Sec("JANELAS");
            body.Controls.Add(Grid4(
                Btn("1 janela", () => Run("V1"), "Uma janela só (V1)."),
                Btn("2 janelas", () => Run("V2"), "Planta + 3D lado a lado (V2)."),
                Btn("3 janelas", () => Run("V3"), "Topo, frente e 3D (V3)."),
                Btn("Ajustar", () => Run("HN_JANELAS_AJUSTAR"), "Reajusta o zoom de todas as janelas.")));
            Sec("MOSTRAR / ESCONDER PEÇAS");
            body.Controls.Add(Grid2(
                Btn("Mostrar tudo", () => Run("HN_VISIB *\n1"), "Liga todas as camadas do HN METAL DET.", primary: true),
                Btn("Só estrutura principal", () => Run("HN_VISIB !\n1"), "Pilares, vigas, treliças e eixos; esconde terças, travamentos, ligações e telhas.")));
            foreach (var v in Roles.Visibility)
            {
                string label = v.Item1;
                var cb = new CheckBox { Text = label, AutoSize = true, Checked = true, Font = Theme.Base, Margin = new Padding(2, 3, 0, 3) };
                cb.CheckedChanged += (s3, e3) => { if (!_loading) Run($"HN_VISIB {label}\n{(cb.Checked ? 1 : 0)}"); };
                Hover(cb, "Liga/desliga: " + string.Join(", ", v.Item2) + ".");
                visBoxes[label] = cb; body.Controls.Add(cb);
            }
            Note("Cada tipo de peça tem a sua camada (cor e liga/desliga). Desenhos antigos: use Atualizar camadas (etapa 2 › Editar).");
            body = flows[0];
        }

        static List<StepState> FinishSteps(ModelSnapshot s)
        {
            var p = s.Project;
            bool hasModel = s.Members.Count > 0;
            bool okStruct = !string.IsNullOrEmpty(p.ApprovedSignature);
            return new List<StepState>
            {
                new StepState { Title = "Verificar estrutura", Done = okStruct && hasModel, Command = "HN_VERIFICAR_ESTRUTURA",
                    Status = !hasModel ? "Modele ou importe a estrutura primeiro" : okStruct ? "Aprovada em " + p.ApprovedAt : "Interferências, ligações, travamentos",
                    Tip = "Audita o modelo inteiro como um engenheiro detalhista: nós que não se encontram, barras soltas ou duplicadas, peças giradas, ligações faltando, travamentos, esbeltez e interferências. Cada item diz onde está e sugere a correção; você aceita e o modelo é corrigido." },
                new StepState { Title = "Gerar pranchas", Done = p.SheetsGenerated, Command = "HN_PRANCHAS",
                    Status = !okStruct ? "Libera depois da estrutura aprovada" : p.SheetsGenerated ? "Geradas (" + p.SheetFormat + ") — gere de novo se mudar o modelo" : "Pré-visualização, carimbo e notas",
                    Tip = "Monta as pranchas (locação, cobertura, pórticos, filas, detalhes, isométrica e lista). Você confere a pré-visualização, edita o carimbo e as notas, arrasta vistas e só então gera os layouts com janelas em escala." },
                new StepState { Title = "Auditar pranchas", Done = p.SheetsApproved, Command = "HN_AUDITAR_PRANCHAS",
                    Status = !p.SheetsGenerated ? "Libera depois de gerar" : p.SheetsApproved ? "Pranchas aprovadas" : "Escalas, títulos, cotas, carimbo",
                    Tip = "Confere cada prancha: escala padrão, janelas travadas e dentro da moldura, títulos, cotas, carimbo preenchido, notas, plotagem configurada e se toda peça e ligação aparece." },
                new StepState { Title = "Plotar PDF e DWG", Done = false, Command = "HN_PLOTAR",
                    Status = !p.SheetsApproved ? "Libera depois da auditoria" : "Um PDF com todas as pranchas + DWG",
                    Tip = "Gera um PDF único (uma página por prancha, penas monocromáticas e espessuras HN) e a cópia DWG com os layouts, na pasta Pranchas ao lado do desenho." }
            };
        }

        void FitWidth()
        {
            // largura útil: a da paleta, menos a margem e a barra de rolagem (reservada sempre, para o conteúdo não pular)
            int w = Math.Max(220, host.ClientSize.Width - 22 - SystemInformation.VerticalScrollBarWidth);
            foreach (var fl in flows)
                foreach (Control c in fl.Controls)
                {
                    if (c is StepRow || c.Tag as string == "full") c.Width = w;
                    if (c is Label l && l.MaximumSize.Width > 0) l.MaximumSize = new Size(w, 0);
                    // linhas: nada passa da borda (sem barra horizontal). A lista da linha encolhe; sem lista, a linha quebra.
                    if (c is FlowLayoutPanel linha && linha.Tag as string != "full")
                    {
                        var lista = linha.Controls.OfType<ComboBox>().FirstOrDefault();
                        if (lista != null)
                        {
                            int resto = linha.Controls.Cast<Control>().Where(x => x != lista).Sum(x => x.Width + x.Margin.Horizontal);
                            lista.Width = Math.Max(70, w - resto - lista.Margin.Horizontal);
                        }
                        else { linha.MaximumSize = new Size(w, 0); linha.WrapContents = true; }
                    }
                }
            foreach (Control c in warnList.Controls) c.Width = w;
        }

        void Sec(string t)
        {
            var l = new Label
            {
                Text = t, Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = false, Height = 26,
                TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 4), Tag = "full", Width = 260
            };
            l.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, l.Height - 1, l.Width, l.Height - 1); };
            body.Controls.Add(l);
        }

        void Note(string t) => body.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(260, 0), Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 6, 0, 0) });

        /// <summary>Grade de comandos em duas colunas: ícone da família + nome (os mesmos da faixa de opções).</summary>
        void Tiles(params string[] runs)
        {
            var cmds = runs.Select(r => Cmds.Find(r)).Where(c => c != null).ToList();
            int rows = (cmds.Count + 1) / 2;
            var t = new TableLayoutPanel { ColumnCount = 2, RowCount = rows, AutoSize = false, Tag = "full", Width = 260, Height = rows * 42, Margin = new Padding(0, 2, 0, 2) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            foreach (var c in cmds)
            {
                var tile = new ToolTile(c) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 4) };
                tile.Click += (s, e) => Run(c.Run);
                Hover(tile, c.Label + " (" + c.Run.Split(' ')[0] + "): " + c.Tip);
                t.Controls.Add(tile);
            }
            body.Controls.Add(t);
        }

        Control Row(params Control[] cs)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2), Tag = "linha" };
            foreach (var c in cs) { c.Margin = new Padding(0, c.Margin.Top, 6, 0); p.Controls.Add(c); }
            return p;
        }

        Control Grid2(params Button[] bs)
        {
            int rows = (bs.Length + 1) / 2;
            var t = new TableLayoutPanel { ColumnCount = 2, RowCount = rows, AutoSize = false, Tag = "full", Width = 260, Height = rows * 36, Margin = new Padding(0, 2, 0, 2) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            foreach (var b in bs) { b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 0, 4, 4); t.Controls.Add(b); }
            return t;
        }

        Control Grid4(params Button[] bs)
        {
            var t = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, AutoSize = false, Tag = "full", Width = 260, Height = 32, Margin = new Padding(0, 2, 0, 2) };
            for (int i = 0; i < 4; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            foreach (var b in bs) { b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 0, 3, 3); b.Font = Theme.Small; b.Padding = new Padding(0); t.Controls.Add(b); }
            return t;
        }

        Button Btn(string text, Action a, string tip, int width = 0, bool primary = false)
        {
            var b = Theme.FlatButton(text, primary, width);
            b.Click += (s, e) => a();
            Hover(b, tip);
            Theme.FitText(b);
            return b;
        }

        void Hover(Control c, string tip)
        {
            c.MouseEnter += (s, e) => ShowTip(tip);
            c.MouseLeave += (s, e) => ShowTip(null);
        }

        Control ProfileRow(string label, LinkLabel link, MemberKind kind)
        {
            var l = new Label { Text = label, AutoSize = false, Width = 52, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 6, 6, 0) };
            link.LinkClicked += (s, e) =>
            {
                string chosen = ProfilePicker.Pick(Settings.ProfileFor(kind), kind);
                if (chosen != null) { Settings.SetProfileFor(kind, chosen); RefreshProfiles(); }
            };
            Hover(link, $"Clique para escolher o perfil dos próximos {(kind == MemberKind.Pilar ? "pilares" : kind == MemberKind.Viga ? "vigas" : "barras")}. Durante o comando, a opção Perfil faz o mesmo.");
            return Row(l, link);
        }

        // ------------------------------------------------------------------ cabeçalho e dicas

        void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int x = 12;
            var logo = Theme.SymbolWhite;
            if (logo != null) { int h = 30, w = logo.Width * h / Math.Max(1, logo.Height); g.DrawImage(logo, new Rectangle(x, 8, w, h)); x += w + 10; }
            int maxW = Math.Max(60, header.Width - x - 66);
            void Txt(string t, Font f, Color c, int tx, int ty, int tw) =>
                TextRenderer.DrawText(g, t, f, new Rectangle(tx, ty, tw, f.Height + 2), c, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Txt("HN METAL DET", Theme.Big, Theme.OnDark, x, 5, maxW);
            string sub = _obra == "" ? "v" + Shell.Version + " · Estruturas metálicas" : _obra;
            if (_obra == "" && TextRenderer.MeasureText(sub, Theme.Small, new Size(4000, 100), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width > maxW) sub = "v" + Shell.Version;
            Txt(sub, Theme.Small, Theme.OnDarkM, x + 1, 25, maxW);
            Txt((_summary == "" ? "" : _summary + "  ·  ") + "Vista: " + _viewLabel, Theme.Small, Theme.AccentOnDark, 12, 41, header.Width - 20);
            using (var pen = new Pen(Theme.AccentOnDark, 2)) g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        void LayoutTip()
        {
            tipText.Size = new Size(Math.Max(100, tipPanel.Width - 20), tipPanel.Height - 40);
            tipNext.Location = new Point(Math.Max(10, tipPanel.Width - tipNext.Width - 10), tipPanel.Height - 19);
        }

        void ShowTip(string tip)
        {
            if (tip == null) { tipTitle.Text = "DICA"; tipText.Text = _defaultTip; }
            else { tipTitle.Text = "SOBRE ESTE BOTÃO"; tipText.Text = tip; }
            // o rodapé cresce até cinco linhas para a dica caber inteira
            int precisa = Theme.TextHeight(tipText.Text, tipText.Font, Math.Max(100, tipPanel.Width - 20)) + 44;
            int alvo = Math.Max(78, Math.Min(118, precisa));
            if (tipPanel.Height != alvo) tipPanel.Height = alvo;
        }

        void NextTip()
        {
            var tips = Advice.GeneralTips;
            Settings.TipIndex = (Settings.TipIndex + 1) % tips.Length;
            _defaultTip = tips[Settings.TipIndex];
            ShowTip(null);
        }

        // ------------------------------------------------------------------ estado

        void RefreshProfiles()
        {
            void Set(LinkLabel l, string name)
            {
                var p = Catalog.Find(name);
                l.Text = p == null ? name + "  (fora do catálogo!)" : name;
                l.LinkColor = p == null ? Theme.Error : Theme.Accent;
            }
            Set(lnkCol, Settings.ColumnProfile); Set(lnkBeam, Settings.BeamProfile); Set(lnkBar, Settings.BarProfile);
        }

        /// <summary>Atualiza tudo a partir do retrato do desenho.</summary>
        public void UpdateFrom(ModelSnapshot s)
        {
            _loading = true;
            try
            {
                var p = s.Project;
                _viewLabel = Shell.ViewLabel();
                _obra = p.Info.Obra ?? ""; _summary = ProjectTree.Summary(s);
                header.Invalidate();

                // etapas: ✓ no que está feito, destaque na que tem o próximo passo; a paleta acompanha até você escolher uma etapa
                int cur = (int)ProjectTree.CurrentStage(s);
                bar.Set(ProjectTree.StagesDone(s), cur);
                if (!_userChose && _page != cur) ShowPage(cur);

                var st = Advice.Steps(s);
                int next = st.FindIndex(x => !x.Done);
                for (int i = 0; i < steps.Count && i < st.Count; i++) steps[i].Set(st[i], i == next);
                var fs = FinishSteps(s);
                int fn = s.Members.Count == 0 ? -1 : fs.FindIndex(x => !x.Done);
                for (int i = 0; i < finish.Count; i++) finish[i].Set(fs[i], i == fn);

                try
                {
                    foreach (var kv in Shell.VisState())
                        if (visBoxes.TryGetValue(kv.Key, out var cbx)) { cbx.Checked = kv.Value ?? true; cbx.Enabled = kv.Value.HasValue; }
                }
                catch { }

                string selLv = cLevel.SelectedItem?.ToString();
                cLevel.Items.Clear();
                foreach (var lv in p.LevelsSorted) cLevel.Items.Add(lv.ToString());
                if (cLevel.Items.Count > 0) cLevel.SelectedIndex = Math.Max(0, cLevel.Items.IndexOf(selLv ?? ""));
                cLevel.Enabled = cLevel.Items.Count > 0;

                string selAx = cAxis.SelectedItem as string;
                cAxis.Items.Clear();
                foreach (var a in p.Grid.AxesY) cAxis.Items.Add(a.Label);
                foreach (var a in p.Grid.AxesX) cAxis.Items.Add(a.Label);
                if (cAxis.Items.Count > 0) cAxis.SelectedIndex = Math.Max(0, cAxis.Items.IndexOf(selAx ?? ""));
                cAxis.Enabled = cAxis.Items.Count > 0;

                chkRef.Checked = p.ShowReference3D;
                lView.Text = p.Grid.IsEmpty ? "Crie os eixos para usar as vistas de trabalho."
                           : p.Levels.Count == 0 ? "Defina os níveis para ter plantas por nível."
                           : "Em elevação, clique nos cruzamentos nível × eixo.";

                cMat.Items.Clear();
                foreach (var m in Catalog.Materials) cMat.Items.Add(m.Name);
                int mi = cMat.Items.IndexOf(Settings.Material);
                cMat.SelectedIndex = mi >= 0 ? mi : (cMat.Items.Count > 0 ? 0 : -1);

                RefreshProfiles();

                // avisos: lista completa na etapa 4 e resumo sempre à vista acima da dica
                var ws = Advice.Check(s).Where(w => w.Severity != Severity.Info || s.Members.Count > 0 || w.Command == "UNITS").ToList();
                warnList.SuspendLayout();
                warnList.Controls.Clear();
                if (ws.Count == 0)
                {
                    lWarnHead.Text = s.Members.Count == 0 ? "Sem peças para conferir ainda." : "● Nenhum aviso";
                    lWarnHead.ForeColor = s.Members.Count == 0 ? Theme.Muted : Theme.Ok;
                    warnStrip.Visible = false;
                }
                else
                {
                    bool err = ws.Any(w => w.Severity == Severity.Erro);
                    lWarnHead.Text = (err ? "■ " : "▲ ") + ws.Count + (ws.Count == 1 ? " aviso" : " avisos");
                    lWarnHead.ForeColor = err ? Theme.Error : Theme.Warn;
                    foreach (var w in ws.Take(8)) warnList.Controls.Add(new WarningCard(w));
                    warnStrip.Set(err ? 2 : ws.Any(w => w.Severity == Severity.Atencao) ? 1 : -1, ws.Count + (ws.Count == 1 ? " aviso no modelo" : " avisos no modelo"), ws[0].Title);
                    warnStrip.Visible = true;
                }
                warnList.ResumeLayout();
                FitWidth();
            }
            finally { _loading = false; }
        }

        void Run(string cmd) => Shell.Run(cmd);
    }

    /// <summary>Topo da paleta: as cinco etapas, com ✓ nas concluídas e destaque na etapa do próximo passo.</summary>
    public class StageBar : Control
    {
        public static readonly string[] Names = { "Projeto", "Modelo", "Ligações", "Conferir", "Pranchas" };
        public static readonly string[] Tips =
        {
            "Etapa 1 · Projeto: dados da obra, eixos, níveis, bibliotecas e assistentes.",
            "Etapa 2 · Modelo: lançar pilares, vigas, barras e travamentos; editar e agrupar.",
            "Etapa 3 · Ligações: todas as ligações, com figura, verificação e modelos salvos.",
            "Etapa 4 · Conferir: NBR 8800, estrutura, avisos, marcas e lista de material.",
            "Etapa 5 · Pranchas: desenhos, montagem das pranchas, auditoria e PDF."
        };
        static readonly Font SmallBold = new Font(Theme.Small, FontStyle.Bold);
        static readonly string[] Ic = { "eixos", "pilar", "ligacoes", "verificar", "pranchas" };
        static readonly Fam[] Fm = { Fam.Projeto, Fam.Modelar, Fam.Ligar, Fam.Conferir, Fam.Desenhar };
        bool[] _done = new bool[5]; int _cur = -1, _idx, _hover = -1;
        public event Action<int> Selected, Hovered;
        public int Index { get => _idx; set { _idx = value; Invalidate(); } }
        public StageBar() { Height = 74; DoubleBuffered = true; BackColor = Theme.Paper; Cursor = Cursors.Hand; SetStyle(ControlStyles.ResizeRedraw, true); }
        public void Set(bool[] done, int current) { _done = done ?? new bool[5]; _cur = current; Invalidate(); }
        int Hit(Point p) => Math.Max(0, Math.Min(4, p.X * 5 / Math.Max(1, Width)));
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != _hover) { _hover = h; Invalidate(); Hovered?.Invoke(h); } }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); Hovered?.Invoke(-1); }
        protected override void OnMouseClick(MouseEventArgs e) => Selected?.Invoke(Hit(e.Location));
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float cw = Width / 5f;
            using (var p = new Pen(Theme.Line2, 2)) g.DrawLine(p, cw / 2, 25, Width - cw / 2, 25);
            int lastDone = -1; for (int i = 0; i < 5 && _done[i]; i++) lastDone = i;
            if (lastDone >= 0) using (var p = new Pen(Theme.Ok, 2)) g.DrawLine(p, cw / 2, 25, cw * Math.Min(4, lastDone + 1) + cw / 2, 25);
            for (int i = 0; i < 5; i++)
            {
                float cx = cw * i + cw / 2; bool on = i == _idx;
                var cell = new RectangleF(cw * i + 2, 3, cw - 4, Height - 8);
                if (on || i == _hover)
                    using (var path = Icons.Round(cell, 5)) { using (var b = new SolidBrush(on ? Theme.AccentSoft : Theme.Bg)) g.FillPath(b, path); if (on) using (var p = new Pen(Theme.Accent)) g.DrawPath(p, path); }
                Icons.Tile(g, Ic[i], Fm[i], new RectangleF(cx - 14, 11, 28, 28), on || _done[i] || i == _cur);
                if (_done[i]) { using (var b = new SolidBrush(Theme.Ok)) g.FillEllipse(b, cx + 6, 5, 14, 14); Icons.Glyph(g, "verificar", new RectangleF(cx + 5, 4, 16, 16), Color.White); }
                else if (i == _cur) using (var b = new SolidBrush(Theme.Accent)) using (var w = new Pen(Theme.Paper, 2)) { g.FillEllipse(b, cx + 8, 7, 10, 10); g.DrawEllipse(w, cx + 8, 7, 10, 10); }
                TextRenderer.DrawText(g, cw >= 66 ? (i + 1) + " " + Names[i] : Names[i], on ? SmallBold : Theme.Small, new Rectangle((int)(cw * i) - 8, 44, (int)cw + 16, 20), on ? Theme.Accent : Theme.Ink2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>Botão de comando da paleta: ícone da família + nome.</summary>
    public class ToolTile : Control
    {
        readonly Cmd _c; bool _hover, _down;
        public ToolTile(Cmd c) { _c = c; DoubleBuffered = true; Cursor = Cursors.Hand; Height = 38; SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); TabStop = true; AccessibleName = c.Label; }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Icons.Round(r, 4))
            {
                using (var b = new SolidBrush(_down ? Theme.AccentSoft : _hover ? Theme.AccentSoft : Theme.Paper)) g.FillPath(b, path);
                using (var p = new Pen(_hover || Focused ? Theme.Accent : Theme.Line)) g.DrawPath(p, path);
            }
            int s = Math.Min(26, Height - 10);
            Icons.Tile(g, _c.Icon, _c.Fam, new RectangleF(6, (Height - s) / 2f, s, s));
            // nome comprido em paleta estreita: fonte menor antes de cortar (cabem duas linhas)
            var fonte = Theme.TextHeight(_c.Label, Theme.Base, Width - s - 13) > Height - 2 ? Theme.Small : Theme.Base;
            TextRenderer.DrawText(g, _c.Label, fonte, new Rectangle(s + 11, 1, Width - s - 13, Height - 2), Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Ícone clicável do cabeçalho escuro (olho, engrenagem).</summary>
    public class HeaderIcon : Control
    {
        readonly string _icon; bool _hover; public readonly string Tip;
        public HeaderIcon(string icon, string tip) { _icon = icon; Tip = tip; Size = new Size(26, 26); DoubleBuffered = true; Cursor = Cursors.Hand; BackColor = Theme.DarkBand; AccessibleName = tip; }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (_hover) using (var b = new SolidBrush(Theme.Navy2)) using (var p = Icons.Round(new RectangleF(0, 0, Width - 1, Height - 1), 4)) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.FillPath(b, p); }
            Icons.Glyph(e.Graphics, _icon, new RectangleF(3, 3, Width - 6, Height - 6), _hover ? Theme.OnDark : Theme.OnDarkM);
        }
    }

    /// <summary>Resumo dos avisos, sempre à vista acima da dica: forma + texto, um clique abre a etapa Conferir.</summary>
    public class WarnStrip : Control
    {
        int _lvl; string _a = "", _b = "";
        public WarnStrip() { Height = 40; DoubleBuffered = true; Cursor = Cursors.Hand; SetStyle(ControlStyles.ResizeRedraw, true); }
        public void Set(int level, string head, string first) { _lvl = level; _a = head; _b = first ?? ""; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(_lvl >= 2 ? Theme.CritSoft : _lvl == 1 ? Theme.CautSoft : Theme.AccentSoft)) g.FillRectangle(b, ClientRectangle);
            using (var b = new SolidBrush(_lvl >= 2 ? Theme.Error : _lvl == 1 ? Theme.WarnFill : Theme.Accent)) g.FillRectangle(b, 0, 0, 3, Height);
            if (_lvl >= 1) Theme.Shape(g, _lvl, 12, 13, 13);
            int x = _lvl >= 1 ? 32 : 12;
            TextRenderer.DrawText(g, _a + "  ›", Theme.Bold, new Point(x, 3), Theme.Ink);
            TextRenderer.DrawText(g, _b, Theme.Small, new Rectangle(x, 20, Width - x - 6, 16), Theme.Ink2, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Linha do roteiro: número/✓, título, estado; destaque ciano no próximo passo.</summary>
    public class StepRow : Control
    {
        readonly int _n;
        StepState _s;
        bool _next, _hover;
        public string Command => _s?.Command;
        public string Tip => _s?.Tip;

        public StepRow(int n)
        {
            _n = n;
            DoubleBuffered = true;
            Height = 44; Width = 260;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 0, 3);
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void Set(StepState s, bool isNext) { _s = s; _next = isNext; Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bg = _hover ? Theme.CyanSoft : Theme.Paper;
            using (var br = new SolidBrush(bg)) g.FillRectangle(br, ClientRectangle);
            using (var pen = new Pen(_next ? Theme.Cyan : Theme.Line)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (_next) using (var br = new SolidBrush(Theme.Cyan)) g.FillRectangle(br, 0, 0, 4, Height);

            bool done = _s?.Done == true;
            var circle = new Rectangle(12, (Height - 24) / 2, 24, 24);
            using (var br = new SolidBrush(done ? Theme.Ok : _next ? Theme.Accent : Theme.ConcreteDark)) g.FillEllipse(br, circle);
            TextRenderer.DrawText(g, done ? "✓" : _n.ToString(), Theme.Bold, circle, done || _next ? Color.White : Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            string title = _s?.Title ?? "";
            if (_next) title += "   ← próximo passo";
            TextRenderer.DrawText(g, title, Theme.Bold, new Point(44, 5), _next ? Theme.Navy : Theme.Text);
            TextRenderer.DrawText(g, _s?.Status ?? "", Theme.Small, new Rectangle(44, 23, Width - 50, 16), Theme.TextMuted,
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Cartão de aviso: título, o que fazer, botões para resolver e selecionar as peças.</summary>
    public class WarningCard : Panel
    {
        public WarningCard(Warning w)
        {
            BackColor = Theme.Paper;
            Width = 260;
            Margin = new Padding(0, 0, 0, 4);
            Padding = new Padding(10, 6, 6, 6);
            var color = w.Severity == Severity.Erro ? Theme.Error : w.Severity == Severity.Atencao ? Theme.WarnFill : Theme.Accent;
            int lvl = w.Severity == Severity.Erro ? 2 : w.Severity == Severity.Atencao ? 1 : -1;
            // veredito HN: borda esquerda na cor do estado + símbolo (forma) no canto
            Paint += (s, e) =>
            {
                using (var br = new SolidBrush(color)) e.Graphics.FillRectangle(br, 0, 0, 3, Height);
                if (lvl >= 1) Theme.DrawState(e.Graphics, lvl, Width - 16, 8, 8);
            };

            var t = new Label { Text = w.Title, Font = Theme.Bold, ForeColor = Theme.Text, AutoSize = true, MaximumSize = new Size(240, 0), Location = new Point(10, 6) };
            var a = new Label { Text = w.Action, Font = Theme.Small, ForeColor = Theme.TextMuted, AutoSize = true, MaximumSize = new Size(240, 0) };
            Controls.Add(t);
            Controls.Add(a);
            a.Location = new Point(10, t.Bottom + 2);
            int y = a.Bottom + 4;

            int x = 10;
            if (!string.IsNullOrEmpty(w.Command) && w.Command != "UNITS")
            {
                var l = new LinkLabel { Text = "resolver", AutoSize = true, Font = Theme.Small, LinkColor = Theme.Cyan, Location = new Point(x, y) };
                l.LinkClicked += (s, e) => Shell.Run(w.Command);
                Controls.Add(l); x += 70;
            }
            if (w.Handles.Count > 0)
            {
                var l = new LinkLabel { Text = $"selecionar {w.Handles.Count} peça(s)", AutoSize = true, Font = Theme.Small, LinkColor = Theme.Cyan, Location = new Point(x, y) };
                l.LinkClicked += (s, e) => { Shell.PendingSelection = w.Handles; Shell.Run("HN_SELECIONAR"); };
                Controls.Add(l);
            }
            Height = y + 22;
        }
    }
}
