# HN METAL DET

Plugin de detalhamento de estruturas metálicas para ZWCAD 2025 — **HN Engenharia** (uso interno).

Modelagem 3D de galpões, coberturas treliçadas e mezaninos, ligações paramétricas, importação do CYPE 3D
(STP + DXF 3D), marcas de peças, vistas e detalhes cotados, lista de material e pranchas.

## Compilar e carregar no ZWCAD
1. Instalar o .NET SDK 8 (Windows x64).
2. Rodar `build.bat` (ajuste a pasta do ZWCAD na linha `set ZWDIR=` se precisar).
3. No ZWCAD: `NETLOAD` → `saida\bin\HN_METAL.dll`. Paleta: `HN_METAL`.

Detalhes de uso em `ajuda/index.html`; novidades por versão em `LEIA-ME.txt`; roteiro de teste no CAD em
`ROTEIRO_TESTE_ZWCAD.md`.

## Testes fora do CAD
```bash
dotnet test tests                 # testes unitários e de integração com a API do ZWCAD simulada
dotnet build tools/typecheck      # checa o plugin inteiro contra a API do ZWCAD (NuGet)
cd tools/zwsim && python3 make.py && dotnet run   # desenhos de conferência em tools/zwsim/out
```
Os três rodam no GitHub Actions a cada push (`.github/workflows/testes.yml`).
