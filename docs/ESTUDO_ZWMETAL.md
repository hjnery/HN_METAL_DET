# Estudo do ZwMetal × HN METAL DET (comparativo atualizado na versão 2.15.0, 17/12/2026)

Instaladores estudados: r408 (11/12/2026) e r410 (16/12/2026), mais um vídeo e duas fotos enviados em 16/12/2026.

Fonte: `ZwMetal_Setup_r408.exe` (Inno Setup 6.7), desempacotado **sem executar**. Foram lidos só os arquivos abertos que
o instalador grava para o usuário editar: catálogos (`.csv`/`.txt`), idiomas (`en.txt`/`es.txt`, que listam todos os
textos da interface), configuração padrão, modelos de ligação, figuras das janelas e ícones.
**Não foram extraídos nem abertos**: `ZwMetal.dll`, `ZwMetalLogic.zwm` e demais binários (regra do `CLAUDE.md`).
**Nada do ZwMetal entra neste repositório** (ícones, figuras, textos, catálogos): o estudo serve de referência de
organização e de lista de funções; desenho, texto e código são nossos. Os arquivos ficaram só na pasta temporária.

> **Atualização 2.10.1 (16/12/2026):** cobertura treliçada em arco nos dois assistentes (banzo em segmentos retos, sem calandra), correntes desencontradas, e auditoria ajustada à treliça gerada (nó soldado, banzo entre travamentos, presilhas pela regra do gerador). Itens 2.9.1 a 2.10.1 detalhados no `LEIA-ME.txt`.

## 0 · Placar (onde estamos)
Legenda: ✔ igual ou melhor · ◐ parcial · ✘ não temos. "Verificado" quer dizer testes automáticos e compilação contra a
API do ZWCAD 2025, **fora do CAD**. A partir de 16/12/2026 parte do programa foi testada dentro do ZWCAD 2025 do
escritório (ver a seção 7); o que ainda não foi visto lá está dito em cada item.

