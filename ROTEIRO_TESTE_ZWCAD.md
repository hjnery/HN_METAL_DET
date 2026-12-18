# HN METAL DET 1.7 — roteiro de teste no ZWCAD 2025

Compilar com `build.bat`, abrir um desenho novo em milímetros e carregar com `NETLOAD` (saida\bin\HN_METAL.dll).
A paleta deve mostrar **v1.7.0**. Use Ctrl+Z para desfazer cada geração.

## Preparação: a treliça de referência (TRELICA_130)
`HN_COBERTURA` e preencher:

| Aba | Campo | Valor |
|---|---|---|
| Geometria | O que gerar | Só as treliças |
| Geometria | Sistema / Vão | Biapoiada / 17925 (17700 entre chapas + pilar de 200 + 2 chapas de 12,5) |
| Geometria | Número de treliças | 1 |
| Geometria | Forma | Banzos paralelos (plana) |
| Treliça | Altura h0 | 1300, com "Altura medida fora a fora" marcado |
| Treliça | Distância da chapa ao primeiro nó | 100 |
| Treliça | Aço dos perfis | ASTM A36 |
| Treliça | Painel | 648 |
| Treliça | Tipo | Howe |
| Treliça | Banzos | U 150x50x3 |
| Treliça | Diagonais (montantes iguais) | L 2" x 1/4" |
| Treliça | Contraflecha | 35 |
| Apoios | Apoio / Apoiada por | Pilar de concreto / Montante extremo |
| Apoios | Pilar de concreto | 300 x 200 |
| Ligação no montante | Tipo | Duas chapas |

Gerar. Enter no ponto de inserção e na direção.

## Passos

| # | ID | O que fazer | Resultado esperado |
|---|---|---|---|
| 1 | — | Ler a linha de comando depois de gerar | "Treliça(s) gerada(s)": 1 banzo inferior, 1 superior, 2 fechamentos, 52 montantes, 54 diagonais, 6 emendas de banzo. Avisos: banzo de 17700 em 4 barras (5708 + 5833 + 3889 + 2269 mm) e excentricidade de até ~89 mm. Nenhuma exceção. |
| 2 | L-01 | Vista frontal (VF), zoom num nó do banzo superior | O montante vai até a alma do banzo. A diagonal para antes dele: fresta visível de 12 mm entre as duas cantoneiras. Nada atravessado. |
| 3 | L-01 | Zoom na ponta da treliça | A primeira diagonal não entra no fechamento em U. |
| 4 | L-03 | Zoom no banzo superior a ~5,7 m da ponta esquerda, e no inferior a ~5,7 m da direita | Uma chapa de 125 x 250 por dentro do U, encostada na alma, entre dois nós. As do banzo de cima e de baixo não ficam uma sobre a outra. |
| 5 | D-03, N-03 | `HN_PROPRIEDADES` num montante, numa diagonal e num banzo | Campo Marca preenchido: MT1, DG1 (ou DG2 nas pontas), BS1 / BI1. Gerar uma segunda treliça igual ao lado: as marcas da primeira não mudam e as da segunda são as mesmas. |
| 6 | D-05, L-02, D-06 | Aba Desenhos → "Treliça: vista frontal + apoio…", clicar numa diagonal | Saem 6 desenhos no Model: vista frontal 1:25; nó típico do banzo superior e do inferior 1:5; detalhe do apoio A (frontal e lateral) e do apoio B 1:10. |
| 7 | D-05 | Conferir a vista frontal | Cadeia com 27 cotas de painel de 648 (623 nas pontas, mais 307 do toco do banzo e da chapa), total embaixo, 1250 à esquerda e 1300 à direita. Seis textos "EMENDA". Três notas em cima: solda dos nós, contraflecha 35 mm, emendas. As cotas são entidades de cota (clicar numa: é DIMENSION). |
| 8 | L-02 | Conferir os dois desenhos de nó típico | Diagonal afastada do montante, cota de ~64 mm entre os eixos, dois símbolos de solda com "3", três linhas de texto (e = 64 mm; montante 2 x 42 + 51; diagonal 2 x 45 + 51). |
| 9 | D-01, D-02 | "Gerar desenhos" → Peças | UMA peça "TRELIÇA TR1" (sem "2 UNID." e sem TR2): pano superior, vista lateral (corte de 260 x 1432, não a treliça em pé) e vista frontal com tudo. |
| 10 | D-04 | `HN_PRANCHAS` e abrir a prancha da lista de material | Tabela "LISTA DE MATERIAL — PERFIS, POR MARCA": MARCA, QTD, PERFIL, MATERIAL, COMPR., kg/UN, kg TOTAL, PINT. (m²). Subtotal de perfis com a área de pintura e TOTAL GERAL DE AÇO. |
| 11 | D-06 | Apagar, gerar de novo com Contraflecha = 0 e repetir o passo 6 | A nota de contraflecha não aparece. |
| 12 | I-01 | `HN_IMPORTAR_CYPE`, selecionar **TRELICA_130.stp e Tela_atual.dxf juntos** (Ctrl+clique) | Linha de comando: "Origem: CYPE 3D (DXF 3D + STP)". Janela de mapeamento com 57 barras. Depois de importar: 110 peças, 1 treliça reconstruída, "4 chapa(s) de ancoragem e 16 chumbador(es) trazidos do cálculo". (Na 1.7, só com o STP: 5 barras soltas.) |
| 13 | S-03 | Rodar o passo 6 duas vezes seguidas | Os desenhos da segunda vez ficam à direita dos primeiros, em faixas por tipo, sem sobrepor. Se sair empilhado ou fora de lugar, mande o print: esta parte nunca rodou no ZWCAD. |

## Passos novos da 1.6

| # | ID | O que fazer | Resultado esperado |
|---|---|---|---|
| 14 | G-01 | Vista frontal, zoom na ponta | Os dois banzos passam 100 mm do fechamento e encostam nas chapas da face do pilar. |
| 15 | N-05 | Quadro de peças do desenho da TR1 | Linha BS1 com "4 BARRAS: 5708 + 5833 + 3889 + 2269". |
| 16 | D-08, D-09 | Detalhe do apoio A | Uma chamada só para os chumbadores ("8 × CHUMBADOR…"), nomes das chapas sem o texto entre parênteses. Na vista lateral as duas chapas aparecem na frente do pilar. |
| 17 | D-07 | "Gerar desenhos" → Chapas | Um croqui só para a tala (6 unid.) e um para cada chapa lateral. |
| 18 | N-02 | `HN_COBERTURA`: 1 água, tipo "Sentido único: diagonais sobem para o fim" | Todas as diagonais inclinadas para o mesmo lado. |
| 19 | N-03 | `HN_MARCAS` → Completar, depois de desenhar uma viga com HN_VIGA | Mensagem "1 peça(s) receberam marca"; a viga fica V1. |
| 20 | S-01 | Rodar `HN_CHAPATOPO` e clicar numa linha qualquer (não é peça) | Mensagem do próprio programa, sem erro cru do ZWCAD. |

## Importação do CYPE 3D (1.7)

Desenho novo. `HN_IMPORTAR_CYPE`, escolher o relatório HTML do GALPÃO, deixar marcadas as três opções e Importar.

| # | O que fazer | Resultado esperado |
|---|---|---|
| 21 | Ler a linha de comando | "3 treliça(s) reconstruída(s)…", "26 terça(s) posicionada(s) sobre o banzo", "8 pilar(es) cortado(s)…", "4 viga(s) de travamento rebaixada(s)", "335 peças marcadas". Aviso de 2 terças únicas na cumeeira. |
| 22 | Vista de frente de um pórtico, zoom na ponta da treliça | Banzos em U deitado (faixa de 50 mm de altura), cantoneiras entre as abas, diagonal parando antes do montante, fechamento em U na ponta, terça em cima do banzo, pilar terminando embaixo do banzo. |
| 23 | Vista de cima de um banzo (ou corte) | Duas cantoneiras por barra, uma em cada aba do U, com presilhas entre elas. |
| 24 | "Treliça: vista frontal + apoio…" numa diagonal | Vista frontal com 22 painéis cotados e dois detalhes de nó típico. Mensagem dizendo que não há peças de apoio (as ligações de apoio ainda não foram lançadas). |
| 25 | Repetir a importação com "Reconstruir as treliças" desmarcado | Comportamento antigo: barras no eixo. Serve para comparar. |

## Propagar e copiar ligação (2.1)
51. Galpão do assistente, com as placas de base apagadas menos uma (ou crie uma só com `HN_PLACABASE`). `HN_PROPAGARLIGACAO`, clique a placa: os outros pilares **do mesmo perfil** ficam destacados e a linha de comando diz quantos são. Responda Sim. **Print** do 3D com todas as placas.
52. Confira: pilar de perfil diferente (ex.: pilar de oitão) **não** recebeu; pilar que já tinha placa não ganhou outra; `Ctrl+Z` uma vez tira todas.
53. Faça uma ligação viga × pilar numa ponta de viga. `HN_PROPAGARLIGACAO` nela: as outras pontas iguais recebem a chapa e as vigas são recortadas na face do pilar como no modelo. **Print** de duas pontas, a original e uma propagada.
54. Selecione antes só os pilares de um eixo e rode `HN_PROPAGARLIGACAO`: só eles recebem.
55. `HN_COPIARLIGACAO` com a placa de base de modelo: selecione um pilar de **outro perfil**. A placa é criada com os mesmos parâmetros e a linha de comando mostra as verificações desse pilar.
56. `HN_PROPAGARLIGACAO` num enrijecedor: deve só explicar por que não repete.
57. Os dois botões aparecem na faixa (HN Modelo > Ligações), na etapa 3 da paleta ("Repetir e alterar") e o propagar no botão direito sobre uma chapa de ligação.
58. Na paleta, troque o perfil das vigas: na janela de escolha, marque dois perfis com "☆ Favorito" e confirme um. Abra de novo: "★ Favoritos" lista os dois e "Usados por último" traz o que você confirmou no topo. **Print** da janela.
59. `HN_BIBLIOTECAS`: devem aparecer "Soldados" e "Europeus"; ative as duas. Na escolha de perfil, lance uma viga VS 400x32 e um pilar CS 250x52; confira d, bf e espessuras em `HN_PROPRIEDADES` e o peso na lista de material (31,9 e 51,8 kg/m). **Print**.

