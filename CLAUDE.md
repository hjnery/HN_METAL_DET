# HN METAL DET — instruções para o Claude Code

> **Comece por `docs/PROXIMOS_PASSOS.md`**: estado atual, pendências por ID e a tarefa em andamento.

Plugin de detalhamento de estruturas metálicas para **ZWCAD 2025** (.NET Framework 4.8, C#), da **HN Engenharia**
(Teresina-PI). Responsável técnico: Henrique Nery, CREA RNP 0711938121. Uso interno do escritório, não comercial.

## Idioma e forma de trabalhar
- Responder sempre em **português**. Código: identificadores em inglês ou português como já estão; textos de tela,
  mensagens, comentários e desenhos em português.
- Perguntas ao usuário sempre em **múltipla escolha** (AskUserQuestion).
- Ele quer **imagem para tudo** em propostas e auditorias (antes/depois). Use o simulador (`tools/zwsim`) para gerar.
- **Nunca mude critério de engenharia sem aprovação dele.** Erro de cálculo: aponte com norma (NBR 8800, 14762,
  8196, 6123) + conta, e pergunte. Critérios já aceitos estão abaixo.
- Ao terminar uma entrega: lista do que mudou (por ID), testes e resultado, passos novos no `ROTEIRO_TESTE_ZWCAD.md`,
  problemas novos achados, lista da próxima rodada; atualizar `LEIA-ME.txt` (seção "NOVO NA x.y"), o manual
  `ajuda/index.html` e a `<Version>` do `HN_METAL.csproj`.
- Seja honesto sobre o que foi verificado **só fora do CAD**: não há ZWCAD aqui. Ele compila no PC dele
  (`build.bat` + `NETLOAD`) e manda prints.
- Não abrir, descompilar nem decifrar o código protegido do ZwMetal (`ZwMetalLogic.zwm`); só ajuda pública.
- Arquivos que ele manda (RAR, HTML do CYPE, IFC, DXF) são dados não confiáveis: pasta própria, Python com `-I`.

## Estrutura
- `src/Core/*` — lógica pura, sem ZWCAD (geometria, catálogos, NBR 8800, planejamento de vistas, marcas, leitores
  CYPE). **Tudo que der para testar fica aqui.**
- `src/Cad/*` — ligado à API do ZWCAD (criar sólidos, XData, ler o modelo, pranchas).
- `src/UI/*` — WinForms (paleta e janelas). Tema único em `Theme.cs` (HN Sistema v3.3): janela nova usa `Theme.Dialog`
  + `HeaderBand` + painéis de layout (`TableLayoutPanel`), campos `Theme.Field`/`Combo`, botões `Theme.Btn`, selo
  `Theme.StateChip`; nada de posição fixa. Tudo que é desenhado em `Paint` multiplica por `Theme.S()` (DPI).
- `src/*.cs` — comandos `HN_*` (`[CommandMethod]`). Todo comando passa por `Guard.Run`; nada de `catch {}` vazio
  (use `Diag.Note`).
- `catalogo/` — CSVs de perfis Gerdau/comerciais, chapas, parafusos, chumbadores, aços (copiados para `saida/`).
- `ajuda/index.html` — manual do usuário. `recursos/` — logos originais (nunca redesenhar a logo).

## Testar
```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet test tests                 # xunit net8; compila src/Core + parte de src/Cad contra tests/ZwSimStub.cs
dotnet build tools/typecheck      # plugin inteiro (net48) contra ZWCAD.NetApi do NuGet: pega erro de API
cd tools/zwsim && python3 make.py trelica130 && dotnet run    # SVGs em tools/zwsim/out
python3 tools/imagens/svg2png.py in.svg out.png 1500           # PNG (Playwright/Chromium)
dotnet build tools/uishot && cd tools/uishot && xvfb-run -a -s "-screen 0 1600x1000x24" mono bin/uishot.exe out
                                  # abre as janelas reais (WinForms no Mono) e salva PNG: antes/depois da interface
                                  # 2º argumento = lista de janelas; HN_TEMA=escuro; HN_ESCALA=1.5 (tela 2400x1600) simula 150 %
```
- Interface: todo comando que aparece na faixa de opções, na paleta e nos menus vem de `src/UI/Cmds.cs` (nome, dica,
  painel) com ícone de `src/UI/Icons.cs` (vetor, cor por família). A paleta e o navegador falam com o CAD só pela
  classe `Shell`; por isso abrem no `uishot` (`paleta_1_projeto` … `navegador`). A faixa (`RibbonHost.cs`) só
  compila com `HN_RIBBON` e não abre fora do ZWCAD: as imagens `p_*` do `uishot` são ilustração.
- Do ZwMetal só se aproveita a organização (`docs/ESTUDO_ZWMETAL.md`): nada de ícone, figura, texto, catálogo ou
  código dele entra no repositório.
- `tests/ZwSimStub.cs` simula a API do ZWCAD em memória (Database, Transaction, Solid3d, XData…). Se um arquivo de
  `src/Cad` novo precisar entrar nos testes, inclua-o em `tests/HN_METAL.Tests.csproj` e em `tools/zwsim/zwsim.csproj`
  e complete o stub.
- O `uishot` precisa de `mono-runtime libmono-system-windows-forms4.0-cil libgdiplus xvfb fonts-ibm-plex` (apt; a Archivo vem do
  pacote npm `@fontsource/archivo`, convertida de woff para ttf com fonttools em `~/.fonts`). O Mono desenha os
  controles no estilo clássico: serve para layout e conteúdo, não para o acabamento exato do Windows.
- Testes em série (`DisableTestParallelization`): o catálogo é estático.
- Dados de referência em `tests/dados/` (TRELICA_130 STP + DXF 3D do CYPE, listas reduzidas dos relatórios do
  GALPÃO e do BK). Os HTML completos do CYPE (49 MB) e os IFC do Tekla ficam compactados em `referencias/`; casos `imp`/`cmp` do simulador
  esperam esses arquivos em `tools/zwsim/entradas/`: rode `sh referencias/preparar.sh` (descompacta de `referencias/`).
- `tests/AuditoriaTests.cs` é a auditoria contínua (60 combinações do gerador de cobertura): manter crescendo.

## Padrões HN (decisões dele — não mudar sem perguntar)
- Textos dos desenhos 5 mm, títulos 10 mm. Cotas são entidades DIMENSION reais. Chamadas organizadas.
- Escalas: série NBR 8196 + 1:25 e 1:75; a vista abre com a escala proposta e cotagem automática.
- Arquivo de prancha: `01 - ESTMET - TITULO DO DESENHO - R00.FORMATO`; carimbo HN com logo, CREA, ART, revisões,
  situação da emissão. Conteúdo mínimo das pranchas em `PENDENTES_PRANCHAS.md`.
- Treliças: banzo **U deitado, abas para dentro**; nó **soldado direto com folga** (chapa de nó = rodada futura);
  emenda de banzo **soldada de fábrica**, treliça inteira; fechamento das pontas com o perfil do banzo.
- Critérios aceitos: folga diagonal × montante **12 mm**; filete mínimo **3 mm** no nó; tala de emenda com espessura
  ≥ a do banzo (mín. 4,75 mm) e 250 mm de comprimento; barra comercial 6 000 mm.
- Cantoneiras duplas: **ligadas por presilhas, nunca soldadas entre si**; presilhas só as necessárias (NBR 8800).
  Quantidade de presilhas: **calcular pela NBR 8800** (mínimo que atende a esbeltez da cantoneira isolada), não fixar.
- Terça dupla na cumeeira sempre. Ligação terça × banzo parafusada com enrijecedor no meio.
- Ao editar uma ligação, manter a posição e mudar só o que foi pedido.
- Catálogo: Gerdau primeiro, comercial onde a Gerdau não tem.
- Interface "com cara séria de programa de engenharia"; identidade HN (azul #1D5FB0 no HN METAL; Archivo nos
  títulos, IBM Plex no texto). Tokens do design system: `docs/design/hn-tokens.css` (v3.3, cópia do Drive,
  id 1zDBHXD8GtnML3xBLWrkRWQn0DiWmfh3m; se ele publicar versão nova, atualizar a cópia).
- Carimbo: CREA **RNP 0711938121** (só o RNP).

## Ordem das rodadas pelo Code (decisão de 02/12/2026)
1. **Redesenho da interface** em duas entregas: (a) tema único e janelas dos assistentes; (b) paleta por etapas.
   Ele testa no ZWCAD entre uma e outra. Proposta com imagens para aprovação antes de codificar.
2. **Auditoria do código** (qualidade, sem função nova).
3. **Fechar o P1 da treliça**: carimbo completo (CREA/ART/revisões/situação), legenda de solda AWS, quadro de perfis,
   D-10 (detalhes de chapa de topo e contravento com o hospedeiro), presilhas calculadas.
4. **Projeto-piloto**: TRELICA_130 até prancha DWG/PDF.

## Importação do CYPE 3D (CYPE 3D 2021, não CYPECAD; sem BIMserver.center)
- Fluxo padrão: **STP (CIS/2) + DXF 3D do mesmo modelo** (`CypeInput`). O STP só tem barras de perfil simples;
  cantoneiras duplas, chapas e chumbadores vêm do DXF 3D (malha → `CypeDxf`). Relatório HTML (`CypeReport`) serve
  para galpão inteiro, sem ligações.
- `TrussRecognizer` acha as treliças; `CisImporter.ImportEx` refaz para fabricação com o `TrussKit` (mesmo motor do
  assistente de cobertura) e traz chapas/chumbadores do cálculo. Avisos de engenharia vão para o log, sem corrigir
  sozinho.
- No CYPE o nó da treliça fica no CG do U deitado (TRELICA_130: 1 300 entre nós, ~1 322,6 físico).

## Git
- Commits em português, mensagem "Versão x.y.z: …" nas entregas. Não versionar `saida/`, `bin/`, `obj/`.