| Grupo | Na 1.9 (início do estudo) | Agora (2.9) | O que entrou | O que falta |
|---|---|---|---|---|
| Interface | ✘ | ✔ | faixa de opções, paleta por etapas, navegador, botão direito, modelos com nome (2.0); as 12 janelas antigas no arranjo novo e grupos da faixa iguais aos do ZwMetal (2.8) | configuração única |
| Projeto (eixos, níveis) | ◐ | ✔ quase | mover eixo levando as peças (2.9) | copiar/girar eixo; configuração única |
| Perfis | ◐ | ✔ quase | favoritos e recentes; inverter, unir, quebrar, copiar por vãos (2.6); formas T, Z, Z enrijecido e cartola; dobrado sob medida; composto costas com costas e caixão; viga soldada de alma variável e celular; espelhar (2.7) | perfil por pontos, castelada de abertura hexagonal, composto de perfis diferentes |
| Chapas | ✘ | ◐ | chapa avulsa retangular com furos, editável (2.6); DXF de chapa (2.4); chapa por contorno de polilinha; planificação dos perfis dobrados (2.7); lista de chapas (2.9) | chapa com várias dobras livres, bandeja, transição, furos na chapa por contorno |
| Furos | ◐ | ✔ quase | tabela de furação em Excel (2.6); furo avulso e série na alma e nas mesas, copiar e apagar furação; o furo sai no sólido, muda a marca e vai para o NC1 (2.7); lista de furos por marca (2.8); **furo oblongo (2.14, falta ver no ZWCAD)** | furo avulso em chapa já lançada, cota automática da furação nas pranchas |
| Usinagem | ◐ | ◐ | quebrar, unir e inverter peça (2.6); furos avulsos (2.7); **recorte de ponta e entalhe (2.14, conferidos no ZWCAD em 17/12/2026)**; **corte por plano, meia-esquadria e boca de lobo (2.15, falta ver no ZWCAD)** | rosca; afastar do banzo/diagonais; cota de ângulo do corte na prancha |
| Soldagem | ◐ | ◐ | solda de fábrica × obra por ligação e relatório de soldas (2.8); ver o que é de obra (2.9) | soldar/dessoldar peça a peça, preparação de solda, comprimento de solda |
| Ligações | ◐ (16 famílias) | ◐ (30 famílias) | emenda I/U/L/tubo, consolo, tubo com chapa, inserto (2.2); talas de mesa, chapa do X (2.3); placa de base dupla, conectores, caderno (2.5); propagar e copiar (2.1, 2.4); editar todas as iguais de uma vez (já existia); emenda de T (2.7); refazer ligações (2.9) | **feito na 2.11 (falta ver no ZWCAD):** consolo em toco de perfil, viga apoiada em concreto, flange avulso, tubo de ponta amassada, travejamento soldado. Dupla cantoneira já existia (solução da chapa de extremidade). Falta: travejamento parafusado, flange vazado fora de tubo redondo |
| Parafusos | ◐ | ◐ | parafusos sobrepostos na colisão (2.4); fábrica × obra por ligação e lista de parafusos separada (2.8); trocar parafuso em várias ligações (2.9) | parafuso avulso, inverter, obra × fábrica |
| Macros | ◐ | ◐ | terças por espaços (2.3); contravento em X de cantoneira (2.3); copiar por vãos (2.6); vigas secundárias (2.9); cobertura treliçada em arco, de banzo reto ou de banzos paralelos (2.10); **escada reta, em L e em U, guarda-corpo NR-12 e acessos do mezanino (2.12)**; **contravento em tirante e em escora de compressão, beiral e telhas calandradas (2.13)**; frechal com suporte na treliça (2.15.3); **terças em leque, ponta chanfrada e suporte dobrado para terças em ângulo (2.18)** | tubos, caldeiraria; escada com longarina de chapa ou degrau de grade |
| Vistas | ◐ | ◐ | vista alinhada com a peça (2.9) | vistas que se regeneram, detalhe ampliado, interromper vista |
| Marcação | ◐ | ◐ | comparar conjuntos (2.6); tabela de marcação (2.9) | rótulo avulso, tabela de marcação editável |
| Detalhamento | ◐ | ◐ | detalhe das ligações novas nas pranchas | símbolo de solda AWS, corte de detalhe |
| Listas | ◐ | ✔ quase | plano de corte, lista de compras, NC1 + DXF (2.4); caderno de ligações (2.5); NC1 com os furos avulsos; planificação (2.7); lista personalizada por colunas (2.9) | NC1 com os furos das ligações (recortes e oblongo entram na 2.14), estoque de retalhos, listas por tokens |
| Pranchas | ◐ | ◐ | — | gerenciador com revisões, carimbo por bloco com tokens |
| Auditoria | ◐ | ✔ quase | colisão entre peças, parafusos sobrepostos (2.4); auditoria de chapas (2.6); relatório da auditoria em Excel (2.9) | colisão de chave, colisão com chapas |
| Visualização | ◐ | ◐ | isolar/mostrar pelo botão direito (2.0); filtro por perfil, material, marca e função (2.9) | estilos por vista, cores suaves |
| BIM | ◐ | ◐ | exportar IFC 2x3 das barras (2.9) | chapas e parafusos no IFC, importar IFC, .glb |
| Concreto | ◐ | ◐ | — | viga, laje, estaca, grout avulsos |
| Catálogos | ◐ | ◐ | Gerdau conferido, soldados CS/CVS/VS, europeus (2.1); T laminado Gerdau, 10 bitolas (2.7); Z, Z enrijecido, cartola e cantoneira desigual por medida digitada (2.7) | tabelas de fabricante para Z, cartola e cantoneira de abas desiguais (não achei na Gerdau) |

**Onde o nosso já é melhor:** desenho ao vivo cotado dentro da janela da ligação, verificações da NBR 8800 linha a linha
com o item da norma, avisos do modelo sempre à vista, importação do CYPE (STP + DXF 3D), assistentes de galpão,
cobertura e mezanino.

