using System.Collections.Generic;
using System.Linq;

namespace HnMetal.UI
{
    /// <summary>Um comando do HN METAL DET como aparece na interface (faixa de opções, paleta, menus).</summary>
    public sealed class Cmd
    {
        public string Icon, Run, Label, Tip, Panel, Tab; public Fam Fam; public bool Big;

        /// <summary>Nome em duas linhas (botão grande da faixa): quebra no espaço mais perto do meio.</summary>
        public string TwoLines
        {
            get
            {
                int best = -1;
                for (int i = Label.IndexOf(' '); i >= 0; i = Label.IndexOf(' ', i + 1))
                    if (best < 0 || System.Math.Abs(i - Label.Length / 2) < System.Math.Abs(best - Label.Length / 2)) best = i;
                return best < 0 ? Label : Label.Substring(0, best) + "\n" + Label.Substring(best + 1);
            }
        }
    }

    /// <summary>
    /// Tabela única dos comandos da interface. A faixa de opções, a paleta e a folha de ícones saem daqui,
    /// para que um comando tenha sempre o mesmo nome, o mesmo ícone e a mesma dica em todo lugar.
    /// </summary>
    public static class Cmds
    {
        public const string TabModelo = "HN Modelo", TabDoc = "HN Documentação";
        static readonly List<Cmd> _all = new List<Cmd>();
        public static IReadOnlyList<Cmd> All => _all;
        public static IEnumerable<string> Panels(string tab) => _all.Where(c => c.Tab == tab).Select(c => c.Panel).Distinct();
        public static IEnumerable<Cmd> In(string tab, string panel) => _all.Where(c => c.Tab == tab && c.Panel == panel);
        public static Cmd Find(string run) => _all.FirstOrDefault(c => c.Run == run);

        static string _tab, _panel; static Fam _fam;
        static void P(string tab, string panel, Fam fam) { _tab = tab; _panel = panel; _fam = fam; }
        static void A(string icon, string run, string label, string tip, bool big = false) =>
            _all.Add(new Cmd { Icon = icon, Run = run, Label = label, Tip = tip, Panel = _panel, Tab = _tab, Fam = _fam, Big = big });