## Ligações novas (2.2)
60. Duas vigas W do mesmo perfil, alinhadas, com 5 mm entre as pontas. `HN_EMENDA`: clique a primeira perto da ponta e depois a segunda. Devem sair 2 talas de mesa (por fora), 2 de alma e os parafusos. **Print** em 3D e de frente.
61. `HN_EMENDA` numa viga inteira: clique a viga, **Enter**, clique um ponto no meio. A viga vira duas peças com a folga e a emenda entra no corte. `Ctrl+Z` uma vez desfaz tudo.
62. `HN_EMENDA` em duas cantoneiras alinhadas: escolha "Talas nas duas abas"; as talas ficam **por dentro** das abas. Repita com perfil U: a tala de alma fica só no lado plano. **Print** de cada.
63. `HN_EMENDA` em dois tubos de topo (quadrado e depois circular, este com nervuras): as pontas recuam e os dois flanges ficam encostados entre elas. **Print**.
64. `HN_EMENDA` em duas vigas desalinhadas ou de perfis diferentes: só a mensagem explicando, sem criar nada.
65. `HN_CONSOLO`: viga chegando na mesa de um pilar e depois outra chegando na alma. Assento sob a viga, encostado no pilar, nervura por baixo, 2 parafusos; a viga recua até a folga. **Print** das duas.
66. `HN_TUBOCHAPA`: diagonal em tubo chegando num pilar, nas duas soluções (rasgo e tampa). A gusset encosta no pilar e a chapa de ponta fica sobreposta a ela. **Print**; diga se o lado da gusset ficou bom.
67. `HN_INSERTO` na ponta de uma viga, com chapa simples e depois com consolo: chapa na ponta da viga, barras para o lado do concreto, e o ponto de atenção da ancoragem na linha de comando. **Print**.
68. `HN_EDITARLIGACAO` num consolo: mude o comprimento e o número de nervuras; a ligação é refeita e a viga não recua de novo. `HN_APAGARLIGACAO` remove tudo.
69. Galeria `HN_LIGACAO`, etapa 3 da paleta e faixa: aparecem Emenda, Consolo, Tubo com chapa e Inserto, com ícone. Gere as pranchas: cada ligação nova sai em "Detalhes de ligações" (elevação + corte). **Print** de um detalhe.

## Terças, viga × pilar rígida e contravento em X (2.3)
70. Desenhe 4 ou 5 vigas paralelas inclinadas (ou use os banzos superiores de uma cobertura), selecione todas e rode `HN_TERCAS`. A janela mostra o comprimento da água, os vãos e a inclinação. Com `150; 6*; 150`: 7 linhas de terça, uma peça por vão. **Print em 3D e em planta.**
71. Na mesma janela, teste `300; 4*1500; 800` e `0; 5*; 0`: a prévia e a linha verde das verificações mudam na hora; um texto errado (ex.: `abc`) dá linha vermelha e não deixa lançar.
72. Troque "Abertura do perfil" e "Alma": no 3D, as abas do Ue apontam para a cumeeira ou para o beiral, e a alma fica perpendicular ao telhado ou no prumo. **Print de perto de uma terça sobre o apoio**; diga se a terça ficou assentada na face de cima.
73. `HN_TERCAS` com "Criar suporte de terça em cada apoio" marcado: um suporte por terça em cada apoio. **Print.**
74. `HN_LIGTALASMESA`: viga W chegando de nível na mesa de um pilar W. Tala em cima e embaixo das mesas, chapa na alma, 4 enrijecedores no pilar, viga recuada 10 mm. Na linha de comando, o aviso de que a resistência não é calculada. **Print.**
75. `HN_LIGTALASMESA` com a viga chegando na alma do pilar e com uma viga inclinada: no primeiro, sem enrijecedores; no segundo, só a mensagem explicando.
76. `HN_CONTRAVENTOX`: clique os 4 cantos de um painel entre dois pilares (em volta, em sequência). Uma cantoneira inteira, a outra em duas metades, chapa central com parafusos e gusset nas 4 pontas. **Print de frente e de perto da chapa central**; diga se a chapa e as gussets encostam na aba.
77. `HN_EDITARLIGACAO` na chapa central e na viga × pilar rígida: mude a espessura e o número de parafusos; a ligação é refeita. `HN_APAGARLIGACAO` remove tudo.
78. Faixa, paleta (etapas 2 e 3) e `HN_LIGACAO`: aparecem Terças, Contravento X (cantoneira) e Viga × pilar rígida, com ícone.

## Fabricação e conferência (2.4)
79. Com um modelo pronto (galpão do assistente serve), rode `HN_MARCAS` e depois `HN_PLANOCORTE` (Enter, Enter). A linha de comando mostra barras e perda por perfil; grave o CSV e abra no Excel. **Mande o arquivo.**
80. `HN_LISTACOMPRAS`: grave o CSV. Compare o peso total com o da `HN_LISTA` (o de compras é maior: conta a barra inteira). **Mande o arquivo.**
81. `HN_NC1`: escolha uma pasta vazia. Devem aparecer as subpastas `NC1` e `DXF chapas`. Abra um DXF de chapa no ZWCAD: contorno e furos em tamanho real. **Mande um NC1 e um DXF**; se tiver a máquina ou o programa dela, diga se o NC1 abriu.
82. `HN_COLISAO` (Enter, Enter): num modelo limpo, "Nenhuma colisão". Desenhe uma viga atravessando outra no mesmo nível e repita: o par aparece com quantos mm entra, e as duas ficam selecionadas. Com a opção Tudo, aparecem também os encontros de ponta. **Print da linha de comando.**
83. Etapa 4 da paleta e aba HN Documentação: aparecem Colisão, Plano de corte, Lista de compras e NC1 e DXF, com ícone.
84. Pórtico com dois pilares e uma viga: `HN_LIGTALASMESA` numa ponta e depois `HN_PROPAGARLIGACAO` clicando essa ligação. A outra ponta é destacada; confirme. A ligação aparece lá e a viga recua igual. Repita com `HN_CONSOLO`. **Print.**

## Placa de base dupla, conectores e caderno (2.5)
85. Dois pilares W a 600 mm um do outro: selecione os dois e rode `HN_PLACABASEDUPLA`. Uma placa só, centrada entre eles, cobrindo os dois, com chumbadores. **Print em planta e em 3D**; diga como ficaram as nervuras.
86. `HN_PLACABASEDUPLA` com um pilar só, ou com dois a mais de 3 m: só a mensagem explicando.
87. `HN_CONECTORES` numa viga W: pinos em cima da mesa, no eixo, com o passo pedido e a mesma sobra nas duas pontas. Edite (`HN_EDITARLIGACAO`) para 2 filas. **Print de lado.**
88. `HN_CADERNOLIGACOES` num galpão do assistente: a linha de comando lista L1, L2… com a quantidade; grave o CSV. **Mande o arquivo.**

## Editar peças, chapa avulsa e comparar (2.6)
89. `HN_INVERTER` numa terça Ue: as abas passam para o outro lado; a alma e o comprimento ficam iguais. **Print antes e depois.**
90. `HN_UNIR` em três terças alinhadas de vãos vizinhos (lançadas pelo `HN_TERCAS`): viram uma peça só. Com uma terça de outra linha na seleção, ela fica como estava.
91. `HN_QUEBRAR` numa viga: clique a viga, o ponto e folga 10. Ficam duas peças com 10 mm entre elas.
92. `HN_COPIARVAOS`: selecione um pórtico, dois pontos na direção do galpão e digite `3x6000`. Três cópias, a 6, 12 e 18 m. **Print em planta.**
93. `HN_CHAPA`: 200 × 300, com furos 2 × 2. Clique um ponto em planta e outro numa elevação (UCS girado). **Print**; depois `HN_EDITARLIGACAO` na chapa, mudando a largura.
94. `HN_COMPARAR`: dois pórticos iguais (resposta: IGUAIS); apague uma peça de um deles e repita (lista a diferença). **Print da linha de comando.**
95. `HN_TABELAFUROS` e `HN_AUDITARCHAPAS`: grave a tabela e **mande o arquivo**; a auditoria lista as espessuras do modelo.

## Perfis especiais, chapa por contorno e furos (2.7)
96. `HN_PERFILDOBRADO`: forma `ZE`, medidas `200x75x20x3`, Enter na seleção; depois `HN_BARRA` com dois pontos. **Print da seção em 3D** (Z com os dois enrijecedores). Repita com `CA` e `100x80x25x2` (cartola).
97. `HN_BARRA` com o perfil `T 2" x 1/4"` (escolha na janela de perfis, biblioteca Gerdau). **Print.**
98. `HN_COMPOSTO`: tipo `CC`, afastamento 8, selecione duas diagonais de cantoneira. Ficam duas cantoneiras costas com costas, 8 mm afastadas. Repita com `CX` numa terça Ue. **Print dos dois.**
99. `HN_VIGAVARIAVEL`: 600 → 300, com aberturas Ø 200 a cada 300; clique dois pontos a 8 m. **Print em elevação e em 3D.** Depois `HN_EDITARLIGACAO` nela, mudando a altura final.
100. `HN_ESPELHAR`: selecione meia água de terças Ue e espelhe pela cumeeira, sem apagar. As abas das cópias ficam espelhadas. **Print.**
101. `HN_CHAPACONTORNO`: desenhe uma polilinha fechada em L e clique nela; espessura 9,5. **Print em 3D**; confira o peso na `HN_LISTA`.
102. `HN_FURO` numa viga W: face A, 3 furos em série com passo 75; depois face S com afastamento 40. **Print em 3D mostrando os furos cortados.** Este é o ponto mais importante: os furos nunca foram cortados dentro do ZWCAD.
103. `HN_COPIARFUROS` para outra viga igual; `HN_MARCAS`: as duas furadas ganham a mesma marca, diferente das lisas. `HN_NC1`: **mande o NC1 da peça furada.**
104. `HN_PLANIFICAR` num galpão com terças Ue: **mande o arquivo.**
105. `HN_EMENDA` em duas barras T alinhadas, com 5 mm entre as pontas. **Print.**

## Janelas no arranjo novo, parafusos, soldas e furos (2.8)
106. Abrir `HN_OBRA`, `HN_NIVEIS`, `HN_BIBLIOTECAS`, `HN_LISTA`, `HN_VERIFICAR_ESTRUTURA` e `HN_PRANCHAS`. Em cada uma: rodapé com a dica à esquerda e o botão azul por último à direita; nenhum texto cortado. **Print de cada uma.**
107. Em `HN_VERIFICAR_ESTRUTURA` e `HN_LISTA`, puxar o canto da janela e maximizar: listas e painéis crescem, botões continuam no rodapé. **Print maximizada.**
108. Selecionar uma peça e abrir `HN_PROPRIEDADES`; depois `HN_GRUPOS` e, com pranchas geradas, a conferência das pranchas. Mesma conferência do passo 106 (estas três eu não consegui fotografar fora do CAD). **Print de cada uma.**
109. Aba **HN Modelo** da faixa: conferir os painéis Projeto, Assistentes, Perfis, Chapas, Furos, Parafusos, Soldagem, Macros (terças, correntes, contraventos), Ligações e Editar. **Print da faixa.**
110. Num galpão do assistente: `HN_LISTAPARAFUSOS`. Tudo deve sair na coluna Obra. **Mande o CSV.**
111. Selecionar dois pilares, `HN_PARAFUSOSMONTAGEM` › Fabrica; repetir `HN_LISTAPARAFUSOS`. Os chumbadores desses dois pilares passam para a coluna Fábrica e o total não muda.
112. `HN_SOLDAMONTAGEM` com Enter (todas) › Obra; depois `HN_LISTASOLDAS`. Todas as ligações saem como soldadas em obra. Voltar com `HN_SOLDAMONTAGEM` › Padrao. **Mande o CSV.**
113. Furar uma viga com `HN_FURO`, rodar `HN_MARCAS` e `HN_LISTAFUROS`. **Mande o CSV.**