### Comandos novos desde o estudo
| Versão | Comandos |
|---|---|
| 2.0 | `HN_FAIXA`, `HN_NAVEGADOR`, botão direito, modelos com nome |
| 2.1 | `HN_PROPAGARLIGACAO`, `HN_COPIARLIGACAO`, favoritos de perfil, bibliotecas Soldados e Europeus |
| 2.2 | `HN_EMENDA`, `HN_CONSOLO`, `HN_TUBOCHAPA`, `HN_INSERTO` |
| 2.3 | `HN_TERCAS`, `HN_LIGTALASMESA`, `HN_CONTRAVENTOX` |
| 2.4 | `HN_PLANOCORTE`, `HN_LISTACOMPRAS`, `HN_NC1`, `HN_COLISAO` |
| 2.5 | `HN_PLACABASEDUPLA`, `HN_CONECTORES`, `HN_CADERNOLIGACOES` |
| 2.6 | `HN_INVERTER`, `HN_UNIR`, `HN_QUEBRAR`, `HN_COPIARVAOS`, `HN_CHAPA`, `HN_COMPARAR`, `HN_TABELAFUROS`, `HN_AUDITARCHAPAS` |
| 2.7 | `HN_PERFILDOBRADO`, `HN_COMPOSTO`, `HN_VIGAVARIAVEL`, `HN_ESPELHAR`, `HN_CHAPACONTORNO`, `HN_PLANIFICAR`, `HN_FURO`, `HN_COPIARFUROS`, `HN_APAGARFUROS`; formas T, Z, ZE, cartola; emenda de T |
| 2.8 | `HN_PARAFUSOSMONTAGEM`, `HN_SOLDAMONTAGEM`, `HN_LISTAPARAFUSOS`, `HN_LISTASOLDAS`, `HN_LISTAFUROS`; 12 janelas antigas no arranjo novo; grupos Chapas, Furos, Parafusos e Soldagem na faixa e na paleta |
| 2.9 | `HN_MOVEREIXO`, `HN_LISTACHAPAS`, `HN_VEROBRA`, `HN_REFAZERLIGACOES`, `HN_TROCARPARAFUSO`, `HN_SECUNDARIAS`, `HN_VISTAPECA`, `HN_TABELAMARCAS`, `HN_LISTAPERSONALIZADA`, `HN_FILTRAR`, `HN_EXPORTARIFC`, `HN_RELATORIOAUDITORIA` |

## 1 · Como o ZwMetal organiza a interface × como está a nossa (2.9)
| Elemento | No ZwMetal | No HN METAL DET 2.9 |
|---|---|---|
| Faixa de opções (ribbon) | Abas próprias: Iniciar · Modelagem 3D · Documentação 2D · Ferramentas, com painéis por família | ✔ faixa "HN METAL" montada a partir da mesma lista de comandos da paleta (2.0); se o ZWCAD não tiver a biblioteca da faixa, a paleta cobre tudo |
| Paletas | Uma paleta por família, com engrenagem de configuração no topo | ✔ uma paleta em 5 etapas (Projeto, Modelo, Ligações, Conferir, Pranchas) com o próximo passo marcado e avisos à vista |
| Ícones | ~370 comandos com ícone e cor por família | ✔ ícones próprios, cor por família, iguais na faixa, na paleta e no navegador (113 comandos) |
| Navegador | Árvore do projeto com abas | ✔ `HN_NAVEGADOR`: peças por função, ligações, marcas, com busca e seleção |
| Janelas de ligação | Abas por assunto, figura com medidas numeradas, miniatura por variante | ✔ seções na lateral, desenho ao vivo cotado e verificações NBR 8800 na própria janela (o ZwMetal não mostra verificação) |
| Modelos com nome | Um arquivo de modelos por tipo de ligação | ✔ Modelo › Salvar como, em todas as janelas de ligação e assistentes |
| Botão direito | Editar peça, figura da ligação, recorte, ocultar, mesma marca | ◐ editar, propriedades, mesma marca, isolar; recorte de ponta pela paleta (`HN_RECORTE`, 2.14), não pelo botão direito |
| Configuração | Uma janela com tudo e "salvar como padrão / exportar" | ✘ ainda espalhada (plotagem, janelas) |
| Idiomas | Arquivos de tradução editáveis | Só português (suficiente) |
| Assistente | Roteiro à direita | ✔ roteiro dentro de cada etapa da paleta |

