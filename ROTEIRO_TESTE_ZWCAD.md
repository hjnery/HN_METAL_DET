# HN METAL DET 1.5 — roteiro de teste no ZWCAD 2025

Compilar com `build.bat`, abrir um desenho novo em milímetros e carregar com `NETLOAD` (saida\bin\HN_METAL.dll).
A paleta deve mostrar **v1.5.0**. Use Ctrl+Z para desfazer cada geração.

## Preparação: a treliça de referência (TRELICA_130)
`HN_COBERTURA` e preencher:

| Aba | Campo | Valor |
|---|---|---|
| Geometria | O que gerar | Só as treliças |
| Geometria | Sistema / Vão | Biapoiada / 17500 |
| Geometria | Número de treliças | 1 |
| Geometria | Forma | Banzos paralelos (plana) |
| Treliça | Altura h0 (entre eixos) | 1250 |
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
| 1 | — | Ler a linha de comando depois de gerar | "Treliça(s) gerada(s)": 1 banzo inferior, 1 superior, 2 fechamentos, 52 montantes, 54 diagonais, 4 emendas de banzo. Avisos: emendas com barras de 6000 + 5931 + 5344 mm e excentricidade de até ~89 mm. Nenhuma exceção. |
| 2 | L-01 | Vista frontal (VF), zoom num nó do banzo superior | O montante vai até a alma do banzo. A diagonal para antes dele: fresta visível de 12 mm entre as duas cantoneiras. Nada atravessado. |
| 3 | L-01 | Zoom na ponta da treliça | A primeira diagonal não entra no fechamento em U. |
| 4 | L-03 | Zoom no banzo inferior a ~6,0 m da ponta direita, e no superior a 6,0 m da esquerda | Uma chapa de 125 x 250 por dentro do U, encostada na alma, entre dois nós. As do banzo de cima e de baixo não ficam uma sobre a outra. |
| 5 | D-03 | "Gerar desenhos" → Peças, e olhar o quadro de peças da treliça | Coluna MARCA com BS1, BI1, FE1, MT1 (52 un.) e DG1, DG2… As mesmas marcas aparecem na lista de material do passo 10. Obs.: a marca é calculada ao ler o modelo e ainda NÃO é gravada nas propriedades da peça (HN_PROPRIEDADES mostra o campo vazio). |
| 6 | D-05, L-02, D-06 | Aba Desenhos → "Treliça: vista frontal + apoio…", clicar numa diagonal | Saem 6 desenhos no Model: vista frontal 1:25; nó típico do banzo superior e do inferior 1:5; detalhe do apoio A (frontal e lateral) e do apoio B 1:10. |
| 7 | D-05 | Conferir a vista frontal | Cadeia com 27 cotas de painel (615 nas pontas, 640 no meio), total embaixo, 1250 à esquerda e 1300 à direita. Quatro textos "EMENDA". Três notas em cima: solda dos nós, contraflecha 35 mm, emendas. As cotas são entidades de cota (clicar numa: é DIMENSION). |
| 8 | L-02 | Conferir os dois desenhos de nó típico | Diagonal afastada do montante, cota de ~64 mm entre os eixos, dois símbolos de solda com "3", três linhas de texto (e = 64 mm; montante 2 x 42 + 51; diagonal 2 x 45 + 51). |
| 9 | D-01, D-02 | "Gerar desenhos" → Peças | UMA peça "TRELIÇA TR1" (sem "2 UNID." e sem TR2): pano superior, vista lateral (corte de 260 x 1432, não a treliça em pé) e vista frontal com tudo. |
| 10 | D-04 | `HN_PRANCHAS` e abrir a prancha da lista de material | Tabela "LISTA DE MATERIAL — PERFIS, POR MARCA": MARCA, QTD, PERFIL, MATERIAL, COMPR., kg/UN, kg TOTAL, PINT. (m²). Subtotal de perfis com a área de pintura e TOTAL GERAL DE AÇO. |
| 11 | D-06 | Apagar, gerar de novo com Contraflecha = 0 e repetir o passo 6 | A nota de contraflecha não aparece. |
| 12 | I-01 | `HN_IMPORTAR_CIS` e escolher TRELICA_130.stp | Janela de mapeamento com 1 seção (U150X50X3.0 → U 150x50x3) e 5 barras. Antes: "nenhuma barra". |
| 13 | S-03 | Rodar o passo 6 duas vezes seguidas | Os desenhos da segunda vez ficam à direita dos primeiros, em faixas por tipo, sem sobrepor. Se sair empilhado ou fora de lugar, mande o print: esta parte nunca rodou no ZWCAD. |

## O que me mandar
Print de qualquer passo que não bata com o esperado, com o texto da linha de comando (F2).
