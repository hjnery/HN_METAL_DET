# HN METAL DET — estado em 11/12/2026 e próximos passos

Documento de passagem do trabalho feito nas sessões do Claude (claude.ai) para o Claude Code. Ler junto com
`CLAUDE.md` (regras e padrões HN), `LEIA-ME.txt` (o que entrou em cada versão) e `PENDENTES_PRANCHAS.md`.

## Onde estamos
- Versão **2.10.0** (16/12/2026): junção do trabalho da sessão do PC-01 (teste do roteiro no ZWCAD 2025, cobertura em arco, correntes desencontradas) com o da nuvem; 252 testes. A sessão "Claude remote-control" do PC-01 é quem testa no ZWCAD; a da nuvem troca mensagens com ela (send_message) e junta pelo GitHub. O dono quer acompanhar tudo numa conversa só (a da nuvem).
- Versão 2.9.1 (correções do 1º teste dele no ZWCAD em 16/12/2026: contraventos de 480 m, 82 erros falsos da auditoria, janelas). Ele compilou e rodou a 2.9.0 no ZWCAD 2025: faixa, paleta, janelas, mover eixo, secundárias, filtrar, ver obra, listas e IFC funcionaram.
- Versão 2.9.0 (um comando novo em cada grupo: mover eixo, lista de chapas, ver obra, refazer ligações, trocar parafuso, vigas secundárias, vista da peça, tabela de marcação, lista personalizada, filtrar, exportar IFC, relatório da auditoria; antes a 2.8.0 com as 12 janelas antigas no arranjo novo; faixa e paleta nos grupos Projeto, Perfis, Chapas, Furos, Parafusos, Soldagem, Ligações; montagem fábrica × obra; listas de parafusos, soldas e furos; antes a 2.7.0 com formas T, Z e cartola, perfil dobrado sob medida, composto, viga de alma variável, espelhar, chapa por contorno, furos avulsos, planificação, emenda de T; antes a 2.6.0 com inverter, unir, quebrar, copiar por vãos, chapa avulsa, comparar conjuntos, tabela de furação, auditoria de chapas; antes a 2.5.0 com placa de base dupla, conectores e caderno de ligações, a 2.4.0 com plano de corte, lista de compras, NC1/DXF e colisão, a 2.3.0 com terças, viga × pilar com talas de mesa e contravento em X, a 2.2.0 com seis ligações novas, a 2.1.0 com propagar/copiar ligação e a 2.0.0, branch `claude/interface-padrao-zwmetal`, feito sobre a 1.9.0 do `claude/redesenho-ui-entrega1`):
  interface no padrão dos programas de detalhamento (faixa de opções, paleta por etapas, navegador, botão direito,
  modelos com nome), a partir do estudo do ZwMetal r408 (`docs/ESTUDO_ZWMETAL.md`).
  233 testes passando fora do CAD; plugin inteiro compila contra a API do ZWCAD 2025 (`tools/typecheck`), com e sem a faixa.
- **Nada das versões 1.4 a 2.9 rodou ainda dentro do ZWCAD.** O Henrique compila no PC dele (`build.bat` +
  `NETLOAD`) e manda prints; o roteiro está em `ROTEIRO_TESTE_ZWCAD.md` (123 passos; 114–123 da 2.9; 106–113 da 2.8; 31–38 da 1.9, 39–50 da 2.0, 51–59 da 2.1, 60–69 da 2.2, 70–78 da 2.3, 79–84 da 2.4, 85–88 da 2.5, 89–95 da 2.6, 96–105 da 2.7).
- Histórico da rodada "treliça até a prancha" (pedido dele de 19/11/2026):
  - Etapa 1 · auditoria (aprovada "como está") — 10 P0, 12 P1, 2 P2.
  - Etapa 2 · P0 corrigidos (v1.5): L-01 folga no nó, L-02 solda no nó, L-03 emenda de banzo, D-01..D-06, I-01.
  - Etapa 3 · P1 (v1.6): N-01..N-05, G-01, G-02, D-07, D-08, D-09, S-01, S-02; auditoria automática de 60
    treliças achou A-01..A-03 (corrigidos).
  - v1.7: importação do CYPE refeita (treliças reconstruídas para fabricação).
  - v1.8: importação **STP + DXF 3D** juntos, com chapas e chumbadores do cálculo (ver
    `docs/imagens/importacao/imp130_antes_depois.png`).

## Teste da 2.14.0 no ZWCAD (17/12/2026, sessão do PC)
- Passos 57 e 157 a 190 feitos; resultado por passo no fim do roteiro. Falta só o botão direito (57 e 152), com o mouse dele.
- **Corrigidos:** cota de altura das peças longas nas pranchas (media a linha de ruptura: 384 numa viga de 310; `ViewBreak.RupturaElem`); vão de 235 mm depois do patamar das escadas em L e em U; chapa de pé da ponta do guarda-corpo fora da viga; erro falso na janela do travejamento; "outra ligação igual" que contava a própria; avisos antigos do NC1 e do mezanino.
- **Pranchas já emitidas:** as folhas "PEÇAS" com vigas, pilares ou terças de mais de 3 m podem ter a cota de altura errada. Gerar de novo.
- Vistos e não mexidos: recorte e entalhe sem cota na prancha; ponta amassada abre com 2 linhas de parafusos e avisa para usar 1; diagonais do travejamento se sobrepõem no nó; modelo sem pilar ainda gera a folha de locação dos pilares; botão "Parafusos: fábrica ou obra" com a 3ª linha cortada na paleta.

## Teste da 2.10.4 no ZWCAD (17/12/2026)
- Passos 146 a 156, 58, 59 e 69 feitos e corrigidos (resultado no roteiro, depois do passo 156). Falta o 152 (botão direito).
- Vistos e não mexidos: textos de cotas muito próximas ainda se cobrem (pior na 14, 35 pares); cota total da planta de cobertura (prancha 03, 1:100) encosta na linha das cotas parciais; frechal de 5 m continua no aviso "sem correntes" (não tem peça vizinha para ligar).
- Para ele decidir: (a) arco de banzo reto, 154 peças com L/r > 200: trocar o perfil sozinho ou só avisar; (b) T-29, ligação do frechal com a treliça.

## Achados do teste de 16/12/2026 ainda abertos (perguntar a ele)
- Auditoria do galpão padrão: atenções falsas tiradas na 2.9.1 com o sim dele (16/12/2026): peças unidas por ligação lançada não contam como ponta solta / nó desencontrado. Sobram 4 linhas (esbeltez, 64 cruzamentos sem suporte, 96 "terças" sem correntes que são longarinas e frechais, 96 barras sem detalhe de nó): perguntar se são reais para ele.
- HN_TROCARPARAFUSO: testado no ZWCAD em 16/12/2026 (passos 129 e 131). A 1ª correção duplicava as ligações recusadas; agora `RebuildConn` recebe `aceitar` e descarta a transação.
- Passos 124 a 129 feitos no ZWCAD 2025 dele pelo Claude Code local em 16/12/2026. Vistos e não mexidos: (a) o cabeçalho da paleta soma as telhas (21,6 t) e o cartão "Conferir e listar" não (17.807 kg), sem dizer; (b) às vezes aparece uma barra de rolagem horizontal na paleta; (c) HN_TROCARPARAFUSO em todas as ligações leva cerca de 1 min sem mostrar andamento.
- HN_MOVEREIXO: correntes e mãos-francesas ficam na posição antiga do vão.
- Lista de parafusos 2 dele saiu com tudo em Fábrica: confirmar se ele teclou Enter (todas) em vez de selecionar dois pilares.
- Relatório de soldas: todas as ligações saem "(não definida na ligação)".
- O computador dele (PC-01) não pode ser usado desta sessão na nuvem (Windows não disponível para a conta).

## Igualar ao ZwMetal: o que falta (pedido dele de 16/12/2026: "implemente logo tudo que não temos")
Feito até a 2.4: interface, propagar/copiar ligação, catálogos Gerdau, 6 ligações, terças, viga × pilar rígida,
contravento em X, plano de corte, lista de compras, NC1 (cabeçalho) + DXF de chapa, colisão.
**Para ele confirmar (2.9):** os comandos HN_REFAZERLIGACOES e HN_TROCARPARAFUSO usam o mesmo código de HN_EDITARLIGACAO, mas o laço
sobre várias ligações só foi compilado, não testado (os testes não alcançam os comandos). O IFC foi validado com ifcopenshell
(0 erros, geometria conferida em 3 peças); falta abrir em Revit/Tekla/Navisworks. HN_SECUNDARIAS leva as pontas ao eixo do apoio.
O painel "Travamentos" virou "Macros" e "Conferir" virou "Auditoria" (nomes do ZwMetal).

**Para ele confirmar (2.8):** padrão sem marcação = parafuso, chumbador e esticador em obra e solda na fábrica (fui eu que pus);
a marcação de montagem se perde quando a ligação é editada (ela é refeita); o relatório de soldas não calcula comprimento.
Janelas de propriedades, grupos, conferência das pranchas, importação e editor de perfis passaram pelo mesmo código das outras,
mas não foram fotografadas (dependem do CAD): só o teste dele confirma.

**Para ele confirmar (2.7):** a planificação usa a linha média com cantos vivos (sem raio de dobra nem fator K); o bloco BO do NC1
(face v/o/u, referência "u") foi escrito de memória do formato DSTV e não foi testado em máquina; `HN_FURO` só confere se o furo cabe
(não aplica borda e passo da NBR 8800); a viga de alma variável e o composto não têm verificação de resistência. As ligações antigas
não foram testadas com as formas novas (T, Z, cartola, composto): podem recusar ou sair erradas.

**A lista atualizada do que falta e o placar por grupo estão em `docs/ESTUDO_ZWMETAL.md` (seções 0 e 5); a lista abaixo é a da 2.4.**
Falta, na ordem sugerida (cada bloco é uma rodada; ver `docs/ESTUDO_ZWMETAL.md`, seção 2):
1. Ligações (placa de base dupla, conectores e caderno feitos na 2.5): viga em concreto, consolo em toco, emenda de T; propagar/copiar
   para emenda, inserto e chapa do X (talas de mesa, consolo e tubo com chapa já propagam); caderno de ligações.
2. Macros: unir terças, deslocar/inverter/editar terça, telhas calandradas, beiral, frechal, copiar por vãos,
   contravento em tirante e de compressão, vigas secundárias; escada e guarda-corpo.