A interface foi verificada só por fotos fora do CAD; faixa, botão direito e paleta encaixada dependem do teste no ZWCAD.

## 2 · Mapa de funções do ZwMetal × o que temos na 2.9
Legenda: ✔ temos · ◐ parcial · ✘ não temos.

| Grupo | Funções do ZwMetal | HN METAL DET 2.9 |
|---|---|---|
| Projeto | Dados da obra (tokens no carimbo), malha de eixos, níveis; mover/girar/copiar/apagar eixo e nível com as peças indo junto | ◐ eixos e níveis; editar eixo levando as peças ainda não na 2.8 |
| Perfis | Viga, pilar, perfil composto, perfil de usuário, eixo mecânico, elemento genérico, biblioteca de peças DWG, perfil por sólido, viga castelada, viga de seção variável (2 e 4 pontos), cadastro de perfis, multipropriedades, espelhar | ✔ quase: pilar, viga, barra, propriedades em lote, favoritos; T, Z, Z enrijecido, cartola; dobrado sob medida; composto 2CC/2CX; viga soldada de alma variável e celular; espelhar, inverter, unir, quebrar. Falta perfil por pontos, castelada hexagonal, biblioteca de peças DWG |
| Chapas | Rápida, por contorno, paramétrica, por vértices, pelos furos, por m² (grade/xadrez/expandida), dobrada, transição, bandeja, planificar (fator K DIN 6935) | ◐ avulsa retangular com furos, por contorno de polilinha, planificação dos dobrados (linha média, sem fator K). Falta paramétrica, por m², várias dobras, transição, bandeja; **2.9:** lista de chapas |
| Furos | Série, manual, mover, editar, copiar furação, tabela de furação (bitola → Ø, borda, passo, chave), padronizar, verificar, lista de furos | ✔ quase: série e furo avulso em peça, copiar e apagar furação, tabela de furação; furo no sólido, na marca e no NC1. Falta mover/editar um furo, padronizar; **2.8:** `HN_LISTAFUROS`; **2.14:** furo oblongo |
| Usinagem | Recorte, entalhe (R01–R07), corte por plano, trim/extend de perfil, boca de lobo, meia-esquadria, quebrar perfil, rosca, afastar do banzo/diagonais/quadro | ◐ quebrar, unir, inverter; folgas de nó automáticas na treliça. **2.14:** `HN_RECORTE` e `HN_ENTALHE` (um formato retangular com raio, contra R01–R07 do ZwMetal). **2.15:** `HN_CORTEPLANO`, `HN_MEIAESQUADRIA`, `HN_BOCADELOBO` (linha de comando, sem janela). Falta rosca |
| Soldagem | Soldar/dessoldar, conjunto, estratégia de montagem (oficina/campo), solda de campo, preparação de solda (bisel) | ◐ grupos e marcas; sem oficina × campo nem preparação de solda; **2.8:** `HN_SOLDAMONTAGEM` (fábrica × obra por ligação) e `HN_LISTASOLDAS`; **2.9:** ver o que é de obra |
| Ligações | Viga×pilar (mesa/alma), viga×viga (alma/mesa), consolo, tubo com chapa, viga sobre pilar, viga em concreto, emendas (I, U, L, T, tubo), placa de base (simples/dupla), chumbadores, inserto, gusset, presilhas, suporte de terça, enrijecedores, conectores; **caderno de ligações, copiar, propagar, editar várias, agrupar** | ◐ 26 famílias: viga×pilar, viga×viga, talas de mesa, consolo (chapa), tubo com chapa, emendas I/U/L/T/tubo, placa de base simples e dupla, inserto, gusset, presilhas, suporte de terça, enrijecedores, conectores; caderno, copiar, propagar, editar todas as iguais. Falta consolo em toco, viga em concreto, dupla cantoneira, flange avulso, tubo amassado, travejamento, agrupar; **2.9:** refazer ligações |
| Parafusos | Automáticos nas pilhas de furos, no grupo, único, porca/arruela avulsa, alterar, inverter, obra/fábrica, ancoragem de expansão | ◐ parafusos das ligações, sobrepostos na colisão; sem parafuso avulso, inverter, obra × fábrica; **2.8:** `HN_PARAFUSOSMONTAGEM` (fábrica × obra) e `HN_LISTAPARAFUSOS`; **2.9:** trocar parafuso em várias ligações |
| Macros | Pilar/viga treliçados, tesoura (Warren, Pratt, Howe, Fink), arco, desenvolvedor por 2 polilinhas, por unifilar; terças, telhas (incl. calandradas), correntes, beiral, frechal, mão-francesa, **copiar por vãos**; contraventos (X, tirante, compressão); vigas secundárias, painel wall; escadas, guarda-corpos (NR-12); tubos e caldeiraria; domo e treliça espacial | ◐ assistentes de galpão, cobertura e mezanino; terças por espaços, correntes, mão-francesa, contravento X (barra e cantoneira), copiar por vãos. Falta telhas calandradas, beiral, frechal, tirante/compressão, vigas secundárias, escadas, guarda-corpos, tubos e caldeiraria; **2.9:** vigas secundárias |
| Vistas | Planta, corte, elevação, 3D, detalhe ampliado, detalhe 3D, vista de seção, interromper vista/peça, regenerar, explodir | ◐ planta, elevação, 3D, desenho específico; sem vistas que regeneram, detalhe ampliado, interromper vista; **2.9:** vista alinhada com a peça |
| Marcação | Marcar, prefixos, tabela de marcação, comparar conjuntos, rótulos com/sem seta, automático, cotar furo | ◐ marcas, grupos, comparar conjuntos; sem rótulo avulso nem tabela de marcação editável; **2.9:** tabela de marcação |
| Detalhamento | Detalhar marca/posições/ligação, corte de detalhe, símbolo de solda AWS (auto e manual), hachura | ◐ peças, ligações (incluindo as novas), chapas, treliça; falta símbolo de solda AWS e corte de detalhe |
| Listas | Lista de materiais, **listas personalizadas por tokens**, prefixos, **plano de corte** (barras 6/12 m e chapas, estoque de retalhos), lista de compras, **NC1 (DSTV) + DXF** | ✔ quase: lista com Excel, plano de corte, lista de compras, NC1 (cabeçalho + furos avulsos) e DXF de chapas, caderno de ligações, planificação. Falta listas por tokens, estoque de retalhos, NC1 com furos das ligações; **2.9:** lista personalizada por colunas |
| Pranchas | Gerenciador (ordem, nº, título, formato, revisões, situação), nova prancha NBR 16752, janela de vista, atualizar carimbos, lista de desenhos, carimbo por bloco DWG com tokens | ◐ pranchas, carimbo HN, auditoria; sem gerenciador com revisões nem carimbo por bloco com tokens |
| Auditoria | Colisão entre peças, duplicadas, parafusos sobrepostos, colisão de chave, auditoria do projeto, de chapas (espessuras atípicas) | ✔ quase: verificar NBR 8800 e estrutura, colisão entre peças, parafusos sobrepostos, auditoria de chapas. Falta colisão de chave e colisão com chapas; **2.9:** relatório da auditoria em Excel |
| Visualização | Filtro por marca/perfil/material, estilos por vista, arame/cinza/renderizado, só selecionados, cores suaves | ◐ D1–D4, visibilidade por função, isolar pelo botão direito; filtro por marca/perfil a partir da 2.9; **2.9:** filtro por perfil, material, marca e função |
| BIM / Render | Exportar/importar IFC, perfil por sólido, .glb, Sketchfab | ◐ importa CYPE STP + DXF 3D; IFC de saída só a partir da 2.9; **2.9:** exportar IFC 2x3 das barras |
| Concreto | Bloco, pilar, viga, laje, parede, estaca, grout, booleanas | ◐ pilar de concreto e bloco nos assistentes; sem peças avulsas |