## Um comando novo por grupo e IFC (2.9)
114. Num galpão do assistente: `HN_MOVEREIXO`, eixo `2`, distância `500`. O eixo 2, os pilares e a treliça dele andam 500 mm; terças e longarinas esticam. Tentar de novo com a distância de um vão inteiro: o programa recusa. **Print em planta.**
115. Selecionar os pilares do eixo movido e rodar `HN_REFAZERLIGACOES`. As placas de base voltam para baixo dos pilares. **Print.**
116. `HN_TROCARPARAFUSO`, digitar parte do nome de um parafuso maior, Enter (todas). Mande o texto da linha de comando (quantas trocaram e quantas ficaram com erro).
117. Duas vigas paralelas a 5 m: `HN_SECUNDARIAS`, 3 vigas. **Print em planta.**
118. Selecionar uma viga inclinada: `HN_VISTAPECA` › Lado; depois › Ponta. **Print de cada.**
119. `HN_FILTRAR` › Perfil › `W2*`; depois botão direito › Isolar a seleção. **Print.**
120. `HN_LISTACHAPAS`, `HN_TABELAMARCAS`, `HN_LISTAPERSONALIZADA` (colunas `QTD;PERFIL;COMP_M;KG_TOTAL`) e `HN_RELATORIOAUDITORIA`. **Mande os quatro CSV.**
121. `HN_SOLDAMONTAGEM` › Obra em dois pilares; `HN_VEROBRA` › Soldas. Ficam selecionadas as chapas desses dois pilares, mais as chapas de apoio das treliças, que já são soldadas em obra por padrão.
122. `HN_EXPORTARIFC`. Abra o arquivo no programa que você usa (Revit, Tekla, Navisworks, BIMcollab, Solibri). **Mande o IFC e um print dele aberto.**
123. Aba **HN Documentação** da faixa: painéis Auditoria, Marcação, Listas, Desenhos, Pranchas, Vistas, Visualização, BIM. **Print.**

## O que me mandar
Print de qualquer passo que não bata com o esperado, com o texto da linha de comando (F2).

## Importação STP + DXF 3D (1.8)

| # | O que fazer | O que deve acontecer |
|---|---|---|
| 26 | `HN_IMPORTAR_CYPE`, escolher **só** TRELICA_130.stp, com o DXF na mesma pasta | Pergunta "Achei o DXF 3D do mesmo modelo na pasta… Importar os dois juntos?". Sim → igual ao passo 12. |
| 27 | Mesmo comando, só o STP, respondendo Não | Aviso na linha de comando: "Só o STP: o CIS/2 do CYPE não traz cantoneiras duplas, chapas nem chumbadores". Entram 5 barras. |
| 28 | Depois do passo 12, olhar o modelo de frente | Banzos U 150x50x3 contínuos de 17 700; 26 montantes e 27 diagonais em 2L 2" x 1/4" entre as abas, nenhum atravessando o outro; fechamento em U nas duas pontas; chapa 250 x 150 com 4 chumbadores Ø 1/2" na ponta de cada banzo. |
| 29 | `HN_DES_TRELICA` clicando numa diagonal | Vista frontal 1:25 com a cadeia de painéis de 648, nó típico 1:5 e DETALHE DO APOIO A/B mostrando a chapa de ancoragem e os chumbadores com chamada de texto. |
| 30 | Ler o relatório da importação na linha de comando (F2) | Três avisos: chapa 9 → 9,5 mm; chumbador Ø 1/2" fora do catálogo; ganchos que se cruzam no modelo do CYPE. |

## Interface nova (1.9) — entrega 1 do redesenho

| # | O que fazer | O que deve acontecer |
|---|---|---|
| 31 | `HN_COBERTURA` | Janela com faixa escura no topo (símbolo HN, título, linha de cota vermelha), lista **Seções** 01–07 à esquerda, campos no meio, desenho e verificações à direita, rodapé com dica, selo verde "TUDO CONFERIDO", Cancelar e **Gerar cobertura** por último. Nada cortado. |
| 32 | Clicar em cada seção da lista; depois PgDn/PgUp | A lista não muda de ordem; o título do meio mostra "Seção 02 de 07 · Apoios" etc.; o desenho acompanha a seção (ex.: Apoios, Placa de base). |
| 33 | Em Geometria, apagar o "Número de treliças" e digitar `abc` | Campo fica vermelho com um quadradinho. Clicar em outra seção e em **Gerar cobertura**: a janela volta para Geometria e avisa "Corrija os campos em vermelho". |
| 34 | Arrastar a borda da janela (maior e menor) e maximizar | O desenho e as verificações crescem; a janela não encolhe abaixo do mínimo; nenhum botão some. |
| 35 | `HN_PLACABASE` num pilar; mudar a Largura B para 150 | Linha vermelha com quadrado no topo das verificações, norma à direita (NBR 8800 6.3.9), contador "■ 1" e selo vermelho "1 NÃO ATENDE" no rodapé. |
| 36 | `HN_LIGACAO` e depois uma viga × pilar | Galeria com cartões numerados; o escolhido fica azul-claro com contorno azul; duplo clique abre os parâmetros. |
| 37 | `HN_EIXOS`, modelo "Galpão 20 × 40 m" | Campos alinhados em três blocos (Vãos, Nomes dos eixos, Avançado); selo verde "11 EIXOS · 18 CRUZAMENTOS"; apagando os vãos, selo vermelho com a mensagem. |
| 38 | Se usar o Windows com escala de 125 % ou 150 % (Configurações → Tela): repetir 31, 37 e abrir `HN_PROJETO` | Textos inteiros, botões com o texto, nada sobreposto. **Mande print mesmo se estiver bom**: esta parte não pôde ser testada fora do Windows. |

## Interface 2.0 — faixa de opções, paleta por etapas, navegador, botão direito e modelos

Compile com `build.bat`. Na saída da compilação não pode aparecer erro; se aparecer, mande o texto.

| # | O que fazer | O que deve acontecer |
|---|---|---|
| 39 | Abrir o ZWCAD (espaço de trabalho com faixa de opções) e um desenho novo | Duas abas novas no topo: **HN Modelo** e **HN Documentação**, com ícones coloridos. Na linha de comando: "Faixa de opções criada…". Se não aparecerem: digite `HN_FAIXA` e mande o texto que sair. |
| 40 | Aba HN Modelo: passar o mouse em "Placa de base" e clicar em "Eixos" | Dica com o nome, a descrição e o comando; o clique abre a janela de eixos (igual a digitar `HN_EIXOS`). |
| 41 | Olhar a paleta num desenho vazio | Cabeçalho escuro com olho e engrenagem; cinco etapas no topo; aberta em **1 Projeto**, com ponto azul na etapa 1. |
| 42 | Preencher obra, eixos e níveis; lançar um pilar | ✓ verde na etapa 1 e a paleta passa sozinha para **2 Modelo**; cabeçalho mostra "1 peça · … kg". Clicar em outra etapa: a paleta fica onde você escolheu. |
| 43 | Clicar no olho do cabeçalho; depois na engrenagem | Olho: página Vistas (planta, elevação, estilo, janelas, mostrar/esconder). Engrenagem: menu com Bibliotecas, Recarregar catálogo, Navegador, Recriar a faixa, Ajuda. |
| 44 | Gerar um galpão pelo assistente e abrir a aba **Navegador** da paleta (ou `HN_NAVEGADOR`) | Árvore: obra, Eixos e níveis, Peças (Pilares, Treliças, Terças…), Ligações por tipo com círculo/triângulo/quadrado, Marcas, Pranchas. As contagens batem com a lista de material. |
| 45 | No navegador: duplo clique em "Pilares"; depois botão direito › Selecionar e aproximar | Os pilares ficam selecionados no desenho; a vista aproxima deles sem mudar de direção. |
| 46 | No navegador, digitar uma marca na busca (ex.: `TE1`) | Só os ramos com essa marca ficam; apagar a busca volta tudo. |
| 47 | Selecionar uma terça no desenho, botão direito › HN METAL DET › Selecionar mesma marca | Todas as terças com a mesma marca ficam selecionadas; a linha de comando diz quantas. Repetir com "Selecionar a ligação inteira" numa placa de base. |
| 48 | Botão direito › Isolar a seleção; depois › Mostrar tudo de novo | Só as peças selecionadas ficam visíveis; depois tudo volta. Se o ZWCAD pedir para selecionar objetos, mande print. |
| 49 | `HN_PLACABASE` num pilar: mudar a largura B, **Salvar como…** "teste 1", Cancelar; abrir de novo e escolher "teste 1" na lista Modelo | Os campos voltam com os valores gravados e as verificações são refeitas. "(valores propostos)" volta ao que o programa propôs. Excluir apaga o modelo. |
| 50 | Trocar o espaço de trabalho do ZWCAD (clássico ↔ faixa) e voltar | As abas HN voltam sozinhas em poucos segundos (ou com `HN_FAIXA`). No clássico, a paleta continua completa. |

## Versão 2.9.1 — correções do primeiro teste

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 124 | Desenho novo, `HN_GALPAO` com os valores padrão; olhar em planta e em 3D | Nenhuma linha saindo do galpão: os contraventos de cobertura ficam entre os pórticos. O cabeçalho da paleta mostra perto de 21 t (antes 33,4 t). |
| 125 | `HN_LISTA` | BR 5/8": 24 barras, cerca de 167 m no total (antes 7.751 m). |
| 126 | `HN_VERIFICAR_ESTRUTURA` | 0 erro no galpão padrão; só itens de atenção. Maximizar: a coluna "Problema" ocupa a largura da lista. |
| 127 | `HN_PROPRIEDADES` numa peça | O campo Observação aparece inteiro, sem rolar. |
| 128 | `HN_SECUNDARIAS` | A pergunta mostra o valor padrão uma vez só (`<3>`). |
| 129 | `HN_TROCARPARAFUSO`, parafuso `A325 1"`, Enter (todas); depois `HN_VERIFICAR_ESTRUTURA` | A linha de comando diz quantas ligações NÃO foram trocadas porque o parafuso não cabe; a auditoria continua sem erro novo de ligação. O peso na paleta não muda (17.807 kg no galpão padrão). |
| 130 | No galpão padrão, `HN_VERIFICAR_ESTRUTURA` | 0 erro e só 4 linhas: esbeltez (L/r > 300), cruzamentos terça × viga sem suporte, terças acima de 4,5 m sem correntes (são as longarinas e os frechais) e barras sem detalhe de nó. Apagar o suporte de uma terça de ponta e verificar de novo: a "ponta solta" dela volta a aparecer. |
| 131 | `HN_TROCARPARAFUSO`, parafuso `A325 5/8"`, Enter (todas), no galpão padrão; depois `HN_LISTA` | 117 ligações trocadas e 180 recusadas. Na lista, A307 1/2" x 1 1/4" cai de 1.012 para 832 e aparecem 180 A325 5/8" x 1 1/2": a soma não muda. |
| 132 | Rodar o `build.bat` com o ZWCAD aberto | Aparece "[ERRO] Compilou, mas NAO instalou", e não "Pronto". |

Resultado em 16/12/2026, no ZWCAD 2025 do escritório: 124 a 128 certos; 129 falhou, foi corrigido (T-08) e passou; 130 com as 4 linhas certas (falta a parte de apagar o suporte); 131 e 132 certos.