3. Chapas avulsas (rápida, por contorno, dobrada, planificar) e furos avulsos (série, tabela de furação) —
   é o que permite pôr furos e recortes no NC1.
4. Usinagem avulsa (recorte, entalhe, corte por plano, boca de lobo, meia-esquadria, quebrar perfil).
5. Marcação e listas: comparar conjuntos, rótulos avulsos, listas personalizadas, estoque de retalhos.
6. Perfis: composto livre, seção variável, castelada, perfil de usuário por pontos; catálogos T, Z, cartola, L desigual.
7. Solda oficina × campo, vistas vivas, IFC de saída, concreto (viga, laje, estaca), editar eixo levando as peças.

## Rodada 2.3 (pedido dele de 16/12/2026: instalador r410, vídeo e 2 fotos do ZwMetal)
- Feito: N-01 `HN_TERCAS`, N-02 `HN_LIGTALASMESA`, N-03 `HN_CONTRAVENTOX` (ver LEIA-ME "NOVO NA 2.3").
- r410 × r408, arquivos abertos: só 3 carimbos de cliente, 3 perfis de usuário por pontos e um arquivo de estilos
  regravado. As mudanças reais estão no código protegido, que não é aberto.
- Do vídeo, falta: deslocar/inverter uma terça só, "ponto no nó", folga do apoio, editar terças lançadas, e as
  macros unir terças, telhas calandradas, beiral, frechal, copiar por vãos, escadas, guarda-corpos, tubos, caldeiraria.
- Ideia anotada do r410: perfil desenhado pelo usuário (seção por pontos).
- Contravento em X: só cantoneira; a diagonal cortada é recriada invertida quando a aba cairia do outro lado.

### Para ele confirmar (2.5)
- Limites usados em `HN_CONECTORES` (Anexo O da NBR 8800): passo ≥ 6 d e ≤ 8 × laje, altura ≥ 4 d, filas ≥ 4 d,
  pino fora da alma com Ø ≤ 2,5 × mesa. Pino padrão proposto: Ø 19 × 105, passo 200, aço ASTM A108.
- Plano de corte "Misto": 12 m para I/H, 6 m para os demais.

### Suspeita para ele decidir (não corrigida)
- `HN_GUSSET` em **cantoneira** com alinhamento no centro: a chapa é posta no eixo da peça, e não encostada na aba; fica 20 a 30 mm afastada da aba e o lado varia. No contravento em X novo a
  chapa já vai na aba (parâmetros internos `_abaN`/`_abaOff`); o `HN_GUSSET` em si ficou como estava. Perguntar
  se corrige o comando antigo do mesmo jeito.

## Ordem das próximas rodadas (decisão dele, 02/12/2026)
1. **Redesenho da interface** — entrega 1 agora (abaixo).
2. **Auditoria do código** (qualidade, sem função nova; mesmo formato da auditoria do CALCSAP).
3. **Fechar o P1 da treliça** (lista abaixo).
4. **Projeto-piloto**: TRELICA_130 detalhada até prancha DWG/PDF no padrão HN.

## 1 · Redesenho da interface
Pedido original dele: interface, usabilidade e gráficos "no nível de TQS, CYPE, SAFE, RFEM, Tecnometal", com
"cara séria de programa de engenharia, não infantilizada". Duas entregas; ele testa no ZWCAD entre uma e outra.

**Entrega 1 — FEITA na 1.9.0 (aguardando o teste dele no ZWCAD, passos 31–38).** Proposta aprovada em 02/12
(`docs/PROPOSTA_UI_ENTREGA1.md`, U-01 a U-09): tema único v3.3 em `Theme.cs`; `SchemaForm` com seções na lateral,
campos em grade, verificações em tabela e rodapé único; `GridForm` e `VariantForm` no mesmo padrão; janelas
redimensionáveis e com `AutoScaleMode.Dpi`. Decisões dele: lista lateral numerada; botão principal à direita, depois
de Cancelar; janelas redimensionáveis. Imagens: `docs/imagens/ui_v19/` (antes × depois reais, claro/escuro/150 %).

Pendências da entrega 1 (não verificáveis fora do Windows / fora do escopo aprovado):
- Escala de 125–150 % no Windows real: só simulada no Mono (`HN_ESCALA=1.5`). As janelas antigas passaram a usar
  `AutoScaleMode.Dpi` pelo `Theme.StyleDialog`, mas o que elas desenham em `Paint` ainda tem medidas fixas.
- Janelas ainda no arranjo antigo (posições fixas), só com o tema novo: `ProjectForm`, `LibraryForm`, `LevelsForm`,
  `BomForm`, `AuditForm`, `DrawingsForm`, `SheetPreviewForm`, `SheetAuditForm`, `MemberPropsForm`, `GroupsForm`,
  `ImportMapForm`, `ProfilePicker`. Perguntar se entram na entrega 2 ou numa 2b.
- `LibraryForm`: o texto de ajuda sob a lista sai cortado em uma linha ("…mais acima na"); já era assim na 1.8.
- Pré-visualização do galpão: a cota "8 × 5 = 40 m" da planta fica sob a legenda (desenho, já era assim).

**Entrega 2 — FEITA na 2.0.0 (11/12/2026), ampliada a pedido dele.** Ele mandou o instalador do ZwMetal r408 e pediu
para refazer a interface no padrão dele, dispensando a aprovação prévia por imagens ("Você tem minha permissão").
O que entrou (I-01 a I-07 no `LEIA-ME.txt`):
- `src/UI/Icons.cs` (ícones em vetor, cor por família) e `src/UI/Cmds.cs` (tabela única dos comandos: nome, ícone,
  dica, painel). **Comando novo na interface = uma linha em `Cmds.cs` + um desenho em `Icons.cs`.**
- `src/UI/RibbonHost.cs`: faixa de opções pela API `ZwSoft.Windows` (ZdWindows.dll). Só compila com `HN_RIBBON`,
  que o `HN_METAL.csproj` define quando acha `ZdWindows.dll` na pasta do ZWCAD; sem ela o plugin compila igual.
- `src/UI/MainPalette.cs` reescrita por etapas; `Shell` (no mesmo arquivo) é a ponte com o CAD, então a paleta e o
  navegador abrem no `uishot`. `src/UI/NavigatorPalette.cs` + `src/Core/ProjectTree.cs` (árvore, etapas, resumo).
- `src/ShellCommands.cs`: HN_NAVEGADOR, HN_FAIXA, HN_MESMA_MARCA, HN_MESMA_LIGACAO, HN_ZOOM_SELECAO, HN_IR_PRANCHA e
  o menu do botão direito (`ContextMenus`).
- `src/Core/Presets.cs` + barra "Modelo" no `SchemaForm` (modelos com nome em %APPDATA%\HN_METAL\modelos).
- Imagens reais em `docs/imagens/ui_v20/` (03 a 07); 01 e 02 são ILUSTRAÇÃO da faixa dentro do ZWCAD
  (`tools/uishot/proposta/Mock.cs`), porque a faixa é do ZWCAD e não abre fora dele.

Riscos que só o ZWCAD confirma (roteiro 39–50): a faixa aparecer e voltar depois de trocar o espaço de trabalho; o
botão direito usar a seleção atual; `_.ISOLATEOBJECTS`/`_.UNISOLATEOBJECTS` existirem com esse nome; a paleta com duas
abas (HN METAL DET / Navegador) no `PaletteSet`; o comando encadeado `HN_SELECIONAR` + outro pelo navegador.

**Funções do ZwMetal que ainda não temos (não são interface; cada uma pede decisão dele antes).** Lista completa
em `docs/ESTUDO_ZWMETAL.md` §2 e §5. Ordem sugerida: propagar/copiar ligação e caderno de ligações · plano de corte
e lista de compras · NC1 (DSTV) e DXF de chapas · colisão e peças duplicadas · comparar conjuntos · tabela de furação
(chave, borda, passo por bitola) · escada e guarda-corpo · emendas de U/L/T/tubo · catálogos CS/CVS/VS, Z e cartola.
As 12 janelas no arranjo antigo (lista acima) continuam só com o tema novo.

**Igualar ao ZwMetal ("iguale o nosso ao dele, para depois evoluirmos", 11/12/2026) — em rodadas.**
- Rodada 1 — FEITA na **2.1.0**: `HN_PROPAGARLIGACAO` e `HN_COPIARLIGACAO` (`src/Cad/ConnCopy.cs`,
  `src/ConnCopyCommands.cs`, `tests/PropagarTests.cs`). Nó igual = mesma função + mesmo perfil das peças, mesma ponta,
  mesmo ângulo (cos ±0,05) e mesma face (mesa/alma). Não repete as ligações que dependem de ponto clicado.
  Roteiro 51–57, sem teste no ZWCAD.
