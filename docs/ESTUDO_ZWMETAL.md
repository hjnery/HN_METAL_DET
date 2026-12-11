# Estudo do ZwMetal r408 (instalador enviado em 11/12/2026)

Fonte: `ZwMetal_Setup_r408.exe` (Inno Setup 6.7), desempacotado **sem executar**. Foram lidos só os arquivos abertos que
o instalador grava para o usuário editar: catálogos (`.csv`/`.txt`), idiomas (`en.txt`/`es.txt`, que listam todos os
textos da interface), configuração padrão, modelos de ligação, figuras das janelas e ícones.
**Não foram extraídos nem abertos**: `ZwMetal.dll`, `ZwMetalLogic.zwm` e demais binários (regra do `CLAUDE.md`).
**Nada do ZwMetal entra neste repositório** (ícones, figuras, textos, catálogos): o estudo serve de referência de
organização e de lista de funções; desenho, texto e código são nossos. Os arquivos ficaram só na pasta temporária.

## 1 · Como o ZwMetal organiza a interface
| Elemento | No ZwMetal | No HN METAL DET 1.9 |
|---|---|---|
| Faixa de opções (ribbon) | Abas próprias: **Iniciar · Modelagem 3D · Documentação 2D · Ferramentas** (+ Sólidos/Concreto, BIM, Render), com painéis por família | Não tem: tudo na paleta lateral, em botões de texto |
| Paletas | Uma paleta por família (Projeto, Modelagem, Perfis, Chapas, Furos, Usinagem, Soldagem, Ligações, Parafusos, Macros, Vistas, Marcação, Detalhamento, Listas, Pranchas, Auditoria, Visualizações…), com engrenagem ⚙ de configuração no topo | Uma paleta com abas (Modelar, Ligações, Pranchas) |
| Ícones | ~370 comandos, cada um com ícone 32 px + 16 px; **cor por família** (cinza-azulado = projeto/vistas, azul = modelagem/perfis, laranja = furos/usinagem, roxo = ligações, verde = solda/marcação/listas, cinza = ferramentas) | Sem ícones |
| Navegador | Árvore do projeto (vistas, pranchas, "fora do desenho"), com abas que fecham | Não tem |
| Janelas de ligação | Abas por assunto (DADOS, NERVURAS, CHUMBADORES, CISALHAMENTO, GROUT…); cada aba tem **figura com as medidas numeradas** (1, 2, 3…) e os campos levam o mesmo número; opções com miniatura por variante | Seções na lateral + desenho **ao vivo e cotado com os valores** + verificações NBR 8800 (o ZwMetal não mostra verificação na janela) |
| Modelos com nome | Cada ligação guarda modelos ("W200", "TUBO REDONDO 200") num `.txt` por tipo (`catalogo\ligacoes\PB.txt`…) | Não tem: só os valores padrão |
| Botão direito | Menu próprio: Editar peça, Figura da ligação, Recorte de ponta, Ocultar nesta vista, Selecionar mesma marca | Não tem |
| Configuração | Uma janela (`ZM_CONFIG`) com tudo (cotas, folha, marcas, camadas), **salvar como padrão / exportar**; `config_padrao.txt` | Espalhada (plotagem.cfg, janelas) |
| Idiomas | `idiomas\*.txt` (português ⇒ tradução), editável | Só português (suficiente) |
| Assistente | Janela à direita com roteiro (eixos, níveis, pilares, vigas, consultar, ajuda) | Roteiro de 7 passos na aba Modelar |

## 2 · Mapa de funções do ZwMetal × o que já temos
Legenda: ✔ temos · ◐ parcial · ✘ não temos.