## Resultado do roteiro completo no ZWCAD 2025 (16/12/2026, feito pelo Claude, parcial)
- **Passam:** 1 a 37, 39, 40, 43 a 46, 49, 51, 53 a 56, 60, 61, 63 a 68, 70 a 77, 79 a 81, 84 a 105, 110 a 113, 124 a 129, 131, 132. Galeria de ligações do 69 e do 78: passa.
- **Falharam e foram corrigidos (conferidos no ZWCAD):** 66 (`HN_TUBOCHAPA` não terminava com tubo inclinado), 71 (texto errado deixava lançar), 76 (cantoneira proposta não comportava o parafuso; "0 gusset(s)" com 4 criadas), 82 (falsas colisões na cumeeira e nos tirantes em X), 89 (a alma andava ao inverter), 112 (50 s; agora 2 s).
- **Falham e ainda não foram corrigidos:** 47, 48 (menu do botão direito não aparece), 62 no U dobrado (a emenda recusa), 82 no que sobra (160 porcas sobrepostas nas correntes: ver T-12).
- **Não feitos:** 38, 50, 52 (o Ctrl+Z do teste não representou o uso real), 57 a 59, 69 (pranchas das ligações novas), 78 (faixa e paleta), 83, 106 a 109, 114 a 123, parte do 130.
- No 103, o NC1 traz os furos do `HN_FURO` (bloco BO); a mensagem dizia o contrário e foi corrigida.

## Versão 2.10.0 — cobertura em arco e correntes desencontradas (só conferidas fora do CAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 133 | `HN_GALPAO`: tipo de pórtico Treliça, Águas = arco com banzo inferior reto, flecha 0 | A pré-visualização mostra o arco; o galpão sai com o banzo superior em segmentos retos de nó a nó e as terças acompanhando o arco. Mandar print em elevação. |
| 134 | Repetir com o arco de banzos paralelos e flecha 3000 | O banzo inferior acompanha o superior. Com pórtico de alma cheia, o assistente recusa o arco com mensagem. |
| 135 | `HN_COBERTURA`: Forma = arco, 6 treliças | Treliças em arco com terças, correntes e contraventos. Marquise em arco é recusada com mensagem. |
| 136 | No galpão padrão, olhar de perto uma terça onde chegam duas correntes | Cada corrente no seu furo, a 60 mm uma da outra; `HN_COLISAO` não acusa porcas sobrepostas. |

Resultado em 16/12/2026, no ZWCAD 2025 do escritório (versão 2.10.0 em 1773731, feito pelo Claude):
- **133:** o modelo sai certo (arco de 14 segmentos, flecha 2500, raio 21,25 m). **Falha no `HN_COLISAO`:** 4 mãos-francesas cruzavam o contravento de cobertura nos vãos contraventados (T-25). **Corrigido e testado de novo no ZWCAD: nenhuma colisão.**
- **134:** certo, sem colisão; com alma cheia o assistente recusa com mensagem.
- **135:** as duas formas saem certas e a marquise em arco é recusada. A forma com banzo inferior reto tinha as mesmas 4 colisões (T-25), **também corrigidas e testadas de novo**; a de banzos paralelos não tinha nenhuma.
- **136:** certo: porcas separadas em 60 mm e nenhuma colisão no galpão padrão.
- **106 a 109 e 123:** certos. O 106 citava `HN_DESENHOS`, que não existe (é `HN_PRANCHAS`), e o 109 citava o painel Travamentos (é Macros): textos corrigidos acima. Dois textos cortados: dica do rodapé em `HN_GRUPOS` e subtítulo de `HN_PROPRIEDADES` (T-20). No 107 a janela foi maximizada; puxar o canto com o mouse não foi feito. No 108 a conferência das pranchas não foi reaberta nesta rodada.
- **114 a 121:** certos. No 116: 10 ligações passaram para A325 7/8" e 150 foram recusadas por borda ou espaçamento. No 118, com a peça inclinada, a vista de ponta abre com a peça pequena na tela (T-27).
- **122:** o IFC sai com 533 peças e sem referência quebrada; **falta abrir em outro programa**.
- **Continuam sem teste:** 38, 50, 52, 57 a 59, 69 (pranchas das ligações novas), 78, 83 e parte do 130; e as pranchas da treliça em arco.

## Versão 2.10.1 — auditoria da treliça (só conferida fora do CAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 137 | `HN_GALPAO` com pórtico em Treliça (duas águas), depois `HN_VERIFICAR_ESTRUTURA` | Nenhuma linha "Nó desencontrado", nenhuma "presilhas a menos", nenhuma "Fila de pilares sem contraventamento vertical". |
| 138 | Na mesma janela, abrir a linha de esbeltez (L/r > 200) | Não lista banzo nenhum; o texto explica que o banzo é medido entre travamentos. Só aparecem as mãos-francesas `L 2" x 3/16"` (64 peças). |
| 139 | Repetir o 137 com Águas = arco (as duas formas) | Sem "Nó desencontrado" e sem banzo na esbeltez. No arco de banzo reto aparecem montantes, diagonais e mãos-francesas com L/r > 200 (são reais). No de banzos paralelos, flecha 3000, aparecem 32 "cruzamento terça × viga sem suporte": é o frechal, que não tem ligação (T-29). |
| 140 | `HN_COBERTURA` com os valores padrão, depois `HN_VERIFICAR_ESTRUTURA` | Nenhum erro: só a linha de informação das barras sem detalhe de nó. Nunca "Barra solta no espaço" para o banzo. |

Resultado em 16/12/2026, no ZWCAD 2025 do escritório: 137 e 138 certos. 139 falhou no arco de banzos paralelos com flecha de 3 m (36 banzos reprovados por engano), foi corrigido e passou. 140 falhou (6 banzos inferiores como "Barra solta", com a opção de apagar), foi corrigido e passou.

## Versão 2.10.2 — mão-francesa na treliça alta, emenda soldada e vista da peça (só conferidas fora do CAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 141 | `HN_GALPAO` com pórtico em Treliça, valores padrão | No relatório final: "32 mão(s)-francesa(s) L 2" x 3/16" ficam com L/r > 200 ... Use L 3" x 3/16" ou maior". No 3D, as mãos-francesas do meio de cada água estão mais em pé que as do beiral; `HN_COLISAO` sem colisão nova. |
| 142 | Repetir com Altura da treliça no apoio = 600 | Sem o aviso; `HN_VERIFICAR_ESTRUTURA` não lista mão-francesa na esbeltez. |
| 143 | `HN_EMENDA`, clicar um banzo U dobrado e depois um ponto no meio de um painel | Mensagem de emenda soldada; aparece a tala por dentro da alma, centrada no ponto; a peça continua uma só. Ponto a menos de 600 mm da ponta é recusado. Em perfil W continua a emenda parafusada de antes. |
| 144 | `HN_VISTAPECA` › Ponta numa diagonal de treliça | A seção da peça ocupa boa parte da tela (antes aparecia pequena). `HN_VERIFICAR_ESTRUTURA` › mostrar um item continua enquadrando com folga. |
| 145 | (2.10.3) `HN_GALPAO` com pórtico em Treliça, sem mudar nada | O campo "Altura da treliça no apoio" vem com 600. O relatório não traz aviso de mão-francesa; `HN_VERIFICAR_ESTRUTURA` sem erro; `HN_COLISAO` sem colisão. O passo 141 passa a exigir digitar 1000 nesse campo. |

Resultado em 16/12/2026, no ZWCAD 2025 do escritório (2.10.2 e 2.10.3):
- 141 (com 1000) certo: aviso das 32 mãos-francesas, 96 peças no total, 0 colisões. Também 0 colisões nos dois arcos, com 1000 e com 600.
- 142 e 145 certos: sem aviso, 0 erros na auditoria, 0 colisões. Peso das peças: 15.979,5 kg com 600 e 16.793,3 kg com 1000.
- 143 certo: tala do lado de dentro da alma no banzo superior, no inferior, em U e Ue soltos e em U inclinado; ponto a 200 mm da ponta recusado; W abre a emenda parafusada. Acrescentado aviso quando a emenda fica a menos de 225 mm de um nó.
- 144 certo no enquadramento (viga inclinada solta). Numa diagonal de treliça montada, as peças vizinhas ainda cobrem a seção na vista de ponta (T-31).

## Versão 2.10.4 — pranchas, paleta estreita e acertos (só conferidas fora do CAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 146 | Galpão treliçado padrão, `HN_PRANCHAS` em A1 | Nenhuma nota passa da moldura; "ESCALA" não encosta no número; sublinhado do título do tamanho do título. Propriedades de um texto: fator de largura 0,9. |
| 147 | Na prancha 01 | A planta de locação fica sozinha ou com os detalhes que couberem; o resto dos detalhes de base vai para "(CONT.)". Nada sobre a coluna de notas. |
| 148 | Elevações laterais | As chamadas da direita ficam dentro da área útil, sem cobrir as notas. |
| 149 | Prancha da treliça | O título da vista lateral não cruza chamada; nomes de perfil não ficam um sobre o outro. |
| 150 | `HN_AUDITAR_PRANCHAS` | Nenhum "Sem cotas" em folha que tem cotas; nenhuma "Vista fora da moldura" nem "Vista sobre notas/carimbo". |
| 151 | Paleta na largura mínima, páginas Modelo e Vistas | Todo botão com o texto inteiro em uma linha; sem barra de rolagem horizontal; a dica do rodapé aparece inteira. |
| 152 | Botão direito numa viga | Aparecem os itens do HN METAL DET (sem ícone). |
| 153 | Importar HTML do CYPE com "Reconstruir as treliças" | As barras ficam com o aço do cálculo; não aparece eixo em cada nó da treliça. |
| 154 | Apagar algumas correntes, `HN_VERIFICAR_ESTRUTURA` › corrigir | As correntes recriadas chegam cada uma no seu furo (desencontradas). |
| 155 | Viga com chapa de topo no pilar; criar um consolo em outro nó e propagar | O consolo não é criado nas pontas que já têm chapa de topo. |
| 156 | `HN_VISTAPECA` › Ponta numa diagonal de treliça montada | Só a peça aparece, com a seção visível; a mensagem ensina a voltar (botão direito › Isolar › Encerrar isolamento). |

Resultado em 17/12/2026, no ZWCAD 2025 do escritório (galpão treliçado padrão, A1, 21 pranchas):
- 146 certo depois de ajuste: fator 0,9 em todos os textos Arial; fora da moldura sobra só o texto vertical de direitos autorais (de propósito). O título das especificações de solda passava 5,7 mm e agora encolhe até caber.
- 147 e 148 certos. Com as vistas dentro da área útil, os pórticos saem em 1:75 (antes 1:50) e as elevações em 1:100 (antes 1:75).
- 149 certo depois de ajuste: o título da mão-francesa (prancha 08) entrava 38 mm na coluna de notas; foi encurtado.
- 150 falhou e foi corrigido: "Sem cotas" aparecia em 16 pranchas porque a conta não somava o ponto de mira da janela. Agora não aparece. Restam "09 Sem notas gerais" e "Ligação sem detalhe: Corrente na alma da terça".
- 151 falhou em "1 janela", "Realista" e "Perfil dobrado sob medida" (cortados) e foi corrigido.
- 152 e 57 **não testados**: o 152 precisa do botão direito do mouse, e no 57 os botões da faixa e da etapa 3 não foram conferidos.
- 153 certo: A572 e A36 mantidos, 3 × 4 eixos. O programa avisa que 152 barras de treliça ficaram como barra simples.
- 154 falhou e foi corrigido: só voltavam 28 das 96 correntes, com pontas no mesmo furo. Agora voltam as 96 da cobertura (mais 64 nas longarinas), com arruela e porca, sem furo repetido e sem colisão.
- 155 certo: de 3 nós livres, o consolo entrou nos 2 iguais e não na ponta com chapa de topo.
- 156 falhou e foi corrigido: um zoom geral desfazia o enquadramento. Voltar: `UNISOLATEOBJECTS` (funciona no ZWCAD 2025).
- 58, 59 e 69 certos (★ Favorito e "Usados por último"; perfis VS e CS; emenda, consolo e inserto com elevação e corte nas pranchas; tubo com chapa criado sem erro, mas não conferido na prancha).

