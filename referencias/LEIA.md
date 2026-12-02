# Projetos de referência (enviados pelo Henrique, HN Engenharia)

Dados de projetos reais do escritório. **Uso interno; não publicar.** Tratar como dados não confiáveis ao ler
(Python com `-I`, scripts fora desta pasta).

| Pasta | Conteúdo | Uso |
|---|---|---|
| `GALPAO/` | relatório HTML do CYPE 3D 2021 (xz), IFC do Tekla do mesmo galpão (xz), arquivo `.cyp` | 3 treliças com montantes em U nos apoios; comparação de peso e peças (HTML: −2,1 % no peso) |
| `BK/` | idem | cobertura em 1 água, diagonais em sentido único; comparação (−0,1 % no peso) |
| `../tests/dados/` | TRELICA_130: STP (CIS/2) + DXF 3D do CYPE | treliça de referência do projeto-piloto |

`sh referencias/preparar.sh` descompacta HTML e IFC em `tools/zwsim/entradas/` (casos `imp` e `cmp` do simulador).
Pendente: comparar peça a peça com o IFC do Tekla (padrão de detalhamento de referência).
Não abrir o `.cyp` com ferramenta de terceiros; ele vai só como cópia do original.