| Grupo | Funções do ZwMetal | HN |
|---|---|---|
| Projeto | Dados da obra (tokens no carimbo), malha de eixos, níveis; mover/girar/copiar/apagar eixo e nível com as peças indo junto | ◐ (eixos e níveis sim; editar eixo arrastando as peças não) |
| Perfis | Viga, pilar, perfil composto, perfil de usuário, eixo mecânico, elemento genérico, biblioteca de peças DWG, perfil por sólido, viga castelada, viga de seção variável (2 e 4 pontos), cadastro de perfis, multipropriedades, espelhar | ◐ (pilar, viga, barra, propriedades em lote; sem composto livre, seção variável, castelada) |
| Chapas | Rápida, por contorno, paramétrica, por vértices, pelos furos, por m² (grade/xadrez/expandida), dobrada, transição, bandeja, planificar (fator K DIN 6935) | ✘ (chapas só dentro das ligações) |
| Furos | Série, manual, mover, editar, copiar furação, tabela de furação (bitola → Ø, borda, passo, chave), padronizar, verificar, lista de furos | ◐ (furos das ligações; verificação de borda/passo no NBR 8800) |
| Usinagem | Recorte, entalhe (R01–R07), corte por plano, trim/extend de perfil, boca de lobo, meia-esquadria, quebrar perfil, rosca, afastar do banzo/diagonais/quadro | ◐ (folgas de nó automáticas na treliça; sem ferramentas avulsas) |
| Soldagem | Soldar/dessoldar, conjunto, estratégia de montagem (oficina/campo), solda de campo, preparação de solda (bisel) | ◐ (grupos e marcas; sem oficina × campo) |
| Ligações | Viga×pilar (mesa/alma), viga×viga (alma/mesa), consolo, tubo com chapa, viga sobre pilar, viga em concreto, emendas (I, U, L, T, tubo), placa de base (simples/dupla), chumbadores, inserto, gusset, presilhas, suporte de terça, enrijecedores, conectores; **caderno de ligações, copiar, propagar, editar várias, agrupar** | ◐ (16 famílias; falta emenda de U/L/T/tubo, consolo, inserto, conectores, **propagar/copiar ligação e caderno**) |
| Parafusos | Automáticos nas pilhas de furos, no grupo, único, porca/arruela avulsa, alterar, inverter, obra/fábrica, ancoragem de expansão | ◐ (parafusos das ligações; parabolt no catálogo) |
| Macros | Pilar/viga treliçados, tesoura (Warren, Pratt, Howe, Fink), arco, desenvolvedor por 2 polilinhas, por unifilar; terças, telhas (incl. calandradas), correntes, beiral, frechal, mão-francesa, **copiar por vãos**; contraventos (X, tirante, compressão); vigas secundárias, painel wall; escadas, guarda-corpos (NR-12); tubos e caldeiraria; domo e treliça espacial | ◐ (assistentes de galpão, cobertura e mezanino; correntes, contravento, mão-francesa, longarina; **sem escada, guarda-corpo, copiar por vãos**) |
| Vistas | Planta, corte, elevação, 3D, detalhe ampliado, detalhe 3D, vista de seção, interromper vista/peça, regenerar, explodir | ◐ (planta, elevação, 3D, desenho específico; sem vistas vivas que regeneram) |
| Marcação | Marcar, prefixos, tabela de marcação, comparar conjuntos, rótulos com/sem seta, automático, cotar furo | ◐ (marcas e grupos; sem comparar conjuntos nem rótulo avulso) |
| Detalhamento | Detalhar marca/posições/ligação, corte de detalhe, símbolo de solda AWS (auto e manual), hachura | ◐ (peças, ligações, chapas, treliça; legenda AWS pendente no P-02) |
| Listas | Lista de materiais, **listas personalizadas por tokens**, prefixos, **plano de corte** (barras 6/12 m e chapas, estoque de retalhos), lista de compras, **NC1 (DSTV) + DXF** | ◐ (lista com Excel; sem plano de corte nem NC1/DXF) |
| Pranchas | Gerenciador (ordem, nº, título, formato, revisões, situação), nova prancha NBR 16752, janela de vista, atualizar carimbos, lista de desenhos, carimbo por bloco DWG com tokens | ◐ (pranchas, carimbo HN, auditoria; P-01 pendente) |
| Auditoria | Colisão entre peças, duplicadas, parafusos sobrepostos, colisão de chave, auditoria do projeto, de chapas (espessuras atípicas) | ◐ (verificar NBR 8800 e estrutura; sem colisão) |
| Visualização | Filtro por marca/perfil/material, estilos por vista, arame/cinza/renderizado, só selecionados, cores suaves | ◐ (D1–D4, visibilidade por função) |
| BIM / Render | Exportar/importar IFC, perfil por sólido, .glb, Sketchfab | ◐ (importa CYPE STP + DXF 3D; sem IFC de saída) |
| Concreto | Bloco, pilar, viga, laje, parede, estaca, grout, booleanas | ◐ (pilar de concreto e bloco nos assistentes) |

## 3 · Catálogos
ZwMetal: 26 famílias de perfil (W/HP Gerdau 111, soldados CS/CVS/VS 347, I europeu 100, WF 47, U laminado 39, U/Ue/Z/cartola
dobrados ~560, L laminada/desigual/dobrada 161, T 74, tubos redondos 853 e retangulares 642, barras), tabela de furação
(18 bitolas com folga, borda, passo e chave), espessuras padrão, materiais, curvas de tubo, correspondência IFC.
HN: Gerdau (W/HP, I, U, L, Ue, U e L dobrados) + comercial (tubos e barras), parafusos, chapas, chumbadores, parabolt, telhas.
**Faltam no nosso** (a preencher com tabela de fabricante/norma, não com o arquivo deles): soldados CS/CVS/VS (NBR 5884),
Z e cartola dobrados (NBR 6355), cantoneira de abas desiguais, T, tabela de chave/borda/passo por bitola.

## 4 · O que vale trazer para a interface (proposta)
1. **Faixa de opções "HN METAL"** no ZWCAD, com painéis por etapa e ícones próprios coloridos por família.
2. **Paleta por etapas** com os mesmos ícones (era a entrega 2) e engrenagem de configuração no topo.
3. **Navegador do projeto**: árvore com eixos/níveis, peças por função, ligações, marcas, desenhos e pranchas; duplo clique dá zoom/seleciona.
4. **Modelos com nome** nas ligações e assistentes (salvar/carregar "Placa W200", "Cobertura 15 m").
5. **Menu do botão direito** nas peças HN (editar ligação, propriedades, selecionar mesma marca, ocultar).
6. **Configuração única** com salvar como padrão / exportar.
Mantemos o que já é melhor no nosso: desenho ao vivo cotado e verificações NBR 8800 dentro da janela.

## 5 · Funções novas candidatas (rodadas seguintes; cada uma é função, não interface)
Prioridade sugerida para fabricação: propagar/copiar ligação · caderno de ligações · plano de corte e lista de compras ·
NC1/DXF · colisão e peças duplicadas · comparar conjuntos · tabela de furação · escada e guarda-corpo · emendas de U/L/T/tubo.