## Versão 2.11.0 — cinco ligações novas (conferida no ZWCAD em 17/12/2026, resultado no fim)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 157 | `HN_CONSOLO`, viga W chegando na mesa de um pilar W, tipo **Toco** | A viga recua a folga; o toco fica sob a viga, encostado no pilar, com 2 parafusos na mesa e um par de enrijecedores. Com "Enrijecedores no pilar", 2 pares no pilar na altura das mesas do toco. |
| 158 | `HN_CONSOLO`, Enter no tipo (Chapas) | Consolo de chapas igual ao de antes. |
| 159 | `HN_VIGACONCRETO` na ponta de uma viga W horizontal, com 4 chumbadores, enrijecedor e "Desenhar o concreto" | Chapa de apoio sob a mesa, graute, 4 chumbadores atravessando a mesa de baixo, bloco. Comprimento 150 no chumbador: erro de embutimento. |
| 160 | `HN_FLANGE` na ponta de um tubo redondo, depois com contraflange | Flange redondo com a face de fora na ponta original; o tubo recua a espessura. Com contraflange: segundo flange e os parafusos. |
| 161 | `HN_EDITARLIGACAO` no flange › abertura "Vazado" | O tubo volta a atravessar o flange (ponta na face de fora); flange com furo central. |
| 162 | `HN_FLANGE` num perfil W e num tubo retangular | Flange retangular cobrindo a seção, 4 furos fora da peça. |
| 163 | `HN_TUBOCHAPA` em tubo redondo, solução "Ponta amassada", 1 linha de parafusos | Sem chapa de ponta nem tampa: ponta achatada com os furos, parafusada na gusset. Aviso do comprimento a somar no corte. Em tubo quadrado: erro "só para tubo redondo". |
| 164 | `HN_TRAVEJAMENTO` em dois U paralelos: Presilhas, depois Treliçado simples e em X (editar) | Chapas de extremidade e presilhas nas duas faces; no treliçado, diagonais de barra chata entre as chapas de ponta. Lista de material com as chapas. Perfis não paralelos: recusa. |

## Versão 2.12.0 — escada, guarda-corpo e acessos do mezanino (conferida no ZWCAD em 17/12/2026, resultado no fim)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 165 | `HN_ESCADA`: clique o pé no piso e a chegada 3000 acima; Aplicar com os valores propostos | Escada reta: 2 longarinas U com as abas para fora, degraus de chapa dobrada entre elas, 2 chapas de base no piso e 2 de topo na chegada, guarda-corpo nos dois lados. A janela mostra o aviso da NR-12 de patamar se o desnível passar de 3,00 m. |
| 166 | `HN_ESCADA`, tipo **Em L**, giro Esquerda e depois Direita | Primeiro lance, patamar com 4 pilaretes e chapas de base, segundo lance saindo para o lado do giro. Guarda-corpo do patamar nas bordas livres, com rodapé; nada atravessando a passagem. |
| 167 | `HN_ESCADA`, tipo **Em U**, vão entre lances 100 | Segundo lance voltando ao lado do primeiro; patamar da largura dos dois lances mais o vão. |
| 168 | `HN_ESCADA` reta com "Patamar no topo" | Plataforma na chegada sem pilaretes, com guarda-corpo nas laterais; aviso para ligar as vigas à estrutura; sem chapa de topo. |
| 169 | `HN_EDITARLIGACAO` clicando um degrau da escada › trocar Reta por Em U e a largura | A escada inteira é refeita no mesmo pé e sentido: os perfis antigos somem, sem sobras nem peças duplicadas. |
| 170 | `HN_GUARDACORPO` › Pontos: 3 pontos em L no piso de um mezanino | Montantes em vãos iguais, um só no canto; corrimão por cima, travessa a 700, rodapé de 200 à esquerda do sentido clicado. |
| 171 | `HN_GUARDACORPO` › Viga: clique uma viga de borda; pé "Chapa de pé parafusada" | Guarda-corpo no topo da viga; chapa 100 × 100 com 2 furos sob cada montante. |
| 172 | `HN_EDITARLIGACAO` no rodapé do guarda-corpo › 2 travessas e vão de 1000 | Guarda-corpo refeito no mesmo caminho. |
| 173 | `HN_MEZANINO` › Acessos: guarda-corpo em todas as faces e escada na frente, posição 2500 | Escada reta de fora para dentro, chegando na borda do piso; guarda-corpo em volta com a abertura na chegada. Com Acessos desmarcado: igual ao de antes. |
| 174 | `HN_VERIFICAR_ESTRUTURA` e `HN_LISTA` no modelo do passo 173 | A auditoria não acusa nó desencontrado, ponta solta nem esbeltez nas peças da escada e do guarda-corpo. A lista traz longarinas, tubos, degraus, piso, rodapé e chapas. |

## Versão 2.13.0 — contravento tirante e escora, beiral e telhas calandradas (conferida no ZWCAD em 17/12/2026, resultado no fim)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 175 | `HN_CONTRAVENTO` › Enter (X) num painel de 4 cantos | A pergunta nova "Tipo de contravento [X/Tirante/Escora]" aparece uma vez só, com X como padrão; o X sai igual ao de antes. |
| 176 | `HN_CONTRAVENTO` › **Tirante**, esticador Sim, chapas Sim; clique 2 nós em pilares; repita em outro painel; Enter | Uma barra redonda por par de cliques, com esticador no meio e chapa de contravento nas pontas que encostam em pilar ou viga. |
| 177 | `HN_CONTRAVENTO` › **Escora**, tubo proposto; clique 2 nós a 6 m um do outro | Tubo entre os nós, na camada das agulhas/escoras. Se L/r passar de 200 aparece o aviso na linha de comando. No fim, lembrete de fazer as ligações das pontas. |
| 178 | `HN_BEIRAL`: selecione as vigas de cobertura de uma fachada, clique fora do galpão desse lado; Aplicar com os valores propostos | Todas as vigas crescem 1000 mm na horizontal (seguindo a inclinação) do lado clicado; uma linha de terças a 100 mm da ponta. A outra ponta das vigas não se mexe. |
| 179 | `HN_BEIRAL` com **Toco** e depois com **Prolongar + mão-francesa**, 2 terças e testeira | Toco: peça separada do mesmo perfil, com a seção alinhada à da viga. Mão-francesa: barra a 45° da viga até o prumo da ponta antiga. Testeira ligando as pontas. Avisos de que saem sem ligação. |
| 180 | `HN_TELHASCURVAS` nas terças de uma cobertura em arco (`HN_COBERTURA`, forma em arco, sem telhas) | A janela mostra o raio do arco e quantas peças saem. Aplicar: telha curva encostada no topo das terças, na largura das terças mais o avanço lateral. |
| 181 | `HN_TELHASCURVAS` com comprimento máximo 6000 | Mais de uma peça no sentido do arco, com 200 mm de transpasse. `HN_LISTA`: telha "calandrada R x,xx m · L xxxx mm", com área e peso. |
| 182 | `HN_TELHASCURVAS` em terças de uma água reta | Mensagem de que as terças estão num plano; nada é criado. |

## Versão 2.14.0 — usinagem avulsa: furo oblongo, recorte de ponta e entalhe (conferida no ZWCAD em 17/12/2026, resultado no fim)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 183 | `HN_FURO` numa viga I › Alma › **Oblongo**, Ø 18, comprimento 45, **Transversal**; um furo só | Rasgo de 18 × 45 com o comprimento na altura da alma, de pontas redondas, atravessando a alma. Forma **Redondo** continua igual a antes. |
| 184 | `HN_FURO` › Mesa de cima › Oblongo Longitudinal, série de 3 a cada 75 | Três rasgos ao longo da viga na mesa. A marca da viga muda. `HN_LISTAFUROS`: coluna "Furo" com "18 × 45 oblongo longitudinal". |
| 185 | `HN_RECORTE`: clique uma viga secundária perto da ponta e depois a viga principal em que ela chega; Aplicar com os valores propostos | A janela abre com comprimento e altura tirados da viga principal (aviso sobre o raio de laminação). A ponta perde a mesa de cima e um pedaço da alma, com canto arredondado; a viga entra sob a mesa da principal sem bater. |
| 186 | `HN_RECORTE` › **Os dois**, sem clicar viga de apoio (Enter) | Abre com 100 × 40, raio 10. Recorte em cima e embaixo na mesma ponta. Altura maior que metade da viga nos dois lados: erro, nada muda. |
| 187 | `HN_ENTALHE`: clique a viga a 1,5 m de uma ponta; Em cima, 150 × 50 | Rasgo na mesa de cima e na alma, na largura inteira, começando na posição mostrada. Um segundo entalhe em cima do primeiro, ou em cima de um furo da alma, é recusado com mensagem. |
| 188 | `HN_MARCAS` com duas vigas iguais, uma recortada | Marcas diferentes. `HN_APAGARRECORTES` na recortada e numerar de novo: voltam à mesma marca. |
| 189 | `HN_QUEBRAR`, `HN_INVERTER` e `HN_ESPELHAR` numa viga com recorte numa ponta e entalhe no meio | O recorte continua na mesma ponta física e o entalhe no mesmo lugar; ao quebrar, cada pedaço fica com o que é dele. |
| 190 | `HN_NC1` e prancha da peça (`HN_PRANCHAS`) da viga recortada | NC1 com bloco AK do contorno recortado e o rasgo oblongo no bloco BO. Na vista de frente da peça aparece a linha do recorte. |

Resultado em 17/12/2026, no ZWCAD 2025 do escritório (2.14.0 com as correções deste teste):

| Passo | Resultado |
|---|---|
| 57 | Certo na faixa (HN Modelo › Ligações) e na paleta ("Repetir e alterar"). Falta o botão direito, que precisa do mouse dele (junto com o 152). |
| 157 a 160 | Certos. |
| 161, 162 | Certos (Cego › Vazado › Cego). Corrigido: ao editar, a ligação refeita se contava como "outra igual". |
| 163 | Certo com 1 linha de parafusos. A variante abre com 2 linhas e ela mesma avisa para usar 1. |
| 164 | Certo. Corrigido: a janela mostrava o erro falso "Clique dois perfis paralelos". Visto: diagonais seguidas se sobrepõem no nó e, em X, passam cerca de 4 mm da aba de 60. |
| 165, 168, 169 | Certos, inclusive com o UCS girado. |
| 166, 167 | Corrigido: havia um vão aberto de 235 mm entre o patamar e o primeiro degrau do segundo lance. Agora sai uma chapa no nível do patamar. |
| 170, 172 | Certos. |
| 171 | Corrigido: a chapa de pé das pontas ficava metade fora da viga; agora os montantes das pontas entram 50 mm. |
| 173, 174 | Certos. `HN_VERIFICAR_ESTRUTURA` aprovou; nenhuma colisão. |
| 175 a 179 | Certos. Tirante conferido também com o UCS girado; a escora de 6 m avisou L/r 232. |
| 180 a 182 | Certos: 2 telhas de 7.904 mm; com máximo de 6000, 3 de 5.336 mm. |
| 183 a 189 | Certos. Recorte e entalhe seguem a peça ao inverter, espelhar e quebrar. |
| 190 | NC1 com AK e BO. Corrigido na prancha: em peça longa (vista interrompida) a cota de altura media a linha de ruptura, e a viga de 310 saía com 384 e a mesa de 165 com 205. O recorte aparece, mas sem cota. |