## 3 · Catálogos
ZwMetal: 26 famílias de perfil (W/HP Gerdau 111, soldados CS/CVS/VS 347, I europeu 100, WF 47, U laminado 39, U/Ue/Z/cartola
dobrados ~560, L laminada/desigual/dobrada 161, T 74, tubos redondos 853 e retangulares 642, barras), tabela de furação
(18 bitolas com folga, borda, passo e chave), espessuras padrão, materiais, curvas de tubo, correspondência IFC.

HN METAL DET 2.7, quatro bibliotecas:
- **Gerdau:** W/HP, I, U, cantoneira laminada, T laminado (10 bitolas, 2.7), Ue, U e L dobrados.
- **Soldados:** CS, CVS, VS e eletrossoldados, até o limite da tabela da Gerdau (CS 350, CVS 400, VS 650).
- **Europeus:** IPE, HE, IPN.
- **Comercial:** tubos quadrados, retangulares e circulares, barras redonda e chata.
- **Por medida digitada (2.7):** L, U, Ue, Z, Z enrijecido e cartola de chapa dobrada (`HN_PERFILDOBRADO`), com peso calculado.
- Fixação: parafusos, chumbadores, parabolt, espessuras de chapa, telhas; tabela de furação em Excel (`HN_TABELAFUROS`).