- Também na 2.1.0: favoritos e usados por último na escolha do perfil (`src/Core/ProfileMemory.cs`, roteiro 58).
- Também na 2.1.0, catálogos ("Procure os perfis da Gerdau na internet e use-os"): bibliotecas `Soldados` (CS, CVS, VS,
  CE/VE) e `Europeus` (IPE, HE, IPN) e +19 bitolas W/HP, das tabelas públicas da Gerdau em gsn.gerdau.com ("Tabela de
  Bitolas" e "Tabela de comparações entre perfis"). Conferência: as 86 bitolas W/HP em comum bateram com o nosso CSV;
  nos soldados, área e peso de cada linha batem com a geometria (teste `CatalogoNovoTests`). Roteiro 59.
  NÃO entraram: perfil T (a Gerdau tem tabela, mas falta a forma T no desenho/`ShapeKind`), Z e cartola dobrados e
  cantoneira de abas desiguais (a Gerdau não publica; falta fonte), séries soldadas acima de CS 350/CVS 400/VS 650.
- Rodada 2 — FEITA na **2.2.0** (proposta em `docs/imagens/proposta_ligacoes/`, aprovada por ele em 11/12/2026:
  "Aprovar as 6", verificações "só construtivas"): `HN_EMENDA` (talas I/U, cantoneira, flange de tubo; Enter corta a
  peça), `HN_CONSOLO`, `HN_TUBOCHAPA`, `HN_INSERTO`. Código em `src/Core/ConnectionDefsNovas.cs`,
  `src/Cad/ConnectionsNovas.cs`, `src/ConnNovasCommands.cs`, `src/Core/ConnSketchNovas.cs`; testes em
  `tests/LigacoesNovasTests.cs` (160 no total); fotos em `docs/imagens/lig_v22/`. Roteiro 60–69, sem teste no ZWCAD.
  Ficou devendo: consolo em toco de perfil; comprimento da tala como campo; furo oblongo desenhado; propagar/copiar
  para estas seis; emenda de perfil T (falta a forma T).
- **Placa de base dupla: ele respondeu "Siga o que tem no ZW"** (11/12/2026). Próxima rodada: estudar só o material
  público do ZwMetal (figuras e LEIA-ME da pasta da ligação) e propor a nossa, com imagem, antes de codificar.
- Depois: caderno de ligações · plano de corte e lista de compras · NC1/DXF · colisão · comparar conjuntos ·
  escada e guarda-corpo · catálogos T/Z/cartola/L desigual · 12 janelas antigas · padrão de detalhamento dos desenhos.

## 3 · P1 da treliça em aberto
| ID | Pendência | Decisão dele |
|---|---|---|
| P-01 | Carimbo: nº da ART, situação da emissão (preliminar/para aprovação/para fabricação…), quadro de revisões com várias linhas, referências cruzadas | CREA no carimbo: **só RNP 0711938121** (o padrão atual "20495/D-DF" está errado) |
| P-02 | Legenda de solda AWS e quadro de perfis na prancha | — |
| D-10 | Detalhe da chapa de topo sem o banzo que senta nela; detalhe de contravento em viga I sem a viga | — |
| E-01 | Presilhas das cantoneiras duplas | **calcular pela NBR 8800** (mínimo que atende a esbeltez da cantoneira isolada, 5.3.4); hoje sai fixo |
| — | Comparação peça a peça com o IFC do Tekla (GALPÃO e BK, em `referencias/`) | — |
| — | Agulha × estrutura: ligação nunca auditada | — |
| — | Vista frontal: rótulos de perfil sobrepostos na ponta direita e na cumeeira da treliça importada | — |
| — | Chumbador importado sai 442 mm (408 do DXF + parte acima da chapa): confirmar se os 408 do CYPE já incluem | perguntar |
| — | TRELICA_130 no CYPE: ganchos dos chumbadores de uma mesma chapa se cruzam; Ø 1/2" fora do catálogo (começa em 5/8"); chapa 9 → 9,5 mm | avisados no log; perguntar se corrige o catálogo |
| P2 | N-06 giro da seção no STP; N-07 símbolo de solda da diagonal; L-04 ganchos da placa de base todos para o mesmo lado; L-05 chapa lateral com 5 linhas de chumbadores pelo passo de 150 | — |
| S-03 | Arrumação dos desenhos em faixas (`Sheets.DrawStandalone`) nunca rodou no ZWCAD | depende do teste dele |

## Rodada seguinte (fora do escopo atual, anotado a pedido dele)
Nó com chapa de gusset (opção B do nó); emenda de campo / treliça em módulos; guarda-corpo e escada no mezanino;
reimportar do CYPE e comparar com o modelo editado; corte 3D real dos sólidos nos entalhes; comparação com o
ZwMetal (só pela ajuda pública); conteúdo mínimo completo das pranchas (`PENDENTES_PRANCHAS.md`).

## Projeto parado
`HN_METAL_CALC` (programa de cálculo, v0.12) está parado por decisão dele; não está neste repositório.

## Teste completo do roteiro no ZWCAD (16/12/2026): pendências
Corrigido nesta rodada: tubo com chapa inclinado, bloqueio de texto errado nas terças, contravento em X, falsas colisões, `HN_INVERTER`,
pedidos repetidos na linha de comando, NC1, lentidão de `HN_SOLDAMONTAGEM`/`HN_PARAFUSOSMONTAGEM`. O stub dos testes agora recusa contorno cruzado, como o ZWCAD.

| ID | Problema visto no ZWCAD | Situação |
|---|---|---|
| T-11 | Menu do botão direito não aparece: item com `Icon` some do menu do ZWCAD 2025 (`ShellCommands.cs`, `ContextMenus.Register`). Tirar o ícone e agrupar em "HN METAL DET". Com SHORTCUTMENU=0 o menu também não abre | corrigir |
| T-12 | Galpão: duas correntes chegam no mesmo furo da terça, com porcas e arruelas sobrepostas (160 pontos) e contadas em dobro na lista | **decisão dele** (desencontrar os furos ou outra solução) |
| T-13 | Pranchas: texto mais largo no ZWCAD que o estimado (`DrawStd.CharW`): notas passam da borda, sublinhado curto, "ESCALA" sobre o número | corrigir (mais grave) |
| T-14 | Pranchas: notas do nó típico sobre o título; "EMENDA" sobre montantes; cotas sobrepostas na vista 1:50 e no apoio A | corrigir |
| T-15 | Auditoria das pranchas acusa "Sem cotas" em folhas que têm cotas | corrigir |
| T-16 | Verificar estrutura em treliça sozinha: montantes contados como pilares sem placa de base | corrigir |
| T-17 | L/r dos banzos usa o comprimento total (1195) e 53 cantoneiras com presilhas a menos | **decisão dele** (critério) |
| T-18 | Importar HTML do CYPE com "Reconstruir as treliças" perde o aço do cálculo (A572 vira A36; A36 vira ZAR 345) | corrigir |
| T-19 | Importação do CYPE cria eixo em todo nó da treliça | corrigir |
| T-20 | Textos cortados na paleta (Vistas, Modelo) | corrigir |
| T-21 | `HN_EMENDA` recusa U dobrado, mas a mensagem diz que aceita "U" | feito na 2.10.2 (tala soldada); ele confirmou "aceitar" em 17/12/2026 |
| T-22 | ZWCAD fechou sozinho uma vez (erro interno em clr.dll) no segundo `HN_CONSOLO`; não repetiu em 4 tentativas; causa desconhecida | observar |
| T-23 | `D3` às vezes é atendido pelo ZwMetal instalado, que usa o mesmo nome | feito na 2.15.2 (`HN_D1` a `HN_D4`; a paleta chama esses) |
| T-24 | Propagar consolo também cria nos nós que já têm outra ligação viga × pilar | feito na 2.10.4 |

## Decisões dele em 16/12/2026 e situação (sessão do PC, branch claude/teste-zwcad-pc01)
- **T-12, correntes:** "desencontrar". Feito nos dois assistentes e no `HN_CORRENTES`: cada corrente com o seu furo, a 60 mm do vizinho (`SagRods.Gap`). Falta na correção automática da auditoria (`AuditRunner.SagRods`).
- **T-17, L/r dos banzos:** "entre travamentos". No plano, distância entre nós; fora do plano, entre terças (superior) ou mãos-francesas (inferior); vale o pior. **Feito na 2.10.1** (`Audit.ChordSpans`): os banzos são encadeados ponta a ponta (vale para o arco em segmentos), as pontas da cadeia contam como travadas, frechal conta como terça; o raio de giração e o limite 200 ficaram como estavam. A regra de presilhas passou para `TieRule.Count` (Core), usada pelo gerador e pela auditoria. Conferido só fora do CAD.
- **T-21, `HN_EMENDA` em U dobrado de banzo:** "usar soldado" (tala soldada por dentro da alma, a de `ChordSplice`, e não parafusos). **Não feito.**
- **Cobertura treliçada curva (pedido novo):** banzo em **segmentos retos de nó a nó**, soldados no nó, sem calandra; duas formas, banzo inferior reto e banzos paralelos. Gerador pronto no `HN_GALPAO` (campo Águas) e no `HN_COBERTURA` (campo Forma), com flecha, telha, terças, correntes e contraventos (`src/Core/RoofArc.cs`, `tests/ArcoTests.cs`). Conferido **só nos testes fora do CAD**.
  Falta: ver no ZWCAD (3D, mãos-francesas no banzo inclinado, colisão), ver as pranchas (nota da solda nos nós, medidas dos segmentos), passos no roteiro, LEIA-ME, manual e versão.
- Continuam abertas: T-11, T-13 a T-16, T-18 a T-20, T-22 a T-24 e os passos não feitos listados no `ROTEIRO_TESTE_ZWCAD.md`.

### Teste da 2.10.0 no ZWCAD (16/12/2026): itens novos
- **T-25, arco com banzo inferior reto: mão-francesa cruza o contravento de cobertura.** 4 lugares, nos vãos contraventados, junto ao beiral; no galpão de 20 m os eixos passam a 22 mm um do outro. O contravento vai reto de uma terça a outra e fica abaixo do arco; a mão-francesa comprida passa por ele. Não acontece em duas águas nem no arco de banzos paralelos. **Decisão dele (16/12/2026): "mão-francesa mais em pé". FEITO e conferido no ZWCAD:** só no arco, e só a mão-francesa que encosta no contravento, o ponto na terça chega mais perto da treliça até sobrar 10 mm entre as faces (`KneeClear` em `src/Core/RoofArc.cs`, `TrussKit.KneeReach`). No galpão de 20 m mudam 4 peças (o ponto na terça anda cerca de 150 mm); na cobertura de 15 m mudam 8. Se não couber, o assistente avisa. A conta da posição final da cantoneira saiu de `Connections.KneeBrace` para `KneeFrame`, usada pelos dois.
- **T-26, auditoria acusa "Nó desencontrado" na treliça que o próprio assistente gera.** 168 avisos num galpão de 4 vãos com treliça de duas águas, com a correção automática "Unir no mesmo ponto". O afastamento vem do nó soldado com folga de 12 mm, que é critério aceito. Os nós de treliça não devem entrar nessa conta; não usar a correção automática neles.
- **T-27, `HN_VISTAPECA` › Ponta com peça inclinada:** a peça aparece pequena, porque o enquadramento usa a caixa alinhada aos eixos do desenho (`FinishCommands.ShowHandles`).