O NC1 foi conferido só no texto do arquivo, não numa máquina.

## Versão 2.14.1 — acertos depois do teste no ZWCAD (só conferidos fora do CAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 191 | Prancha da peça de uma viga com recorte numa ponta e entalhe perto da outra (`HN_PRANCHAS`) | Na vista frontal, cota do comprimento do recorte e do entalhe (com a posição a partir das pontas) do lado em que estão, e cota da altura/profundidade na ponta mais próxima. A cota total e a da altura da peça continuam. |
| 192 | `HN_TRAVEJAMENTO` treliçado simples e em X entre dois U 150x60 | Diagonais seguidas uma por cima da outra no nó (camadas alternadas), sem ocupar o mesmo lugar; nenhuma ponta passa da aba do U. |
| 193 | `HN_PRANCHAS` num modelo só com vigas (ou só uma escada) | Não sai a folha "Locação dos pilares e detalhes de base". Num galpão com pilares ela continua sendo a primeira. |
| 194 | Paleta estreita, aba Ligações | Botão "Parafusos fábrica/obra" inteiro, sem linha cortada. |

## Versão 2.15.0 — corte por plano, meia-esquadria e boca de lobo (só conferidos fora do CAD; o sólido só se vê no ZWCAD)

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 195 | `HN_CORTEPLANO` na ponta de uma viga W horizontal › Ângulo › Planta › 45 | A ponta fica cortada a 45° vista de cima; o bico some do sólido. O comprimento cresce meia largura da mesa (ponto mais comprido) e a mensagem mostra o novo comprimento. A linha do eixo continua terminando onde terminava. |
| 196 | Repetir na mesma ponta com Ângulo › Elevação › 30; depois com 0 | Passa a 30° visto de lado (o corte anterior é substituído, sem acumular comprimento). Com 0 a ponta volta ao esquadro e ao comprimento original. |
| 197 | `HN_CORTEPLANO` › 3pontos, clicando três pontos de uma face inclinada qualquer | A ponta é cortada por esse plano. Plano quase paralelo à peça: mensagem, nada muda. |
| 198 | `HN_CORTEPLANO` › Face: viga chegando inclinada num pilar; clique o pilar; folga 5 | A ponta fica paralela à face do pilar que olha para a viga, a 5 mm dela, sem entrar no pilar. |
| 199 | `HN_MEIAESQUADRIA` em dois tubos (ou duas cantoneiras) a 90°, com as pontas afastadas do canto; folga 0 | As duas pontas vão até o canto e fecham a 45°, sem sobra e sem vão. Repetir a 60° e a 120°: fecham na bissetriz. |
| 200 | `HN_MEIAESQUADRIA` com folga 4; depois em duas peças alinhadas | Vão de 4 mm entre as duas pontas. Peças alinhadas: mensagem, nada muda. |
| 201 | `HN_BOCADELOBO`: tubo redondo fino chegando a 90° num tubo redondo grosso; folga 0. Repetir a 45° | A ponta do tubo fino fica na forma de sela, encostada na parede do grosso, sem entrar nele. A 45° a sela é inclinada. |
| 202 | `HN_BOCADELOBO` com tubo quadrado chegando em redondo; com apoio que não é redondo; com tubo mais grosso chegando num mais fino | Quadrado: ponta em sela. Apoio não redondo: mensagem. Mais grosso que o apoio: faz e avisa que parte da seção passa por fora. |
| 203 | Numa peça com corte de ponta: `HN_MARCAS`, `HN_INVERTER`, `HN_QUEBRAR`, `HN_ESPELHAR`, `HN_NC1`, `HN_APAGARCORTES`, prancha da peça | Marca diferente da peça sem corte; o corte fica na mesma ponta física ao inverter e espelhar; ao quebrar fica só no pedaço daquela ponta; NC1 com a linha de ATENCAO; apagar devolve o esquadro; na prancha aparece a linha do corte por plano. |
| 204 | (2.15.1) `HN_TUBOCHAPA` em tubo redondo › cartão **Ponta amassada** | A janela abre com 1 linha de parafusos e sem o aviso "use uma linha só". Nos cartões "Chapa no rasgo" e "Sobreposta" continua abrindo com 2. |
| 205 | (2.15.2) `HN_COBERTURA` (janela sem modelo salvo) | O campo de altura no apoio abre com 600 mm. Gerar: treliça com 600 no apoio, sem erro. |
| 206 | (2.15.2) Na paleta, botões de estilo visual (arame, conceitual, realista, unifilar); depois digitar `HN_D3` | Cada botão troca o estilo, mesmo com o ZwMetal carregado. `HN_D3` deixa realista. |
| 207 | (2.15.2) Galpão com correntes ligadas na alma da terça › `HN_PRANCHAS` › `HN_AUDITAR_PRANCHAS` | A folha de detalhes tem o detalhe "Corrente na alma da terça"; a auditoria não acusa "Ligação sem detalhe" para ela. |
| 208 | (2.15.2) Mesmas pranchas: olhar a folha de peças que tem o quadro de peças mais alto (era a 09) | A coluna de notas mostra as notas ou "(continua na lista de notas do projeto)"; a auditoria não acusa "Sem notas gerais". |

**Resultado dos passos 191 a 204 no ZWCAD 2025 (17/12/2026, PC01, 2.15.1 corrigida para 2.15.2)**

| Passo | Resultado |
|---|---|
| 191 | **Falhou e foi corrigido**: duas vigas com recortes diferentes saíam num desenho só ("2 UNID."), e a cota de 40 sumia ao lado da de 50 |
| 192, 193, 194 | OK. Travejamento simples e em X sem passar da aba; sem folha de locação no modelo só com escada (só com vigas: teste automático); botão inteiro |
| 195 a 202 | OK, conferidos pelo volume dos sólidos: nada invade a peça vizinha, folga 0 encosta (menos de 1 mm), folgas 4 e 5 certas, recusas com mensagem. Tubo mais grosso que o apoio: avisa e corta |
| 203 | Modelo OK: marcas, inverter, quebrar, espelhar, apagar cortes e aviso ATENCAO no NC1. Prancha **corrigida**: o corte saía à esquerda na vista superior e à direita na frontal. Não conferido: NC1 na máquina |
| 204 | OK: abre com 1 linha e sem o aviso de 2 linhas. Fica a atenção de acrescentar 150 mm ao comprimento de corte |

Falta na prancha: a linha do corte inclinado aparece, mas sem cota do ângulo nem do avanço.

**Passos da 2.15.3 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 209 | `HN_GALPAO` com treliça (tesoura), duas águas, "Suportes de terça" marcado | Os frechais ficam inclinados como as terças, no topo do pilar, por fora da ponta da treliça (2.20.2: sem entrar no banzo inferior, no montante de ponta nem na chapa de topo); em cada treliça há um suporte igual ao das terças (chapa parafusada na alma do frechal, aba parafusada no banzo). Nas treliças das pontas, suporte de um lado só. |
| 210 | No mesmo galpão: `HN_AUDITAR`; repetir com cobertura em arco de banzos paralelos | Nenhum aviso de frechal cruzando o banzo nem de frechal sem ligação. |
| 211 | `HN_GALPAO` de alma cheia (padrão) | Frechal de pé, como antes; nada mudou. |
| 212 | Viga com `HN_CORTEPLANO` › Ângulo 30 em elevação numa ponta e 30 em planta na outra › `HN_PRANCHAS` | Na vista frontal: cota do avanço e ângulo de 30° na ponta cortada em elevação. Na vista superior: avanço e 30° na ponta cortada em planta. Textos sem sobrepor as outras cotas. |

**Passos da 2.16.0 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 213 | `HN_AJUSTARPONTA` numa diagonal de treliça, clicando perto da ponta de cima; valor 40. Repetir com −40 | A diagonal cresce 40 mm só naquela ponta; depois volta. A outra ponta, os banzos e as outras peças não mudam. Mensagem com o comprimento novo. |
| 214 | `HN_AJUSTARPONTA` numa viga com furos (`HN_FUROS`) e recorte de ponta, na ponta 1, valor 100; depois numa viga com `HN_CHAPATOPO` | Os furos ficam no mesmo lugar físico (não andam com a ponta); aviso de que o recorte ficou no lugar antigo; na viga com ligação, aviso de que chapas e parafusos não acompanham. |
| 215 | `HN_AJUSTARPONTA` com valor 0 e com valor negativo maior que a peça | Mensagem nos dois casos; nada muda. |
| 216 | `HN_NIVEIS` com N1 0, N2 3000, N3 6000 › `HN_PILAR` › Niveis N1 → N3 › lançar 2 pilares › selecionar um › `HN_PROPRIEDADES` | A janela mostra "Níveis do pilar": Base N1 +0, Topo N3 +0, comprimento 6000, tudo visível sem rolar. |
| 217 | Na mesma janela: deslocamento da base −100, topo N2 com +50 › Aplicar. Reabrir | O pilar vai de −100 a 3050, no mesmo lugar em planta. Ao reabrir: Base N1 −100, Topo N2 +50. Pilar de galpão gerado antes: mostra o nível mais próximo e a observação de pilar sem nível gravado. |
| 218 | `HN_NIVEIS`: mudar N3 de 6000 para 6500 › OK | Pergunta se move os pilares presos ao N3; Sim: o topo do pilar que está em N3 sobe 500 e o outro (topo em N2) não muda. Não: nada muda e a janela Propriedades passa a mostrar N3 −500. |

**Passos da 2.17.0 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 219 | Terça passando por cima de uma viga › `HN_SUPORTETERCA` › "Deslocamento ao longo da terça" 60 | O suporte inteiro (chapa, parafusos, aba, enrijecedor) fica 60 mm para um lado do eixo do apoio. Com −60, para o outro. Com 0, centrado como antes. |
| 220 | Terça que começa exatamente no eixo da viga › `HN_SUPORTETERCA` › tipo "Chapa soldada no apoio", deslocamento 0 | A chapa começa na ponta da terça, sem passar dela. |
| 221 | `HN_GALPAO` com treliça e sem balanço de oitão: olhar o suporte de terça da primeira e da última treliça | O suporte recuou até onde os parafusos da aba ficam no banzo; se ainda passar da ponta da terça, a lista de verificações da ligação mostra quanto. |

**Conferência fora do CAD em 18/12/2026 (2.18.1):** passos 205, 207, 209 a 227 passam nos testes automáticos do modelo e do plano das pranchas; o 207 falhava (detalhe da corrente não saía) e foi corrigido. O 208 foi conferido só por leitura do código e o 206 só pode ser visto no ZWCAD. Todos continuam pendentes de ver no ZWCAD.

