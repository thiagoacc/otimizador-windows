@echo off
chcp 65001 >nul 2>&1
title Otimizador Windows 11 26H2 - Thiago
cd /d "%~dp0"

:: Auto-elevacao para Administrador (duplo clique ja funciona)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Solicitando permissao de Administrador...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

:: Tira a marca da internet do .ps1 (se tiver)
powershell -NoProfile -Command "Unblock-File -LiteralPath '%~dp0Otimizador-Win11-26H2.ps1' -ErrorAction SilentlyContinue" >nul 2>&1

:menu
cls
echo ===============================================================================
echo   OTIMIZADOR WINDOWS 11 26H2
echo ===============================================================================
echo.
echo   [1] MOSTRAR   - so lista o que faria (NAO altera nada) - comece por aqui
echo   [2] APLICAR   - aplica tudo (cria ponto de restauracao antes)
echo   [3] DESFAZER  - reverte tudo pelo ultimo registro de alteracoes
echo   [0] SAIR
echo.
set /p op=Escolha e tecle ENTER:

if "%op%"=="1" set MODO=Mostrar& goto run
if "%op%"=="2" set MODO=Aplicar& goto run
if "%op%"=="3" set MODO=Desfazer& goto run
if "%op%"=="0" exit /b
goto menu

:run
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Otimizador-Win11-26H2.ps1" -Modo %MODO%
echo.
echo Terminou o modo %MODO%. Volte ao menu para outra opcao.
pause >nul
goto menu
