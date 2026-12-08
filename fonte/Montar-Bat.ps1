# Junta o cabecalho .bat + o .ps1 num unico arquivo: Otimizador-Win11-26H2.bat
# Uso: powershell -NoProfile -File Montar-Bat.ps1
$ErrorActionPreference = 'Stop'
$aqui  = $PSScriptRoot
$ps1   = Join-Path $aqui 'Otimizador-Win11-26H2.ps1'
$saida = Join-Path (Split-Path $aqui -Parent) 'Otimizador-Win11-26H2.bat'

$cabecalho = @'
@echo off
chcp 65001 >nul 2>&1
title Otimizador Windows 11 26H2
cd /d "%~dp0"

:: Auto-elevacao para Administrador (duplo clique ja funciona)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Solicitando permissao de Administrador...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

:: Extrai o script embutido (tudo depois da linha de marcador, no fim deste arquivo)
set "PS1=%TEMP%\Otimizador-Win11-26H2.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText('%~f0',[Text.Encoding]::UTF8); $i=$t.LastIndexOf([char]10+'::=====INICIO-DO-PS1====='); if($i -lt 0){exit 1}; $j=$t.IndexOf([char]10,$i+1); [IO.File]::WriteAllText('%PS1%',$t.Substring($j+1),(New-Object Text.UTF8Encoding $true))"
if %errorlevel% neq 0 (
    echo ERRO: nao consegui extrair o script embutido.
    pause
    exit /b 1
)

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
if "%op%"=="0" goto sair
goto menu

:run
powershell -NoProfile -ExecutionPolicy Bypass -File "%PS1%" -Modo %MODO%
echo.
echo Terminou o modo %MODO%. Volte ao menu para outra opcao.
pause >nul
goto menu

:sair
del "%PS1%" >nul 2>&1
exit /b
::=====INICIO-DO-PS1=====
'@

# O .ps1 original tem BOM; aqui vai sem BOM (o .bat extrai e regrava com BOM).
$corpo = [IO.File]::ReadAllText($ps1, [Text.Encoding]::UTF8)
$corpo = $corpo.TrimStart([char]0xFEFF)
$cab = ($cabecalho -replace "`r`n", "`n") -replace "`n", "`r`n"
$txt = $cab + "`r`n" + ($corpo -replace "`r`n", "`n" -replace "`n", "`r`n")
# .bat sem BOM, UTF-8 (cmd le o cabecalho em ASCII; o PowerShell le o resto como UTF-8)
[IO.File]::WriteAllText($saida, $txt, (New-Object Text.UTF8Encoding $false))
"Gerado: $saida ($([math]::Round((Get-Item $saida).Length/1KB,1)) KB)"