**Faltam:** tabela de fabricante ou norma para Z, cartola e cantoneira de abas desiguais (hoje só por medida digitada),
WF americano, T acima de 2", alturas soldadas maiores, chave por bitola. Nenhum arquivo do ZwMetal é usado como fonte.

## 4 · Proposta de interface do estudo: situação
| Item proposto | Situação |
|---|---|
| Faixa de opções "HN METAL" com ícones por família | ✔ feito na 2.0 |
| Paleta por etapas com os mesmos ícones | ✔ feito na 2.0 |
| Navegador do projeto | ✔ feito na 2.0 |
| Modelos com nome nas ligações e assistentes | ✔ feito na 2.0 |
| Menu do botão direito nas peças | ✔ feito na 2.0 (sem recorte de ponta) |
| Configuração única com salvar como padrão / exportar | ✘ falta |
| 12 janelas antigas (dados da obra, bibliotecas, lista de material…) no padrão novo | ✔ feito na 2.8: rodapé único, dica, botão principal à direita, redimensionáveis (5 delas sem foto fora do CAD) |

## 5 · O que falta, por rodada
1. ~~Ligações: consolo em toco de perfil, viga apoiada em concreto, flange avulso, tubo amassado, travejamento~~ — feitas na 2.11.0 (falta ver no ZWCAD). Dupla cantoneira já existia.
2. Macros: ~~escada, guarda-corpo~~ — feitos na 2.12.0 (falta ver no ZWCAD); ~~telhas calandradas, beiral e contravento em tirante e de compressão~~ — feitos na 2.13.0 (falta ver no ZWCAD); ~~telhas planas sobre terças (`HN_TELHAS`)~~ — feitas na 2.20.0 (falta ver no ZWCAD); tubos e caldeiraria.
3. Usinagem avulsa: ~~recorte, entalhe, furo oblongo~~ — feitos na 2.14.0 e conferidos no ZWCAD; ~~corte por plano, boca de lobo, meia-esquadria~~ — feitos na 2.15.0 (falta ver no ZWCAD).
4. Chapas: várias dobras livres, bandeja, transição; furos na chapa por contorno.
5. Marcação e listas: rótulo avulso, listas por tokens, estoque de retalhos; NC1 com os furos das ligações.
6. Perfis: perfil por pontos, castelada hexagonal; tabelas de fabricante para Z, cartola e cantoneira desigual.
7. Soldar/dessoldar peça a peça e comprimento de solda, parafuso avulso, vistas que se regeneram, exportar IFC, concreto avulso, editar eixo levando as peças.