        static Cmds()
        {
            P(TabModelo, "Projeto", Fam.Projeto);
            A("obra", "HN_OBRA", "Dados da obra", "Cliente, obra, responsável e revisão: vão para o carimbo de todas as pranchas.", true);
            A("eixos", "HN_EIXOS", "Eixos", "Malha de eixos em planta. As peças já lançadas não se movem.", true);
            A("niveis", "HN_NIVEIS", "Níveis", "Níveis de trabalho (base, piso, topo) usados pelos pilares e pelas vistas.");
            A("movereixo", "HN_MOVEREIXO", "Mover eixo", "Desloca um eixo da malha; as peças que estão nele vão junto ou esticam.");
            A("bibliotecas", "HN_BIBLIOTECAS", "Bibliotecas", "Perfis, materiais e fixações do catálogo. Marque o que a obra usa.");
            A("importar", "HN_IMPORTAR_CYPE", "Importar CYPE", "Traz as barras do CYPE 3D e casa os perfis com o catálogo.");

            P(TabModelo, "Assistentes", Fam.Assistente);
            A("galpao", "HN_GALPAO", "Galpão", "Pórticos, terças, correntes, contraventos, telhas e ligações de uma vez.", true);
            A("cobertura", "HN_COBERTURA", "Cobertura", "Treliças, terças, travamentos e telhas sobre os apoios que você indicar.", true);
            A("mezanino", "HN_MEZANINO", "Mezanino", "Pilares, vigas principais e secundárias, piso, ligações, guarda-corpo e escada.", true);
            A("escada", "HN_ESCADA", "Escada", "Escada reta, em L ou em U: longarinas, degraus de chapa dobrada, patamar e guarda-corpo.");
            A("beiral", "HN_BEIRAL", "Beiral", "Prolonga as vigas da borda além do apoio, com terças no balanço, mão-francesa e testeira.");
            A("telhas", "HN_TELHAS", "Telhas sobre terças", "Panos de telha sobre as terças selecionadas: um por água, ou um por vão em leque, com divisa em chanfro.");
            A("telhascurvas", "HN_TELHASCURVAS", "Telhas calandradas", "Telha curva sobre as terças de um arco, com o raio de calandragem na lista.");
            A("guardacorpo", "HN_GUARDACORPO", "Guarda-corpo", "Montantes, corrimão, travessa intermediária e rodapé ao longo de um caminho ou de uma viga.");

            P(TabModelo, "Perfis", Fam.Modelar);
            A("pilar", "HN_PILAR", "Pilar", "Clique a posição em planta. O pilar vai da base ao topo escolhidos.", true);
            A("viga", "HN_VIGA", "Viga", "Clique as pontas. Continua da última ponta até Enter.", true);
            A("barra", "HN_BARRA", "Barra", "Peça linear qualquer, com a linha no centro da seção.");
            A("cruzamentos", "HN_PILAR Intersecoes", "Pilares nos eixos", "Janela em planta: um pilar em cada cruzamento de eixos.");
            A("vigavariavel", "HN_VIGAVARIAVEL", "Viga de alma variável", "Viga soldada com altura diferente em cada ponta; aberturas circulares opcionais.");
            A("perfildobrado", "HN_PERFILDOBRADO", "Perfil dobrado", "L, U, Ue, Z, Z enrijecido ou cartola com as medidas que você digitar.");
            A("composto", "HN_COMPOSTO", "Perfil composto", "Dois perfis iguais costas com costas ou em caixão (cantoneira, U, Ue).");

            P(TabModelo, "Chapas", Fam.Modelar);
            A("chapa", "HN_CHAPA", "Chapa avulsa", "Chapa retangular com malha de furos opcional, no ponto clicado.", true);
            A("chapacontorno", "HN_CHAPACONTORNO", "Chapa por contorno", "Chapa com o contorno de uma polilinha fechada do desenho.");
            A("planificar", "HN_PLANIFICAR", "Planificar dobrados", "Largura da tira de cada perfil de chapa dobrada do modelo, em Excel.");
            A("auditarchapas", "HN_AUDITARCHAPAS", "Auditar chapas", "Chapas por espessura; aponta as espessuras fora da tabela comercial.");
            A("listachapas", "HN_LISTACHAPAS", "Lista de chapas", "Chapas iguais juntas, com quantidade, área e peso; grava em Excel.");

            P(TabModelo, "Furos", Fam.Modelar);
            A("furo", "HN_FURO", "Furo na peça", "Furo redondo ou oblongo, ou série de furos, na alma ou nas mesas; sai no sólido, na marca e no NC1.", true);
            A("recorte", "HN_RECORTE", "Recorte de ponta", "Tira a mesa e parte da alma na ponta da viga; as medidas podem sair da viga de apoio.");
            A("entalhe", "HN_ENTALHE", "Entalhe", "Rasgo na largura inteira da seção, em cima ou embaixo, em qualquer ponto do comprimento.");
            A("corteplano", "HN_CORTEPLANO", "Corte por plano", "Corta a ponta da peça por um plano: por ângulo (em planta ou em elevação), por 3 pontos ou pela face de outra peça.");
            A("meiaesquadria", "HN_MEIAESQUADRIA", "Meia-esquadria", "Leva as pontas de duas peças até o canto e corta as duas na bissetriz, com folga opcional.");
            A("bocadelobo", "HN_BOCADELOBO", "Boca de lobo", "Corta a ponta de um tubo na forma do tubo redondo de apoio, em qualquer ângulo, com folga de solda.");
            A("ajustarponta", "HN_AJUSTARPONTA", "Ajustar ponta", "Prolonga (valor positivo) ou encurta (negativo) só a peça clicada, só na ponta clicada. A outra ponta não muda.");
            A("apagarcortes", "HN_APAGARCORTES", "Apagar cortes", "Tira o corte de ponta (plano, meia-esquadria, boca de lobo) das peças selecionadas: voltam ao esquadro.");
            A("apagarrecortes", "HN_APAGARRECORTES", "Apagar recortes", "Tira os recortes e entalhes das peças selecionadas.");
            A("copiarfuros", "HN_COPIARFUROS", "Copiar furação", "Leva os furos de uma peça para outras, nas mesmas distâncias.");
            A("apagarfuros", "HN_APAGARFUROS", "Apagar furos", "Tira os furos avulsos das peças selecionadas.");
            A("tabelafuros", "HN_TABELAFUROS", "Tabela de furação", "Furo padrão, borda mínima e passo mínimo de cada parafuso do catálogo; grava em Excel.");
            A("listafuros", "HN_LISTAFUROS", "Lista de furos", "Furos avulsos de cada marca (face, posição, diâmetro) e o resumo por diâmetro; grava em Excel.");

            P(TabModelo, "Parafusos", Fam.Ligar);
            A("parafmontagem", "HN_PARAFUSOSMONTAGEM", "Parafusos fábrica/obra", "Marca se os parafusos das ligações selecionadas são apertados na fábrica ou em obra.", true);
            A("listaparafusos", "HN_LISTAPARAFUSOS", "Lista de parafusos", "Parafusos, chumbadores e esticadores por especificação, separados em fábrica e obra; grava em Excel.");
            A("trocarparafuso", "HN_TROCARPARAFUSO", "Trocar parafuso", "Troca o parafuso das ligações selecionadas e refaz cada uma, conferindo bordas e espaçamentos.");

            P(TabModelo, "Soldagem", Fam.Ligar);
            A("soldamontagem", "HN_SOLDAMONTAGEM", "Solda: fábrica ou obra", "Marca se as chapas das ligações selecionadas são soldadas na fábrica ou em obra (solda de campo).", true);
            A("listasoldas", "HN_LISTASOLDAS", "Relatório de soldas", "Ligações soldadas, onde se solda e o que cada ligação define de solda; grava em Excel.");
            A("verobra", "HN_VEROBRA", "Ver o que é de obra", "Seleciona e enquadra as chapas soldadas em obra, ou os parafusos de obra.");

            P(TabModelo, "Macros", Fam.Travar);
            A("tercas", "HN_TERCAS", "Terças", "Selecione os apoios: uma terça por vão, nas posições que você escrever ao longo da água.", true);
            A("longarina", "HN_LONGARINA", "Longarina", "Ue por fora do pilar, com suporte soldado e 2 parafusos.");
            A("agulha", "HN_AGULHA", "Agulha / escora", "Corrente rígida ou escora; confere L/r ≤ 200.");
            A("correntes", "HN_CORRENTES", "Correntes", "Barras redondas entre as terças de uma água.");
            A("contravento", "HN_CONTRAVENTO", "Contravento", "X de barras (4 cantos do painel), tirante de uma barra ou escora de compressão (2 nós).");
            A("contraventox", "HN_CONTRAVENTOX", "Contravento X (cantoneira)", "Cantoneira: uma diagonal inteira, a outra cortada na chapa central, gusset nas 4 pontas.");
            A("maofrancesa", "HN_MAOFRANCESA", "Mão-francesa", "Cantoneiras travando o banzo inferior nas terças.");
            A("esticador", "HN_ESTICADOR", "Esticador", "Esticador no meio das barras redondas selecionadas.");
            A("secundarias", "HN_SECUNDARIAS", "Vigas secundárias", "Vigas igualmente espaçadas entre dois apoios paralelos, com o perfil ativo de viga.");

            P(TabModelo, "Ligações", Fam.Ligar);
            A("ligacoes", "HN_LIGACAO", "Todas as ligações", "Galeria com todas as ligações, cada uma com figura.", true);
            A("vigaviga", "HN_LIGVIGAVIGA", "Viga × viga", "Secundária na alma da principal: aleta, cantoneira dupla, chapa de topo ou assento.");
            A("vigapilar", "HN_LIGVIGAPILAR", "Viga × pilar", "Chapa de extremidade, com enrijecedores opcionais.");
            A("talasmesa", "HN_LIGTALASMESA", "Viga × pilar rígida", "Talas soldadas no pilar e parafusadas nas mesas da viga, chapa na alma e enrijecedores no pilar.");
            A("placabasedupla", "HN_PLACABASEDUPLA", "Placa de base dupla", "Uma placa só para dois pilares paralelos, centrada entre eles.");
            A("conectores", "HN_CONECTORES", "Conectores", "Pinos com cabeça na mesa de cima da viga mista, com passo e filas.");
            A("placabase", "HN_PLACABASE", "Placa de base", "Pilar × placa × chumbadores × graute × bloco.");
            A("chapatopo", "HN_CHAPATOPO", "Chapa de topo", "Apoio de treliça ou viga sobre o pilar.");
            A("cumeeira", "HN_CUMEEIRA", "Cumeeira", "Emenda de topo com duas chapas parafusadas.");
            A("gusset", "HN_GUSSET", "Gusset", "Chapa para contravento, agulha ou mão-francesa.");
            A("emenda", "HN_EMENDA", "Emenda", "Duas peças de topo: talas (I/H, U), talas de cantoneira ou flanges de tubo. Enter corta a peça num ponto e emenda ali.");
            A("consolo", "HN_CONSOLO", "Consolo", "Apoio de viga no pilar: assento de chapas com nervura ou toco de perfil I. A viga apoia e é parafusada.");
            A("tubochapa", "HN_TUBOCHAPA", "Tubo com chapa", "Chapa de ponta no tubo (rasgo ou tampa) ou ponta amassada, e gusset soldada no apoio.");
            A("vigaconcreto", "HN_VIGACONCRETO", "Viga em concreto", "Viga metálica apoiada sobre concreto: chapa de apoio, graute e chumbadores pela mesa de baixo.");
            A("flange", "HN_FLANGE", "Flange", "Chapa de flange na ponta de um tubo ou perfil, redonda ou retangular, com furação; opcionalmente com o contraflange e os parafusos.");
            A("travejamento", "HN_TRAVEJAMENTO", "Travejamento", "Dois perfis paralelos unidos por presilhas ou por diagonais de barra chata.");
            A("inserto", "HN_INSERTO", "Inserto em concreto", "Chapa com barras de ancoragem na face do concreto; a viga chega por chapa simples ou consolo.");
            A("suporteterca", "HN_SUPORTETERCA", "Suporte de terça", "Um suporte em cada cruzamento de terça com viga ou banzo.");
            A("enrijecedor", "HN_ENRIJECEDOR", "Enrijecedores", "No perfil I, no ponto clicado. Confere b/t.");
            A("chapacontravento", "HN_CHAPACONTRAVENTO", "Chapa contravento", "Chapa soldada no apoio da barra redonda, com porca e contraporca.");
            A("editarligacao", "HN_EDITARLIGACAO", "Editar ligação", "Clique qualquer peça da ligação: a janela reabre com os valores.");
            A("apagarligacao", "HN_APAGARLIGACAO", "Apagar ligação", "Apaga todas as peças da ligação clicada.");
            A("propagar", "HN_PROPAGARLIGACAO", "Propagar ligação", "Clique uma ligação pronta: o programa acha os nós iguais (mesmas peças, mesmos perfis, mesma posição) e repete em todos.");
            A("copiarligacao", "HN_COPIARLIGACAO", "Copiar ligação", "Clique a ligação modelo e indique os nós que recebem, mesmo que não sejam iguais.");
            A("refazerligacoes", "HN_REFAZERLIGACOES", "Refazer ligações", "Refaz as ligações das peças selecionadas depois de mover a peça ou trocar o perfil, com as mesmas medidas.");

            P(TabModelo, "Editar", Fam.Editar);
            A("inverter", "HN_INVERTER", "Inverter peça", "Troca as pontas: a abertura do U, Ue ou cantoneira passa para o outro lado.");
            A("espelhar", "HN_ESPELHAR", "Espelhar peças", "Espelha as peças em planta, com a abertura do perfil e os furos.");
            A("unir", "HN_UNIR", "Unir peças", "Junta peças alinhadas do mesmo perfil que estão ponta com ponta.");
            A("quebrar", "HN_QUEBRAR", "Quebrar peça", "Corta a peça em duas no ponto clicado, com folga opcional.");
            A("copiarvaos", "HN_COPIARVAOS", "Copiar por vãos", "Repete as peças selecionadas numa direção, com os vãos que você digitar (3x6000 4500).");
            A("propriedades", "HN_PROPRIEDADES", "Propriedades", "Troque perfil, material, giro e alinhamento de uma ou várias peças.");
            A("copiarprop", "HN_COPIARPROP", "Copiar propriedades", "De uma peça modelo para as selecionadas.");
            A("atualizar", "HN_ATUALIZAR", "Atualizar peças", "Refaz as peças com a seção do catálogo.");
            A("camadas", "HN_ATUALIZARCAMADAS", "Atualizar camadas", "Recoloca cada peça na camada da sua função.");
            A("grupos", "HN_GRUPOS", "Grupos iguais", "Sugere grupos de peças iguais para você escolher.");
            A("agrupar", "HN_AGRUPAR", "Agrupar", "Cria um grupo com as peças selecionadas.");
            A("desagrupar", "HN_DESAGRUPAR", "Desagrupar", "Tira as peças selecionadas do grupo.");

            P(TabDoc, "Auditoria", Fam.Conferir);
            A("verificar", "HN_VERIFICAR", "Verificar NBR 8800", "Confere as ligações (bordas, espaçamentos, folgas) e a esbeltez das barras.", true);
            A("verificarestrutura", "HN_VERIFICAR_ESTRUTURA", "Verificar estrutura", "Peças soltas, sobrepostas ou sem ligação.");
            A("avisos", "HN_AVISOS", "Avisos", "Lista dos avisos do modelo, com zoom em cada um.");
            A("colisao", "HN_COLISAO", "Colisão", "Peças que entram uma na outra e parafusos sobrepostos.");
            A("relatorioauditoria", "HN_RELATORIOAUDITORIA", "Relatório da auditoria", "Todos os itens da auditoria do modelo, com gravidade e situação; grava em Excel.");

            P(TabDoc, "Marcação", Fam.Conferir);
            A("marcas", "HN_MARCAS", "Marcar peças", "Grava a marca em cada peça: iguais com a mesma marca.", true);
            A("comparar", "HN_COMPARAR", "Comparar conjuntos", "Diz se dois conjuntos de peças são iguais e lista as diferenças.");
            A("tabelamarcas", "HN_TABELAMARCAS", "Tabela de marcação", "Uma linha por marca: função, perfil, material, quantidade, comprimento, peso e pintura; grava em Excel.");

            P(TabDoc, "Listas", Fam.Conferir);
            A("lista", "HN_LISTA", "Lista de material", "Perfis, chapas, parafusos, chumbadores, graute e telhas, com Excel.", true);
            A("compras", "HN_LISTACOMPRAS", "Lista de compras", "Barras por perfil, chapas por espessura e fixadores; grava em Excel.");
            A("planocorte", "HN_PLANOCORTE", "Plano de corte", "Encaixa as peças em barras de 6 ou 12 m, com a perda da serra; grava em Excel.");
            A("caderno", "HN_CADERNOLIGACOES", "Caderno de ligações", "As ligações do modelo por tipo e parâmetros iguais, com as verificações; grava em Excel.");
            A("nc1", "HN_NC1", "NC1 e DXF", "Um NC1 (DSTV) por marca, para a serra, e um DXF por chapa, para o corte.");
            A("listapersonalizada", "HN_LISTAPERSONALIZADA", "Lista personalizada", "Lista de peças com as colunas que você escolher, na ordem que escrever (MARCA;PERFIL;QTD…).");

            P(TabDoc, "Desenhos", Fam.Desenhar);
            A("desenho", "HN_DESENHO", "Gerar desenhos", "Escolha o que desenhar; cada desenho sai na escala própria.", true);
            A("vista", "HN_DES_VISTA", "Desenho específico", "Uma elevação, um corte por dois pontos ou as peças que selecionar.");
            A("destrelica", "HN_DES_TRELICA", "Treliça", "Vista frontal da treliça inteira e o detalhe do apoio.");
            A("desgerais", "HN_DES_GERAIS", "Gerais", "Eixos, locação, plantas e elevações.");
            A("despecas", "HN_DES_PECAS", "Peças", "Treliças, pilares, vigas e terças em 1:20.");
            A("desligacoes", "HN_DES_LIGACOES", "Ligações", "Detalhes de ligação em 1:10, com solda e parafusos.");
            A("deschapas", "HN_DES_CHAPAS", "Chapas", "Croqui de cada chapa diferente, com furação cotada.");
            A("cotar", "HN_COTAR", "Cotar seleção", "Cotagem automática dos objetos selecionados.");
            A("legendas", "HN_LEGENDAS", "Legenda e notas", "Legenda e notas gerais como desenho solto.");

            P(TabDoc, "Pranchas", Fam.Desenhar);
            A("pranchas", "HN_PRANCHAS", "Montar pranchas", "Distribui os desenhos nas pranchas, com carimbo HN.", true);
            A("auditarpranchas", "HN_AUDITAR_PRANCHAS", "Auditar pranchas", "Confere sobreposição, escala e carimbo de cada prancha.");
            A("plotar", "HN_PLOTAR", "Plotar PDF", "Plota todas as pranchas em PDF.");

            P(TabDoc, "Vistas", Fam.Vista);
            A("planta", "HN_PLANTA", "Planta", "Vista de trabalho em planta no nível escolhido.");
            A("elevacao", "HN_ELEVACAO", "Elevação", "Vista de trabalho na elevação de um eixo.");
            A("vistapeca", "HN_VISTAPECA", "Vista da peça", "Alinha a vista com a peça selecionada: de lado, de cima ou de ponta.");
            A("3d", "HN_3D", "Vista 3D", "Volta para a isométrica e o UCS do mundo.");
            A("janelas", "V2", "Janelas", "Uma, duas ou três janelas de trabalho (V1, V2, V3).");

            P(TabDoc, "Visualização", Fam.Vista);
            A("visib", "HN_VISIB", "Mostrar / esconder", "Liga e desliga as peças por função.");
            A("estilo", "HN_ESTILO", "Estilo visual", "Arame, unifilar, conceitual ou realista.");
            A("filtrar", "HN_FILTRAR", "Filtrar peças", "Seleciona as peças por perfil, material, marca ou função.");

            P(TabDoc, "BIM", Fam.Projeto);
            A("exportarifc", "HN_EXPORTARIFC", "Exportar IFC", "Grava as barras do modelo em IFC 2x3, com seção, marca e material, para Revit, Tekla, Navisworks e visualizadores.", true);

            P(TabDoc, "HN METAL", Fam.Projeto);
            A("paleta", "HN_METAL", "Paleta", "Mostra a paleta lateral do HN METAL DET.");
            A("navegador", "HN_NAVEGADOR", "Navegador", "Árvore do projeto: peças, ligações, marcas, desenhos e pranchas.");
            A("ajuda", "HN_AJUDA", "Ajuda", "Manual com o passo a passo de um galpão.");
        }
    }
}