### Versão 2.10.1 (16/12/2026)
- **T-25 feito** (sessão do PC, conferido no ZWCAD): no arco, a mão-francesa que encosta no contravento fica mais em pé; decisão do dono.
- **T-26 feito:** barras de treliça (banzos, diagonais, montantes) saem da conta de "Nó desencontrado" e da correção "Unir no mesmo ponto". Efeito colateral aceito: nó de treliça realmente fora de lugar (modelo importado ou feito à mão) deixa de ser acusado.
- **T-16 feito em parte:** montante vertical de treliça não conta mais como pilar na "fila de pilares sem contraventamento vertical". Falta conferir a auditoria da treliça isolada (`HN_TRELICA`) no ZWCAD.
- **T-17 feito** (ver acima). **Falta ver no ZWCAD** T-16, T-17 e T-26: passos 137 a 139 do roteiro.
- **Suspeita para o dono (critério, não mexi):** no galpão padrão com treliça de duas águas, 64 mãos-francesas `L 2" x 3/16"` têm L/r > 200 (comprimento até 2,8 m, raio mínimo ≈ 10 mm). A auditoria acusa como erro pelo critério que já existia. Decidir: perfil padrão maior, cantoneira dupla, ou tratar mão-francesa como peça só de travamento.
- **T-28 (novo, não corrigido):** no galpão em arco de banzos paralelos, a auditoria acusa 50 "cruzamento terça × viga sem suporte" entre o frechal/terça de beiral e o toco de 235 mm do banzo inferior sobre o pilar. Parece falso alarme; conferir no ZWCAD antes de mexer.
- Continuam abertas: T-11, T-13 a T-15, T-18 a T-24 (T-21 decidido e não feito), T-27 e os passos sem teste.

### Teste da 2.10.1 no ZWCAD (16/12/2026, sessão do PC) e correções
- **T-17 corrigido:** a 2.10.1 dividia o maior trecho pelo menor raio. No arco de banzos paralelos com flecha de 3 m, isso reprovava 36 segmentos do banzo inferior (5.773 mm, L/r 314). A decisão dele é o pior entre os dois planos: agora cada plano usa o seu trecho e o seu raio (U deitado: rx fora do plano, ry no plano), e o mesmo banzo dá 99 (`Audit.ChordBracing`).
- **T-16 feito:** montante não conta como pilar em "fora dos eixos" (acusava 252) nem em "sem placa de base". Não existe comando `HN_TRELICA`: a treliça sem pilares foi conferida pelo `HN_COBERTURA`.
- **T-28, causa achada:** eram 18 encontros do toco com o segmento seguinte do próprio banzo (falsos, corrigidos) e 32 do frechal com esse segmento. Os 32 continuam aparecendo: o par é falso, mas apontam uma falta real (T-29).
- **T-29 (novo): o frechal não tem ligação na treliça**, em nenhuma forma de cobertura do `HN_GALPAO`. Ele passa encostado no banzo, sem chapa nem parafuso, e a auditoria só acusa no arco de banzos paralelos. **Decisão dele:** qual ligação usar.
- **T-30 (antigo, grave, corrigido):** no `HN_COBERTURA` a auditoria dava "Barra solta no espaço" para todos os banzos inferiores, com a correção automática "Apagar a barra". A chapa de apoio sobre o concreto agora conta como apoio, e banzo com diagonal ou montante chegando nele nunca é oferecido para apagar.
- **Esbeltez que sobra é real (decisão dele):** com os perfis padrão, passam de L/r 200: 64 mãos-francesas no galpão de duas águas; 90 montantes, 108 diagonais e 96 mãos-francesas no galpão em arco de banzo reto (montantes de até 3,5 m, L/r até cerca de 226); 172 peças na cobertura em arco de banzo reto; 20 mãos-francesas na cobertura com balanço.
- Auditados no ZWCAD: galpão de alma cheia, duas águas e os dois arcos; cobertura de duas águas, dois arcos, marquise e com balanço. Falta a cobertura contínua.

### Versão 2.10.2 (16/12/2026)
- **Mão-francesa na treliça alta (pedido do dono: "sugira como agir melhor e siga"):** `KneeSlender` (`src/Core/RoofArc.cs`), usada no `ShedBuilder` e no `CoverBuilder`. Mais em pé só quando a 45° passa de L/r 200, até 2:1; senão fica a 45° e avisa. O comprimento é o final, já com a ligação (`TrussKit.KneeLength`). Não troca o perfil nem a altura da treliça. Só fora do CAD (`tests/MaoFrancesaEsbeltaTests.cs`).
- **Pendente de decisão do dono:** altura padrão da treliça no apoio. Ele disse que 1,0 m no apoio (2,08 m na cumeeira, vão/10) afasta demais os banzos. Com 600 mm (1,6 m na cumeeira, vão/12,5) todas as mãos-francesas `L 2" x 3/16"` passam. Valor padrão não foi mudado.
- **T-21 feito:** `HN_EMENDA` em U/Ue dobrado cria a tala soldada (`TrussKit.SplicePlate`, a mesma conta do gerador). Não confere a distância aos nós; só avisa na mensagem. Só fora do CAD.
- **T-27 feito:** `ShowHandles` enquadra pela caixa orientada da peça; `HN_VISTAPECA` usa janela mínima de 400 mm. Só fora do CAD.
- **T-16, T-17, T-28 (parte) e T-30:** corrigidos e conferidos no ZWCAD pela sessão do PC (commit e35a7f9).
- **Falta ver no ZWCAD:** passos 141 a 144 do roteiro.
- Continuam abertas: T-11, T-13 a T-15, T-18 a T-20, T-22 a T-24, T-28 (frechal × banzo, 32 avisos), T-29 e os passos sem teste.

### Versão 2.10.3 (16/12/2026)
- **Decisão do dono:** altura padrão da treliça no apoio do `HN_GALPAO` = 600 mm (era 1000). Feito em `ShedDef.Defaults`. O `HN_COBERTURA` continua com 800 mm (não foi perguntado). Galpão treliçado padrão: nenhuma mão-francesa fora de L/r 200 e nenhum erro na auditoria (teste fora do CAD). Falta ver no ZWCAD: passo 145.

### Teste da 2.10.2 e da 2.10.3 no ZWCAD (16/12/2026, sessão do PC)
- Passos 141 a 145 feitos; resultados no `ROTEIRO_TESTE_ZWCAD.md`. `KneeSlender` e `KneeReach` convivem: 0 colisões nos galpões de duas águas e nos dois arcos, com 600 e com 1000 no apoio.
- **T-21 completado:** o `HN_EMENDA` mede a distância da tala ao nó mais próximo e avisa abaixo de 225 mm (`ChordSplice.NodeDistance`). Só avisa, não recusa.
- **T-31 (novo):** `HN_VISTAPECA` › Ponta numa peça de estrutura montada: o enquadramento está certo, mas as peças vizinhas cobrem a seção. Sugestão: isolar a peça durante a vista.
- **Arco de banzo inferior reto com 600 mm no apoio:** caem de 294 para 154 as peças com L/r > 200; o assistente avisa 64 mãos-francesas de até 3,98 m. Continua **decisão dele** (perfis ou flecha).

### Versão 2.19.0 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Decisões dele (18/12):** aprovou as duas propostas (Ligações e Telhas); 2L: regra automática pelo vão (centro se vão ≥ espessura, senão duas por fora); cantoneira de esticamento = **perfil L do catálogo**; `HN_TELHAS` = **um pano por água** (em leque, um por vão).
- **Feito Ligações:** `Connections.GussetNode/GussetNodes/Hull/CompGap` em `src/Cad/Connections219.cs`; campos `pos` e `comp2` no gusset (`GussetAtBars`); refazer usa `_no`, `_barras`, `_pontas`; `HN_GUSSET` agora aceita barras verticais na seleção (no modo "No apoio" elas são ignoradas, como antes). `RodPlate`: `RodAngle`, campos `cant`, `compCant`, `invCant`; a cantoneira é `PartData` (não é membro: não entra na lista de perfis; avisado no LEIA-ME).
- Passos 228 a 233. 411 testes. (`HN_TELHAS` entrou na 2.20.0, abaixo.)

### Versão 2.20.0 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Feito:** comando novo `HN_TELHAS` (janela `TELHAS_TERCAS` em `src/Core/Defs220.cs`; `Connections.PlanSheets/FlatSheets`, `SheetPano`, `SheetRow` em `src/Cad/Telhas220.cs`; comando em `src/Telhas220Commands.cs`; testes em `tests/Telhas220Tests.cs`). Agrupa as terças por direção em planta (1°), fileiras (25 mm) e inclinação (1°); paralelas = um pano por água; mais de uma direção = leque, um pano por vão com divisa no meio das pontas das terças vizinhas (até 400 mm). Peça = `PartKind.Telha`, `ConnType "TELHA"`, `Spec "Telha <nome>"` (a auditoria do vão máximo já lê assim).
- **Limites avisados no LEIA-ME:** divisa só entre vãos selecionados juntos; linha das pontas pela 1ª e última fileira; sem campo "Um pano por vão"; telha não associada às terças; sem reedição por dois cliques.
- Passos 234 a 240. 418 testes. Com isso a lista de sugestões do dono de 17/12 está toda codificada; **nada da 2.15.2 à 2.20.0 foi visto no ZWCAD (passos 205 a 240)**.
- **Próximas opções (perguntar a ele):** tubos e caldeiraria; travejamento parafusado; pendências T-12, "Lista de parafusos 2", textos de cota sobrepostos.