## 6 · r410, vídeo e fotos (16/12/2026)
- r410 × r408, arquivos abertos: 3 carimbos de cliente, 3 perfis de usuário por pontos, um arquivo de estilos regravado.
  O resto das mudanças está no código protegido, que não é aberto.
- Vídeo (macro de terças do ZwMetal): virou o `HN_TERCAS`. Não entrou: deslocar uma terça só dentro da janela,
  "ponto no nó", folga do apoio e reabrir a janela clicando numa terça (hoje: `HN_INVERTER`, `HN_UNIR`, mover do CAD,
  ou apagar e lançar de novo).
- Fotos: viga × pilar com talas de mesa (`HN_LIGTALASMESA`) e contravento em X de cantoneira (`HN_CONTRAVENTOX`).

## 7 · Comparação na 2.10.4 (16/12/2026)

### Placar resumido
Dos 20 grupos do ZwMetal: **1 igual ou melhor** (Interface), **5 quase iguais** (Projeto, Perfis, Furos, Listas,
Auditoria) e **14 parciais** (Chapas, Usinagem, Soldagem, Ligações, Parafusos, Macros, Vistas, Marcação, Detalhamento,
Pranchas, Visualização, BIM, Concreto, Catálogos). Nenhum grupo está sem nada. São 154 comandos nossos (2.20.3) contra cerca de
370 do ZwMetal.

### O que mudou da 2.9 para a 2.10.4
| Assunto | ZwMetal | HN METAL DET 2.10.4 |
|---|---|---|
| Treliça em arco | macro de arco | ✔ nos dois assistentes (galpão e cobertura), banzo em segmentos retos, banzo inferior reto ou paralelo. Testado no ZWCAD: sem colisão |
| Emenda de banzo dobrado | emenda de U | ✔ `HN_EMENDA` em U/Ue dobrado faz tala soldada por dentro da alma e avisa se ficar perto de um nó. Testado no ZWCAD |
| Auditoria de treliça | auditoria do projeto | ✔ nó soldado não é "nó desencontrado"; banzo medido entre travamentos, no plano e fora dele; presilhas pela regra do gerador; aviso de mão-francesa esbelta já no assistente. Testado no ZWCAD. O ZwMetal não faz verificação de norma |
| Correntes | macro de correntes | ✔ desencontradas, cada uma no seu furo, também na correção automática |
| Pranchas | gerenciador com revisões e carimbo por bloco | ◐ texto com a largura real da fonte, vistas dentro da área útil, chamadas e nomes sem sobrepor, conferência que enxerga as cotas (2.10.4, **falta ver no ZWCAD**). Continua sem gerenciador de revisões nem carimbo por bloco com tokens |
| Importar cálculo | IFC | ◐ CYPE (HTML, STP, DXF 3D) mantendo o aço do cálculo e sem eixo em nó de treliça (2.10.4, falta ver no ZWCAD). Sem importar IFC |
| Paleta | uma por família | ✔ uma só por etapas; na 2.10.4 os textos cabem na largura mínima (falta ver no ZWCAD) |

### O que já foi visto dentro do ZWCAD 2025
Roteiro completo do dono em 16/12/2026 e as conferências da sessão do PC: assistentes de galpão (duas águas e arco),
cobertura, auditoria, colisão, emenda soldada, vista da peça, listas e relatórios, exportação IFC (arquivo gerado).
Ainda não vistos lá: passos 38, 50, 52, 57 a 59, 69, 78, 83, parte do 130 e os 146 a 156 (2.10.4); pranchas do arco;
IFC aberto em outro programa.

