using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using HnMetal.Cad;
using HnMetal.Core;

namespace HnMetal.UI
{
    /// <summary>
    /// Paleta lateral do HN METAL DET.
    /// Princípios de UX aplicados:
    ///  - Roteiro visível: as etapas do projeto em ordem, com o "próximo passo" destacado;
    ///  - Estado sempre à vista: o que já foi feito, vista de trabalho atual, perfis atuais;
    ///  - Ajuda no lugar: passar o mouse num botão mostra a dica daquele botão no rodapé;
    ///  - Prevenção de erros: avisos com o que fazer e um clique para selecionar as peças envolvidas;
    ///  - Nada escondido: cada botão chama um comando com nome claro, que também pode ser digitado.
    /// </summary>
    public class MainPalette : UserControl
    {
        static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

        readonly Panel header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Theme.Navy };
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.Bold, Padding = new Point(10, 4) };
        readonly List<Panel> scrolls = new List<Panel>();
        readonly List<FlowLayoutPanel> flows = new List<FlowLayoutPanel>();
        Panel scroll;
        FlowLayoutPanel body;

        void AddTab(string title)
        {
            var page = new TabPage(title) { BackColor = Theme.Concrete };
            var sc = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Concrete };
            var fl = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(10, 6, 10, 12) };
            sc.Controls.Add(fl);
            page.Controls.Add(sc);
            tabs.TabPages.Add(page);
            scrolls.Add(sc); flows.Add(fl);
            sc.Resize += (s, e) => FitWidth();
        }
        readonly Panel tipPanel = new Panel { Dock = DockStyle.Bottom, Height = 92, BackColor = Theme.TipBg };
        readonly Label tipTitle = new Label { Text = "DICA", Font = Theme.Section, ForeColor = Theme.Warn, AutoSize = true, Location = new Point(10, 6) };
        readonly Label tipText = new Label { Font = Theme.Small, ForeColor = Theme.Text, AutoSize = false, Location = new Point(10, 24) };
        readonly LinkLabel tipNext = new LinkLabel { Text = "próxima dica ›", Font = Theme.Small, AutoSize = true, LinkColor = Theme.Cyan };

        readonly List<StepRow> steps = new List<StepRow>();
        readonly ComboBox cLevel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        readonly ComboBox cAxis = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        readonly CheckBox chkRef = new CheckBox { Text = "Malha 3D de referência", AutoSize = true, Font = Theme.Small };
        readonly LinkLabel lnkCol = ProfileLink(), lnkBeam = ProfileLink(), lnkBar = ProfileLink();
        readonly ComboBox cMat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        readonly Label lWarnHead = new Label { AutoSize = true, Font = Theme.Bold };
        readonly FlowLayoutPanel warnList = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0) };
        string _viewLabel = "";
        string _defaultTip = "";
        bool _loading;

        static LinkLabel ProfileLink() => new LinkLabel
        {
            AutoSize = true, Font = Theme.Bold, LinkColor = Theme.Navy, ActiveLinkColor = Theme.Cyan,
            LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(0, 4, 0, 0)
        };

        public MainPalette()
        {
            Font = Theme.Base;
            BackColor = Theme.Concrete;
            ForeColor = Theme.Text;
            HandleCreated += (s0, e0) => Theme.ApplyInputs(this);
            DoubleBuffered = true;

            header.Paint += PaintHeader;
            header.Resize += (s, e) => header.Invalidate();

            tipPanel.Controls.Add(tipTitle);
            tipPanel.Controls.Add(tipText);
            tipPanel.Controls.Add(tipNext);
            tipPanel.Resize += (s, e) => LayoutTip();
            tipPanel.Paint += (s, e) => { using (var p = new Pen(Theme.Warn, 3)) e.Graphics.DrawLine(p, 0, 0, tipPanel.Width, 0); };
            tipNext.LinkClicked += (s, e) => NextTip();

            AddTab("Modelar"); AddTab("Ligações"); AddTab("Pranchas"); AddTab("Visibilidade");
            scroll = scrolls[0]; body = flows[0];
            Controls.Add(tabs);
            Controls.Add(tipPanel);
            Controls.Add(header);

            BuildBody();
            NextTip();
        }

        // ------------------------------------------------------------------ layout

        void BuildBody()
        {
            // ROTEIRO
            body.Controls.Add(SectionTitle("ROTEIRO DO PROJETO"));
            for (int i = 0; i < 7; i++)
            {
                var row = new StepRow(i + 1);
                row.Click += (s, e) => { if (row.Command != null) Run(row.Command); };
                row.MouseEnter += (s, e) => ShowTip(row.Tip);
                row.MouseLeave += (s, e) => ShowTip(null);
                steps.Add(row);
                body.Controls.Add(row);
            }

            // MODELOS AUTOMÁTICOS
            body.Controls.Add(SectionTitle("MODELOS AUTOMÁTICOS"));
            var bShed = Btn("Assistente de galpão…", () => Run("HN_GALPAO"),
                "Gera o galpão inteiro: eixos, níveis, pórticos (alma cheia ou treliça), terças, correntes, mãos-francesas, longarinas, contraventos com esticadores, telhas e ligações. Depois tudo pode ser editado à mão.", 0, true);
            bShed.Height = 36; bShed.Tag = "full";
            body.Controls.Add(bShed);
            var bCis = Btn("Importar do CYPE 3D…", () => Run("HN_IMPORTAR_CYPE"),
                "No Cype3D: Arquivo › Exportar › CIS/2 (.stp). Aqui: escolha o arquivo, confira a troca de seções por perfis HN e importe. Em seguida a verificação da estrutura aponta eixos, ligações e travamentos que faltam.", 0, false);
            bCis.Height = 32; bCis.Tag = "full";
            body.Controls.Add(bCis);
            var bCov = Btn("Assistente de cobertura…", () => Run("HN_COBERTURA"),
                "Só a cobertura: vãos, distância entre treliças e apoios (pilar metálico, pilar de concreto, console ou viga de concreto), apoiada pelo banzo inferior ou pelo montante, biapoiada, com balanço, marquise ou contínua.", 0, true);
            bCov.Height = 34; bCov.Tag = "full";
            body.Controls.Add(bCov);
            var bMez = Btn("Assistente de mezanino…", () => Run("HN_MEZANINO"),
                "Mezanino completo: pilares, vigas principais nas linhas de pilares, vigas secundárias no mesmo nível, piso (steel deck, painel wall ou chapa xadrez), contraventamento opcional e as ligações (placa de base, viga × pilar, viga × viga).", 0, true);
            bMez.Height = 34; bMez.Tag = "full";
            body.Controls.Add(bMez);
            var lSoon = new Label { Text = "Em breve: escada, guarda-corpo.", AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 2, 0, 0) };
            body.Controls.Add(lSoon);

            // VISTA DE TRABALHO
            body.Controls.Add(SectionTitle("VISTA DE TRABALHO"));
            body.Controls.Add(Row(cLevel, Btn("Planta", () =>
            {
                if (cLevel.SelectedIndex >= 0) Run("HN_PLANTA " + (cLevel.SelectedIndex + 1));
                else Run("HN_PLANTA");
            }, "Planta no nível escolhido: o plano de trabalho fica na cota do nível. Bom para pilares, vigas de piso e terças.", 90)));
            body.Controls.Add(Row(cAxis, Btn("Elevação", () =>
            {
                if (cAxis.SelectedItem is string ax) Run("HN_ELEVACAO " + ax);
                else Run("HN_ELEVACAO");
            }, "Elevação no eixo escolhido: o plano de trabalho fica no plano vertical do eixo. Bom para pórticos, tesouras e contraventos.", 90)));
            var b3d = Btn("Vista 3D", () => Run("HN_3D"), "Volta para a vista isométrica 3D e o UCS do mundo.", 120);
            chkRef.Margin = new Padding(8, 7, 0, 0);
            chkRef.CheckedChanged += (s, e) => { if (!_loading) Run("HN_REF3D"); };
            Hover(chkRef, "Liga/desliga a malha 3D (eixos repetidos em cada nível + verticais nos cruzamentos). Desligue para ver só as peças.");
            body.Controls.Add(Row(b3d, chkRef));
            body.Controls.Add(Grid4(
                Btn("Topo", () => Run("VT"), "Vista de topo (atalho VT)."),
                Btn("Frente", () => Run("VF"), "Vista frontal (atalho VF)."),
                Btn("Lateral", () => Run("VL"), "Vista lateral (atalho VL)."),
                Btn("Iso", () => Run("VI"), "Isométrica (atalho VI).")));
            body.Controls.Add(Grid4(
                Btn("Arame", () => Run("D1"), "Estilo arame (D1): o mais leve para editar."),
                Btn("Unifilar", () => Run("D4"), "Só os eixos das peças (D4): navegação leve em modelos grandes. Clique de novo para voltar."),
                Btn("Conceitual", () => Run("D2"), "Estilo conceitual (D2): cores por tipo de peça."),
                Btn("Realista", () => Run("D3"), "Estilo realista (D3).")));
            body.Controls.Add(Grid4(
                Btn("1 janela", () => Run("V1"), "Uma janela só (V1)."),
                Btn("2 janelas", () => Run("V2"), "Planta + 3D lado a lado (V2)."),
                Btn("3 janelas", () => Run("V3"), "Topo, frente e 3D (V3)."),
                Btn("Ajuda", () => Run("HN_AJUDA"), "Guia rápido com todos os atalhos.")));
            var lView = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 2, 0, 0), Name = "lView" };
            body.Controls.Add(lView);

            // PERFIS ATUAIS
            body.Controls.Add(SectionTitle("PERFIS PARA LANÇAR"));
            body.Controls.Add(ProfileRow("Pilar", lnkCol, MemberKind.Pilar));
            body.Controls.Add(ProfileRow("Viga", lnkBeam, MemberKind.Viga));
            body.Controls.Add(ProfileRow("Barra", lnkBar, MemberKind.Barra));
            var lMat = new Label { Text = "Material", AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 8, 6, 0), Width = 52 };
            cMat.SelectedIndexChanged += (s, e) => { if (!_loading && cMat.SelectedItem is string m) { Settings.Material = m; Settings.Save(); } };
            Hover(cMat, "Material aplicado às próximas peças lançadas. Para mudar peças existentes: selecione e use Propriedades.");
            body.Controls.Add(Row(lMat, cMat));
            var lnkLib = new LinkLabel { Text = "Bibliotecas de perfis…", AutoSize = true, Font = Theme.Small, LinkColor = Theme.Cyan, Margin = new Padding(0, 4, 0, 0) };
            lnkLib.LinkClicked += (s2, e2) => Run("HN_BIBLIOTECAS");
            Hover(lnkLib, "Escolha as bibliotecas ativas (Gerdau, Comercial) ou crie a sua a partir delas.");
            body.Controls.Add(lnkLib);

            // LANÇAR
            body.Controls.Add(SectionTitle("LANÇAR"));
            body.Controls.Add(Grid2(
                Btn("Pilar", () => Run("HN_PILAR"), "Clique a posição em planta (ou em elevação). O pilar vai da base ao topo escolhidos. Opções: Perfil, Niveis, Giro.", primary: true),
                Btn("Pilares nos cruzamentos", () => Run("HN_PILAR Intersecoes"), "Faça uma janela em planta: um pilar em cada cruzamento de eixos dentro dela. Cruzamentos que já têm pilar são pulados."),
                Btn("Viga", () => Run("HN_VIGA"), "Clique as pontas. Continua da última ponta (viga contínua) até Enter. Topo da viga na linha clicada.", primary: true),
                Btn("Barra", () => Run("HN_BARRA"), "Peça linear qualquer, com a linha no centro da seção. Travamentos têm botões próprios abaixo.")));

            // TRAVAMENTOS (separados das barras comuns)
            body.Controls.Add(SectionTitle("TRAVAMENTOS"));
            body.Controls.Add(Grid2(
                Btn("Longarina", () => Run("HN_LONGARINA"), "Ue com a abertura para baixo, por fora do pilar; propõe o suporte soldado no pilar com 2 parafusos."),
                Btn("Agulha / escora", () => Run("HN_AGULHA"), "Corrente rígida ou escora (compressão): parafusada nas almas; confere L/r ≤ 200."),
                Btn("Correntes", () => Run("HN_CORRENTES"), "Barras redondas entre as terças de uma água, presas na alma com arruela e porca."),
                Btn("Contravento X", () => Run("HN_CONTRAVENTO"), "Clique os 4 cantos do painel: X com esticadores e chapas soldadas nos apoios."),
                Btn("Mão-francesa", () => Run("HN_MAOFRANCESA"), "Escolha o banzo inferior (ou a viga) e as terças: cantoneira dos dois lados, chapa no banzo e parafusos."),
                Btn("Esticador", () => Run("HN_ESTICADOR"), "Coloca esticador no meio das barras redondas selecionadas.")));

            // ====== aba LIGAÇÕES
            body = flows[1];
            body.Controls.Add(SectionTitle("LIGAÇÕES E DETALHES"));
            body.Controls.Add(Grid2(
                Btn("Todas as ligações…", () => Run("HN_LIGACAO"), "Galeria com todas as ligações, cada uma com figura: escolha o que quer ligar e depois a solução. As medidas, parafusos e soldas são editáveis na janela seguinte.", primary: true),
                Btn("Viga × viga", () => Run("HN_LIGVIGAVIGA"), "Viga secundária na alma da principal: aleta, cantoneira dupla, chapa de topo ou assento, com recorte da mesa. Clique a secundária perto da ponta e depois a principal."),
                Btn("Gusset", () => Run("HN_GUSSET"), "Chapa gusset para contravento, agulha ou mão-francesa em cantoneira, U ou barra chata: soldada no apoio, barra parafusada ou soldada. Selecione as barras."),
                Btn("Placa de base", () => Run("HN_PLACABASE"), "Pilar × placa × chumbadores × graute × bloco. Selecione os pilares: a janela confere bordas, folga da porca e embutimento (NBR 8800)."),
                Btn("Chapa de topo", () => Run("HN_CHAPATOPO"), "Apoio de treliça ou viga sobre o pilar: chapa no topo e parafusos fora da projeção do pilar."),
                Btn("Viga × pilar", () => Run("HN_LIGVIGAPILAR"), "Chapa de extremidade: clique a viga perto da ponta e o pilar. A viga é ajustada até a face do pilar; enrijecedores opcionais."),
                Btn("Cumeeira", () => Run("HN_CUMEEIRA"), "Emenda de topo: clique as duas vigas perto da cumeeira. Duas chapas parafusadas."),
                Btn("Suporte de terça", () => Run("HN_SUPORTETERCA"), "Selecione as terças e depois as vigas/banzos: um suporte em cada cruzamento."),
                Btn("Enrijecedores", () => Run("HN_ENRIJECEDOR"), "Clique o perfil I no ponto desejado. Confere b/t ≤ 0,56√(E/fy)."),
                Btn("Correntes", () => Run("HN_CORRENTES"), "Selecione as terças de uma água: barras redondas entre elas a 1/2 ou 1/3 do vão."),
                Btn("Contravento X", () => Run("HN_CONTRAVENTO"), "Clique os 4 cantos do painel: duas barras em X, com esticadores."),
                Btn("Esticador", () => Run("HN_ESTICADOR"), "Coloca esticador no meio das barras redondas selecionadas."),
                Btn("Chapa contravento", () => Run("HN_CHAPACONTRAVENTO"), "Selecione as barras redondas: chapa soldada no pilar/viga, perpendicular à barra, com arruela e porca/contraporca. A barra é cortada no comprimento certo."),
                Btn("Mão-francesa", () => Run("HN_MAOFRANCESA"), "Clique a terça e a viga: duas cantoneiras travando a mesa inferior da viga."),
                Btn("Editar ligação", () => Run("HN_EDITARLIGACAO"), "Clique qualquer peça da ligação: a janela reabre com os valores e a ligação é refeita."),
                Btn("Apagar ligação", () => Run("HN_APAGARLIGACAO"), "Clique qualquer peça: apaga todas as peças daquela ligação.")));

            // EDITAR (volta para a aba Modelar)
            body = flows[0];
            body.Controls.Add(SectionTitle("EDITAR"));
            body.Controls.Add(Grid2(
                Btn("Propriedades", () => Run("HN_PROPRIEDADES"), "Selecione uma ou várias peças: troque perfil, material, giro, alinhamento. Só muda o que você alterar."),
                Btn("Copiar propriedades", () => Run("HN_COPIARPROP"), "Clique uma peça modelo e selecione as que recebem perfil, material, giro e alinhamento."),
                Btn("Atualizar peças", () => Run("HN_ATUALIZAR"), "Refaz as peças com a seção do catálogo (após editar o .csv, ou se alguém escalou uma peça)."),
                Btn("Eixos / níveis", () => Run("HN_EIXOS"), "Muda a malha de eixos. As peças já lançadas não se movem."),
                Btn("Grupos de peças iguais", () => Run("HN_GRUPOS"), "Sugere grupos (treliças iguais, pilares, peças soltas, ligações) para você escolher. Alterar uma peça agrupada pergunta se aplica às demais.", primary: true),
                Btn("Desagrupar", () => Run("HN_DESAGRUPAR"), "Tira as peças selecionadas do grupo."),
                Btn("Atualizar camadas", () => Run("HN_ATUALIZARCAMADAS"), "Recoloca cada peça na camada da sua função (pilares, treliças, terças, longarinas, correntes, agulhas, contraventos...)."),
                Btn("Agrupar seleção", () => Run("HN_AGRUPAR"), "Cria um grupo com as peças selecionadas.")));

            // ====== aba PRANCHAS
            body = flows[2];
            body.Controls.Add(SectionTitle("CONFERIR"));
            body.Controls.Add(Grid2(
                Btn("Lista de material", () => Run("HN_LISTA"), "Perfis, chapas, parafusos, chumbadores, graute e telhas, com exportação para Excel.", primary: true),
                Btn("Marcar peças", () => Run("HN_MARCAS"), "Grava a marca em cada peça (BS1, MT1, DG2…): iguais com a mesma marca, numeração que não muda depois. Os assistentes já marcam ao gerar; use aqui depois de lançar ou alterar peças à mão."),
                Btn("Verificar NBR 8800", () => Run("HN_VERIFICAR"), "Confere todas as ligações (bordas, espaçamentos, folgas) e a esbeltez das barras. Lista na linha de comando."),
                Btn("Ajuda", () => Run("HN_AJUDA"), "Guia rápido do HN METAL DET com o passo a passo de um galpão.")));

            // DESENHOS: cada desenho por comando, na escala do tipo, já cotado e com título
            body.Controls.Add(SectionTitle("DESENHOS"));
            body.Controls.Add(Grid2(
                Btn("Gerar desenhos", () => Run("HN_DESENHO"), "Escolha o que desenhar (eixos, locação, plantas, elevações, peças, ligações, chapas). Cada desenho sai no Model, na escala proposta para o tipo, com cotas, chamadas, título e escala. Selecione antes uma peça ou ligação para ela já vir marcada.", primary: true),
                Btn("Desenho específico…", () => Run("HN_DES_VISTA"), "Você pede UM desenho: a elevação de um eixo, um corte por dois pontos, as peças que selecionar (uma treliça, um nó) ou o detalhe de uma ligação. Sai cotado, com chamadas e título, na escala do tipo. Dica: selecione as peças antes de clicar."),
                Btn("Treliça: vista frontal + apoio…", () => Run("HN_DES_TRELICA"), "Clique uma barra da treliça: sai a vista frontal da treliça inteira (painéis cotados, alturas, inclinação, perfis) e o detalhe da ligação de cada apoio, com chapas, parafusos e chumbadores chamados."),
                Btn("Ligações", () => Run("HN_DES_LIGACOES"), "Detalhes de ligação em 1:10 (1:5 a 1:20 conforme o tamanho), com vista complementar, solda e parafusos."),
                Btn("Peças", () => Run("HN_DES_PECAS"), "Treliças, pilares, vigas e terças em 1:20 (1:10 a 1:50). Peça longa de seção constante sai com vista interrompida."),
                Btn("Chapas", () => Run("HN_DES_CHAPAS"), "Croqui de cada chapa diferente (CH1, CH2…) em 1:5, com furação cotada, quantidade e peso."),
                Btn("Cotar seleção", () => Run("HN_COTAR"), "Cotagem automática dos objetos selecionados: parciais por dentro, total por fora, chamada dos furos. A escala é proposta pelo tamanho do desenho."),
                Btn("Legenda e notas", () => Run("HN_LEGENDAS"), "Insere a legenda (cores, hachuras, solda) e as notas gerais como desenho solto, na prancha atual ou no Model, para você posicionar.")));

            // FINALIZAR
            body.Controls.Add(SectionTitle("FINALIZAR — PRANCHAS"));
            string[] fc = { "HN_VERIFICAR_ESTRUTURA", "HN_PRANCHAS", "HN_AUDITAR_PRANCHAS", "HN_PLOTAR" };
            for (int i = 0; i < 4; i++)
            {
                var row = new StepRow(i + 1);
                string cmd = fc[i];
                row.Click += (s2, e2) => Run(cmd);
                row.MouseEnter += (s2, e2) => ShowTip(row.Tip);
                row.MouseLeave += (s2, e2) => ShowTip(null);
                finish.Add(row);
                body.Controls.Add(row);
            }
            // ====== aba VISIBILIDADE
            body = flows[3];
            body.Controls.Add(SectionTitle("MOSTRAR / ESCONDER ELEMENTOS"));
            body.Controls.Add(Grid2(
                Btn("Mostrar tudo", () => Run("HN_VISIB *\n1"), "Liga todas as camadas do HN METAL DET.", primary: true),
                Btn("Só estrutura principal", () => Run("HN_VISIB !\n1"), "Pilares, vigas, treliças e eixos; esconde terças, travamentos, ligações e telhas.")));
            foreach (var v in Roles.Visibility)
            {
                string label = v.Item1;
                var cb = new CheckBox { Text = label, AutoSize = true, Checked = true, Font = Theme.Base, Margin = new Padding(2, 3, 0, 3) };
                cb.CheckedChanged += (s3, e3) => { if (!_loading) Run($"HN_VISIB {label}\n{(cb.Checked ? 1 : 0)}"); };
                Hover(cb, "Liga/desliga: " + string.Join(", ", v.Item2) + ".");
                visBoxes[label] = cb;
                body.Controls.Add(cb);
            }
            body.Controls.Add(new Label { Text = "Cada tipo de peça tem a sua camada (cor e liga/desliga). Desenhos antigos: use Atualizar camadas (aba Modelar › Editar).",
                AutoSize = true, MaximumSize = new Size(260, 0), Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 8, 0, 0), Tag = "full" });

            flows[0].Controls.Add(lWarnHead);
            flows[0].Controls.Add(warnList);
            body = flows[0];
        }

        readonly Dictionary<string, CheckBox> visBoxes = new Dictionary<string, CheckBox>();

        readonly List<StepRow> finish = new List<StepRow>();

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
            int w = Math.Max(240, (scrolls.FirstOrDefault(x => x.ClientSize.Width > 50)?.ClientSize.Width ?? 280) - 22);
            foreach (var fl in flows)
                foreach (Control c in fl.Controls)
                    if (c is StepRow || c.Tag as string == "full") c.Width = w;
            foreach (Control c in warnList.Controls) c.Width = w;
        }

        Control SectionTitle(string t)
        {
            var l = new Label
            {
                Text = t, Font = Theme.Section, ForeColor = Theme.TextMuted, AutoSize = false, Height = 26,
                TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 4), Tag = "full", Width = 260
            };
            l.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, l.Height - 1, l.Width, l.Height - 1); };
            return l;
        }

        Control Row(params Control[] cs)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
            foreach (var c in cs) { c.Margin = new Padding(0, c.Margin.Top, 6, 0); p.Controls.Add(c); }
            return p;
        }

        Control Grid2(params Button[] bs)
        {
            int rows = (bs.Length + 1) / 2;
            var t = new TableLayoutPanel
            {
                ColumnCount = 2, RowCount = rows, AutoSize = false, Tag = "full",
                Width = 260, Height = rows * 36, Margin = new Padding(0, 2, 0, 2)
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            foreach (var b in bs) { b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 0, 4, 4); t.Controls.Add(b); }
            // a altura de cada linha acompanha o texto (2 linhas quando o rótulo não cabe na largura da coluna)
            void Fit()
            {
                int cw = Math.Max(50, t.ClientSize.Width / 2 - 4 - 14), total = 0;
                for (int r = 0; r < rows; r++)
                {
                    int h = 36;
                    for (int k = 2 * r; k < Math.Min(bs.Length, 2 * r + 2); k++)
                        h = Math.Max(h, TextRenderer.MeasureText(bs[k].Text, bs[k].Font, new Size(cw, 0), TextFormatFlags.WordBreak).Height + 16);
                    if (Math.Abs(t.RowStyles[r].Height - h) > 0.5f) t.RowStyles[r].Height = h;
                    total += h;
                }
                if (t.Height != total) t.Height = total;
            }
            t.Resize += (s, e) => Fit();
            Fit();
            return t;
        }

        Control Grid4(params Button[] bs)
        {
            var t = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, AutoSize = false, Tag = "full", Width = 260, Height = 32, Margin = new Padding(0, 2, 0, 2) };
            for (int i = 0; i < 4; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            foreach (var b in bs) { b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 0, 3, 3); b.Font = Theme.Small; t.Controls.Add(b); }
            return t;
        }

        Button Btn(string text, Action a, string tip, int width = 0, bool primary = false)
        {
            var b = Theme.FlatButton(text, primary, width);
            b.Click += (s, e) => a();
            Hover(b, tip);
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
            if (logo != null)
            {
                int h = 30, w = logo.Width * h / Math.Max(1, logo.Height);
                g.DrawImage(logo, new Rectangle(x, 12, w, h));
                x += w + 10;
            }
            using (var br = new SolidBrush(Color.White)) g.DrawString("HN METAL DET", Theme.Title, br, x, 8);
            using (var br = new SolidBrush(Color.FromArgb(151, 163, 170))) g.DrawString("◆ ESTRUTURAS METÁLICAS · V" + Plugin.Version, Theme.Section, br, x + 1, 34);
            using (var br = new SolidBrush(Theme.AccentOnDark)) g.DrawString("Vista: " + _viewLabel, Theme.Small, br, 12, 54);
            using (var pen = new Pen(Theme.AccentOnDark, 2)) g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        void LayoutTip()
        {
            tipText.Size = new Size(Math.Max(100, tipPanel.Width - 20), tipPanel.Height - 44);
            tipNext.Location = new Point(Math.Max(10, tipPanel.Width - tipNext.Width - 10), tipPanel.Height - 20);
        }

        void ShowTip(string tip)
        {
            if (tip == null) { tipTitle.Text = "DICA"; tipText.Text = _defaultTip; }
            else { tipTitle.Text = "SOBRE ESTE BOTÃO"; tipText.Text = tip; }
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
            Set(lnkCol, Settings.ColumnProfile);
            Set(lnkBeam, Settings.BeamProfile);
            Set(lnkBar, Settings.BarProfile);
        }

        /// <summary>Atualiza tudo a partir do retrato do desenho.</summary>
        public void UpdateFrom(ModelSnapshot s)
        {
            _loading = true;
            try
            {
                var p = s.Project;
                _viewLabel = WorkPlanes.CurrentLabel;
                header.Invalidate();

                // roteiro
                var st = Advice.Steps(s);
                int next = st.FindIndex(x => !x.Done);
                for (int i = 0; i < steps.Count && i < st.Count; i++)
                    steps[i].Set(st[i], i == next);
                var fs = FinishSteps(s);
                int fn = s.Members.Count == 0 ? -1 : fs.FindIndex(x => !x.Done);
                for (int i = 0; i < finish.Count; i++) finish[i].Set(fs[i], i == fn);

                // visibilidade
                try
                {
                    var doc = ZwSoft.ZwCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                    if (doc != null)
                        foreach (var kv in Visibility.State(doc.Database))
                            if (visBoxes.TryGetValue(kv.Key, out var cbx)) { cbx.Checked = kv.Value ?? true; cbx.Enabled = kv.Value.HasValue; }
                }
                catch { }

                // níveis e eixos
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
                var lView = flows[0].Controls.Find("lView", false).FirstOrDefault() as Label;
                if (lView != null)
                    lView.Text = p.Grid.IsEmpty ? "Crie os eixos para usar as vistas de trabalho."
                               : p.Levels.Count == 0 ? "Defina os níveis para ter plantas por nível."
                               : "Em elevação, clique nos cruzamentos nível × eixo.";

                // material
                cMat.Items.Clear();
                foreach (var m in Catalog.Materials) cMat.Items.Add(m.Name);
                int mi = cMat.Items.IndexOf(Settings.Material);
                cMat.SelectedIndex = mi >= 0 ? mi : (cMat.Items.Count > 0 ? 0 : -1);

                RefreshProfiles();

                // avisos
                var ws = Advice.Check(s).Where(w => w.Severity != Severity.Info || s.Members.Count > 0 || w.Command == "UNITS").ToList();
                warnList.SuspendLayout();
                warnList.Controls.Clear();
                if (ws.Count == 0)
                {
                    lWarnHead.Text = s.Members.Count == 0 ? "" : "✓ Nenhum aviso";
                    lWarnHead.ForeColor = Theme.Ok;
                }
                else
                {
                    lWarnHead.Text = $"⚠ {ws.Count} aviso(s)";
                    lWarnHead.ForeColor = ws.Any(w => w.Severity == Severity.Erro) ? Theme.Error : Theme.Warn;
                    foreach (var w in ws.Take(8)) warnList.Controls.Add(new WarningCard(w));
                }
                lWarnHead.Margin = new Padding(0, 10, 0, 4);
                warnList.ResumeLayout();
                FitWidth();
            }
            finally { _loading = false; }
        }

        void Run(string cmd) => PaletteHost.Run(cmd);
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
                l.LinkClicked += (s, e) => PaletteHost.Run(w.Command);
                Controls.Add(l); x += 70;
            }
            if (w.Handles.Count > 0)
            {
                var l = new LinkLabel { Text = $"selecionar {w.Handles.Count} peça(s)", AutoSize = true, Font = Theme.Small, LinkColor = Theme.Cyan, Location = new Point(x, y) };
                l.LinkClicked += (s, e) => { PaletteHost.PendingSelection = w.Handles; PaletteHost.Run("HN_SELECIONAR"); };
                Controls.Add(l);
            }
            Height = y + 22;
        }
    }
}
