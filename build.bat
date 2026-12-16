@echo off
chcp 65001 >nul
title HN METAL - compilar
echo ==============================================
echo   HN METAL - compilacao
echo ==============================================

set "ZWDIR=C:\Program Files\ZWSOFT\ZWCAD 2025"
if not exist "%ZWDIR%\ZwManaged.dll" (
  echo.
  echo [ERRO] Nao achei o ZWCAD 2025 em "%ZWDIR%".
  echo        Edite a linha "set ZWDIR=" deste arquivo com a pasta certa.
  pause
  exit /b 1
)

where dotnet >nul 2>nul
if errorlevel 1 (
  echo.
  echo [ERRO] O .NET SDK nao esta instalado.
  echo        Baixe em https://dotnet.microsoft.com/download  ^(SDK 8, Windows x64^)
  pause
  exit /b 1
)

dotnet build "%~dp0HN_METAL.csproj" -c Release -p:ZwcadDir="%ZWDIR%"
if errorlevel 1 (
  echo.
  echo [ERRO] A compilacao falhou. Copie as mensagens acima e mande para o Claude.
  pause
  exit /b 1
)

echo.
echo Instalando em C:\HN_METAL ... (o ZWCAD precisa estar fechado)
xcopy /E /I /Y "%~dp0saida\*" "C:\HN_METAL\" >nul
if errorlevel 1 (
  echo.
  echo [ERRO] Compilou, mas NAO instalou: o ZWCAD esta aberto e segura a versao antiga.
  echo        Feche o ZWCAD e rode o build.bat de novo.
  pause
  exit /b 1
)
echo.
echo Pronto. No ZWCAD 2025: digite NETLOAD e escolha C:\HN_METAL\bin\HN_METAL.dll
echo (so na primeira vez; depois ele carrega sozinho).
pause