### Regressão no ZWCAD (18/12/2026, depois da 2.20.11)
- Pedido dele: "Rodar o roteiro". Os passos 1 a 245 já tinham sido vistos no ZWCAD (sessão do PC) e 247 a 254 pelo `HN_TESTE_ROTEIRO`. Comando novo de teste `HN_TESTE_REGRESSAO` (`tools/zwteste/Regressao.cs`): gera num desenho limpo, com os valores iniciais, galpão alma cheia, galpão em treliça, os dois arcos, `HN_COBERTURA` e `HN_MEZANINO`; roda a auditoria do modelo (`AuditRunner.Run`) e mede com sólidos chapa × perfil (sem barras) e chapa × chapa de ligações diferentes.
- **Comparação 2.20.7 × 2.20.11 (mesmo teste):** auditoria igual; cruzamentos só diminuíram (alma cheia 138 → 90 chapa × perfil e 34 → 18 chapa × chapa; treliça 336 → 288 e 43 → 35; arcos 100 → 52 e 127 → 79; cobertura 204 → 172; mezanino 0). Nenhuma exceção.
- **2.20.12 (18/12/2026), "Corrigir os cruzamentos":** cumeeira cortada no plano da chapa (36 → 0), chapa da mão-francesa abaixo do banzo (→ 0), suporte de terça sobe o preciso sobre banzo não reto (chapa medida; aba a medir no ZWCAD, o PC caiu no meio da regressão). Chapa × perfil (execução 22012c): alma cheia 90 → 0, treliça 288 → 135, arcos 52/79 → 25, cobertura 172 → 88.
- **2.20.13 (18/12/2026), decisões dele:** (1) "Suporte na chapa de topo": suporte do frechal soldado na chapa de topo (apoio virtual `Connections.CapSupport`, guardado em `_apoioTopo` para refazer); (2) "Afastar a 1ª terça": `ShedLayout.FirstPurlinGap` (padrão 115 mm); (3) "Mover a chapa de contravento": `ShedLayout.BraceNodeShift` (padrão 155 mm, galpão e cobertura). Falta medir no ZWCAD (passos 255 a 258) — o PC caiu.
- **Cruzamentos que já existiam (para ele decidir a ordem):**
  - cumeeira do galpão alma cheia: a viga atravessa a chapa de extremidade da emenda (36×, até 41.809 mm³);
  - suporte de terça × banzo superior U da treliça (261× no galpão em treliça, 144× na cobertura, até 2.438 mm³): aba da cantoneira dentro do banzo;
  - chapa de topo do pilar × suporte de terça do beiral (27× nos galpões em treliça e arco, até 52.070 mm³);
  - chapa de extremidade viga × pilar × suporte de terça (18× no alma cheia, ~4.000 mm³);
  - chapas da mão-francesa × viga (27 a 54×, até 2.075 mm³); suporte de terça × chapa de contravento (2 a 20×, até 4.337 mm³); suporte de terça × pilar nos arcos (16×, 1.175 mm³); chapa de contravento × banzo U da cobertura (16×, 649 mm³).
- **Auditoria (já existia):** alma cheia "64 cruzamentos terça × viga sem suporte"; arco de banzo reto "154 peças comprimidas com L/r > 200" (decidido: só avisar).

### Versão 2.20.11 (18/12/2026, sessão da nuvem; visto no ZWCAD do PC-01 por medida)
- **Decisão dele (18/12):** contraporca da cantoneira de esticamento tocando a alma (passo 248, 197 mm³) = "Corrigir a cantoneira".
- **Feito (`RodPlate`, ramo da alma):** laço virou a função local `Ajusta()`. Na cantoneira o furo anda de 2,5 em 2,5 mm (`bIn`) até a borda livre `b − bIn` = `Nbr8800.MinEdge(d)`; o sólido e a origem usam `Fora()`. Se não basta, tenta as cantoneiras L de abas iguais da mesma família (dobrada ou não), aba maior e t ≥ t atual, em ordem de aba; a primeira que cabe entre as mesas e dá folga vira `p["cant"]`, refaz `Check(p)` e avisa "Cantoneira trocada de … para …". Quando o furo sai do meio da aba, tira a verificação inicial "Furo × borda da chapa" (supõe o meio) e diz a borda real.
- **Visto no ZWCAD:** 248: L 75x6,3 → L 100x6,3 (dobrada), furo 65/35 mm, 0 mm³ com o pilar (cantoneira, arruela, porcas). 247, 249 (0 chapa × chapa, 0 chapa × perfil) e 252 (0 textos sobrepostos) sem mudança.
- **Limite:** a troca de perfil é escolha geométrica (folga), não de resistência; a cantoneira nova fica na janela para ele conferir.
- 443 testes.

### Versão 2.20.10 (18/12/2026, sessão da nuvem; visto no ZWCAD do PC-01 por medida)
- **Decisão dele (18/12):** 8 nós do galpão padrão com as chapas das duas diagonais do X se tocando = "Afastar as chapas".
- **Causa (vista no ZWCAD na 2.20.9, diagnóstico `Hosts2` do `HN_TESTE_ROTEIRO`):** as duas barras chegam à mesma viga pelo mesmo lado, pontas a 21 mm uma da outra; com a chapa crescida por igual para 140 mm, as pontas de fora das chapas se cruzavam a ~100 mm da alma.
- **Feito (`RodPlate`):** `bIn` (furo → borda soldada) cresce de 10 em 10; lado de fora (`bh`) e largura (`b`) ficam com a medida original. Chapa `Rect(0, 0, bh + bIn, b)`, furo em (bh, bh); `Place` usa `e1·bIn`; ocupação entre mesas conta `bIn` do lado do apoio e `bh` do lado de fora. Mensagem "Chapa alongada do lado da alma…". Cantoneira e caso da ponta das mesas sem mudança.
- **Visto no ZWCAD (passo 253, `HN_TESTE_ROTEIRO`):** galpão padrão: 192 chapas/cantoneiras de contravento, 0 chapa × perfil, 0 chapa × chapa (eram 8 na 2.20.9); 247: chapa CH 12,5 x 80 x 110, 0 mm³ com o pilar (chapa, arruela, porcas); 252: 0 textos sobrepostos. Sem mudança: 248 cantoneira (contraporca 197 mm³, só aviso), 250 montante girado (aviso).
- 442 testes. Na cópia do PC-01 a mudança está como alteração local (sem commit), igual ao branch.

### Versão 2.20.9 (18/12/2026, ZWCAD no PC-01 pela sessão da nuvem)
- **Decisões dele (18/12):** contraporca na alma = "Aumentar o lado só o preciso"; lista de material = "Quebrar o texto em 2 linhas".
- **Feito:** `RodPlate`: na alma, laço que cresce `b` de 10 em 10 mm até `FolgaPorcas` (porca/contraporca e ponta da barra, com o raio lateral) ≥ 2 mm e ponta ≥ 5 mm, enquanto `ocupa` ≤ vão entre mesas; mensagem Ok com o aumento (ou Atenção se chegou ao máximo). Cantoneira não cresce. `Sheets.DrawBom`: `Quebra2` e linha da tabela com altura de duas linhas quando precisa.
- **Visto no ZWCAD (medida):** 247: chapa 80 → 130 mm, 0 mm³ com o pilar (chapa, porcas). Galpão: 0 peça de contravento × perfil; 252: 0 textos sobrepostos.
- **Ainda aberto:** galpão padrão: em 8 nós as duas chapas de contravento do mesmo lado da alma (as duas diagonais do X) se tocam 1,1 mm (75 mm³) com o lado maior; 248 cantoneira: contraporca ainda toca a alma (197 mm³), só aviso.
- 442 testes.

### Versão 2.20.8 (18/12/2026, teste no ZWCAD pela sessão da nuvem ligada ao PC-01)
- Sessão do PC desconectada; esta sessão ligou na pasta do PC-01 (só linha de comando, sem tela). Teste pelo comando `HN_TESTE_ROTEIRO` (`tools/zwteste`, DLL à parte, carregada com NETLOAD via COM): cria os casos dos passos 247 a 252 no ZWCAD 2025, mede volume comum entre sólidos (BoolIntersect) e conta textos sobrepostos nos layouts. Relatório em `saida/teste_zwcad/roteiro_247_252.txt` no PC.
- **Achado e corrigido:** `RodPlate.Place`: canto da espessura da chapa inclinada entrava (t/2)·|cos| no apoio (247: 1.457 mm³ na alma; galpão: 48 chapas × W310 e 8 chapa × chapa). `sPar += t/2·sign(den)`. Depois: 0 mm³ chapa × apoio e chapa × chapa.
- **Achado e corrigido:** símbolo de solda: 8 anéis de busca (eram 4). Textos sobrepostos nas 18 pranchas do galpão padrão: 6 → 2 (sobram 2 na tabela da lista de material: "COMPR. (mm)" × "kg/UN" e descrição longa do chumbador × material). Nenhum "E70XX" nem "TOPO DO BLOCO" × "BASE DA PLACA".
- **Visto no ZWCAD (por medida, sem tela):** 247/248 chapa e cantoneira na alma, entre as mesas; W150 com aviso e na ponta das mesas; 250/251 rasgos das diagonais 2CC sem cruzar (0 mm³), área 82.214 mm² (com montante girado, 6 rasgos, 0 mm³). Montante 2CC vertical com rotação 0 num plano XZ: aviso "está girada" e cruza (7.133 mm³), como esperado.
- ~~**Para ele decidir:**~~ (decidido na 2.20.9: aumentar o lado) contraporca do contravento cruza a alma quando a chapa vai até ela (247: 44 mm³; galpão: 48 contraporcas × W310, até 253 mm³; contraporcas dos dois lados se tocam em 8 nós).
- 441 testes.

### Versão 2.20.7 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Decisão dele (18/12):** 26 pares de textos sobrepostos que não são cotas = "Afastar os textos".
- **Feito (`Sheets.cs`, só compilado; não roda nos testes):** solda: retângulo ocupado e de busca inclui a cauda (`3,5 + TextW("E70XX", 0,7·TxCota) + 1`); níveis de detalhe: nível a menos de `TxCota + 2,5 + 2·TxNota + 4` do anterior escreve o nome embaixo da pílula.
- **A conferir no ZWCAD (passo 252):** recontar os pares de textos sobrepostos nas 18 pranchas do galpão padrão (eram 26); se sobrar algum de outro tipo, listar.
- 441 testes (inalterados).

### Versão 2.20.6 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Decisão dele (18/12):** gusset "Duas chapas por fora" em 2CC cruzando as abas deitadas = "Recortar a chapa".
- **Feito:** `src/Core/PolyCut.cs` (`Notch`: recorte de contorno, côncavo ou não, por faixa convexa que entra por uma borda; `SignedArea`). `Connections219.GussetNode`: com 2CC e duas chapas por fora, `AbasAlem` corta cada contorno da seção pelo plano da face interna da chapa (por lado, `sg`) e dá a faixa em pv de cada perfil que passa; faixa ± 2 mm, de −3 mm até além da chapa; contorno recortado usado no sólido, no `Shape` "PL|" e na área/peso. Aviso de borda mínima (furo × recorte) e de barra girada (faixa cobre a linha dos furos: não recorta).
- **Achado no teste:** o montante vertical do teste (treliça no plano XZ, rotação 0) sai com as costas das cantoneiras perpendiculares à chapa. Conferir no ZWCAD se o montante 2CC das treliças geradas fica assim (seria anterior a esta versão; não mexi no gerador).
- Passos 250 e 251. 441 testes.

