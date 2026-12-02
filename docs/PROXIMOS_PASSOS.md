# HN METAL DET — estado em 02/12/2026 e próximos passos

Documento de passagem do trabalho feito nas sessões do Claude (claude.ai) para o Claude Code. Ler junto com
`CLAUDE.md` (regras e padrões HN), `LEIA-ME.txt` (o que entrou em cada versão) e `PENDENTES_PRANCHAS.md`.

## Onde estamos
- Versão **1.8.0** (commit `7775a4b`). 119 testes passando fora do CAD; plugin inteiro compila contra a API do
  ZWCAD 2025 (`tools/typecheck`).
- **Nada das versões 1.4 a 1.8 rodou ainda dentro do ZWCAD.** O Henrique compila no PC dele (`build.bat` +
  `NETLOAD`) e manda prints; o roteiro está em `ROTEIRO_TESTE_ZWCAD.md` (30 passos).
- Histórico da rodada "treliça até a prancha" (pedido dele de 19/11/2026):
  - Etapa 1 · auditoria (aprovada "como está") — 10 P0, 12 P1, 2 P2.
  - Etapa 2 · P0 corrigidos (v1.5): L-01 folga no nó, L-02 solda no nó, L-03 emenda de banzo, D-01..D-06, I-01.
  - Etapa 3 · P1 (v1.6): N-01..N-05, G-01, G-02, D-07, D-08, D-09, S-01, S-02; auditoria automática de 60
    treliças achou A-01..A-03 (corrigidos).
  - v1.7: importação do CYPE refeita (treliças reconstruídas para fabricação).
  - v1.8: importação **STP + DXF 3D** juntos, com chapas e chumbadores do cálculo (ver
    `docs/imagens/importacao/imp130_antes_depois.png`).

## Ordem das próximas rodadas (decisão dele, 02/12/2026)
1. **Redesenho da interface** — entrega 1 agora (abaixo).
2. **Auditoria do código** (qualidade, sem função nova; mesmo formato da auditoria do CALCSAP).
3. **Fechar o P1 da treliça** (lista abaixo).
4. **Projeto-piloto**: TRELICA_130 detalhada até prancha DWG/PDF no padrão HN.

## 1 · Redesenho da interface — entrega 1 (tema único + janelas dos assistentes)
Pedido original dele: interface, usabilidade e gráficos "no nível de TQS, CYPE, SAFE, RFEM, Tecnometal", com
"cara séria de programa de engenharia, não infantilizada". Decidiu fazer **tudo, em duas entregas**:
(a) tema único e janelas dos assistentes; (b) paleta por etapas. Ele testa no ZWCAD entre uma e outra.

**Processo:** proposta com imagens (antes × depois) para ele aprovar **antes** de codificar. Gerar o "antes" e o
"depois" com `tools/uishot` (janelas reais no Mono). Perguntas sempre em múltipla escolha.

**Ponto de partida** (`docs/imagens/ui_antes/`, fotos de 02/12 no Mono, estilo clássico dos controles):
- `variantes_placa_base.png`: a janela de escolha de solução abriu **vazia** (só os botões). Confirmar se é
  defeito do `VariantForm` ou só do Mono antes de mexer.
- Assistentes (`cobertura`, `galpao`, `mezanino`): com muitas abas o `TabControl` multilinha quebra em duas linhas
  e as linhas trocam de lugar ao clicar ("Apoios"/"Placa de base" sobem). Trocar por navegação lateral por seção
  ou abas de uma linha com rolagem.
- `eixos.png`: campos de "1º eixo", origem e balão cortados e desalinhados (posições absolutas); aviso vermelho
  cortado.
- Verificações: a lista ocupa metade da janela com uma linha; dica amarela espremida ao pé da coluna.
- Tamanhos fixos em pixels por toda parte (`Theme.StyleDialog(this, w, h)`, `Location/Size` à mão): risco de
  corte com escala do Windows de 125–150 %. Usar `TableLayoutPanel`/`FlowLayoutPanel`, `AutoScaleMode.Dpi`.
- Tema (`src/UI/Theme.cs`) já usa os tokens do HN Sistema v3.1; atualizar para **v3.3**
  (`docs/design/hn-tokens.css`). HN METAL = azul (#1D5FB0) no lugar do petróleo. Faixa escura no topo com o
  símbolo, linha de cota sob o título, rótulos mono com losango, estados com cor **e** forma.
- Não mudar nenhum cálculo, critério, campo ou valor padrão: só estrutura, componentes e visual.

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
