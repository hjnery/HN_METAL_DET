#!/bin/sh
# Descompacta os projetos de referência do CYPE 3D para o simulador (tools/zwsim/entradas/).
# Uso: sh referencias/preparar.sh
set -e
cd "$(dirname "$0")/.."
mkdir -p tools/zwsim/entradas
xz -dc referencias/GALPAO/Relatorios.html.xz > "tools/zwsim/entradas/Relatórios.html"
xz -dc referencias/BK/RelatoriosBK.html.xz   > "tools/zwsim/entradas/RelatóriosBK.html"
xz -dc referencias/GALPAO/IFC_GALPAO.ifc.xz  > tools/zwsim/entradas/IFC_GALPAO.ifc
xz -dc referencias/BK/IFC_BK.ifc.xz          > tools/zwsim/entradas/IFC_BK.ifc
echo "Entradas prontas em tools/zwsim/entradas/"