### Versão 2.20.5 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Decisão dele (18/12):** chapa de contravento em perfil visto pelo lado da alma = "Levar até a alma".
- **Feito:** `Connections.RodPlate` ganhou a função local `Place(uf, hf)`; com `ShapeKind.I` e |u·X| > 0,9 tenta a alma (`hf = tw/2`, `uf = ±X`) e confere se chapa/cantoneira/nervuras cabem em `D/2 − tf` (sem raio de laminação); senão volta para a face da caixa com aviso. `Audit.Geometry`: `MesmoApoioNoMeio` dispensa "Nó desencontrado" entre pontas ligadas à mesma peça que passa entre elas. Testes em `tests/ContraventoAlmaTests.cs`.
- No galpão padrão muda o contravento de cobertura (48 chapas nas vigas W310): ponta da barra a 14 mm do centro da alma (antes 33,5).
- **Ainda para ele decidir:** ~~gusset "Duas chapas por fora" em 2CC~~ (decidido: recortar, 2.20.6); ~~26 pares de textos sobrepostos~~ (decidido: afastar, 2.20.7).
- Passos 247 a 249. 437 testes.

### Versão 2.20.4 (18/12/2026, botão direito no ZWCAD, PC01)
- Pedido dele (na conversa da nuvem, repassado): "Simule o botão direito do mouse e faça". Passos **57 e 152 vistos no ZWCAD 2025** com clique direito real (computer use), `SHORTCUTMENU` = 11.
- Menu abre em viga, chapa e parafuso com os 9 itens de `ContextMenus.Register`, sem ícone, direto no menu (o `Title` "HN METAL DET" não vira grupo no ZWCAD 2025). Itens executados: Aproximar da seleção, Selecionar a ligação inteira, Propagar.
- **Corrigido:** `HN_PROPAGARLIGACAO` com a seleção toda de UMA ligação usa essa ligação como modelo (`ConnectionDefs.SingleConn`, `ConnCopyCommands.SourceOf`); antes limpava a seleção e pedia o clique de novo. Reconferido: achou o nó igual, perguntou e criou.
- **Observado:** no PC dele `SHORTCUTMENU` estava 0 (menu não abre); com a peça selecionada, clique direito sobre o gizmo abre o menu do gizmo. Decidir se o plugin deve avisar quando `SHORTCUTMENU` = 0 (não mexi na configuração dele).
- 434 testes.

### Versão 2.20.3 (18/12/2026, teste no ZWCAD, PC01)
- Pedido dele na sessão do PC: "faça todos os testes pendentes antes da gente passar para os próximos implementações. Faça todos os passos." Passos **228 a 245 vistos no ZWCAD 2025** (resultado por passo no `ROTEIRO_TESTE_ZWCAD.md`). Com isso **tudo até a 2.20.1 foi visto no ZWCAD**, menos o que depende dele (abaixo).
- **Corrigido depois do teste (reconferido no ZWCAD):**
  - gusset em cantoneira: chapa na face de fora da aba que está no plano dela (`Connections219.LegFace`, usado em `GussetNode` e em `Connections.Gusset`); antes `tb/2` do eixo, a 23 mm da aba e cortando a aba deitada; aviso novo quando a aba de uma barra do nó está do outro lado;
  - `AxisMove.Ends`: mão-francesa achada pela ponta a até `MfTol` = 200 mm do eixo (prende na lateral do banzo, a 56,5 mm; com 5 mm ficava parada);
  - `DimTexts.Place`: a cota que cabe também procura lugar quando uma cota pequena da cadeia de dentro já desceu para o lugar dela (0 par cota × cota nas 18 pranchas do galpão padrão; eram 6);
  - `ShedDef.Check`/`CoverDef.Check`: telha "Não desenhar" não confere vão de telha (`Catalog.FindRoof` devolvia a primeira do catálogo: erro falso e pedido de confirmação);
  - `HN_TELHAS` escreve as linhas "Ok" (panos, peças, área, peso); `HN_CHAPACONTRAVENTO` com `UsePickSet`;
  - achados da 2.20.2: `HN_VERIFICAR` soma os avisos de geometria gravados na ligação (`ConnectionDefs.GeometryOnly`, uma linha por tipo); `Audit.SemCorrentes` (título diz terça/longarina/frechal; só fora do CAD, passo 246); `catch` vazio de `DisplayCommands.cs` virou `Diag.Note`.
- **Para ele decidir (com imagem em `saida/teste_zwcad/`, nada mudado):**
  - chapa de contravento / cantoneira de esticamento em pilar visto pelo lado da alma: `RodPlate` usa a face da caixa da seção (`Bf/2`, plano das pontas das mesas), então a peça fica a ~77 mm da alma, solta; é o caso do contravento vertical do galpão e já era assim na chapa perpendicular;
  - gusset "Duas chapas por fora" em 2CC cruza as abas deitadas;
  - 26 pares de textos sobrepostos nas pranchas que não são cotas (símbolo de solda "E70XX" nos detalhes; "TOPO DO BLOCO" × "BASE DA PLACA").
- **Abertos:** viga sobre `HN_CHAPATOPO` não é hospedeira da ligação (sem aviso no `HN_AJUSTARPONTA`); botões de estilo com o ZwMetal carregado (206); NC1 na máquina; cota total × parciais na planta de cobertura; `HN_COTAR` sem o `DimTexts`.
- 433 testes.

### Versão 2.20.2 (18/12/2026, teste no ZWCAD, PC01)
- Passos **205 a 227 vistos no ZWCAD 2025** (resultado por passo no `ROTEIRO_TESTE_ZWCAD.md`). Corrigido depois do teste:
  - janela do suporte de terça não aceitava o Aplicar (campo "Deslocamento ao longo da terça" vazio): `DefaultsCleat` grava 0 e `FieldDef.Or`/`FillEmpty` completam campo novo vazio em ligação antiga (`SchemaForm`);
  - cota de ângulo do corte inclinado: `SheetPieces.AngleLeg` (o texto caía dentro da peça na vista frontal);
  - aviso falso "Com esse deslocamento o suporte passa 95 mm…" em todo suporte de duas terças sem deslocamento (`Connections.PurlinCleat`);
  - **frechal sobre treliça (decisão dele em 18/12, com imagem):** fica no topo do pilar, por fora da ponta da treliça (`ShedBuilder.FrechalOffset`: meia aba inclinada + 10 mm de folga de montagem) e encostado na chapa de topo; antes entrava no banzo inferior, no montante de ponta e na chapa.
- **Vistos e não mexidos (perguntar a ele ou tratar na auditoria do código):** "terças sem correntes" conta longarinas e frechais (`Audit.cs`); o galpão manda ver `HN_VERIFICAR`, mas ele só refaz as contas dos parâmetros e não mostra os avisos de geometria do suporte; viga sobre `HN_CHAPATOPO` não é peça da ligação (o `HN_AJUSTARPONTA` não avisa); `catch { ok = false; }` vazio em `src/DisplayCommands.cs`.
- **Abertos:** passos 228 a 245 no ZWCAD (não pedidos na sessão do PC); botões de estilo com o ZwMetal carregado (206); botão direito (57/152); NC1 na máquina.
- 427 testes.

### Versão 2.20.1 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- Pedido dele: "Faça todos os passos pendentes, deixe tudo resolvido, e após isso resolva as pendências antigas." Os passos 205 a 240 estão sendo feitos pela sessão do PC-01 (voltou a funcionar em 18/12; estava nos passos 219 a 225 e achou defeito no campo "Deslocamento ao longo da terça" do suporte).
- **Feito:** `DimTexts` (`src/Core/DimTexts.cs`, usado em `Sheets.Dim`: texto de cota pequena centrado, alternando acima/abaixo, `Dimtmove = 2` + `TextPosition`); confirmação do "Enter = todas" em `Montagem28Commands.Marcar`; `Erection.WeldDetails` cai nas linhas de "filete" do `def.Check`; `AxisMove.Ends` com `EndMove.Factor` (mão-francesa inteira; corrente/tirante/agulha proporcional no vão vizinho).
- **Abertos:** cota total × parciais na planta de cobertura; T-22 (observar); `HN_COTAR` sem o `DimTexts`; passos 205 a 245 no ZWCAD; botão direito (57/152) precisa do mouse dele.
- Passos 241 a 245. 425 testes.

### Propostas enviadas em 18/12/2026 (aprovadas por ele no mesmo dia)
- **Ligações (2.19.0):** gusset "Nas peças" (várias barras + banzo, sem mexer no comprimento; em 2L, uma chapa no centro se o vão entre perfis ≥ espessura, senão duas por fora) como opção nova do `HN_GUSSET`; "Cantoneira de esticamento" + "Inverter cantoneira" como solução nova do `HN_CHAPACONTRAVENTO`. Hoje: `Connections.Gusset` é de uma barra e ajusta a barra; `RodPlate` é chapa perpendicular.
- **Telhas (2.20.0):** comando novo `HN_TELHAS` (não existe macro de telha plana avulsa; só `RoofPanel` nos assistentes e `HN_TELHASCURVAS`): pano por água ou por vão, em leque cortado em chanfro na divisa do apoio, bordas pela 1ª e última fileira + beiral, "Parar nas pontas das terças".
- Imagens (fora do repositório): `prop219/ligacoes_proposta.png` e `prop219/telhas_proposta.png`, script `prop219.py` no rascunho da sessão.

### Versão 2.18.1 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- Pedido dele: "Faça todos os testes necessários dos passos pendentes, aí siga para as implementações novas." A sessão do PC estava desconectada (limite de uso até 15h30 de Fortaleza); recado deixado para ela fazer os passos 205 a 227 quando voltar e ele confirmar lá.
- `tests/RoteiroPendenteTests.cs` (207, 221, 225 no nível do modelo). **Defeito achado e corrigido:** `SheetPlanner.Details` não tinha `case RodWeb` (o detalhe da corrente nunca saía); `DetailInfo` ganhou o texto da corrente.
- 208 conferido só por leitura (`DrawNotes` marca "notas" no título e no texto de continuação). 206 só no ZWCAD.