**Passos da 2.18.0 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 222 | Desenhar 4 vigas em leque (saindo de perto de um centro, 15° a 20° entre elas, no mesmo nível) › `HN_TERCAS` › selecionar as 4 | A janela abre e mostra "Apoios em leque ou em sequência: o vão das terças vai de … a … mm". Lançar: as terças formam polígonos; a 1ª fileira fica à mesma distância da ponta de FORA de cada viga. |
| 223 | Mesmo leque › `HN_TERCAS` › "Contar a partir da" = Ponta de cima | As distâncias passam a ser medidas pela ponta de DENTRO de cada viga. |
| 224 | No leque do passo 222, olhar de cima a emenda de duas terças sobre uma viga do meio | As duas pontas estão cortadas paralelas à viga, com a folga (5 mm) dividida ao meio; sem dente nem sobreposição. Nas vigas de fora a ponta é reta. A linha de comando diz quantas pontas foram cortadas. |
| 225 | Leque de novo › `HN_TERCAS` com "Criar suporte de terça em cada apoio" | Nas vigas do meio sai UM suporte por cruzamento, dobrado na divisa das terças, com 2 parafusos em cada terça; cada metade encosta na alma da sua terça, sem atravessar a terça. Lista de material: "Suporte de terça dobrado a …°". |
| 226 | Clicar duas vezes num suporte dobrado › "Duas terças em ângulo" = Duas chapas › OK | O suporte é refeito com duas chapas separadas, uma por terça. Voltar para "Chapa dobrada no ângulo" refaz a peça única. |
| 227 | Terças em apoios PARALELOS (galpão comum) › `HN_TERCAS` e `HN_SUPORTETERCA` | Tudo como antes: pontas retas com meia folga, suporte reto, nenhuma mensagem de leque. |

**Resultado dos passos 205 a 227 no ZWCAD 2025 (18/12/2026, PC01, 2.18.1 e depois 2.20.1 corrigida para 2.20.2)**

| Passo | Resultado |
|---|---|
| 205 | OK: `HN_COBERTURA` com os valores propostos gera a treliça com 600 no apoio, sem erro |
| 206 | OK pelos comandos `HN_D1` a `HN_D4`. Não conferido: os botões da paleta com o ZwMetal carregado (não está instalado aqui) |
| 207, 208 | OK: folha de detalhes com "Corrente na alma da terça"; folha de peças com "(continua na lista de notas do projeto)"; auditoria só acusa Obra e Cliente vazios |
| 209 | **Mudou por decisão do dono** (18/12): o frechal ficava no topo do pilar com o eixo no eixo do pilar e entrava 30 mm no banzo inferior e no montante de ponta (3,7 e 0,9 cm³) e 3 mm na chapa de topo. Agora fica por fora da ponta da treliça (meia aba + 10 mm de folga de montagem) e encostado na chapa. Reconferido: 0 invasão em peças e chapas, em duas águas e em arco |
| 210, 211 | OK: `HN_VERIFICAR_ESTRUTURA` aprova, sem aviso de frechal; alma cheia como antes (frechal sem giro, sem suporte). Visto e não mexido: "48 terça(s) acima de 4,5 m sem correntes" conta 40 longarinas e 8 frechais |
| 212 | **Falhou e foi corrigido**: na vista frontal o texto "30°" caía dentro da peça e sumia atrás do preenchimento. O arco agora passa perto da borda oposta e o texto sai fora da peça nas duas vistas |
| 213 | OK: só a diagonal clicada muda (1 de 51 peças), +40 e de volta com −40; aviso de que chapas e parafusos não acompanham |
| 214 | OK: furo fica no mesmo lugar físico (A:500 passa a A:600), aviso do recorte no lugar antigo. Na viga sobre `HN_CHAPATOPO` não sai o aviso de ligação: a chapa de topo pertence só ao pilar (a viga não é peça da ligação) |
| 215 | OK: 0 não muda nada; −99999 é recusado com mensagem |
| 216, 217, 218 | OK: seção "Níveis do pilar" visível sem rolar; base N1 −100 e topo N2 +50 dão pilar de −100 a 3050 e reabrem iguais; pilar de galpão mostra o nível mais próximo e "Pilar sem nível gravado"; N3 de 6000 para 6500 pergunta, Sim move só o pilar preso a N3, Não deixa o pilar e mostra "N3 −500" |
| 219 | **Falhou e foi corrigido**: a janela abria com "Deslocamento ao longo da terça" vazio e o Aplicar recusava ("Corrija os campos em vermelho"), também ao editar suporte criado pelo `HN_TERCAS`/galpão. Corrigido o valor inicial e a janela passou a completar campo novo vazio. Depois: 0 centra, 60 e −60 movem o suporte inteiro 60 mm |
| 220 | OK: terça que termina no apoio, chapa soldada: o suporte recua e fica dentro da terça, sem aviso |
| 221 | OK no suporte da ponta: recua 29 mm e avisa "passa 49 mm da ponta da terça". **Corrigido**: todo suporte do meio (duas terças, deslocamento 0) saía com o aviso falso "Com esse deslocamento o suporte passa 95 mm…"; o galpão caiu de 80 para 32 pontos de atenção. Visto e não mexido: o galpão manda ver `HN_VERIFICAR`, que mostra 0 atenção (ele refaz só as contas dos parâmetros); o aviso só aparece ao editar o suporte |
| 222, 223 | OK: mensagem "Apoios em leque…" na janela; terças no mesmo raio em todos os vãos; origem "Ponta de cima" conta a partir de dentro |
| 224 | OK: pontas cortadas paralelas ao apoio, 4,4 mm entre as pontas (folga 5 dividida), volume comum 0 entre terças e com as vigas |
| 225 | OK: uma peça só (175 559 mm³), encostada por fora nas duas almas, sem entrar em terça nem viga; 2 parafusos por terça |
| 226 | OK: "Duas chapas" dá duas de 87 780 mm³; de volta para "Chapa dobrada no ângulo" dá uma de 175 559 mm³ |
| 227 | OK: apoios paralelos como antes (chapa única plana, pontas retas) |

Não conferido nesta rodada: passos 228 a 245 (2.19.0 a 2.20.1); menu do botão direito (57, 152); NC1 na máquina.

**Passos da 2.19.0 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 228 | Banzo (viga) + montante e duas diagonais de cantoneira chegando perto do mesmo ponto, com as pontas a uns 50 mm da face do banzo › `HN_GUSSET` › selecionar as 3 barras › "Posição da chapa" = Nas peças | UMA chapa soldada no banzo cobrindo as três pontas, com 2 parafusos em cada barra. Nenhuma barra muda de comprimento. A linha de comando diz "nenhuma barra foi alterada". |
| 229 | Mesmo nó › `HN_GUSSET` › Nas peças › Solução "Gusset soldada" | Chapa sem furos e sem parafusos; verificação fala da solda de campo. |
| 230 | Nó com barras de perfil composto `2CC` com afastamento 10 mm, chapa 6,3 › `HN_GUSSET` › Nas peças. Repetir com afastamento 0 | Com 10 mm: uma chapa no meio dos dois perfis. Com 0: duas chapas, uma de cada lado. Em "Perfil composto" dá para forçar a outra opção. |
| 231 | Clicar duas vezes na chapa de nó › mudar a espessura › OK | A chapa é refeita no mesmo nó, com as mesmas barras, sem mexer nelas. |
| 232 | Contravento de barra redonda chegando num pilar › `HN_CHAPACONTRAVENTO` › Solução "Cantoneira de esticamento" | Sai uma cantoneira com a barra passando pelo furo de uma aba, arruela e porcas; a outra aba encosta no pilar do lado de onde a barra chega. Marcar "Inverter cantoneira": a aba soldada vai para o lado da porca. |
| 233 | `HN_GUSSET` com "No apoio" e `HN_CHAPACONTRAVENTO` com "Chapa perpendicular soldada" | Tudo como antes da 2.19.0. |

**Passos da 2.20.0 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 234 | Galpão de duas águas com terças › `HN_TELHAS` › selecionar as terças de UMA água › OK com os valores iniciais | Um pano de telha do beiral à cumeeira, na largura toda, apoiado no topo das terças e passando 100 mm da fileira de baixo. Mensagem com a área em m² e o peso. |
| 235 | Mesmo galpão › `HN_TELHAS` › selecionar as terças das DUAS águas | Dois panos, um por água, sem telha atravessando a cumeeira. |
| 236 | `HN_TELHAS` numa água › "Comprimento máximo da peça" = 3000, transpasse 200 | O pano sai em várias peças iguais no sentido da água, sobrepostas 200 mm. A lista de material mostra a telha em m². |
| 237 | Água com terças de comprimentos diferentes num lado (pontas em escada) › `HN_TELHAS` › marcar "Parar nas pontas das terças", beiral lateral 100 | Desse lado a borda da telha fica inclinada, acompanhando as pontas da primeira e da última fileira + 100 mm. Desmarcando, a borda fica reta pela ponta mais saliente. |
| 238 | Terças em leque (passo 222) › `HN_TELHAS` › selecionar as terças de todos os vãos | Um pano por vão, em trapézio; entre dois vãos a divisa fica em chanfro em cima do apoio, sem buraco e sem sobreposição em planta. Mensagem fala em leque e conta as divisas. |
| 239 | `HN_TELHAS` selecionando só uma fileira de terças; depois selecionando também um pilar | Só uma fileira: mensagem pedindo duas fileiras, nada é criado. Com o pilar: ele é ignorado. |
| 240 | `HN_TELHASCURVAS` num arco e telhas de um `HN_GALPAO` novo | Tudo como antes da 2.20.0. |

**Passos da 2.20.1 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 241 | Galpão padrão › gerar as pranchas › abrir a prancha de detalhes com mais cotas pequenas (era a 14) › `HN_AUDITAR_PRANCHAS` e olhar as cadeias 25/24/210 | Os números das cotas pequenas ficam centrados no trecho, alternando acima e abaixo da linha de cota, sem um cobrir o outro. Contar os pares de textos sobrepostos: eram 35 na prancha 14. |
| 242 | `HN_PARAFUSOSMONTAGEM` › Enter sem selecionar nada | Pergunta "Marcar parafusos de TODAS as N ligações do modelo? [Sim/Nao]". Enter ou Não: nada muda. Sim: segue para Fábrica/Obra/Padrão e a mensagem final diz "(TODAS as do modelo)". |
| 243 | `HN_PARAFUSOSMONTAGEM` › selecionar dois pilares › Fábrica › `HN_LISTAPARAFUSOS` | Só os parafusos das ligações desses dois pilares vão para a coluna Fábrica. |
| 244 | Galpão padrão › `HN_LISTASOLDAS` | As linhas de placa de base, chapa de extremidade e gusset trazem a solda das verificações (filete mínimo) em vez de "(não definida na ligação)". |
| 245 | Galpão com correntes e mãos-francesas › `HN_MOVEREIXO` › eixo do meio › 500 | As mãos-francesas do pórtico movido andam inteiras, sem esticar. As correntes dos dois vãos vizinhos andam 250 (continuam no meio do vão). Ctrl+Z desfaz. |

**Resultado dos passos 228 a 245 no ZWCAD 2025 (18/12/2026, PC01, 2.20.2 e depois 2.20.3)**