### Onde o ZwMetal ainda está na frente (por peso no dia a dia)
1. **Usinagem avulsa:** recorte de ponta, entalhe e furo oblongo (2.14.0) foram conferidos no ZWCAD em 17/12/2026; corte por plano, meia-esquadria e boca de lobo entraram na 2.15.0, ainda sem teste no ZWCAD. Falta rosca.
2. **Ligações:** as cinco que faltavam entraram na 2.11.0 (consolo em toco, viga em concreto, flange, tubo amassado,
   travejamento), **ainda não vistas no ZWCAD**. Resta: travejamento parafusado. O frechal ganhou suporte na treliça (2.15.3).
3. **Macros:** escada (reta, L, U) e guarda-corpo entraram na 2.12.0, ainda sem teste no ZWCAD; telhas calandradas, beiral e contravento em tirante/compressão entraram na 2.13.0, também sem teste no ZWCAD; telhas planas sobre terças (`HN_TELHAS`) entraram na 2.20.0, sem teste no ZWCAD; faltam tubos e caldeiraria.
4. **Pranchas:** gerenciador com revisões, carimbo por bloco com tokens, vistas que se regeneram, símbolo de solda AWS.
5. **Chapas:** várias dobras, bandeja, transição, chapa por m².
6. **Parafuso e solda avulsos**, colisão de chave, chapas e parafusos no IFC, importar IFC, concreto avulso.
7. **Catálogos:** tabelas de fabricante para Z, cartola e cantoneira desigual; WF americano.
8. **Configuração única** com salvar como padrão e exportar.

### Lista de sugestões do dono (17/12/2026): situação na 2.20.3
| Grupo | Item | Situação |
|---|---|---|
| Terças | Inverter só a selecionada | já existia (`HN_INVERTER`) |
| Terças | Radiais e em caminho, "contar do outro lado", fileiras parciais | **feito na 2.18.0** (`HN_TERCAS`), **visto no ZWCAD em 18/12/2026** |
| Terças | Ponta chanfrada na emenda | **feito na 2.18.0**, **visto no ZWCAD em 18/12/2026** |
| Suporte de terça | Deslocamento ao longo da terça, recuo com 0 | feito na 2.17.0, **visto no ZWCAD em 18/12/2026** |
| Suporte de terça | Terças em ângulo: chapa dobrada ou duas chapas | **feito na 2.18.0**, **visto no ZWCAD em 18/12/2026** |
| Telhas | Vãos radiais em chanfro, correções de divisa, parar nas pontas das terças | **feito na 2.20.0** (comando novo `HN_TELHAS`), **visto no ZWCAD em 18/12/2026**; a divisa só sai entre vãos selecionados juntos |
| Treliças | Prolongamento negativo de ponta | feito na 2.16.0 (`HN_AJUSTARPONTA`), **visto no ZWCAD em 18/12/2026** |
| Treliças | Peças de treliça abrem como viga | já existia (janela Propriedades única) |
| Ligações | Gusset "Nas peças"; inverter cantoneira de esticamento | **feito na 2.19.0** (`HN_GUSSET`, `HN_CHAPACONTRAVENTO`), **visto no ZWCAD em 18/12/2026** |
| Pilares | Níveis guardados ("N1 −100") | feito na 2.16.0, **visto no ZWCAD em 18/12/2026** |

### Onde o nosso está na frente
Verificações da NBR 8800 com o item da norma na janela da ligação e na auditoria; desenho ao vivo cotado ao editar a
ligação; assistentes completos de galpão, cobertura e mezanino; importação do CYPE; avisos do modelo sempre à vista;
testes automáticos (433 na 2.20.3) que travam o comportamento a cada versão.