### Versão 2.18.0 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **Feitos os itens 1, 2 e 3** do grupo "Terças e suporte de terça": `PurlinMacro.Read` (leque: `Water.Fan/FanMin/FanMax`; ponta de baixo = a de fora no primeiro apoio horizontal), `PurlinMacro.Build` (ponta chanfrada com `Connections.CutEndByPlane`, normal = direção do apoio × Y da terça, folga/2; só em apoio do meio e acima de 2° do esquadro), `Connections.PurlinCleatAngled` em `src/Cad/Connections218.cs` (chapa dobrada = duas metades unidas, forma 2D planificada via `PartFactory.CopyShape`; campo `emAngulo`; `_hostB` = segunda terça, usado ao refazer), `Connections.PurlinCleats` (usado pelo `HN_SUPORTETERCA`, junta pares em ângulo).
- Limites avisados no LEIA-ME: dobra em canto vivo, sem desconto de dobra; `desl` não vale em ângulo; desenho da janela do `HN_TERCAS` não mostra o leque.
- **A conferir no ZWCAD com atenção:** `Solid3d.TransformBy` + união das duas metades (o simulador não faz sólidos); lado da chapa em relação à alma nas duas terças; corte chanfrado sem sobreposição.
- **Grupos da lista dele ainda não começados:** Telhas (itens 6 a 8) e Ligações (itens 11 e 12). Perguntar a ordem; imagens antes de codificar.
- Passos 222 a 227. 400 testes.

### Versão 2.17.0 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- Grupo "Terças e suporte de terça" aprovado com imagem (4 itens). Decisões dele: alma da terça em leque **segue a opção "Alma" da janela**; chapa dobrada **acima de 2°** entre as terças; **codificar e testar tudo junto**.
- **Feito o item 4:** campo `desl` no suporte de terça e recuo automático (`Connections.PurlinCleat`, `_recuo`). No suporte parafusado no banzo o recuo é limitado pela largura do apoio (diferença para a imagem, avisada no LEIA-ME).
- **Falta (2.18.0):** `HN_TERCAS` com apoios em leque ou sequência (`PurlinMacro.Read` hoje exige paralelos), ponta chanfrada na emenda (corte por plano paralelo ao apoio, folga dividida) e suporte de duas terças em ângulo (chapa dobrada padrão, ou duas chapas; furos medidos da dobra).
- "Inverter só a selecionada": já é o `HN_INVERTER`; nada a fazer.
- Passos 219 a 221.

### Versão 2.16.0 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- Sugestões dele, grupo "Treliças e pilares", aprovadas com imagem: **`HN_AJUSTARPONTA`** (`Connections.AdjustEnd`, itens 9) e **níveis do pilar** (`MemberData.LevelBase/LevelTop`, `ColumnLevels`, `ColumnLevelOps`, seção na `MemberPropsForm`, pergunta no `HN_NIVEIS`; item 13). Item 10 (abrir como viga) não se aplica: a janela é uma só.
- Decisões dele: sem campo "Prolongar pontas" nos assistentes; `HN_NIVEIS` **pergunta** se os pilares acompanham.
- `MemberEdit` saiu de `Commands.cs` para `src/Core/MemberEdit.cs` (a janela entrou no uishot: foto `prop216_pilar`).
- Limites: pilares dos assistentes não gravam nível; ligações não acompanham o ajuste de ponta nem a mudança de nível.
- **Próximo grupo escolhido por ele: "Terças e suporte de terça"** (itens 1 a 5). Antes de propor, ver o que já existe em `HN_TERCAS` e no suporte de terça; mandar imagens.
- Passos 213 a 218.

### Versão 2.15.3 (18/12/2026, sessão da nuvem; nada visto no ZWCAD)
- **T-29 feito** (decisão dele: opção A, frechal inclinado): `ShedBuilder`, só com treliça; `PurlinCleat` em cada pórtico, contado em "Suportes de frechal". Depende de `lCleat`. Auditoria sem avisos de frechal nos três tipos de cobertura. Alma cheia igual.
- **Cota do corte inclinado feita** (decisão dele: avanço e ângulo): `Prim2D.Corte`, `SheetPieces.CutBoxes/CutAngles`. Boca de lobo continua sem desenho na prancha.
- **Sugestões dele: começar por "Treliças e pilares"** (itens 9, 10 e 13 da lista abaixo). Mandar imagens antes de codificar.
- Passos 209 a 212.

### Versão 2.15.2 e decisões dele de 17/12/2026 (sessão da nuvem; nada visto no ZWCAD)
- **Frechal (T-29):** "Mesmo suporte das terças". **Não codificado**: mandar imagem antes (prometido) e só então fazer no gerador.
- **Esbeltez L/r > 200:** "Só avisar, como hoje". Nenhum perfil inicial muda. Encerrado.
- **`HN_COBERTURA`:** `h0` 800 → 600 (`CoverDef.Defaults`). Feito.
- **T-23:** `HN_D1` a `HN_D4`, paleta aponta para eles; D1 a D4 mantidos (não dá para registrar comando só quando o ZwMetal não está). Feito.
- **T-21 e T-24:** já estavam feitos (2.10.2 e 2.10.4). Tala parafusada em U dobrado não existe; se ele pedir, é proposta nova.
- **Detalhe da corrente na alma da terça:** `RodWeb` entrou na lista de detalhes (`SheetPlan`). Feito.
- **"Sem notas gerais":** a linha "(continua na lista de notas do projeto)" passou a levar a marca "notas". Causa provável da folha 09 (quadro de peças alto), não confirmada no ZWCAD.
- Passos 205 a 208.

### Sugestões de melhoria dele (17/12/2026) — fila, nada feito; perguntar a ordem e mandar imagem antes de codificar
Texto dele, resumido sem mudar o sentido:
- **Terças:** (1) botão "Inverter" (tecla I) no controle individual inverte só a terça escolhida; (2) terças radiais e em caminho: apoios em raio, leque ou sequência, terças à mesma distância da ponta de fora de cada apoio, opção "Contar do outro lado" mede pela ponta de dentro, fileiras parciais aceitas; (3) ponta chanfrada: na emenda a terça é cortada paralela ao apoio com a folga dividida ao meio, na ponta de balanço o corte fica reto.
- **Suporte de terça:** (4) deslocamento ao longo da terça; com 0, quando a terça termina no apoio, o suporte recua sozinho; (5) terças em ângulo: duas terças radiais no mesmo apoio recebem chapa dobrada no ângulo (padrão) ou duas chapas; furos do E2 medidos a partir da dobra.
- **Telhas:** (6) vãos de terças radiais lançados separados, cortados em chanfro na divisa do apoio, bordas acompanhando a primeira e a última fileira; (7) correções: divisa também com vão vizinho de outro lançamento, sem buraco nos cantos, sem recusa "Vão com 1 terça"; (8) "Parar nas pontas das terças" na aba Beirais.
- **Treliças:** (9) "Prolongar pontas" aceita valor negativo (encurta só aquela peça naquela ponta), em viga treliçada e tesoura; (10) peças de treliça abrem na janela de perfil normal, não como coluna.
- **Ligações:** (11) gusset "Nas peças": chapa encosta nas diagonais e montantes sem ajustar o comprimento; em perfil composto, duas chapas por fora ou uma no centro conforme o vão; sem a 3ª chapa que sobrava; (12) contraventamento: inverter a cantoneira de esticamento.
- **Pilares:** (13) pilar guarda os níveis de base e topo; ao reabrir mostra o deslocamento (ex.: "N1 −100"); pilares antigos pegam o nível mais próximo.
- Antes de propor: ver o que de cada item já existe no nosso (vários termos são da interface do ZwMetal).

### Versão 2.15.2 (17/12/2026, teste no ZWCAD, PC01)
Teste dos passos 191 a 204 no ZWCAD 2025. Corrigido:
- prancha de peças: furo, recorte ou corte de ponta diferente gera desenho próprio (saía um só, com a quantidade somada);
- o título do desenho de peça de um perfil só leva a marca da peça, a mesma do quadro e da lista;
- altura dos recortes: uma linha de cota por recorte, com espaço para o texto;
- vista superior e vista frontal mostram a mesma ponta do mesmo lado;
- linha de comando dos cortes: valor padrão sem repetição; ângulo 0 diz que o corte foi tirado.

Testes: 376 passando. Pendente: cotar ângulo e avanço do corte inclinado na prancha; NC1 conferido na máquina; menu do botão direito (57 e 152), com o usuário.

### Versão 2.15.1 (17/12/2026, sessão da nuvem)
- **Decisão dele (17/12/2026): "Abrir com 1 linha".** A ponta amassada do `HN_TUBOCHAPA` abre com `nl = 1` (`ConnectionDefs.VariantDefaults`, chamado no `AskConn` depois do cartão). Falta ver no ZWCAD: passo 204.

### Versão 2.15.0 (17/12/2026, sessão da nuvem; nada conferido no ZWCAD ainda)
- **Usinagem avulsa, parte 2 (proposta aprovada por ele em 17/12/2026, imagens 3, 4 e 5):** `HN_CORTEPLANO`, `HN_MEIAESQUADRIA`, `HN_BOCADELOBO`, `HN_APAGARCORTES`. Código: `src/Core/Usinagem215.cs` (`EndCut`, `EndCuts`), `src/Cad/Connections215.cs` (`CutEndByPlane/Angle/Face`, `Miter`, `Saddle`, `ClearEndCut`), `src/Usinagem215Commands.cs`, `tests/Usinagem215Tests.cs` (9 testes).
- **Como funciona:** `MemberData.EndCuts` (chave `cortes`): plano `P:ponta:z:nx:ny:nz:ext` ou boca de lobo `S:ponta:px:py:pz:ax:ay:az:R:ext`, nas coordenadas da peça. A ponta vai até o ponto mais comprido (`ext` guarda quanto andou, para refazer e apagar). `Machining` = furos#recortes#cortes; no `BuildSolid` o plano é um disco grosso subtraído (meio-espaço) e a boca de lobo é o cilindro do apoio. Marca: `|K`. NC1: só `EndCuts.Nc1Note`. Inverter = `EndCuts.Reverse`, espelhar = `EndCuts.Mirror`, quebrar reparte por ponta, unir mantém só os das pontas que continuam.
- **Atenção para quem testar:** o simulador (`tests/ZwSimStub.cs`) não faz booleanas: a forma do sólido só se confere no ZWCAD. Conferir o lado do corte (a normal aponta para o lado que fica) e o sentido do ângulo em planta/elevação.
- **Limites conhecidos:** sem janela (linha de comando); prancha só com a linha do corte por plano (sem cota de ângulo; boca de lobo não aparece); face = retângulo envolvente da outra peça; unir perde o corte das absorvidas; trocar perfil só avisa.
- **Próxima:** decisão dele (tubos e caldeiraria, travejamento parafusado, ou as pendências de decisão: frechal na treliça, perfis do arco, valor inicial da ponta amassada).