| Passo | Resultado |
|---|---|
| 228 | Falhou e foi corrigido. Saía uma chapa só, soldada no banzo, 6 parafusos, nenhuma barra alterada; mas a chapa ficava no eixo da cantoneira, a 23 mm da aba, cortando a aba deitada. Na 2.20.3 encosta na face de fora da aba (0 de interferência); a barra com a aba do outro lado recebe o aviso para inverter. |
| 229 | Certo: chapa sem furos e sem parafusos. |
| 230 | Certo: afastamento 10 › uma chapa no centro; afastamento 0 › duas por fora; forçar "Uma chapa no centro" com afastamento 0 › 1 atenção. As duas chapas por fora cruzam as abas deitadas do 2CC (a verificação manda conferir): para ele decidir. |
| 231 | Certo: espessura 6,3 › 8, mesmo nó, barras iguais. |
| 232 | Em parte. A "Cantoneira de esticamento" não é um cartão da galeria: escolhe-se o cartão 01 e depois o campo "Solução". Sai a cantoneira L 75x6,3 x 80 com a barra no furo, arruela, porca e contraporca; "Inverter cantoneira" troca o lado da aba soldada; nada entra no pilar nem na barra. Mas, com o pilar visto pelo lado da alma, a cantoneira fica no plano das pontas das mesas, a uns 77 mm da alma, sem encostar: para ele decidir. |
| 233 | Chapa perpendicular soldada: como antes. Gusset "No apoio" em cantoneira: tinha o mesmo defeito do 228 (chapa no eixo, cortando a aba); corrigido na 2.20.3 e reconferido (0 de interferência). |
| 234 | Certo: um pano do beiral à cumeeira (40,0 × 9,8 m), sem entrar nas terças. Corrigido: a linha de comando só dizia "verificações OK"; agora mostra panos, peças, área e peso. O galpão com telha "Não desenhar" acusava erro falso de vão de telha e pedia confirmação: corrigido. |
| 235 | Certo: dois panos, um por água, sem atravessar a cumeeira. |
| 236 | Certo: 4 peças iguais com 200 mm de transpasse; `HN_LISTA` traz a telha em m² e kg. |
| 237 | Certo: com "Parar nas pontas" a borda acompanha a escada das pontas (25,9 m²); sem marcar, borda reta (28,7 m²); beiral lateral 100 nos dois casos. |
| 238 | Certo: 3 panos em trapézio, um por vão, divisa em chanfro sobre o apoio. Os panos vizinhos se tocam na divisa (15 cm³ em comum, a espessura da telha no chanfro). |
| 239 | Certo: uma fileira › "Selecione as terças de pelo menos duas fileiras."; pilar selecionado junto é ignorado. |
| 240 | Certo: `HN_TELHASCURVAS` no arco e telhas do galpão novo como antes. |
| 241 | Certo nas pranchas de croquis de chapas (14 a 17): 0 par (eram 35). O ZWCAD respeita `TextPosition` com `Dimtmove = 2` e o número abaixo da linha lê bem. Falhou nos detalhes e nas peças (06, 07, 09, 12; 6 pares): a cota pequena que descia caía sobre a cota total da linha seguinte. Corrigido na 2.20.3: 0 par cota × cota nas 18 pranchas. Restam 26 pares de outros textos (símbolo de solda "E70XX"). |
| 242 | Certo: Enter › pergunta das 579 ligações; Enter/Não › "Nada foi marcado"; Sim › Fábrica › "(TODAS as do modelo)", 2434 peças de fábrica. |
| 243 | Certo: dois pilares › 18 ligações, 52 peças de fábrica e 2382 de obra na lista. |
| 244 | Certo: placa de base, viga × pilar, emenda de cumeeira, chapa de contravento e suportes trazem o filete mínimo; só a mão-francesa fica "(não definida na ligação)". |
| 245 | Falhou e foi corrigido. As correntes andaram em proporção (247 de 500, a do meio continua no meio) e o Ctrl+Z desfez, mas as mãos-francesas do eixo ficaram paradas. Na 2.20.3 andam inteiras os 500 mm. |

**Passo da 2.20.3 (ainda não visto no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 246 | Galpão sem correntes (ou apagar as correntes) › auditoria do modelo | O aviso de travamentos diz o que são as peças: "N terça(s), N longarina(s) e N frechais acima de 4,5 m sem correntes", em vez de chamar tudo de terça. |

**Resultado dos passos 57 e 152 no ZWCAD 2025 (18/12/2026, PC01, 2.20.3 e depois 2.20.4; clique direito real, `SHORTCUTMENU` = 11)**

| Passo | Resultado |
|---|---|
| 152 | Certo: botão direito numa viga selecionada abre o menu com os nove itens do HN METAL DET, sem ícone, direto no menu (sem grupo). "Aproximar da seleção" executou. Com `SHORTCUTMENU` = 0 o menu não abre; clique sobre o gizmo abre o menu do gizmo. |
| 57 | Certo, com correção: o "Propagar ligação para os nós iguais…" aparece no botão direito sobre a chapa (e sobre o parafuso) da ligação. Na 2.20.3 ele pedia para clicar de novo a peça modelo; na 2.20.4 usa a peça clicada, achou o nó igual, perguntou "Criar em todos?" e criou a chapa gusset. "Selecionar a ligação inteira" também executou (1 ligação, 3 peças). |

**Passos da 2.20.5 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 247 | Pilar W de 250 mm ou mais, barra redonda de contravento chegando pela perpendicular à alma › `HN_CHAPACONTRAVENTO` › chapa perpendicular soldada | A chapa encosta na alma, entre as mesas, sem bater nelas; arruela, porca e contraporca entre a chapa e a alma, sem encostar na alma. Mensagem "Chapa soldada na alma do apoio". |
| 248 | Mesmo pilar › `HN_CHAPACONTRAVENTO` › "Cantoneira de esticamento"; depois W150 com lado da chapa maior que a altura do perfil | Cantoneira na alma, entre as mesas. No W150: a chapa fica na ponta das mesas e sai o aviso "não cabe entre as mesas". |
| 249 | `HN_GALPAO` padrão gerado de novo › olhar o contravento da cobertura numa viga › auditoria | As chapas encostam na alma das vigas, uma de cada lado, sem cruzar uma com a outra. A auditoria não traz "Nó desencontrado". |

**Passos da 2.20.6 (ainda não vistos no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 250 | Treliça com diagonais 2CC (ex.: 2CC L 50x4,75, encostadas) › `HN_GUSSET` › "Nas peças" › "Duas chapas por fora" | Duas chapas, uma de cada lado. Cada uma tem um rasgo onde passa a aba deitada de cada diagonal, com folga de 2 mm; as abas não cruzam mais as chapas. Furo perto do rasgo: aviso de borda mínima |
| 251 | Mesmo nó › prancha da chapa e lista de material; depois uma barra 2CC girada 90° no mesmo comando | Prancha e DXF mostram o rasgo; área e peso da chapa menores que antes. Barra girada: aviso "está girada", aquela aba sem rasgo |

**Passo da 2.20.7 (ainda não visto no ZWCAD)**

| Passo | O que fazer | O que deve acontecer |
|---|---|---|
| 252 | `HN_GALPAO` padrão › gerar as pranchas › auditoria das pranchas e contagem de textos sobrepostos | Nenhum "E70XX" sobre outro texto ou outra solda; no detalhe da base, "TOPO DO BLOCO" embaixo da pílula dele, sem encostar em "BASE DA PLACA". Antes: 26 pares de textos sobrepostos que não eram cotas |

**Resultado dos passos 247 a 252 (18/12/2026, ZWCAD 2025 no PC-01, por medida com `HN_TESTE_ROTEIRO`, sem olhar a tela)**
- 247 e 248: chapa e cantoneira na alma, entre as mesas. Corrigido na 2.20.8: o canto da espessura entrava 4,3 mm (chapa) e 2,2 mm (cantoneira) na alma; agora 0. Contraporca encosta na alma (44 e 197 mm³): para o dono decidir. W150: aviso "não cabe" e chapa na ponta das mesas, 0 mm³.
- 249: 48 chapas de contravento nas almas das vigas, 0 cruzamento chapa × viga e chapa × chapa (antes da correção: 48 e 8). 48 contraporcas encostam na alma.
- 250 e 251: rasgos nas abas das diagonais 2CC, 0 mm³; montante girado no teste: aviso e cruza; com o montante girado 90°: 6 rasgos, 0 mm³. Área e peso na lista com o rasgo.
- 252: 18 pranchas; textos sobrepostos que não são cotas: 2 (tabela da lista de material). Nenhum "E70XX" nem nível sobreposto.
- Depois da 2.20.9 (mesmo teste): 247 chapa 80 → 130 mm, nada toca o pilar; 249: 0 peça de contravento × perfil, mas em 8 nós as duas chapas do mesmo lado da alma se tocam 1,1 mm; 252: 0 textos sobrepostos; 248 cantoneira: contraporca toca a alma (aviso).
- A conferir na tela: aparência dos rasgos na prancha e no DXF; chapas de 130 mm no galpão e a tabela da lista com linhas duplas.

**Novo na 2.20.10**

| Passo | Como | Resultado esperado |
|---|---|---|
| 253 | `HN_GALPAO` padrão (ou `HN_TESTE_ROTEIRO`) › olhar os nós do contravento da cobertura em que duas diagonais chegam à mesma viga pelo mesmo lado | Cada chapa soldada na alma é mais comprida do lado da alma e continua com 80 mm de largura; as chapas das duas diagonais não se tocam (chapa × chapa = 0); nenhuma porca toca a alma. Verificação: "Chapa alongada do lado da alma…" |

- Resultado (18/12/2026, ZWCAD 2025 no PC-01, `HN_TESTE_ROTEIRO`, por medida): galpão padrão 0 chapa × chapa e 0 chapa × perfil; 247: CH 12,5 x 80 x 110, nada toca o pilar. A conferir na tela: aparência das chapas alongadas.

**Novo na 2.20.11**

| Passo | Como | Resultado esperado |
|---|---|---|
| 254 | Pilar I (ex.: HE 260 A) › barra redonda chegando pelo lado da alma › `HN_CHAPACONTRAVENTO` com "Cantoneira de esticamento" L 75x6,3 | Verificação "Cantoneira trocada de L 75x6,3 (dobrada) para L 100x6,3 (dobrada)…" e "Furo da cantoneira afastado da aba soldada: 65 mm…"; contraporca sem tocar a alma; reabrindo a ligação, o campo da cantoneira mostra L 100x6,3 |

- Resultado (18/12/2026, ZWCAD 2025 no PC-01, `HN_TESTE_ROTEIRO`, por medida): 248 com L 100x6,3, contraporca 0 mm³ com o pilar (era 197). A conferir na tela: furo fora do meio da aba na prancha da cantoneira.

| Passo | Como | Resultado esperado |
|---|---|---|
| 255 | `HN_TESTE_REGRESSAO` (ou gerar o galpão de alma cheia, o galpão em treliça e a cobertura) | Cumeeira: viga cortada no plano da chapa, sem atravessá-la. Mão-francesa: chapa abaixo da face do banzo. Suporte de terça (cantoneira) sobre banzo U: chapa e aba fora do banzo. Chapa × perfil: alma cheia 0; nos modelos em treliça só sobram os frechais, o 1º suporte junto à chapa de extremidade e suporte × chapa de contravento |
| 256 | Galpão em treliça padrão › frechal | Suporte do frechal soldado em cima da chapa de topo, sem entrar nela nem no banzo |
| 257 | Galpão de alma cheia padrão › 1ª terça junto ao pilar | Terça a 115 mm da chapa de extremidade; a aba do suporte não toca a chapa |
| 258 | Galpão padrão e cobertura › contravento de cobertura | Pontas das barras 155 mm para dentro do painel; chapa de contravento sem tocar suporte de terça nem terça. `HN_TESTE_REGRESSAO`: chapa × perfil e chapa × chapa perto de 0 em todos os modelos |
