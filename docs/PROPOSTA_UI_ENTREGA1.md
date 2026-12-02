# Redesenho da interface · entrega 1 — proposta (02/12/2026)

Tema único + janelas dos assistentes. **Nada foi mudado em `src/`**: o "depois" são protótipos em
`tools/uishot/proposta/` que usam os mesmos campos, padrões, verificações e desenhos reais do plugin.
Imagens em `docs/imagens/ui_proposta/` (geradas no Mono/Xvfb; o acabamento exato dos controles é o do Windows).

Gerar de novo:
```bash
dotnet build tools/uishot && cd tools/uishot
xvfb-run -a -s "-screen 0 1600x1000x24" mono bin/uishot.exe out/antes antes
xvfb-run -a -s "-screen 0 1600x1000x24" mono bin/uishot.exe out/depois depois
HN_TEMA=escuro ... depois      # tema escuro
HN_ESCALA=1.5 xvfb-run -a -s "-screen 0 2400x1600x24" mono bin/uishot.exe out/e150 depois   # Windows a 150 %
```

## O que muda
| ID | Mudança | Onde |
|---|---|---|
| U-01 | Tema único no HN Sistema **v3.3**: `--hn-pago-soft` #E8EFF8 / #12233A como suave do sinal; faixa com grade de prancha 40 px e marca de 120 px no canto (no lugar da linha inteira); cabeçalho de tabela claro em mono (v3.3), não mais escuro | `Theme.cs` |
| U-02 | Assistentes e ligações (`SchemaForm`): **navegação lateral numerada** no lugar do `TabControl` multilinha (fim das linhas que trocam de lugar); PgUp/PgDn troca de seção | `SchemaForm.cs` |
| U-03 | Campos em grade **rótulo · valor · unidade** (`TableLayoutPanel`); número em IBM Plex Mono à direita; campo HN (fundo preenchido, linha embaixo, barra azul no foco, vermelho + quadrado quando inválido); lista com opção longa desce para a largura toda | `SchemaForm`, `GridForm` |
| U-04 | Verificações em tabela: forma + cor, linha tingida quando atenção/não atende, **coluna da norma** à direita; altura pelo conteúdo (máx. 42 %), o desenho fica com o resto | `SchemaForm` |
| U-05 | Rodapé único: dica (ⓘ, 2 linhas, texto inteiro no tooltip) · **selo de estado** (●/▲/■) · Cancelar · ação principal à direita | todas |
| U-06 | Desenho em papel com moldura HN (canto recortado + traço azul) e rótulo "◆ DESENHO" | `SchemaForm`, `GridForm` |
| U-07 | Janelas **redimensionáveis**, `AutoScaleMode.Dpi`, tamanho mínimo; tudo que é desenhado à mão multiplicado pelo fator de DPI | todas |
| U-08 | Malha de eixos em grade, com seções Vãos / Nomes dos eixos / Avançado; resumo dos eixos no selo do rodapé | `GridForm` |
| U-09 | Galeria de soluções: cartões com moldura HN, número mono, seleção com fundo suave; rodapé com a escolhida | `VariantForm` |

Não muda: nenhum cálculo, critério, campo, texto de campo, valor padrão ou desenho de pré-visualização.

## Achados
- `variantes_placa_base.png` vazio **não é defeito do VariantForm nem do Mono**: a placa de base não tem variantes em
  `ConnSketch.Variants` e o plugin (`AskConn`) só abre a galeria quando há mais de uma. Era o `uishot` que chamava errado
  (agora fotografa a chapa de extremidade, 7 soluções).
- Escala 150 % (simulada) no atual: "Criar eixos" fica sem texto, rótulos e exemplos cortados, barra de rolagem horizontal.
- Pré-visualização do galpão: a cota "8 × 5 = 40 m" da planta fica sob a legenda (desenho, fora do escopo; anotado).
- O `uishot` não embutia o símbolo HN (a faixa saía sem logo); corrigido no `.csproj` da ferramenta.

## Decisão dele (02/12/2026)
Aprovada como está (U-01 a U-09). Seções em **lista lateral numerada**; botão principal **à direita, após Cancelar**;
janelas **redimensionáveis** com tamanho mínimo. Próximo passo: codificar em `src/UI` (versão 1.9.0).