### Versão 2.14.1 (17/12/2026, sessão da nuvem; acertos ainda não vistos no ZWCAD)
- Depois do teste da 2.14.0 no ZWCAD (passos 57 e 157 a 190, commit `bdfd56b` do PC-01), a nuvem resolveu o que ficou "visto e não mexido": cota de recorte/entalhe na vista frontal da peça (`Prim2D.Usin` → cadeias em `SheetPieces`), diagonais do travejamento em camadas alternadas e sem passar da borda (`Connections.Batten`), folha de locação só com pilar ou placa de base (`SheetPlanner`), rótulo do botão de parafusos. 361 testes.
- **Decisão dele pendente:** a ponta amassada do `HN_TUBOCHAPA` abre com 2 linhas de parafusos e ela mesma avisa para usar 1 (trocar o valor inicial da variante para 1?).
- **Falta ver no ZWCAD:** passos 191 a 194; botão direito (57 e 152) depende do mouse dele.

### Versão 2.14.0 (17/12/2026, sessão da nuvem; conferida no ZWCAD em 17/12/2026)
- **Usinagem avulsa, parte 1 (proposta aprovada por ele em 17/12/2026, imagens 1, 2 e 6):** furo oblongo no `HN_FURO`, `HN_RECORTE`, `HN_ENTALHE`, `HN_APAGARRECORTES`. Código: `src/Core/Usinagem214.cs` (`MemberCut`, `MemberCuts`, janelas `RECORTE` e `ENTALHE`, `DefaultsCope`), `src/Core/Perfis27.cs` (`MemberHole.L/T`), `src/Usinagem214Commands.cs`, `Connections.Cope/Notch/SetCuts` em `src/Cad/Connections27.cs`, `tests/Usinagem214Tests.cs` (8 testes).
- **Decisões dele:** medidas iniciais do recorte tiradas da viga de apoio com folga de 10 mm, arredondadas de 5 em 5; só verificações construtivas; NC1 com oblongo, recorte e entalhe (cortes inclinados da 2.15 só no desenho, com aviso no NC1).
- **Como funciona:** `MemberData.Cuts` ("lado:x:comp:prof:raio", chave `recortes` do dicionário) vai junto de `Holes` para o `MemberFactory.BuildSolid` (`Machining` = furos + "#" + recortes) e entra na chave de marca (`|R`). Furo oblongo = campos 5 e 6 do furo (`:comp:L|T`); furo redondo grava igual a antes. Quebrar/unir/inverter/espelhar levam os recortes (`Clip`, `Shift`, `Reverse`). Trocar o perfil apaga os recortes. `Draw2D.Render` desenha o contorno do recorte nas vistas em que a altura aparece.
- **Limites conhecidos:** o catálogo não tem raio de laminação (altura inicial = mesa + 10; a janela avisa); entalhe só em cima/embaixo na largura inteira; na prancha o recorte é uma linha sobre a peça (parte retirada não é apagada) e furos avulsos não aparecem; NC1 (AK e rasgo) conferido só na sintaxe; recortes não são editáveis (apagar e refazer).
- **Próxima (2.15.0, já aprovada nas imagens 3, 4 e 5):** `HN_CORTEPLANO`, `HN_MEIAESQUADRIA`, `HN_BOCADELOBO`.

### Versão 2.13.0 (17/12/2026, sessão da nuvem; conferida no ZWCAD em 17/12/2026)
- **Macros (proposta aprovada por ele em 17/12/2026, imagens 3 e 4):** `HN_CONTRAVENTO` com tipo X / Tirante / Escora, `HN_BEIRAL`, `HN_TELHASCURVAS`. Código: `src/Core/Defs213.cs` (janelas `BEIRAL` e `TELHAS_CURVAS`, `CurvedPieces`, `EaveStep`), `src/Cad/Macros213.cs` (`BraceBar`, `StrutSlenderness`, `Eave`, `FitPurlins`, `CurvedSheets`), `src/Macros213Commands.cs`, `BraceSingleFlow` em `src/ConnCommands.cs`, `tests/Macros213Tests.cs` (12 testes). Passos 175 a 182.
- **Decisões dele:** beiral sem aviso de balanço; raio mínimo de calandragem informado por ele na tabela (coluna opcional `raio_min` de `catalogo/telhas.csv` → `RoofSheet.MinRadius`; vazia = só lembrete). Escora avisa L/r > 200 (mesmo limite da auditoria, `ConnectionDefs.StrutSlender`).
- **Como funciona:** a escora leva `Roles.Agulha` (a auditoria já trata como comprimida). O beiral usa `MoveEnd` ou um toco, e as terças do balanço saem pelo `PurlinMacro.Build` com os apoios trocados pelo trecho do balanço. As telhas ajustam um círculo (mínimos quadrados) pelo topo das terças; cada peça é uma `PartData` Telha com `ConnType` "TELHA".
- **Limites conhecidos:** escora, mão-francesa, toco e testeira sem ligação; tirante/escora por 2 nós; beiral e telhas calandradas não editáveis; telha numa peça só na largura; peças sobrepostas no transpasse; não há seleção de "água" ou de "cobertura" inteira.
- **Próxima:** usinagem avulsa (recorte, entalhe, corte por plano, boca de lobo, meia-esquadria, furo oblongo) ou tubos e caldeiraria — decisão dele.

### Versão 2.12.0 (17/12/2026, sessão da nuvem; conferida no ZWCAD em 17/12/2026)
- **Macros de acesso (proposta aprovada por ele em 17/12/2026):** `HN_ESCADA` (reta, em L, em U), `HN_GUARDACORPO` (pontos ou viga) e seção "Acessos" do `HN_MEZANINO`. Código: `src/Core/Defs212.cs` (defs, `StairCalc`, limites NR-12), `src/Cad/Acessos212.cs` (`Stair`, `Rail`, `PathsAround`, `RebuildFree212`), `src/Acessos212Commands.cs`, `tests/Acessos212Tests.cs` (22 testes).
- **Decisões dele:** norma NR-12 (corrimão 1100 a 1200, travessa 700, rodapé 200, escada 20° a 45°, largura mínima 600, espelho até 250, piso mínimo 150, patamar a cada 3,00 m) como valores iniciais e avisos de atenção, sem impedir de gerar; tudo soldado de fábrica; degrau de chapa xadrez dobrada; beiral sem aviso de balanço (fica para a 2.13).
- **Como funciona:** tipos `ESCADA` e `GUARDA_CORPO` são `ConnDef` sem hospedeiro. Os perfis criados levam as funções novas `Roles.Escada` e `Roles.GuardaCorpo` (camada HN_BARRAS) e ficam fora de `Audit.Run` (`Roles.Acesso`). A primeira chapa guarda `_o`/`_x` (escada) ou `_pts` (guarda-corpo) e `_membros` (handles dos perfis), para o `HN_EDITARLIGACAO` apagar e refazer.
- **Limites conhecidos:** longarina só U e degrau só de chapa dobrada; pontas das longarinas sem corte em ângulo; corrimão descontínuo entre lance e patamar; mezanino só com escada reta de frente; guarda-corpo sem nenhuma chapa não é editável; apagar à mão as chapas deixa os perfis; sem prancha de detalhe própria (entram como peças comuns); `HN_PROPAGAR` não se aplica.
- **Próxima (2.13.0, já aprovada nas imagens 3 e 4):** `HN_CONTRAVENTO` com tipo Tirante e Escora de compressão, `HN_BEIRAL`, `HN_TELHASCURVAS`.

### Versão 2.11.0 (17/12/2026, sessão da nuvem; conferida no ZWCAD em 17/12/2026)
- **Cinco ligações novas (proposta aprovada por ele em 16/12/2026):** consolo em toco (`CONSOLO_TOCO`, via `HN_CONSOLO` › Toco), `HN_VIGACONCRETO`, `HN_FLANGE`, ponta amassada (variante `TubeFlat` do `HN_TUBOCHAPA`), `HN_TRAVEJAMENTO`. Código: `src/Core/Defs211.cs`, `src/Cad/Connections211.cs`, `src/Lig211Commands.cs`, testes `tests/Ligacoes211Tests.cs`. Passos 157 a 164.
- **Decisões dele:** chumbadores da viga em concreto com os mínimos da placa de base; passo das presilhas pela regra `TieRule`. Só verificações construtivas.
- **Limites conhecidos:** travejamento só soldado; flange vazado só em tubo redondo; ponta amassada não entra no comprimento de corte do tubo (a janela avisa quanto somar); o toco é uma `PartData` do tipo chapa com o peso do perfil; `HN_PROPAGAR` não repete as ligações novas; travejamento sem prancha de detalhe.
- **Estudo corrigido:** "dupla cantoneira" já existia (solução da chapa de extremidade e da viga × viga).

### Versão 2.10.4 (16/12/2026, sessão da nuvem; nada conferido no ZWCAD ainda)
- **T-11, T-12 (correção automática), T-13, T-14, T-15, T-18, T-19, T-20, T-24, T-31 feitos.** Ver LEIA-ME (E-01 a E-09) e passos 146 a 156.
- **T-13:** causa a mais achada pelo PC: o `DBText` não herda o fator de largura do estilo. Agora cada texto grava 0,9 (`DrawStd.TxFator`) e `DrawStd.TextW` é testado contra 837 larguras medidas no ZWCAD (`tests/dados/pranchas_zwcad_2_10_3`).
- **T-14:** o que foi atacado: vistas além da área útil (`Layout` devolve a sobra para folha de continuação; `ElevScale` conta `ExtraRight`), chamadas sobre título (`ReserveTop` e piso da pilha), nomes de perfil repetidos no mesmo lugar, título do croqui de chapa. **Não atacado:** textos de cota muito próximos (25/24/210 etc.), que dependem do estilo de cota do ZWCAD.
- **Abertos:** T-22 (observar), T-23 (`D3` também é do ZwMetal), T-28/T-29 (frechal sem ligação na treliça: decisão dele), `HN_MOVEREIXO` deixa correntes e mãos-francesas, relatório de soldas "(não definida na ligação)", perfis padrão do arco de banzo reto (L/r > 200), `HN_COBERTURA` com 800 no apoio.
