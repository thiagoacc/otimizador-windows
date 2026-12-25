@echo off
chcp 65001 >nul 2>&1
title Otimizador Windows
cd /d "%~dp0"

:: Auto-elevacao para Administrador (duplo clique ja funciona)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Solicitando permissao de Administrador...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

:: Extrai o script embutido (tudo depois da linha de marcador, no fim deste arquivo)
set "PS1=%TEMP%\Otimizador-Windows.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText('%~f0',[Text.Encoding]::UTF8); $i=$t.LastIndexOf([char]10+'::=====INICIO-DO-PS1====='); if($i -lt 0){exit 1}; $j=$t.IndexOf([char]10,$i+1); [IO.File]::WriteAllText('%PS1%',$t.Substring($j+1),(New-Object Text.UTF8Encoding $true))"
if %errorlevel% neq 0 (
    echo ERRO: nao consegui extrair o script embutido.
    pause
    exit /b 1
)

:menu
cls
echo ===============================================================================
echo   OTIMIZADOR WINDOWS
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
#Requires -Version 5.1
<#
================================================================================
 OTIMIZADOR WINDOWS  —  Thiago
 Um script, tres modos. Nao quebra o que esta na lista protegida.
================================================================================
 MODOS (-Modo):
   Mostrar   (padrao)  So lista o que faria. NAO altera nada.
   Aplicar             Aplica tudo. Cria ponto de restauracao e ledger de desfazer.
   Desfazer            Reverte registro (incl. HKCR), servicos, tarefas (estado original) e compressao de memoria.
                       Nao reinstala apps nem reverte automaticamente BCD/powercfg/netsh/controles individuais.

 PROTEGIDOS DURO (nunca removiveis):
   Store base (StorePurchaseApp), Instalador de Apps, Gaming Services, frameworks
   (VCLibs, UI.Xaml, WindowsAppRuntime, NET.Native), Seguranca do Windows, codecs,
   impressao e nucleo do shell. Outros apps ficam desmarcados por padrao na UI.

 DEFENDER: nao faz parte do fluxo Aplicar. E um controle a parte, pela acao
   -Acao DesativarDefender / AtivarDefender (independente, como no app).
   Metodo principal: defendnot (nao apaga nada, reversivel). Plano B: politicas.

 Baseado na analise em ANALISE.md. Remove apenas ajustes com efeito real no 26H2;
 ignora os "mitos" e limpa restos de ajustes antigos ruins.
================================================================================
#>

[CmdletBinding()]
param(
    [ValidateSet('Mostrar', 'Aplicar', 'Desfazer')]
    [string]$Modo = 'Mostrar',
    [switch]$SimTudo,
    [switch]$SemPausa,
    [switch]$ConfirmarDownload,  # o app (.exe) ja confirmou o download do defendnot na janela dele
    [string]$Config,             # JSON do app: quais apps remover (lista por PC)
    [ValidateSet('','Estado','TravarUpdate','DestravarUpdate','DesativarDefender','AtivarDefender','RemoverEdge','InstalarEdge','LimparApps','RepararRede','DiagnosticarViVe','AplicarCfrOficial','AplicarViVe','ResetarViVe','RepararShellViVe')]
    [string]$Acao = ''           # acao individual (Update/Defender/Edge/ViVe), independente do Modo
)
if ($SimTudo) { $SemPausa = $true }

$ErrorActionPreference = 'Continue'

# ---------------------------------------------------------------------------
# 0. Administrador
# ---------------------------------------------------------------------------
$souAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $souAdmin) {
    Write-Host "Execute como Administrador (use o Otimizador-Windows.bat)." -ForegroundColor Red
    if (-not $SemPausa) { Read-Host "ENTER para sair" }
    exit 1
}

# ---------------------------------------------------------------------------
# 1. Pastas, log e ledger
# ---------------------------------------------------------------------------
$BaseDir   = 'C:\OtimizadorWin11'
$LedgerFile = Join-Path $BaseDir 'undo-ledger.json'
$Stamp     = Get-Date -Format 'yyyyMMdd_HHmmss'
$RunDir    = if ($Acao -in @('Estado','DiagnosticarViVe')) { Join-Path $BaseDir 'estado' } else { Join-Path $BaseDir "run_$Stamp" }
$LogFile   = Join-Path $RunDir 'log.txt'
New-Item -ItemType Directory -Path $RunDir -Force | Out-Null

# Ledger: lista de acoes para desfazer. Capturado SO UMA VEZ por alvo
# (reexecucoes nao sobrescrevem o estado original).
# Cuidado (PowerShell 5.1): "@(Get-Content ... | ConvertFrom-Json)" devolve a lista inteira como UM
# item so, e o Desfazer nao conseguia restaurar nada. Carrega numa variavel e achata a lista.
# Tambem conserta o ledger que uma 2a execucao da versao antiga salvava: [ {"value":[...],"Count":n}, ... ]
function ConvertTo-ListaPlana {
    param($Itens)
    foreach ($i in $Itens) {
        if ($null -eq $i) { continue }
        if ($i -is [System.Collections.IList]) { ConvertTo-ListaPlana $i }
        elseif ($null -eq $i.Tipo -and $i.value -is [System.Collections.IList]) { ConvertTo-ListaPlana $i.value }
        else { $i }
    }
}
$script:Ledger = @()
if (Test-Path $LedgerFile) {
    try { $dados = Get-Content $LedgerFile -Raw | ConvertFrom-Json; $script:Ledger = @(ConvertTo-ListaPlana $dados) } catch { $script:Ledger = @() }
}

function Save-Ledger {
    $script:Ledger | ConvertTo-Json -Depth 6 | Set-Content -Path $LedgerFile -Encoding UTF8
}

function Test-NoLedger {
    param([string]$Tipo, [string]$Chave)
    foreach ($e in $script:Ledger) { if ($e.Tipo -eq $Tipo -and $e.Chave -eq $Chave) { return $true } }
    return $false
}

function Write-Log {
    param([string]$Msg, [string]$Nivel = 'INFO')
    $cor = switch ($Nivel) { 'OK' {'Green'} 'AVISO' {'Yellow'} 'ERRO' {'Red'} 'MOSTRAR' {'Cyan'} 'TITULO' {'Magenta'} default {'Gray'} }
    $linha = "[{0}] [{1}] {2}" -f (Get-Date -Format 'HH:mm:ss'), $Nivel, $Msg
    if ($Nivel -eq 'TITULO') { Write-Host "" ; Write-Host $Msg -ForegroundColor Magenta }
    else { Write-Host $linha -ForegroundColor $cor }
    Add-Content -Path $LogFile -Value $linha
}

$aplicando = ($Modo -eq 'Aplicar')
$desfazendo = ($Modo -eq 'Desfazer')

# Configuracao vinda do app (.exe). Sem config, o script roda com os padroes (uso pelo .bat).
#   Apps         = lista de tokens de pacote a remover (substitui a lista padrao de bloatware)
#   TravarUpdate = true/false para travar o Windows Update
$cfg = $null
if ($Config -and (Test-Path $Config)) {
    try { $cfg = Get-Content $Config -Raw | ConvertFrom-Json } catch { $cfg = $null }
}

# PROTEGIDO DURO (apps): frameworks, codecs, impressao, Store base e nucleo do shell.
# Nunca removivel, nem se a config pedir. Usado pela acao independente -Acao LimparApps
# E pelo debloat da otimizacao completa, para as duas listas nunca divergirem.
$ProtegidosApps = @('StorePurchaseApp','DesktopAppInstaller','GamingServices','VCLibs','UI.Xaml','WindowsAppRuntime','NET.Native','SecHealthUI','HEIF','HEVC','VP9','WebMedia','WebpImage','RawImage','AV1','MPEG2','AVCEncoder','PrintDialog','Print','AsyncTextService','MicrosoftWindows.Client','DirectX') -join '|'

# ---------------------------------------------------------------------------
# 2. Deteccao de hardware (so para escolher valores, nao o que e aplicado)
# ---------------------------------------------------------------------------
$cs  = Get-CimInstance Win32_ComputerSystem
$os  = Get-CimInstance Win32_OperatingSystem
$RamGB = [math]::Round($cs.TotalPhysicalMemory / 1GB)
$RamKB = [math]::Ceiling($cs.TotalPhysicalMemory / 1KB)
$chassis = (Get-CimInstance Win32_SystemEnclosure).ChassisTypes
$ehNotebook = $false
foreach ($c in $chassis) { if ($c -in 8,9,10,11,12,14,18,21,30,31,32) { $ehNotebook = $true } }
$ehSSD = $false
try {
    $letra = $env:SystemDrive.Substring(0,1)
    $dn = (Get-Partition -DriveLetter $letra -ErrorAction Stop).DiskNumber
    $pd = Get-PhysicalDisk -ErrorAction Stop | Where-Object { $_.DeviceId -eq "$dn" } | Select-Object -First 1
    if ($pd) { $ehSSD = ($pd.MediaType -eq 'SSD' -or $pd.BusType -eq 'NVMe') }
} catch {}
$build = "$($os.BuildNumber).$((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction SilentlyContinue).UBR)"
# arquitetura do Windows: o defendnot tem um binario para cada (ARM64, x64, x86)
$Arq = switch ((Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1).Architecture) { 12 { 'ARM64' } 0 { 'x86' } default { 'x64' } }

if (-not [Console]::IsOutputRedirected) { Clear-Host }   # no app (.exe) a saida vai para a janela
Write-Host "===============================================================================" -ForegroundColor Cyan
Write-Host "  OTIMIZADOR WINDOWS  —  MODO: $($Modo.ToUpper())" -ForegroundColor Green
Write-Host "===============================================================================" -ForegroundColor Cyan
Write-Log "Windows $($os.Caption) build $build | RAM ${RamGB}GB | Notebook=$ehNotebook | SSD=$ehSSD"
Write-Log "Pasta desta execucao: $RunDir"
if ($Modo -eq 'Mostrar') { Write-Log "MODO MOSTRAR: nada sera alterado. Use -Modo Aplicar para valer." 'AVISO' }

# ---------------------------------------------------------------------------
# 3. Helpers de registro (aplicar / mostrar / ledger)
# ---------------------------------------------------------------------------
function Set-Reg {
    param([string]$Path, [string]$Name, $Value, [string]$Type = 'DWord')
    $alvo = "$Path\$Name"
    if ($Modo -eq 'Mostrar') { Write-Log "definir $alvo = $Value ($Type)" 'MOSTRAR'; return }
    # captura original uma unica vez
    if (-not (Test-NoLedger 'reg' $alvo)) {
        $existia = $false; $antigoVal = $null; $antigoTipo = $null
        if (Test-Path $Path) {
            if ($Name -eq '(default)') {
                $k = Get-Item $Path -ErrorAction SilentlyContinue
                if ($k) {
                    $dv = $k.GetValue('', $null)
                    if ($null -ne $dv) { $existia = $true; $antigoVal = $dv; $antigoTipo = $k.GetValueKind('').ToString() }
                }
            } else {
                $prop = Get-ItemProperty -Path $Path -Name $Name -ErrorAction SilentlyContinue
                if ($null -ne $prop -and $null -ne $prop.$Name) {
                    $existia = $true; $antigoVal = $prop.$Name
                    $antigoTipo = (Get-Item $Path).GetValueKind($Name).ToString()
                }
            }
        }
        $script:Ledger += [pscustomobject]@{ Tipo='reg'; Chave=$alvo; Path=$Path; Name=$Name; Existia=$existia; ValorAntigo=$antigoVal; TipoAntigo=$antigoTipo }
    }
    try {
        if (-not (Test-Path $Path)) { New-Item -Path $Path -Force -ErrorAction Stop | Out-Null }
        if ($Name -eq '(default)') {
            Set-Item -Path $Path -Value $Value -ErrorAction Stop
            $lido = (Get-Item $Path -ErrorAction SilentlyContinue).GetValue('', $null)
        } else {
            New-ItemProperty -Path $Path -Name $Name -Value $Value -PropertyType $Type -Force -ErrorAction Stop | Out-Null
            $lido = (Get-ItemProperty -Path $Path -Name $Name -ErrorAction SilentlyContinue).$Name
        }
        $igual = ("$lido" -eq "$Value")
        # DWord guarda 32 bits sem sinal: -1 vira 0xFFFFFFFF, que o Windows le como
        # 4294967295. Sao o mesmo valor; compara os dois como uint de 32 bits.
        if (-not $igual -and $Type -eq 'DWord') {
            try { $igual = (([int64]"$lido" -band 0xFFFFFFFFL) -eq ([int64]"$Value" -band 0xFFFFFFFFL)) } catch {}
        }
        if ($igual) { Write-Log "OK $alvo = $Value" 'OK' }
        else { Write-Log "GRAVOU mas leu '$lido' em $alvo" 'AVISO' }
    } catch {
        Write-Log "FALHA ao gravar $alvo : $($_.Exception.Message)" 'ERRO'
    }
}

function Remove-Reg {
    param([string]$Path, [string]$Name)
    $alvo = "$Path\$Name"
    if ($Modo -eq 'Mostrar') { Write-Log "remover valor $alvo (se existir)" 'MOSTRAR'; return }
    if (Test-Path $Path) {
        $prop = Get-ItemProperty -Path $Path -Name $Name -ErrorAction SilentlyContinue
        if ($null -ne $prop -and $null -ne $prop.$Name) {
            if (-not (Test-NoLedger 'reg' $alvo)) {
                $tipo = (Get-Item $Path).GetValueKind($Name).ToString()
                $script:Ledger += [pscustomobject]@{ Tipo='reg'; Chave=$alvo; Path=$Path; Name=$Name; Existia=$true; ValorAntigo=$prop.$Name; TipoAntigo=$tipo }
            }
            Remove-ItemProperty -Path $Path -Name $Name -Force -ErrorAction SilentlyContinue
            Write-Log "removido valor antigo $alvo" 'OK'
        }
    }
}

function Set-Svc {
    param([string]$Nome, [ValidateSet('Automatic','Manual','Disabled')]$Inicio)
    $svc = Get-Service -Name $Nome -ErrorAction SilentlyContinue
    if (-not $svc) { return }
    if ($Modo -eq 'Mostrar') { Write-Log "servico $Nome -> $Inicio" 'MOSTRAR'; return }
    if (-not (Test-NoLedger 'svc' $Nome)) {
        $start = (Get-CimInstance Win32_Service -Filter "Name='$Nome'" -ErrorAction SilentlyContinue).StartMode
        $script:Ledger += [pscustomobject]@{ Tipo='svc'; Chave=$Nome; Nome=$Nome; InicioAntigo=$start }
    }
    try {
        if ($Inicio -eq 'Disabled') { Stop-Service -Name $Nome -Force -ErrorAction SilentlyContinue }
        Set-Service -Name $Nome -StartupType $Inicio -ErrorAction Stop
        if ($Inicio -eq 'Automatic') { Start-Service -Name $Nome -ErrorAction SilentlyContinue }
        Write-Log "servico $Nome -> $Inicio" 'OK'
    } catch { Write-Log "servico $Nome falhou: $($_.Exception.Message)" 'AVISO' }
}

function Disable-Tarefa {
    param([string]$Caminho, [string]$Nome)
    if ($Modo -eq 'Mostrar') { Write-Log "desativar tarefa $Caminho$Nome" 'MOSTRAR'; return }
    try {
        $t = Get-ScheduledTask -TaskPath $Caminho -TaskName $Nome -ErrorAction SilentlyContinue
        if ($t) {
            if (-not (Test-NoLedger 'task' "$Caminho$Nome")) {
                $script:Ledger += [pscustomobject]@{ Tipo='task'; Chave="$Caminho$Nome"; Caminho=$Caminho; Nome=$Nome; EstadoAntigo=$t.State.ToString() }
            }
            Disable-ScheduledTask -TaskPath $Caminho -TaskName $Nome -ErrorAction Stop | Out-Null
            Write-Log "tarefa desativada: $Nome" 'OK'
        }
    } catch { Write-Log "tarefa $Nome falhou: $($_.Exception.Message)" 'AVISO' }
}

# Arquitetura de um .exe/.dll pelo cabecalho PE (x64, ARM64, x86 ou ?)
function Get-PeArq {
    param([string]$Arquivo)
    try {
        $fs = [IO.File]::OpenRead($Arquivo)
        try { $b = New-Object byte[] 4096; $n = $fs.Read($b, 0, 4096) } finally { $fs.Dispose() }
        if ($n -lt 64 -or $b[0] -ne 0x4D -or $b[1] -ne 0x5A) { return '?' }
        $pe = [BitConverter]::ToInt32($b, 0x3C)
        if ($pe -lt 0 -or ($pe + 6) -gt $n) { return '?' }
        switch ([BitConverter]::ToUInt16($b, $pe + 4)) { 0x8664 { 'x64' } 0xAA64 { 'ARM64' } 0x14C { 'x86' } default { '?' } }
    } catch { '?' }
}

# O loader do defendnot desta arquitetura (pode haver restos de outra versao na pasta)
function Find-DefendnotLoader {
    param([string]$Pasta)
    Get-ChildItem $Pasta -Recurse -Filter 'defendnot-loader.exe' -ErrorAction SilentlyContinue |
        Where-Object { (Get-PeArq $_.FullName) -eq $Arq } | Select-Object -First 1
}

# Roda o defendnot-loader sem travar o script e sem deixar um console preso em
# "pressione uma tecla": janela escondida, entrada vinda de um arquivo vazio (uma
# pausa recebe fim-de-arquivo e segue), saida capturada, e um limite de tempo que
# encerra o processo e seus filhos se ele empacar (foi o que aconteceu num PC sem a
# Central de Seguranca: erro fatal + console preso mesmo com --silent).
function Invoke-DefendnotLoader {
    param([string]$Exe, [int]$LimiteSeg = 20)
    $fin = New-TemporaryFile; $fout = New-TemporaryFile; $ferr = New-TemporaryFile
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList '--silent' -WindowStyle Hidden -PassThru `
             -RedirectStandardInput $fin.FullName -RedirectStandardOutput $fout.FullName -RedirectStandardError $ferr.FullName
        $travou = -not $p.WaitForExit($LimiteSeg * 1000)
        if ($travou) {
            & taskkill /PID $p.Id /T /F 2>&1 | Out-Null
            try { $p.WaitForExit(3000) | Out-Null } catch {}
        }
        $txt = (@(Get-Content $fout.FullName, $ferr.FullName -ErrorAction SilentlyContinue) -join "`n")
        $cod = if ($travou) { -1 } else { try { $p.ExitCode } catch { -1 } }
        [pscustomobject]@{ ExitCode = $cod; Output = $txt; TimedOut = $travou }
    } finally {
        Remove-Item $fin.FullName, $fout.FullName, $ferr.FullName -Force -ErrorAction SilentlyContinue
    }
}

# ---------------------------------------------------------------------------
# 3B. Modulo Recursos Win 11 & ViVeTool (Zero Manutencao — 2 Pilares)
# ---------------------------------------------------------------------------
$script:ViVeToolDir = Join-Path $BaseDir 'tools\vivetool'
$script:ViVeBackupDir = Join-Path $BaseDir 'vive-backup'
$script:ViVeResgateBat = Join-Path $BaseDir 'RESGATE-WINRE-VIVE.bat'
$script:ViVeToolVersao = '0.3.4'
$script:ViVeToolRelease = @{
    'x64'   = @{
        Url    = 'https://github.com/thebookisclosed/ViVe/releases/download/v0.3.4/ViVeTool-v0.3.4-IntelAmd.zip'
        Sha256 = 'CC27F073F3FE5DD2C3D947FAF558FD4B2F8E34454F812689B0D65EE8A52E4147'
        Zip    = 'ViVeTool-v0.3.4-IntelAmd.zip'
    }
    'ARM64' = @{
        Url    = 'https://github.com/thebookisclosed/ViVe/releases/download/v0.3.4/ViVeTool-v0.3.4-SnapdragonArm64.zip'
        Sha256 = '30AD9A4912686355BFCE60E1D7BEF608735475B7E2160D67418EED8F5E3BA8C7'
        Zip    = 'ViVeTool-v0.3.4-SnapdragonArm64.zip'
    }
}

# Blacklist blindada hard-coded (rejeita mesmo no campo de ID manual)
$script:ViVeBlacklist = @{
    # UCPD / protecao de kernel
    44860385   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    46591190   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    47080059   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    47508383   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    47443885   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    48789334   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    50910371   = 'Driver ucpd.sys (conflito de kernel/Taskbar)'
    # Barra de Tarefas quebrada
    49124644   = 'TaskbarStuckWorkAreas (quebra barra de tarefas)'
    49559611   = 'SearchBoxOnTaskbarShyTaskbar (quebra auto-ocultar)'
    # Bugs conhecidos do Explorer / Menu Iniciar
    51960011   = 'FileExplorerTabLineFix (bug menu ... do Explorer)'
    37634385   = 'TIFE Explorer (risco de crash-loop Win+E)'
    29785184   = 'Relato de Menu Iniciar irrecuperavel (ViVe #143)'
    # Conflitos de Shell / Win+V / Calendario / Notificacoes
    49381526   = 'Conflito historico de Shell/Win+V'
    49082522   = 'Conflito historico de Shell/Win+V'
    48525682   = 'Conflito historico de Shell/Win+V'
    46560374   = 'Conflito historico de Shell/Notificacoes'
    42490626   = 'Conflito historico de Shell/Notificacoes'
    39894504   = 'Conflito historico de Shell/Calendario'
    43340570   = 'Conflito historico de Shell/Clipboard'
    52580348   = 'Conflito historico de Shell/Clipboard'
    54621264   = 'Conflito historico de Shell/Notificacoes'
    54621188   = 'Conflito historico de Shell/Notificacoes'
    57751666   = 'Conflito historico de Shell'
    57751687   = 'Conflito historico de Shell'
    52799658   = 'Conflito historico de Shell'
    # Armazenamento NVMe / Boot / Kernel / Debug
    735209102  = 'NVMe nativo (risco INACCESSIBLE_BOOT_DEVICE)'
    1853569164 = 'NVMe nativo (risco INACCESSIBLE_BOOT_DEVICE)'
    156965516  = 'NVMe nativo (risco INACCESSIBLE_BOOT_DEVICE)'
    35681102   = 'Subsistema critico de boot/kernel'
    3800498    = 'Subsistema critico de kernel/debug'
    38016753   = 'Subsistema critico de kernel/debug'
    38029549   = 'Subsistema critico de kernel/debug'
    38042933   = 'Subsistema critico de kernel/debug'
    38042981   = 'Subsistema critico de kernel/debug'
    38043368   = 'Subsistema critico de kernel/debug'
    # Master bundles mensais (ativacao em massa oculta)
    61161244   = 'Bundle mensal em massa (proibido)'
    61160789   = 'Bundle mensal em massa (proibido)'
    61161304   = 'Bundle mensal em massa (proibido)'
    57048216   = 'Bundle mensal em massa (proibido)'
    57048237   = 'Bundle mensal em massa (proibido)'
    58988972   = 'Bundle mensal em massa (proibido)'
    58989177   = 'Bundle mensal em massa (proibido)'
}

function Get-ViVeCatalogoEmbutido {
    @(
        # 7 itens visuais/interface seguros 2026-2027
        [pscustomobject]@{ Id='start_26h2_custom'; Grupo='iniciar'; Ids=@(61754985,61225604,61596616,61596617,61596618,61596619); PrereqIds=@(); MinBuild=26300; MaxBuild=26399; MinUbr=8553; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo-medio' }
        [pscustomobject]@{ Id='explorer_dark_extra'; Grupo='explorer'; Ids=@(62261462,61372722); PrereqIds=@(); MinBuild=26300; MaxBuild=26399; MinUbr=9000; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
        [pscustomobject]@{ Id='taskbar_compacta'; Grupo='barra'; Ids=@(61090762); PrereqIds=@(); MinBuild=26200; MaxBuild=26399; MinUbr=0; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo-medio' }
        [pscustomobject]@{ Id='taskbar_animacoes'; Grupo='barra'; Ids=@(60511437); PrereqIds=@(); MinBuild=26200; MaxBuild=26399; MinUbr=0; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
        [pscustomobject]@{ Id='contexto_limpo_gerenciar'; Grupo='contexto'; Ids=@(58423575,59764273); PrereqIds=@(); MinBuild=26200; MaxBuild=26399; MinUbr=0; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
        [pscustomobject]@{ Id='explorer_propriedades_winui'; Grupo='explorer'; Ids=@(61483244,60490208); PrereqIds=@(); MinBuild=26200; MaxBuild=26399; MinUbr=0; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo-medio' }
        [pscustomobject]@{ Id='taskbar_bateria_pct'; Grupo='barra'; Ids=@(56328729); PrereqIds=@(); MinBuild=26100; MaxBuild=26399; MinUbr=0; MaxUbr=0; NativeFromBuild=26400; RequerBateria=$true; ConflitaMenuClassico=$false; Risco='baixo' }
        # 3 equivalentes legados (24H2/25H2 — marcados automaticamente como ja nativos na 26H2+)
        [pscustomobject]@{ Id='start_unificado_24h2'; Grupo='iniciar'; Ids=@(47205210,49221331,49402389,49820095,55495322); PrereqIds=@(48433719); MinBuild=26100; MaxBuild=26200; MinUbr=6899; MaxUbr=8654; NativeFromBuild=26300; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
        [pscustomobject]@{ Id='explorer_dark_legado'; Grupo='explorer'; Ids=@(57857165,57994323,58383338,59203365,59270880); PrereqIds=@(48433719,49453572); MinBuild=26100; MaxBuild=26200; MinUbr=0; MaxUbr=9999; NativeFromBuild=26300; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
        [pscustomobject]@{ Id='explorer_drag_tray'; Grupo='explorer'; Ids=@(45624564,53397005); PrereqIds=@(48433719); MinBuild=26100; MaxBuild=26200; MinUbr=0; MaxUbr=9999; NativeFromBuild=26300; RequerBateria=$false; ConflitaMenuClassico=$false; Risco='baixo' }
    )
}

function Test-ViVeIdPermitido {
    param([string]$ValorBruto)
    $txt = "$ValorBruto".Trim()
    if ($txt -notmatch '^\d+$') {
        return [pscustomobject]@{ Ok=$false; Id=[int64]0; Motivo="Formato invalido: '$txt'" }
    }
    $num = [int64]0
    if (-not [int64]::TryParse($txt, [ref]$num)) {
        return [pscustomobject]@{ Ok=$false; Id=[int64]0; Motivo="Numero fora do intervalo: '$txt'" }
    }
    if ($num -lt 100000 -or $num -gt 4294967295) {
        return [pscustomobject]@{ Ok=$false; Id=$num; Motivo="ID $num fora da faixa valida (100000..4294967295)" }
    }
    $chaveInt = if ($num -le 2147483647) { [int]$num } else { $num }
    if ($script:ViVeBlacklist.ContainsKey($chaveInt)) {
        return [pscustomobject]@{ Ok=$false; Id=$num; Motivo="ID $num bloqueado pela Blacklist: $($script:ViVeBlacklist[$chaveInt])" }
    }
    if ($script:ViVeBlacklist.ContainsKey($num)) {
        return [pscustomobject]@{ Ok=$false; Id=$num; Motivo="ID $num bloqueado pela Blacklist: $($script:ViVeBlacklist[$num])" }
    }
    return [pscustomobject]@{ Ok=$true; Id=$num; Motivo='' }
}

function Get-ViVeToolExe {
    $exe = Join-Path $script:ViVeToolDir 'ViVeTool.exe'
    if (Test-Path $exe) {
        $pe = Get-PeArq $exe
        if ($pe -eq $Arq) { return $exe }
    }
    return $null
}

function Get-ViVeAmbiente {
    $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction SilentlyContinue
    $buildNum = 0; $ubrNum = 0
    if ($cv -and $cv.CurrentBuild) { [int]::TryParse("$($cv.CurrentBuild)", [ref]$buildNum) | Out-Null }
    if ($buildNum -eq 0 -and $os) { [int]::TryParse("$($os.BuildNumber)", [ref]$buildNum) | Out-Null }
    if ($cv -and $null -ne $cv.UBR) { [int]::TryParse("$($cv.UBR)", [ref]$ubrNum) | Out-Null }
    $dispVer = if ($cv -and $cv.DisplayVersion) { "$($cv.DisplayVersion)" } else { '' }
    $buildBranch = if ($cv -and $cv.BuildBranch) { "$($cv.BuildBranch)" } else { '' }

    $sh = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\WindowsSelfHost\Applicability' -ErrorAction SilentlyContinue
    $previewOn = ($sh -and $sh.EnablePreviewBuilds -eq 1)
    $shBranch = if ($sh -and $sh.BranchName) { "$($sh.BranchName)" } else { '' }

    $canal = 'Retail'
    if ($buildNum -lt 22000) { $canal = 'Win10' }
    elseif ($shBranch -match 'Canary|Dev' -or $buildNum -ge 28020) { $canal = 'Experimental' }
    elseif ($shBranch -eq 'Beta' -or $buildNum -eq 26320) { $canal = 'Beta' }
    elseif ($shBranch -eq 'ReleasePreview' -or $previewOn) { $canal = 'ReleasePreview' }

    $uxPath = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'
    $wuPath = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
    $auPath = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
    $ciVal = (Get-ItemProperty $uxPath -Name 'IsContinuousInnovationOptedIn' -ErrorAction SilentlyContinue).IsContinuousInnovationOptedIn
    $teVal = (Get-ItemProperty $wuPath -Name 'AllowTemporaryEnterpriseFeatureControl' -ErrorAction SilentlyContinue).AllowTemporaryEnterpriseFeatureControl

    $updTravado = $false
    $swu = Get-Service wuauserv -ErrorAction SilentlyContinue
    if ($swu -and "$($swu.StartType)" -eq 'Disabled') { $updTravado = $true }
    if ((Get-ItemProperty $auPath -Name 'NoAutoUpdate' -ErrorAction SilentlyContinue).NoAutoUpdate -eq 1) { $updTravado = $true }
    if ((Get-ItemProperty $wuPath -Name 'DoNotConnectToWindowsUpdateInternetLocations' -ErrorAction SilentlyContinue).DoNotConnectToWindowsUpdateInternetLocations -eq 1) { $updTravado = $true }

    $ov8Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8'
    $ov4Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\4'
    $ov8Count = if (Test-Path $ov8Path) { @(Get-ChildItem $ov8Path -ErrorAction SilentlyContinue).Count } else { 0 }
    $ov4Count = if (Test-Path $ov4Path) { @(Get-ChildItem $ov4Path -ErrorAction SilentlyContinue).Count } else { 0 }

    $temBateria = $ehNotebook
    if (-not $temBateria) {
        try { if (@(Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue).Count -gt 0) { $temBateria = $true } } catch {}
    }
    $menuClassico = Test-Path 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32'
    $dtSvc = Get-Service DiagTrack -ErrorAction SilentlyContinue
    $diagOff = ($null -ne $dtSvc -and "$($dtSvc.StartType)" -eq 'Disabled')
    $bootStatOk = Test-Path "$env:SystemRoot\BootStat.dat"
    $viveExe = Get-ViVeToolExe
    $ledgerViVe = @($script:Ledger | Where-Object { $_.Tipo -eq 'vive' } | ForEach-Object { [int64]$_.FeatureId } | Select-Object -Unique)

    [pscustomobject]@{
        Build                    = $buildNum
        Ubr                      = $ubrNum
        DisplayVersion           = $dispVer
        BuildBranch              = $buildBranch
        Canal                    = $canal
        Arq                      = $Arq
        RamGB                    = $RamGB
        TemBateria               = [bool]$temBateria
        MenuClassicoAtivo        = [bool]$menuClassico
        CfrContinuousInnovation  = ($ciVal -eq 1)
        CfrTempEnterpriseControl = ($teVal -eq 1)
        UpdateTravado            = [bool]$updTravado
        Overrides8Count          = [int]$ov8Count
        Overrides4Count          = [int]$ov4Count
        DiagTrackDesligado       = [bool]$diagOff
        BootStatExiste           = [bool]$bootStatOk
        ViVeToolInstalado        = ($null -ne $viveExe)
        ViVeToolVersao           = $script:ViVeToolVersao
        ResgateWinREExiste       = [bool](Test-Path $script:ViVeResgateBat)
        LedgerViVeIds            = [object[]]$ledgerViVe
    }
}

function Install-ViVeToolSeguro {
    $ja = Get-ViVeToolExe
    if ($ja) { return $ja }
    if ($Arq -notin @('x64','ARM64')) {
        throw "Arquitetura '$Arq' nao suportada pelo ViVeTool oficial (apenas x64 e ARM64)."
    }
    if (-not ($ConfirmarDownload -or $SimTudo)) {
        throw "Download do ViVeTool.exe v$($script:ViVeToolVersao) nao confirmado (use -ConfirmarDownload)."
    }
    $info = $script:ViVeToolRelease[$Arq]
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    New-Item -ItemType Directory -Path $script:ViVeToolDir -Force | Out-Null
    $zipTmp = Join-Path $env:TEMP ("otimizador_" + $info.Zip)
    try {
        Write-Log "Baixando ViVeTool v$($script:ViVeToolVersao) ($Arq) do GitHub oficial..." 'INFO'
        Invoke-WebRequest -Uri $info.Url -OutFile $zipTmp -UseBasicParsing -ErrorAction Stop
        $hash = (Get-FileHash -Path $zipTmp -Algorithm SHA256 -ErrorAction Stop).Hash.ToUpperInvariant()
        if ($hash -ne $info.Sha256) {
            throw "SHA-256 invalido para $($info.Zip): esperado $($info.Sha256), obtido $hash"
        }
        Expand-Archive -Path $zipTmp -DestinationPath $script:ViVeToolDir -Force -ErrorAction Stop
    } finally {
        Remove-Item $zipTmp -Force -ErrorAction SilentlyContinue
    }
    $exe = Get-ViVeToolExe
    if (-not $exe) {
        throw "ViVeTool.exe nao encontrado ou arquitetura PE incompativel apos extracao em $($script:ViVeToolDir)."
    }
    Write-Log "ViVeTool v$($script:ViVeToolVersao) ($Arq) validado por SHA-256 em $exe" 'OK'
    return $exe
}

function Invoke-ViVeTool {
    param(
        [string]$Exe,
        [string]$Argumentos,
        [int]$LimiteSeg = 20,
        [switch]$ExigirSucesso
    )
    # Lei #4: jamais chamar /fullreset nem /replace (trava em Console.ReadKey e apaga Overrides\4)
    if ($Argumentos -match '(?i)(^|\s)/(fullreset|replace)(\s|$)') {
        throw "Operacao bloqueada por seguranca (Lei #4): '$Argumentos'"
    }
    $fin = New-TemporaryFile; $fout = New-TemporaryFile; $ferr = New-TemporaryFile
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $Argumentos -WindowStyle Hidden -PassThru `
             -RedirectStandardInput $fin.FullName -RedirectStandardOutput $fout.FullName -RedirectStandardError $ferr.FullName
        $travou = -not $p.WaitForExit($LimiteSeg * 1000)
        if ($travou) {
            & taskkill /PID $p.Id /T /F 2>&1 | Out-Null
            try { $p.WaitForExit(3000) | Out-Null } catch {}
        }
        $txt = (@(Get-Content $fout.FullName, $ferr.FullName -ErrorAction SilentlyContinue) -join "`n").Trim()
        # Lei #5: ViVeTool.exe sempre retorna exit code 0 e escreve erros em STDOUT
        $temErro = $travou -or ($txt -match '(?i)Error|Access is denied|Failed|parameter is incorrect|Unhandled Exception|not recognized|Invalid')
        $temOk = ($txt -match '(?i)Successfully (set|reset)|No feature configurations')
        $sucesso = (-not $temErro) -and ((-not $ExigirSucesso) -or $temOk)
        [pscustomobject]@{ Ok = $sucesso; TimedOut = $travou; Output = $txt }
    } finally {
        Remove-Item $fin.FullName, $fout.FullName, $ferr.FullName -Force -ErrorAction SilentlyContinue
    }
}

function Write-ResgateWinREViVe {
    $linhas = @(
        '@echo off'
        'echo =========================================================='
        'echo   RESGATE OFFLINE WINRE - OTIMIZADOR WINDOWS (VIVETOOL)'
        'echo   Remove APENAS Overrides\8 (User), preservando Overrides\4'
        'echo =========================================================='
        'set "WINDRV="'
        'for %%D in (C D E F G H I J) do ('
        '    if exist "%%D:\Windows\System32\config\SYSTEM" set "WINDRV=%%D:"'
        ')'
        'if "%WINDRV%"=="" ('
        '    echo [ERRO] Nao foi possivel localizar \Windows\System32\config\SYSTEM.'
        '    echo Use "diskpart" e "list volume" para verificar a letra do disco.'
        '    pause'
        '    exit /b 1'
        ')'
        'echo [*] Windows encontrado em %WINDRV%\Windows'
        'reg load HKLM\OFFLINE_VIVE "%WINDRV%\Windows\System32\config\SYSTEM"'
        'if errorlevel 1 ('
        '    echo [ERRO] Falha ao carregar hive SYSTEM offline.'
        '    pause'
        '    exit /b 1'
        ')'
        'echo [*] Limpando APENAS a camada 8 (User) nos ControlSets...'
        'reg delete "HKLM\OFFLINE_VIVE\ControlSet001\Control\FeatureManagement\Overrides\8" /f >nul 2>&1'
        'reg delete "HKLM\OFFLINE_VIVE\ControlSet002\Control\FeatureManagement\Overrides\8" /f >nul 2>&1'
        'reg unload HKLM\OFFLINE_VIVE'
        'if errorlevel 1 ('
        '    echo [AVISO] Falha ao descarregar hive; execute "reg unload HKLM\OFFLINE_VIVE" antes de reiniciar.'
        '    pause'
        '    exit /b 1'
        ')'
        'echo [OK] Overrides\8 limpo com seguranca! Overrides\4 e LastKnownGood preservados.'
        'echo Digite "wpeutil reboot" ou feche e reinicie o PC.'
        'pause'
    )
    $conteudo = ($linhas -join "`r`n") + "`r`n"
    [IO.File]::WriteAllText($script:ViVeResgateBat, $conteudo, [Text.Encoding]::ASCII)
    if (-not (Test-Path $script:ViVeResgateBat) -or (Get-Item $script:ViVeResgateBat).Length -lt 200) {
        throw "Falha ao validar $($script:ViVeResgateBat)"
    }
}

function Backup-ViVeSeguranca {
    param($Amb)
    # Camada 1: Ponto de Restauracao + checagem VSS (preserva frequencia original)
    $srPath = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore'
    $freqOrig = $null; $freqExistia = $false
    try {
        $pSr = Get-ItemProperty $srPath -Name 'SystemRestorePointCreationFrequency' -ErrorAction SilentlyContinue
        if ($null -ne $pSr -and $null -ne $pSr.SystemRestorePointCreationFrequency) {
            $freqExistia = $true; $freqOrig = $pSr.SystemRestorePointCreationFrequency
        }
        Enable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction SilentlyContinue
        Set-ItemProperty $srPath 'SystemRestorePointCreationFrequency' 0 -Type DWord -Force -ErrorAction SilentlyContinue
        Checkpoint-Computer -Description "Antes_ViVe_$Stamp" -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop
        Write-Log "Camada 1 OK: Ponto de restauracao criado (Antes_ViVe_$Stamp)." 'OK'
    } catch {
        Write-Log "Camada 1 AVISO: Ponto de restauracao recusado pelo VSS ($($_.Exception.Message)); camadas 2 e 3 seguem obrigatorias." 'AVISO'
    } finally {
        try {
            if ($freqExistia) { Set-ItemProperty $srPath 'SystemRestorePointCreationFrequency' $freqOrig -Type DWord -Force -ErrorAction SilentlyContinue }
            else { Remove-ItemProperty $srPath 'SystemRestorePointCreationFrequency' -Force -ErrorAction SilentlyContinue }
        } catch {}
    }

    # Camada 2 (OBRIGATORIA): Backup exclusivo de Overrides\8 + snapshot imutavel ORIGINAL
    $dest = Join-Path $script:ViVeBackupDir $Stamp
    New-Item -ItemType Directory -Path $dest -Force -ErrorAction Stop | Out-Null
    $ov8Reg = Join-Path $dest 'Overrides8.reg'
    $ov8KeyPs = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8'
    if (Test-Path $ov8KeyPs) {
        & reg.exe export 'HKLM\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8' $ov8Reg /y 2>&1 | Out-Null
        if (-not (Test-Path $ov8Reg) -or (Get-Item $ov8Reg).Length -lt 20) {
            throw "Camada 2 falhou: nao foi possivel exportar Overrides\8 para $ov8Reg"
        }
    } else {
        Set-Content -Path (Join-Path $dest 'Overrides8.empty') -Value "Overrides\8 ausente em $Stamp" -Encoding ASCII
    }
    $Amb | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $dest 'env-snapshot.json') -Encoding UTF8
    $origDir = Join-Path $script:ViVeBackupDir 'ORIGINAL'
    if (-not (Test-Path $origDir)) {
        Copy-Item -Path $dest -Destination $origDir -Recurse -Force -ErrorAction Stop
    }
    Write-Log "Camada 2 OK: Backup exclusivo de Overrides\8 salvo em $dest" 'OK'

    # Camada 3 (OBRIGATORIA): Script de resgate offline WinRE
    Write-ResgateWinREViVe
    Write-Log "Camada 3 OK: Resgate offline WinRE gravado em $($script:ViVeResgateBat)" 'OK'
}

# ===========================================================================
#  ACOES INDEPENDENTES (-Acao)
#  Update, Defender e Edge cada um por conta propria: nao entram no Otimizar nem
#  no Desfazer geral, e um nao mexe no outro. O "destravar/ativar/instalar" volta
#  ao padrao de fabrica (nao depende de ledger). Com -Modo Mostrar, so preve.
# ===========================================================================
if ($Acao) {
    $prever = ($Modo -eq 'Mostrar')
    function RegSet($Path, $Name, $Value, $Tipo = 'DWord') {
        if ($prever) { Write-Log "definir $Path\$Name = $Value" 'MOSTRAR'; return }
        try {
            if (-not (Test-Path $Path)) { New-Item -Path $Path -Force | Out-Null }
            New-ItemProperty -Path $Path -Name $Name -Value $Value -PropertyType $Tipo -Force -ErrorAction Stop | Out-Null
            Write-Log "OK $Path\$Name = $Value" 'OK'
        } catch { Write-Log "falha $Path\$Name : $($_.Exception.Message)" 'AVISO' }
    }
    function RegDel($Path, $Name) {
        if ($prever) { Write-Log "remover $Path\$Name (se existir)" 'MOSTRAR'; return }
        if (Test-Path $Path) { Remove-ItemProperty -Path $Path -Name $Name -Force -ErrorAction SilentlyContinue; Write-Log "removido $Path\$Name" 'OK' }
    }
    function SvcSet($Nome, $Inicio) {
        $sv = Get-Service -Name $Nome -ErrorAction SilentlyContinue
        if (-not $sv) { return }
        if ($prever) { Write-Log "servico $Nome -> $Inicio" 'MOSTRAR'; return }
        try {
            if ($Inicio -eq 'Disabled') { Stop-Service $Nome -Force -ErrorAction SilentlyContinue }
            Set-Service -Name $Nome -StartupType $Inicio -ErrorAction Stop
            if ($Inicio -eq 'Automatic') { Start-Service $Nome -ErrorAction SilentlyContinue }
            Write-Log "servico $Nome -> $Inicio" 'OK'
        } catch { Write-Log "servico $Nome : $($_.Exception.Message)" 'AVISO' }
    }
    function TarSet($Caminho, $Nome, $Ligar) {
        try {
            $t = Get-ScheduledTask -TaskPath $Caminho -TaskName $Nome -ErrorAction SilentlyContinue
            if (-not $t) { return }
            $acaoTxt = if ($Ligar) { 'ligar' } else { 'desligar' }
            $acaoPass = if ($Ligar) { 'ligada' } else { 'desligada' }
            if ($prever) { Write-Log "$acaoTxt tarefa $Caminho$Nome" 'MOSTRAR'; return }
            if ($Ligar) { Enable-ScheduledTask -TaskPath $Caminho -TaskName $Nome -ErrorAction Stop | Out-Null }
            else { Disable-ScheduledTask -TaskPath $Caminho -TaskName $Nome -ErrorAction Stop | Out-Null }
            Write-Log "tarefa $Nome $acaoPass" 'OK'
        } catch {}
    }
    $tarefasWU = @(
        @('\Microsoft\Windows\WindowsUpdate\', 'Scheduled Start'),
        @('\Microsoft\Windows\UpdateOrchestrator\', 'Schedule Scan'),
        @('\Microsoft\Windows\UpdateOrchestrator\', 'Schedule Scan Static Task'),
        @('\Microsoft\Windows\UpdateOrchestrator\', 'UpdateModelTask'),
        @('\Microsoft\Windows\InstallService\', 'ScanForUpdates'),
        @('\Microsoft\Windows\InstallService\', 'ScanForUpdatesAsUser')
    )
    $au = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
    $wu = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
    $dp = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender'
    $base = ${env:ProgramFiles(x86)}; if (-not $base) { $base = 'C:\Program Files (x86)' }
    $edgeExe = Join-Path $base 'Microsoft\Edge\Application\msedge.exe'

    switch ($Acao) {

        'Estado' {
            $upd = $false
            $swu = Get-Service wuauserv -ErrorAction SilentlyContinue
            if ($swu -and "$($swu.StartType)" -eq 'Disabled') { $upd = $true }
            if ((Get-ItemProperty $au -Name NoAutoUpdate -ErrorAction SilentlyContinue).NoAutoUpdate -eq 1) { $upd = $true }
            $defOff = $false
            $swd = Get-Service WinDefend -ErrorAction SilentlyContinue
            if ((Get-ItemProperty $dp -Name DisableAntiSpyware -ErrorAction SilentlyContinue).DisableAntiSpyware -eq 1) { $defOff = $true }
            if ($swd -and $swd.Status -ne 'Running') { $defOff = $true }
            if (Get-ScheduledTask -TaskName 'defendnot' -ErrorAction SilentlyContinue) { $defOff = $true }
            Write-Output ('ESTADO ' + (([pscustomobject]@{ UpdateTravado = [bool]$upd; DefenderOff = [bool]$defOff; EdgeInstalado = [bool](Test-Path $edgeExe) } | ConvertTo-Json -Compress)))
            exit 0
        }

        'TravarUpdate' {
            Write-Log "Travando o Windows Update" 'TITULO'
            RegSet $au 'NoAutoUpdate' 1
            RegSet $au 'AUOptions' 1
            RegSet $wu 'DoNotConnectToWindowsUpdateInternetLocations' 1
            RegSet $wu 'SetDisableUXWUAccess' 1
            SvcSet 'wuauserv' 'Disabled'
            SvcSet 'UsoSvc' 'Disabled'
            RegSet 'HKLM:\SYSTEM\CurrentControlSet\Services\WaaSMedicSvc' 'Start' 4
            foreach ($t in $tarefasWU) { TarSet $t[0] $t[1] $false }
            if (-not $prever) { Write-Log "Windows Update travado." 'OK' }
            exit 0
        }

        'DestravarUpdate' {
            Write-Log "Destravando o Windows Update (voltando ao padrao)" 'TITULO'
            RegDel $au 'NoAutoUpdate'
            RegDel $au 'AUOptions'
            RegDel $wu 'DoNotConnectToWindowsUpdateInternetLocations'
            RegDel $wu 'SetDisableUXWUAccess'
            RegSet 'HKLM:\SYSTEM\CurrentControlSet\Services\WaaSMedicSvc' 'Start' 3
            SvcSet 'wuauserv' 'Manual'
            SvcSet 'UsoSvc' 'Automatic'
            foreach ($t in $tarefasWU) { TarSet $t[0] $t[1] $true }
            if (-not $prever) { Write-Log "Windows Update religado." 'OK' }
            exit 0
        }

        'DesativarDefender' {
            Write-Log "Desativando o Windows Defender" 'TITULO'
            if ($prever) { Write-Log "(previa) tentaria defendnot; plano B: politicas do Defender" 'MOSTRAR'; exit 0 }
            $okDN = $false
            $svcWD = Get-Service WinDefend -ErrorAction SilentlyContinue
            $polAtual = (Get-ItemProperty $dp -Name DisableAntiSpyware -ErrorAction SilentlyContinue).DisableAntiSpyware
            $defenderJaOff = (($svcWD -and $svcWD.Status -ne 'Running') -or $polAtual -eq 1)
            $wsc = Get-Service wscsvc -ErrorAction SilentlyContinue
            $wscOk = ($wsc -and $wsc.Status -eq 'Running')
            if ($defenderJaOff) { Write-Log "Defender ja esta desativado; defendnot dispensado." 'OK' }
            elseif (-not $wscOk) { Write-Log "Central de Seguranca indisponivel: indo direto ao Plano B." 'AVISO' }
            else {
                try {
                    $rel = Invoke-RestMethod -Uri 'https://api.github.com/repos/es3n1n/defendnot/releases/latest' -Headers @{ 'User-Agent' = 'otimizador' } -ErrorAction Stop
                    $asset = $rel.assets | Where-Object { $_.name -eq "$Arq.zip" } | Select-Object -First 1
                    if (-not $asset) { throw "release $($rel.tag_name) sem versao para $Arq" }
                    if ($ConfirmarDownload -or $SimTudo) {
                        $dndir = Join-Path $BaseDir 'defendnot'; New-Item -ItemType Directory -Path $dndir -Force | Out-Null
                        $dest = Join-Path $dndir $asset.name
                        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $dest -UseBasicParsing -ErrorAction Stop
                        if (-not (Test-Path $dest)) { throw "o arquivo baixado sumiu (o Defender costuma apagar)" }
                        Expand-Archive -Path $dest -DestinationPath (Join-Path $dndir $Arq) -Force
                        $loader = Find-DefendnotLoader $dndir
                        if (-not $loader) { throw "o defendnot-loader.exe nao apareceu" }
                        $res = Invoke-DefendnotLoader $loader.FullName
                        if ($res.TimedOut) { throw "o defendnot travou e foi encerrado" }
                        if ($res.ExitCode -ne 0 -or $res.Output -match 'success:\s*false' -or $res.Output -match 'not available') { throw "nao registrou (codigo $($res.ExitCode))" }
                        Write-Log "defendnot executado. O Defender se desliga sozinho (reinicie)." 'OK'
                        $okDN = $true
                    } else { Write-Log "download do defendnot nao confirmado." 'AVISO' }
                } catch { Write-Log "defendnot falhou: $($_.Exception.Message)" 'AVISO' }
            }
            if (-not $okDN) {
                Write-Log "Plano B: politicas do Defender." 'AVISO'
                RegSet $dp 'DisableAntiSpyware' 1
                RegSet "$dp\Real-Time Protection" 'DisableRealtimeMonitoring' 1
                RegSet 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' 'EnableSmartScreen' 0
                try { Set-MpPreference -DisableRealtimeMonitoring $true -ErrorAction SilentlyContinue } catch {}
                $wdPos = Get-Service WinDefend -ErrorAction SilentlyContinue
                if ($wdPos -and $wdPos.Status -eq 'Running') {
                    Write-Log "Se nao cair, desligue a Protecao contra Violacao na Seguranca do Windows e repita." 'AVISO'
                    exit 1
                }
                else { Write-Log "Politicas aplicadas; Defender desativado (confirme ao reiniciar)." 'OK' }
            }
            exit 0
        }

        'AtivarDefender' {
            Write-Log "Reativando o Windows Defender" 'TITULO'
            if ($prever) { Write-Log "(previa) defendnot --disable, removeria politicas e religaria servicos" 'MOSTRAR'; exit 0 }
            $dn = Find-DefendnotLoader (Join-Path $BaseDir 'defendnot')
            if ($dn) { try { & $dn.FullName --disable --silent 2>&1 | Out-Null } catch {} }
            schtasks /Delete /TN 'defendnot' /F 2>&1 | Out-Null
            RegDel $dp 'DisableAntiSpyware'
            RegDel "$dp\Real-Time Protection" 'DisableRealtimeMonitoring'
            RegDel 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' 'EnableSmartScreen'
            try { Set-MpPreference -DisableRealtimeMonitoring $false -ErrorAction SilentlyContinue } catch {}
            foreach ($s in 'WinDefend', 'WdNisSvc', 'Sense', 'SecurityHealthService', 'wscsvc') { SvcSet $s 'Automatic' }
            Write-Log "Defender religado. Reinicie e confira a Seguranca do Windows." 'OK'
            exit 0
        }

        'RemoverEdge' {
            Write-Log "Desinstalando o Microsoft Edge" 'TITULO'
            if ($prever) { Write-Log "(previa) rodaria o setup.exe do Edge com --uninstall --force-uninstall" 'MOSTRAR'; exit 0 }
            RegSet 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdateDev' 'AllowUninstall' 1
            $setup = Get-ChildItem (Join-Path $base 'Microsoft\Edge\Application\*\Installer\setup.exe') -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($setup) {
                & $setup.FullName --uninstall --system-level --force-uninstall --verbose-logging 2>&1 | Out-Null
                Start-Sleep 2
                if (Test-Path $edgeExe) { Write-Log "O Windows bloqueou a desinstalacao do Edge neste build (melhor esforco)." 'AVISO'; exit 1 }
                else { Write-Log "Edge desinstalado." 'OK' }
            } else { Write-Log "Instalador do Edge nao encontrado; nada feito." 'AVISO'; exit 1 }
            exit 0
        }

        'InstalarEdge' {
            Write-Log "Reinstalando o Microsoft Edge" 'TITULO'
            if ($prever) { Write-Log "(previa) instalaria o Edge pelo winget (Microsoft.Edge)" 'MOSTRAR'; exit 0 }
            $wg = Get-Command winget -ErrorAction SilentlyContinue
            if ($wg) { & winget install --id Microsoft.Edge -e --accept-source-agreements --accept-package-agreements --silent 2>&1 | Out-Null }
            if (Test-Path $edgeExe) { Write-Log "Edge instalado." 'OK' }
            else {
                try {
                    $tmp = Join-Path $env:TEMP 'MicrosoftEdgeSetup.exe'
                    Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/?linkid=2109047&Channel=Stable&language=pt-br' -OutFile $tmp -UseBasicParsing -ErrorAction Stop
                    Start-Process $tmp -ArgumentList '/silent /install' -Wait -ErrorAction SilentlyContinue
                    if (Test-Path $edgeExe) { Write-Log "Edge instalado pelo instalador oficial." 'OK' } else { Write-Log "Instalador rodou, mas o Edge nao apareceu ainda." 'AVISO'; exit 1 }
                } catch { Write-Log "nao consegui reinstalar o Edge automaticamente: $($_.Exception.Message)" 'AVISO'; exit 1 }
            }
            exit 0
        }

        'LimparApps' {
            Write-Log "Removendo os apps marcados (independente da otimizacao)" 'TITULO'
            if ($cfg -and ($cfg.PSObject.Properties.Name -contains 'Apps')) { $lista = @($cfg.Apps) } else { $lista = @() }
            if ($lista.Count -eq 0) { Write-Log "Nenhum app marcado: nada a remover." 'AVISO'; exit 0 }
            if ($prever) {
                foreach ($p in $lista) { Write-Log "removeria os pacotes que casam com '$p' (os protegidos do Windows nunca saem)" 'MOSTRAR' }
                exit 0
            }
            foreach ($p in $lista) {
                Get-AppxPackage -AllUsers "*$p*" -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch $ProtegidosApps } | ForEach-Object {
                    try {
                        Remove-AppxPackage -Package $_.PackageFullName -AllUsers -ErrorAction Stop
                        Write-Log "removido: $($_.Name)" 'OK'
                    } catch {
                        Write-Log "falha ao remover $($_.Name): $($_.Exception.Message)" 'AVISO'
                    }
                }
                Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like "*$p*" -and $_.DisplayName -notmatch $ProtegidosApps } | ForEach-Object {
                    Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue | Out-Null
                }
            }
            Write-Log "Apps removidos. Voltam pela Microsoft Store se precisar." 'OK'
            exit 0
        }

        'RepararRede' {
            Write-Log "Reparo profundo de rede (preserva Firewall e IP fixo/DNS)" 'TITULO'
            if ($prever) {
                Write-Log "apagaria regra StopThrottling e sobras SizReqBuf/IRPStackSize" 'MOSTRAR'
                Write-Log "executaria route -f, netsh winsock reset e netsh int ip reset" 'MOSTRAR'
                Write-Log "executaria ipconfig /release, /renew e /flushdns" 'MOSTRAR'
                exit 0
            }
            & netsh.exe advfirewall firewall delete rule name="StopThrottling" 2>&1 | Out-Null
            RegDel 'HKLM:\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters' 'SizReqBuf'
            RegDel 'HKLM:\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters' 'IRPStackSize'
            Write-Log "limpando rotas, Winsock e pilha TCP/IP..." 'INFO'
            & route.exe -f 2>&1 | Out-Null
            & netsh.exe winsock reset 2>&1 | Out-Null
            & netsh.exe int ip reset 2>&1 | Out-Null
            & ipconfig.exe /release 2>&1 | Out-Null
            & ipconfig.exe /renew 2>&1 | Out-Null
            & ipconfig.exe /flushdns 2>&1 | Out-Null
            Write-Log "Reparo profundo de rede concluido. Reinicie o PC para finalizar." 'OK'
            exit 0
        }

        'DiagnosticarViVe' {
            $amb = Get-ViVeAmbiente
            $receitas = @()
            foreach ($r in (Get-ViVeCatalogoEmbutido)) {
                $jaNativo = ($r.NativeFromBuild -gt 0 -and $amb.Build -ge $r.NativeFromBuild)
                $motivo = ''
                $aplicavel = $true
                if ($amb.Canal -eq 'Win10') { $aplicavel = $false; $motivo = 'Exclusivo do Windows 11' }
                elseif ($amb.Canal -eq 'Experimental') { $aplicavel = $false; $motivo = 'Canal Experimental: somente leitura/resgate' }
                elseif ($jaNativo) { $aplicavel = $false; $motivo = 'Ja nativo nesta build' }
                elseif ($amb.Build -lt $r.MinBuild -or ($r.MaxBuild -gt 0 -and $amb.Build -gt $r.MaxBuild)) { $aplicavel = $false; $motivo = "Requer build $($r.MinBuild)..$($r.MaxBuild)" }
                elseif ($r.MinUbr -gt 0 -and $amb.Build -eq $r.MinBuild -and $amb.Ubr -lt $r.MinUbr) { $aplicavel = $false; $motivo = "Requer UBR $($r.MinUbr)+" }
                elseif ($r.MaxUbr -gt 0 -and $amb.Build -eq $r.MaxBuild -and $amb.Ubr -gt $r.MaxUbr) { $aplicavel = $false; $motivo = "Aposentado acima de UBR $($r.MaxUbr)" }
                elseif ($r.RequerBateria -and -not $amb.TemBateria) { $aplicavel = $false; $motivo = 'Apenas dispositivos com bateria' }
                elseif ($r.ConflitaMenuClassico -and $amb.MenuClassicoAtivo) { $aplicavel = $false; $motivo = 'Conflita com menu classico ativo' }
                $receitas += [pscustomobject]@{
                    Id        = $r.Id
                    Grupo     = $r.Grupo
                    Ids       = [object[]]$r.Ids
                    PrereqIds = [object[]]$r.PrereqIds
                    Risco     = $r.Risco
                    Aplicavel = [bool]$aplicavel
                    JaNativo  = [bool]$jaNativo
                    Motivo    = $motivo
                }
            }
            $blIds = @($script:ViVeBlacklist.Keys | ForEach-Object { [int64]$_ } | Sort-Object)
            $payload = [pscustomobject]@{
                Ambiente     = $amb
                Receitas     = [object[]]$receitas
                BlacklistIds = [object[]]$blIds
            }
            Write-Output ('VIVE_ESTADO ' + ($payload | ConvertTo-Json -Depth 6 -Compress))
            exit 0
        }

        'AplicarCfrOficial' {
            Write-Log "Pilar 1 — Destrave Oficial da Microsoft (CFR)" 'TITULO'
            $amb = Get-ViVeAmbiente
            if ($amb.Build -lt 22000) {
                Write-Log "Bloqueado: o Destrave Oficial CFR exige Windows 11 (build atual: $($amb.Build))." 'ERRO'
                exit 2
            }
            $ligarCi = $true
            $ligarTe = $true
            if ($cfg -and ($cfg.PSObject.Properties.Name -contains 'CfrOficial') -and $null -ne $cfg.CfrOficial) {
                if ($cfg.CfrOficial.PSObject.Properties.Name -contains 'ContinuousInnovation') { $ligarCi = [bool]$cfg.CfrOficial.ContinuousInnovation }
                if ($cfg.CfrOficial.PSObject.Properties.Name -contains 'TempEnterpriseControl') { $ligarTe = [bool]$cfg.CfrOficial.TempEnterpriseControl }
            }
            $uxPath = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'
            $wuPath = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
            if ($ligarCi) { Set-Reg $uxPath 'IsContinuousInnovationOptedIn' 1 }
            else { Set-Reg $uxPath 'IsContinuousInnovationOptedIn' 0 }
            if ($ligarTe) { Set-Reg $wuPath 'AllowTemporaryEnterpriseFeatureControl' 1 }
            else { Remove-Reg $wuPath 'AllowTemporaryEnterpriseFeatureControl' }
            if (-not $prever) {
                Save-Ledger
                if ($amb.UpdateTravado) {
                    Write-Log "AVISO: o Windows Update esta travado. Destrave o Update para receber novos pacotes CFR da Microsoft." 'AVISO'
                }
                Write-Log "Preferencias oficiais da Microsoft salvas e registradas no Desfazer." 'OK'
            }
            exit 0
        }

        'AplicarViVe' {
            Write-Log "Pilar 2 — Aplicacao Blindada de Feature IDs (ViVeTool)" 'TITULO'
            $amb = Get-ViVeAmbiente
            if ($amb.Build -lt 22000) {
                Write-Log "Bloqueado (Lei #8): ViVeTool e exclusivo do Windows 11 (build atual: $($amb.Build))." 'ERRO'
                exit 2
            }
            if ($amb.Canal -eq 'Experimental') {
                Write-Log "Bloqueado (Politica de Canal): canal Experimental ($($amb.Build)) permite apenas leitura e resgate." 'ERRO'
                exit 2
            }
            if (-not ($cfg -and ($cfg.PSObject.Properties.Name -contains 'ViVe') -and $null -ne $cfg.ViVe)) {
                Write-Log "Configuracao ViVe ausente em -Config." 'ERRO'
                exit 2
            }
            $vCfg = $cfg.ViVe
            $op = if ($vCfg.PSObject.Properties.Name -contains 'Action' -and $vCfg.Action) { "$($vCfg.Action)".ToLowerInvariant() } else { 'enable' }
            if ($op -notin @('enable','reset')) {
                Write-Log "Bloqueado (Lei #6): operacao '$op' nao permitida (use apenas 'enable' ou 'reset')." 'ERRO'
                exit 2
            }
            $store = if ($vCfg.PSObject.Properties.Name -contains 'Store' -and $vCfg.Store) { "$($vCfg.Store)".ToLowerInvariant() } else { 'runtime' }
            if ($store -notin @('runtime','both')) {
                Write-Log "Modo de armazenamento invalido: '$store' (use 'runtime' ou 'both')." 'ERRO'
                exit 2
            }
            $idsBrutos = @()
            if ($vCfg.PSObject.Properties.Name -contains 'Ids' -and $null -ne $vCfg.Ids) { $idsBrutos = @($vCfg.Ids) }
            if ($idsBrutos.Count -eq 0) {
                Write-Log "Nenhum Feature ID informado." 'ERRO'
                exit 2
            }
            $idsValidos = @()
            foreach ($item in $idsBrutos) {
                $chk = Test-ViVeIdPermitido "$item"
                if (-not $chk.Ok) {
                    Write-Log $chk.Motivo 'ERRO'
                    exit 2
                }
                if ($idsValidos -notcontains $chk.Id) { $idsValidos += $chk.Id }
            }
            $limiteIds = if ($amb.Canal -eq 'Beta') { 3 } else { 20 }
            if ($idsValidos.Count -gt $limiteIds) {
                Write-Log "Bloqueado: maximo de $limiteIds IDs por execucao no canal $($amb.Canal) (recebido: $($idsValidos.Count))." 'ERRO'
                exit 2
            }

            if ($prever) {
                Write-Log "Build $($amb.Build).$($amb.Ubr) ($($amb.Canal)) | Operacao=$op | Store=$store | IDs=$($idsValidos -join ', ')" 'MOSTRAR'
                Write-Log "Criaria Ponto de Restauracao, backup exclusivo de Overrides\8 e $($script:ViVeResgateBat)" 'MOSTRAR'
                foreach ($fid in $idsValidos) {
                    $cmdPrev = if ($op -eq 'enable') { "/enable /id:$fid /priority:user /store:$store" } else { "/reset /id:$fid /priority:user /store:both" }
                    Write-Log "ViVeTool.exe $cmdPrev" 'MOSTRAR'
                }
                exit 0
            }

            try { $viveExe = Install-ViVeToolSeguro } catch { Write-Log $_.Exception.Message 'ERRO'; exit 1 }

            # Lei #11: checagem LKG / BootStat.dat antes da primeira escrita
            if ($amb.DiagTrackDesligado -and -not $amb.BootStatExiste) {
                Write-Log "AVISO (Lei #11): DiagTrack desligado e BootStat.dat ausente; ViVeTool v0.3.4 criara BootStat se necessario." 'AVISO'
            }
            $lkg = Invoke-ViVeTool -Exe $viveExe -Argumentos '/lkgstatus'
            if (-not $lkg.Ok -or $lkg.Output -match '(?i)RollbackPending|Corrupt|Failed') {
                Write-Log "Abortado (Lei #11): estado LKG instavel ou RollbackPending ($($lkg.Output))." 'ERRO'
                exit 1
            }

            # Lei #12: Defesa em 4 camadas obrigatoria antes de gravar qualquer flag
            try { Backup-ViVeSeguranca -Amb $amb } catch { Write-Log "Abortado antes de alterar flags: $($_.Exception.Message)" 'ERRO'; exit 1 }

            $falhas = 0
            foreach ($fid in $idsValidos) {
                $argLinha = if ($op -eq 'enable') { "/enable /id:$fid /priority:user /store:$store" } else { "/reset /id:$fid /priority:user /store:both" }
                $res = Invoke-ViVeTool -Exe $viveExe -Argumentos $argLinha -ExigirSucesso
                if ($res.Ok) {
                    if ($op -eq 'enable' -and -not (Test-NoLedger 'vive' "vive:$fid")) {
                        $script:Ledger += [pscustomobject]@{ Tipo='vive'; Chave="vive:$fid"; FeatureId=$fid; Store=$store }
                    }
                    Write-Log "OK ViVeTool $argLinha" 'OK'
                } else {
                    $falhas++
                    Write-Log "FALHA ViVeTool ($argLinha): $($res.Output)" 'ERRO'
                }
            }
            Save-Ledger
            if ($falhas -gt 0) {
                Write-Log "Concluido com $falhas falha(s). Backup em $($script:ViVeBackupDir) e resgate em $($script:ViVeResgateBat)." 'AVISO'
                exit 1
            }
            $msgFinal = if ($store -eq 'runtime') { "IDs aplicados em memoria (runtime). Ao reiniciar o Windows volta ao padrao." } else { "IDs aplicados em Overrides\8 (User). Reinicie para efetivar. Resgate WinRE pronto em $($script:ViVeResgateBat)." }
            Write-Log $msgFinal 'OK'
            exit 0
        }

        'ResetarViVe' {
            Write-Log "Reset Seguro ViVeTool (preserva Overrides\4, KIR e LastKnownGood)" 'TITULO'
            $modoReset = 'ledger'
            if ($cfg -and ($cfg.PSObject.Properties.Name -contains 'ViVe') -and $null -ne $cfg.ViVe -and ($cfg.ViVe.PSObject.Properties.Name -contains 'ResetMode') -and $cfg.ViVe.ResetMode) {
                $modoReset = "$($cfg.ViVe.ResetMode)".ToLowerInvariant()
            }
            if ($modoReset -notin @('ledger','user_all')) { $modoReset = 'ledger' }
            $amb = Get-ViVeAmbiente

            if ($prever) {
                if ($modoReset -eq 'ledger') { Write-Log "Reverteria $($amb.LedgerViVeIds.Count) ID(s) do ledger via /reset /priority:user" 'MOSTRAR' }
                else { Write-Log "Exportaria backup e limparia APENAS HKLM\...\FeatureManagement\Overrides\8 (preservando Overrides\4)" 'MOSTRAR' }
                exit 0
            }

            if ($modoReset -eq 'ledger') {
                $idsLedger = @($amb.LedgerViVeIds)
                if ($idsLedger.Count -eq 0) {
                    Write-Log "Nenhum ID ViVe registrado no ledger para reverter." 'OK'
                    exit 0
                }
                $viveExe = Get-ViVeToolExe
                if (-not $viveExe) {
                    try { $viveExe = Install-ViVeToolSeguro } catch { Write-Log $_.Exception.Message 'ERRO'; exit 1 }
                }
                $falhas = 0
                foreach ($fid in $idsLedger) {
                    $res = Invoke-ViVeTool -Exe $viveExe -Argumentos "/reset /id:$fid /priority:user /store:both" -ExigirSucesso
                    if ($res.Ok) { Write-Log "Revertido ID $fid (/reset /priority:user)" 'OK' }
                    else { $falhas++; Write-Log "Falha ao reverter ID ${fid}: $($res.Output)" 'AVISO' }
                }
                $script:Ledger = @($script:Ledger | Where-Object { $_.Tipo -ne 'vive' })
                Save-Ledger
                if ($falhas -gt 0) { exit 1 }
                Write-Log "Reset cirurgico pelo ledger concluido. Reinicie o PC." 'OK'
                exit 0
            } else {
                try { Backup-ViVeSeguranca -Amb $amb } catch { Write-Log "Abortado: $($_.Exception.Message)" 'ERRO'; exit 1 }
                $ov8Ps = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8'
                if (Test-Path $ov8Ps) {
                    Remove-Item -Path $ov8Ps -Recurse -Force -ErrorAction Stop
                    New-Item -Path $ov8Ps -Force -ErrorAction SilentlyContinue | Out-Null
                }
                $script:Ledger = @($script:Ledger | Where-Object { $_.Tipo -ne 'vive' })
                Save-Ledger
                Write-Log "Reset seguro concluido: APENAS Overrides\8 (User) limpo. Overrides\4 e LastKnownGood intactos. Reinicie o PC." 'OK'
                exit 0
            }
        }

        'RepararShellViVe' {
            Write-Log "Reparando Shell do Windows (Win+V, Notificacoes, Iniciar e Explorer)" 'TITULO'
            if ($prever) {
                Write-Log "Restauraria Win+V (EnableClipboardHistory=1, cbdhsvc), WpnService/TextInput e reiniciaria Explorer/Shell" 'MOSTRAR'
                exit 0
            }
            RegDel 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' 'AllowClipboardHistory'
            RegDel 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\System' 'AllowClipboardHistory'
            RegSet 'HKCU:\Software\Microsoft\Clipboard' 'EnableClipboardHistory' 1
            foreach ($s in @('cbdhsvc','WpnService','TextInputManagementService')) {
                $sv = Get-Service -Name $s -ErrorAction SilentlyContinue
                if ($sv -and "$($sv.StartType)" -eq 'Disabled') { SvcSet $s 'Manual' }
            }
            foreach ($proc in @('TextInputHost','ShellExperienceHost','StartMenuExperienceHost')) {
                Get-Process -Name $proc -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            }
            try {
                Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
                Start-Sleep -Milliseconds 800
                if (-not (Get-Process -Name explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
            } catch {}
            Write-Log "Shell do Windows reparado e reiniciado com seguranca." 'OK'
            exit 0
        }
    }
    exit 0
}

# ===========================================================================
#  MODO DESFAZER
# ===========================================================================
if ($desfazendo) {
    if (-not (Test-Path $LedgerFile)) {
        Write-Log "Nada para desfazer: $LedgerFile nao existe." 'ERRO'
        if (-not $SemPausa) { Read-Host "ENTER para sair" }; exit 1
    }
    Write-Log "Revertendo pelo ledger ($($script:Ledger.Count) itens)..." 'TITULO'
    New-PSDrive -Name HKCR -PSProvider Registry -Root HKEY_CLASSES_ROOT -ErrorAction SilentlyContinue | Out-Null
    foreach ($e in $script:Ledger) {
        switch ($e.Tipo) {
            'reg' {
                if ($e.Existia) {
                    try {
                        if (-not (Test-Path $e.Path)) { New-Item -Path $e.Path -Force | Out-Null }
                        if ($e.Name -eq '(default)') { Set-Item -Path $e.Path -Value $e.ValorAntigo -ErrorAction Stop }
                        else { New-ItemProperty -Path $e.Path -Name $e.Name -Value $e.ValorAntigo -PropertyType $e.TipoAntigo -Force -ErrorAction Stop | Out-Null }
                        Write-Log "restaurado $($e.Chave) = $($e.ValorAntigo)" 'OK'
                    } catch { Write-Log "falha restaurar $($e.Chave): $($_.Exception.Message)" 'AVISO' }
                } else {
                    if ($e.Name -eq '(default)') {
                        if (Test-Path $e.Path) { try { (Get-Item $e.Path).OpenSubKey('', $true).DeleteValue('', $false) } catch {} }
                    } else {
                        Remove-ItemProperty -Path $e.Path -Name $e.Name -Force -ErrorAction SilentlyContinue
                    }
                    Write-Log "removido (era criado) $($e.Chave)" 'OK'
                }
            }
            'svc' {
                $ini = switch ($e.InicioAntigo) { 'Auto' {'Automatic'} 'Automatic' {'Automatic'} 'Manual' {'Manual'} 'Disabled' {'Disabled'} default {'Manual'} }
                try { Set-Service -Name $e.Nome -StartupType $ini -ErrorAction Stop; Write-Log "servico $($e.Nome) -> $ini" 'OK' } catch {}
            }
            'task' {
                if ($e.EstadoAntigo -eq 'Disabled') {
                    Write-Log "tarefa mantida desativada (ja estava assim): $($e.Nome)" 'INFO'
                } else {
                    try { Enable-ScheduledTask -TaskPath $e.Caminho -TaskName $e.Nome -ErrorAction SilentlyContinue | Out-Null; Write-Log "tarefa reativada $($e.Nome)" 'OK' } catch {}
                }
            }
            'defendnot' {
                Write-Log "Revertendo Defender (defendnot)..." 'AVISO'
                $dn = Find-DefendnotLoader (Join-Path $BaseDir 'defendnot')
                # --silent: sem janela de console e sem "pressione uma tecla" no fim (senao o Desfazer fica parado)
                if ($dn) { try { & $dn.FullName --disable --silent 2>&1 | Out-Null } catch {} }
                schtasks /Delete /TN 'defendnot' /F 2>&1 | Out-Null
                foreach ($s in 'WinDefend','WdNisSvc','Sense') { Set-Service -Name $s -StartupType Automatic -ErrorAction SilentlyContinue }
                Write-Log "Reinicie e verifique a Seguranca do Windows (pode precisar religar na interface)." 'AVISO'
            }
            'mmagent' { try { Enable-MMAgent -MemoryCompression -ErrorAction SilentlyContinue; Write-Log "compressao de memoria religada" 'OK' } catch {} }
            'apps'    {
                if ($e.Chave -like '*WebExperience*') { Write-Log "Widgets removidos: para ter de volta, instale o Windows Web Experience Pack pela Microsoft Store." 'AVISO' }
                else { Write-Log "App removido: $($e.Chave) (reinstale pela Microsoft Store se precisar)" 'AVISO' }
            }
            'vive'    {
                $viveExe = Get-ViVeToolExe
                if ($viveExe) {
                    $resV = Invoke-ViVeTool -Exe $viveExe -Argumentos "/reset /id:$($e.FeatureId) /priority:user /store:both" -ExigirSucesso
                    if ($resV.Ok) { Write-Log "feature ViVe revertida: $($e.FeatureId) (/reset /priority:user)" 'OK' }
                    else { Write-Log "falha ao reverter feature ViVe $($e.FeatureId): $($resV.Output)" 'AVISO' }
                } else {
                    Write-Log "ViVeTool.exe ausente para reverter ID $($e.FeatureId); use -Acao ResetarViVe ou $($script:ViVeResgateBat)." 'AVISO'
                }
            }
        }
    }
    Write-Log "Desfazer concluido. Reinicie o PC. O ponto de restauracao tambem continua disponivel." 'TITULO'
    if (-not $SemPausa) { Read-Host "ENTER para sair" }
    exit 0
}

# ===========================================================================
#  MODOS MOSTRAR / APLICAR
# ===========================================================================

# ---------------------------------------------------------------------------
# 4. Ponto de restauracao (so Aplicar)
# ---------------------------------------------------------------------------
Write-Log "[1] Ponto de restauracao e backup" 'TITULO'
if ($aplicando) {
    try {
        Enable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction SilentlyContinue
        Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore' 'SystemRestorePointCreationFrequency' 0 -Type DWord -Force -ErrorAction SilentlyContinue
        Checkpoint-Computer -Description "Antes_Otimizador_$Stamp" -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop
        Write-Log "Ponto de restauracao criado." 'OK'
    } catch { Write-Log "Ponto de restauracao nao criado (pode haver um recente): $($_.Exception.Message)" 'AVISO' }
    & bcdedit.exe /export (Join-Path $RunDir 'BCD-backup') 2>&1 | Out-Null
    & reg.exe export 'HKLM\SYSTEM\CurrentControlSet\Services' (Join-Path $RunDir 'Services-backup.reg') /y 2>&1 | Out-Null
    Write-Log "Backup de BCD e Services salvo em $RunDir" 'OK'
} else { Write-Log "criaria ponto de restauracao + backup de BCD/Services" 'MOSTRAR' }

# ---------------------------------------------------------------------------
# 5. Limpar restos de ajustes antigos ruins (mitos que quebram)
# ---------------------------------------------------------------------------
Write-Log "[2] Limpando restos de ajustes antigos (mitos/quebras)" 'TITULO'
if ($Modo -eq 'Mostrar') { Write-Log "apagaria regra de firewall StopThrottling e chaves TCP/memoria da era XP" 'MOSTRAR' }
else {
    & netsh.exe advfirewall firewall delete rule name="StopThrottling" 2>&1 | Out-Null
    Write-Log "regra de firewall StopThrottling removida (se existia)" 'OK'
}
$memOld = 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management'
foreach ($n in 'SecondLevelDataCache','ThirdLevelDataCache','IoPageLockLimit','SystemPages','LargeSystemCache') { Remove-Reg $memOld $n }
$tcpOld = 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters'
foreach ($n in 'TcpWindowSize','GlobalMaxTcpWindowSize','MTU','MSS','Tcp1323Opts','TcpMaxDataRetransmissions') { Remove-Reg $tcpOld $n }
# restos que quebram internet / medidor de dados
Remove-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\Ndu' 'Start'  # volta ao padrao mais abaixo? nao: so remove override ruim
Set-Reg  'HKLM:\SYSTEM\CurrentControlSet\Services\NlaSvc\Parameters\Internet' 'EnableActiveProbing' 1 'DWord'
# timers de boot: remove os valores-mito, volta ao dinamico (padrao, melhor no 26H2)
if ($Modo -ne 'Mostrar') {
    & bcdedit.exe /deletevalue useplatformclock 2>&1 | Out-Null
    & bcdedit.exe /deletevalue useplatformtick  2>&1 | Out-Null
    & bcdedit.exe /deletevalue tscsyncpolicy    2>&1 | Out-Null
    & bcdedit.exe /set disabledynamictick no    2>&1 | Out-Null
    Write-Log "timers de boot devolvidos ao padrao dinamico" 'OK'
} else { Write-Log "removeria useplatformclock/tick e devolveria dynamictick ao padrao" 'MOSTRAR' }

# ---------------------------------------------------------------------------
# 6. IA do Windows (Recall, Click to Do, Copilot, Paint/Notepad AI)
# ---------------------------------------------------------------------------
Write-Log "[3] Desligando IA do Windows (Recall, Copilot, Click to Do)" 'TITULO'
if ($aplicando) {
    try {
        $r = Get-WindowsOptionalFeature -Online -FeatureName 'Recall' -ErrorAction SilentlyContinue
        if ($r -and $r.State -ne 'DisabledWithPayloadRemoved') {
            Disable-WindowsOptionalFeature -Online -FeatureName 'Recall' -Remove -NoRestart -ErrorAction SilentlyContinue | Out-Null
            Write-Log "componente Recall removido da imagem" 'OK'
        }
    } catch {}
} else { Write-Log "removeria o componente Recall (Disable-WindowsOptionalFeature)" 'MOSTRAR' }
$ai = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'
$aiU = 'HKCU:\Software\Policies\Microsoft\Windows\WindowsAI'
Set-Reg $ai  'DisableAIDataAnalysis' 1; Set-Reg $aiU 'DisableAIDataAnalysis' 1
Set-Reg $ai  'AllowRecallEnablement' 0
Set-Reg $ai  'TurnOffSavingSnapshots' 1
Set-Reg $ai  'DisableClickToDo' 1; Set-Reg $aiU 'DisableClickToDo' 1
Set-Reg $ai  'RemoveMicrosoftCopilotApp' 1; Set-Reg $aiU 'RemoveMicrosoftCopilotApp' 1
Set-Reg $ai  'DisableSettingsAgent' 1   # agente de IA na busca das Configuracoes (26H2)
Set-Reg 'HKCU:\Software\Policies\Microsoft\Windows\WindowsCopilot' 'TurnOffWindowsCopilot' 1
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot' 'TurnOffWindowsCopilot' 1
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'ShowCopilotButton' 0
$paint = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint'
foreach ($n in 'DisableCocreator','DisableGenerativeFill','DisableImageCreator') { Set-Reg $paint $n 1 }
Set-Reg 'HKLM:\SOFTWARE\Policies\WindowsNotepad' 'DisableAIFeatures' 1
Set-Svc 'WSAIFabricSvc' 'Manual'   # servico de IA; Manual (nao Disabled) para nao quebrar nada

# ---------------------------------------------------------------------------
# 7. Telemetria, propaganda e sugestoes
# ---------------------------------------------------------------------------
Write-Log "[4] Telemetria, propaganda e sugestoes" 'TITULO'
$dc = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection'
Set-Reg $dc 'AllowTelemetry' 0; Set-Reg $dc 'MaxTelemetryAllowed' 0; Set-Reg $dc 'DoNotShowFeedbackNotifications' 1
$cc = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent'
Set-Reg $cc 'DisableWindowsConsumerFeatures' 1; Set-Reg $cc 'DisableSoftLanding' 1
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo' 'DisabledByGroupPolicy' 1
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo' 'Enabled' 0
$cdm = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager'
foreach ($n in 'ContentDeliveryAllowed','OemPreInstalledAppsEnabled','PreInstalledAppsEnabled','SilentInstalledAppsEnabled','SystemPaneSuggestionsEnabled','SoftLandingEnabled','SubscribedContent-338388Enabled','SubscribedContent-338389Enabled','SubscribedContent-338393Enabled','SubscribedContent-353694Enabled','SubscribedContent-353696Enabled','SubscribedContent-353698Enabled') { Set-Reg $cdm $n 0 }
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'Start_IrisRecommendations' 0
# Bing/web na pesquisa (Search LOCAL continua funcionando)
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Search' 'BingSearchEnabled' 0
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Search' 'CortanaConsent' 0
Set-Reg 'HKCU:\Software\Policies\Microsoft\Windows\Explorer' 'DisableSearchBoxSuggestions' 1
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search' 'DisableWebSearch' 1
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search' 'ConnectedSearchUseWeb' 0
# Otimizacao de Entrega (P2P) e sem reinicio com usuario logado (Update CONTINUA ativo)
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization' 'DODownloadMode' 0
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' 'NoAutoRebootWithLoggedOnUsers' 1
# Tarefas agendadas de telemetria
$tasks = @(
  @('\Microsoft\Windows\Application Experience\','Microsoft Compatibility Appraiser'),
  @('\Microsoft\Windows\Application Experience\','ProgramDataUpdater'),
  @('\Microsoft\Windows\Application Experience\','StartupAppTask'),
  @('\Microsoft\Windows\Autochk\','Proxy'),
  @('\Microsoft\Windows\Customer Experience Improvement Program\','Consolidator'),
  @('\Microsoft\Windows\Customer Experience Improvement Program\','UsbCeip'),
  @('\Microsoft\Windows\Feedback\Siuf\','DmClient'),
  @('\Microsoft\Windows\Feedback\Siuf\','DmClientOnScenarioDownload'),
  @('\Microsoft\Windows\Windows Error Reporting\','QueueReporting'),
  @('\Microsoft\Windows\Application Experience\','PcaPatchDbTask'),
  @('\Microsoft\Windows\DiskDiagnostic\','Microsoft-Windows-DiskDiagnosticDataCollector'),
  @('\Microsoft\Windows\Maps\','MapsUpdateTask'),
  @('\Microsoft\Windows\Maps\','MapsToastTask')
)
foreach ($t in $tasks) { Disable-Tarefa $t[0] $t[1] }

# ---------------------------------------------------------------------------
# 8. Servicos de telemetria/lixo -> Manual (reversivel, nao quebra)
# ---------------------------------------------------------------------------
Write-Log "[5] Servicos de telemetria e lixo -> Manual" 'TITULO'
# Protegidos (impressao, Store, Update, Busca, conta Microsoft): o modo de inicio deles NAO muda.
# So religa o que um otimizador antigo DESATIVOU, e desfaz o que a versao antiga deste script forcava
# (6 para Automatico e 4 do Update para Manual), voltando ao valor original guardado no ledger.
# Assim AppXSvc e ClipSVC, que o Windows protege ("acesso negado"), nem sao tocados a toa.
$religar = [ordered]@{ 'Spooler'='Automatic'; 'PrintNotify'='Manual'; 'WSearch'='Automatic'; 'AppXSvc'='Manual'; 'ClipSVC'='Manual'
                       'wlidsvc'='Manual'; 'wuauserv'='Manual'; 'UsoSvc'='Automatic'; 'BITS'='Automatic'; 'CryptSvc'='Automatic' }
foreach ($s in $religar.Keys) {
    $sv = Get-Service -Name $s -ErrorAction SilentlyContinue
    if (-not $sv) { continue }
    $e = @($script:Ledger | Where-Object { $_.Tipo -eq 'svc' -and $_.Nome -eq $s }) | Select-Object -First 1
    $orig = switch ("$($e.InicioAntigo)") { 'Auto' { 'Automatic' } 'Automatic' { 'Automatic' } 'Manual' { 'Manual' } default { '' } }
    $agora = "$($sv.StartType)"
    if ($agora -eq 'Disabled') { Set-Svc $s $(if ($orig) { $orig } else { $religar[$s] }) }
    elseif ($orig -and $agora -ne $orig) { Set-Svc $s $orig }
}
# Xbox 100% funcionando: NAO desativa nada de Xbox (decisao do usuario)
# Lixo seguro -> Manual
foreach ($s in 'DiagTrack','dmwappushservice','diagnosticshub.standardcollector.service','diagsvc','WerSvc','MapsBroker','RetailDemo','RemoteRegistry','Fax','wisvc','WMPNetworkSvc') { Set-Svc $s 'Manual' }

# ---------------------------------------------------------------------------
# 9. Energia (Desempenho Maximo, sem economia USB/PCIe, hibernacao)
# ---------------------------------------------------------------------------
Write-Log "[6] Energia e desempenho" 'TITULO'
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Power\PowerThrottling' 'PowerThrottlingOff' 1
if (-not $ehNotebook) {
    Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Power' 'HibernateEnabled' 0
    Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power' 'HiberbootEnabled' 0   # inicializacao rapida off
    if ($aplicando) { & powercfg.exe /hibernate off 2>&1 | Out-Null }
} else { Write-Log "notebook: hibernacao mantida" 'AVISO' }
if ($aplicando) {
    $ult = powercfg /list | Select-String 'Desempenho M|Ultimate Performance' | Select-Object -First 1
    $guid = $null
    if ($ult -and "$ult" -match '([a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12})') { $guid = $matches[1] }
    else { $d = powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 2>&1; if ("$d" -match '([a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12})') { $guid = $matches[1] } }
    if ($guid) {
        powercfg /setactive $guid 2>&1 | Out-Null
        powercfg -setacvalueindex $guid 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0 2>&1 | Out-Null  # USB suspend off
        powercfg -setacvalueindex $guid 501a4d13-42af-4429-9fd1-a8218c268e20 ee12f906-d277-404b-b6da-e5fa1a576df5 0 2>&1 | Out-Null  # PCIe ASPM off
        powercfg /setactive $guid 2>&1 | Out-Null
        Write-Log "plano Desempenho Maximo ativo; economia USB/PCIe desligada" 'OK'
    }
} else { Write-Log "ativaria Desempenho Maximo e desligaria economia USB/PCIe" 'MOSTRAR' }

# ---------------------------------------------------------------------------
# 10. VBS / Integridade de Memoria OFF (registro; NAO mexe no hypervisor)
# ---------------------------------------------------------------------------
Write-Log "[7] VBS / Integridade de Memoria OFF (virtualizacao preservada)" 'TITULO'
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard' 'EnableVirtualizationBasedSecurity' 0
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity' 'Enabled' 0
Write-Log "hypervisor NAO foi tocado (WSL2/Docker/emuladores seguem funcionando)" 'AVISO'

# ---------------------------------------------------------------------------
# 11. GPU e jogos (HAGS, Game Mode; Game Bar/gravacao preservada)
# ---------------------------------------------------------------------------
Write-Log "[8] GPU e jogos" 'TITULO'
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers' 'HwSchMode' 2   # HAGS
Set-Reg 'HKCU:\Software\Microsoft\GameBar' 'AutoGameModeEnabled' 1
Set-Reg 'HKCU:\Software\Microsoft\GameBar' 'AllowAutoGameMode' 1
# Game Bar e gravacao manual (Win+G / Win+Alt+R) PRESERVADAS; desliga so a gravacao passiva
Set-Reg 'HKCU:\System\GameConfigStore' 'GameDVR_Enabled' 1
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR' 'AppCaptureEnabled' 1
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR' 'HistoricalCaptureEnabled' 0
# "Otimizacoes para jogos em janela" (Configuracoes > Tela > Graficos). O valor real e um texto
# DirectXUserGlobalSettings = "SwapEffectUpgradeEnable=1;" (um DWORD solto com esse nome nao faz nada)
$dxK = 'HKCU:\Software\Microsoft\DirectX\UserGlobalSettings'
$dxAtual = (Get-ItemProperty -Path $dxK -Name 'DirectXUserGlobalSettings' -ErrorAction SilentlyContinue).DirectXUserGlobalSettings
$dxNovo = @(("$dxAtual" -split ';') | Where-Object { $_ -and $_ -notmatch '^SwapEffectUpgradeEnable=' }) + 'SwapEffectUpgradeEnable=1'
Set-Reg $dxK 'DirectXUserGlobalSettings' (($dxNovo -join ';') + ';') 'String'
# GPU: mais folga antes do Windows "reiniciar" o driver de video (padrao 2s)
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers' 'TdrDelay' 10
# MMCSS: 10% reservado ao segundo plano (padrao 20; 0 vira 20, por isso 10) e sem limite de rede
$mm = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile'
Set-Reg $mm 'SystemResponsiveness' 10
Set-Reg $mm 'NetworkThrottlingIndex' -1   # -1 = 0xFFFFFFFF (desligado)
# ULPS da AMD (se existir) para a GPU nao dormir sob carga
if ($aplicando) {
    Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue | ForEach-Object {
        if (Get-ItemProperty -Path $_.PSPath -Name 'EnableUlps' -ErrorAction SilentlyContinue) { Set-Reg $_.PSPath 'EnableUlps' 0 }
    }
}

# ---------------------------------------------------------------------------
# 12. Memoria / SSD (so o que tem efeito real e nao quebra)
# ---------------------------------------------------------------------------
Write-Log "[9] Memoria e SSD" 'TITULO'
$svcHost = [int64]($RamKB + 1048576); if ($svcHost -gt 4294967295) { $svcHost = 4294967295 }
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control' 'SvcHostSplitThresholdInKB' $svcHost   # menos processos svchost
$fs = 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem'
Set-Reg $fs 'NtfsDisable8dot3NameCreation' 1
Set-Reg $fs 'NtfsDisableLastAccessUpdate' 1
Set-Reg $fs 'NtfsMemoryUsage' 2   # = fsutil behavior set memoryusage 2 (mais cache do NTFS)
if ($aplicando) {
    & fsutil.exe behavior set disabledeletenotify 0 2>&1 | Out-Null   # garante TRIM ligado
    if ($ehSSD -and $RamGB -ge 16) {
        Stop-Service SysMain -Force -ErrorAction SilentlyContinue
        Set-Svc 'SysMain' 'Disabled'
        Write-Log "SSD + ${RamGB}GB: SysMain desativado" 'OK'
    } else { Write-Log "SysMain mantido (SSD=$ehSSD RAM=${RamGB}GB)" 'AVISO' }
    if ($RamGB -ge 32) {
        if (-not (Test-NoLedger 'mmagent' 'MemoryCompression')) { $script:Ledger += [pscustomobject]@{ Tipo='mmagent'; Chave='MemoryCompression' } }
        Disable-MMAgent -MemoryCompression -ErrorAction SilentlyContinue
        Write-Log "compressao de memoria desligada (>=32GB)" 'OK'
    } else { Write-Log "compressao de memoria mantida (<32GB ou GPU integrada usa RAM)" 'AVISO' }
} else { Write-Log "SvcHost ajustado; SysMain/compressao conforme hardware; TRIM garantido" 'MOSTRAR' }

# ---------------------------------------------------------------------------
# 13. Rede (sem mitos; otimizacao segura baseada em PC-Tuning/Atlas/ReviOS)
# ---------------------------------------------------------------------------
Write-Log "[10] Rede" 'TITULO'
# Remove sobras antigas de otimizadores de rede (servidor de arquivos / era XP)
Remove-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters' 'SizReqBuf'
Remove-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters' 'IRPStackSize'
if ($aplicando) {
    & netsh.exe int tcp set global autotuninglevel=normal 2>&1 | Out-Null   # NAO limita fibra
    & netsh.exe int tcp set global rss=enabled 2>&1 | Out-Null
    & netsh.exe int tcp set global rsc=disabled 2>&1 | Out-Null
    Get-NetAdapter -Physical -ErrorAction SilentlyContinue | ForEach-Object {
        $ad = $_.Name
        Disable-NetAdapterPowerManagement -Name $ad -NoRestart -ErrorAction SilentlyContinue
        # Desliga Energy-Efficient Ethernet (EEE) / Green Ethernet (maior causa real de picos de ping)
        Get-NetAdapterAdvancedProperty -Name $ad -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -match 'Energy[- ]Efficient|Green Ethernet|Power Saving|Ultra Low Power' -or $_.RegistryKeyword -match 'EEE|GreenEthernet|EnableGreenEthernet|PowerSavingMode' } |
            ForEach-Object {
                Set-NetAdapterAdvancedProperty -Name $ad -DisplayName $_.DisplayName -RegistryValue 0 -NoRestart -ErrorAction SilentlyContinue
            }
    }
    & ipconfig.exe /flushdns 2>&1 | Out-Null
    Write-Log "autotuning=normal, rss on, rsc off, EEE/economia de energia off, DNS limpo" 'OK'
} else { Write-Log "autotuning normal, rss on, rsc off, EEE/economia da placa off, flushdns e limpeza de sobras" 'MOSTRAR' }
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Psched' 'NonBestEffortLimit' 0

# ---------------------------------------------------------------------------
# 14. Interface e aparencia (decisoes do usuario)
# ---------------------------------------------------------------------------
Write-Log "[11] Interface e aparencia" 'TITULO'
Set-Reg 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Serialize' 'StartupDelayInMSec' 0
Set-Reg 'HKCU:\Control Panel\Desktop' 'MenuShowDelay' '0' 'String'
Set-Reg 'HKCU:\Control Panel\Desktop' 'WaitToKillAppTimeout' '2000' 'String'
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control' 'WaitToKillServiceTimeout' '2000' 'String'
# aceleracao do mouse OFF (decisao do usuario)
Set-Reg 'HKCU:\Control Panel\Mouse' 'MouseSpeed' '0' 'String'
Set-Reg 'HKCU:\Control Panel\Mouse' 'MouseThreshold1' '0' 'String'
Set-Reg 'HKCU:\Control Panel\Mouse' 'MouseThreshold2' '0' 'String'
# atalhos de acessibilidade (5x Shift etc) OFF
foreach ($k in 'StickyKeys','ToggleKeys','Keyboard Response','MouseKeys') { Set-Reg "HKCU:\Control Panel\Accessibility\$k" 'Flags' '0' 'String' }
# Explorer abre em "Este Computador", sem Visao de Tarefas, sem Widgets
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'LaunchTo' 1
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'ShowTaskViewButton' 0
# Widgets: o Windows bloqueia TaskbarDa e a politica Dsh para scripts (driver UCPD: "operacao nao
# autorizada"). Os Widgets saem pela remocao do pacote, na etapa de bloatware (como o WinUtil faz).
# mostra extensao dos arquivos; sem propaganda de OneDrive dentro do Explorer
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'HideFileExt' 0
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' 'ShowSyncProviderNotifications' 0
# garantia do Win+V (historico da area de transferencia): tira bloqueios antigos e liga o historico
Remove-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' 'AllowClipboardHistory'
Remove-Reg 'HKCU:\Software\Policies\Microsoft\Windows\System' 'AllowClipboardHistory'
Set-Reg 'HKCU:\Software\Microsoft\Clipboard' 'EnableClipboardHistory' 1
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\cbdhsvc' 'Start' 3   # padrao (Manual)
# menu de contexto: mantem o NOVO do Windows 11 (decisao do usuario) -> nada a fazer
# apps em segundo plano off
Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications' 'GlobalUserDisabled' 1
# atalho "Otimizar Unidades" no clique direito do disco
if ($aplicando) {
    New-PSDrive -Name HKCR -PSProvider Registry -Root HKEY_CLASSES_ROOT -ErrorAction SilentlyContinue | Out-Null
    Set-Reg 'HKCR:\Drive\shell\Otimizar Unidades' 'Icon' 'dfrgui.exe' 'String'
    Set-Reg 'HKCR:\Drive\shell\Otimizar Unidades\command' '(default)' 'dfrgui.exe' 'String'
}

# ---------------------------------------------------------------------------
# 15. Edge (mantido, sem rodar escondido)
# ---------------------------------------------------------------------------
Write-Log "[12] Edge sem segundo plano" 'TITULO'
$edge = 'HKLM:\SOFTWARE\Policies\Microsoft\Edge'
foreach ($n in 'BackgroundModeEnabled','StartupBoostEnabled','HubsSidebarEnabled','EdgeShoppingAssistantEnabled','ShowRecommendationsEnabled','CopilotPageContext','CopilotCDPPageContext','PersonalizationReportingEnabled','DiagnosticData') { Set-Reg $edge $n 0 }

# ---------------------------------------------------------------------------
# 16. OneDrive (desinstala e bloqueia resync) + BitLocker auto OFF
# ---------------------------------------------------------------------------
Write-Log "[13] OneDrive e criptografia automatica" 'TITULO'
if ($aplicando) {
    Stop-Process -Name OneDrive -Force -ErrorAction SilentlyContinue
    $od = if (Test-Path "$env:SystemRoot\SysWOW64\OneDriveSetup.exe") { "$env:SystemRoot\SysWOW64\OneDriveSetup.exe" } elseif (Test-Path "$env:SystemRoot\System32\OneDriveSetup.exe") { "$env:SystemRoot\System32\OneDriveSetup.exe" } else { $null }
    if ($od) { Start-Process $od -ArgumentList '/uninstall' -NoNewWindow -Wait -ErrorAction SilentlyContinue }
    Write-Log "OneDrive desinstalado (pastas do usuario intactas)" 'OK'
} else { Write-Log "desinstalaria o OneDrive (sem apagar suas pastas)" 'MOSTRAR' }
Set-Reg 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\OneDrive' 'DisableFileSyncNGSC' 1
Set-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\BitLocker' 'PreventDeviceEncryption' 1

# ---------------------------------------------------------------------------
# 17. Debloat (lista EXPLICITA; nunca toca nos protegidos)
# ---------------------------------------------------------------------------
Write-Log "[14] Removendo bloatware (lista explicita)" 'TITULO'
# PROTEGIDO DURO: nunca removivel, nem se a config pedir (frameworks, codecs, impressao,
# Store base e nucleo do shell). Edge, Loja, Paint, Notepad, Calculadora, Captura, Fotos,
# players, Camera, Xbox e Terminal NAO estao aqui: o usuario pode marca-los para remover.
$manter = $ProtegidosApps
# Lista padrao de bloatware (usada quando o script roda pelo .bat, sem config do app).
# Mantem alinhada com o catalogo do app (.exe), usando nomes especificos para evitar falso positivo.
$remover = @('Clipchamp','BingNews','BingWeather','Microsoft.BingFinance','Microsoft.BingSports','Microsoft.BingSearch','DevHome','GetHelp','Getstarted','MicrosoftOfficeHub','MicrosoftTeams','MSTeams','People','PowerAutomate','QuickAssist','SkypeApp','SolitaireCollection','Todos','WindowsAlarms','WindowsFeedbackHub','WindowsMaps','WindowsSoundRecorder','YourPhone','CrossDevice','Microsoft.MixedReality.Portal','Microsoft.Microsoft3DViewer','Paint','Microsoft.Wallet','Disney','PrimeVideo','Netflix','LinkedIn','Spotify','MicrosoftCorporationII.MicrosoftFamily','Copilot','Microsoft.StartExperiencesApp','WindowsTerminal','WindowsCamera','ZuneVideo','MicrosoftStickyNotes','Microsoft.WindowsCommunicationsApps','Microsoft.Whiteboard','Microsoft.MicrosoftJournal','Microsoft.549981C3F5F10','Microsoft.Office.OneNote','Microsoft.Messaging','BytedancePte.Ltd.TikTok','Facebook.Instagram','Facebook.Facebook','king.com.CandyCrush','king.com.BubbleWitch')
# O app manda a lista escolhida por PC; sem ela, fica o padrao acima.
if ($cfg -and ($cfg.PSObject.Properties.Name -contains 'Apps')) { $remover = @($cfg.Apps) }
if ($aplicando) {
    foreach ($p in $remover) {
        Get-AppxPackage -AllUsers "*$p*" -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch $manter } | ForEach-Object {
            try {
                Remove-AppxPackage -Package $_.PackageFullName -AllUsers -ErrorAction Stop
                if (-not (Test-NoLedger 'apps' $_.Name)) { $script:Ledger += [pscustomobject]@{ Tipo='apps'; Chave=$_.Name } }
                Write-Log "removido: $($_.Name)" 'OK'
            } catch {
                Write-Log "falha ao remover $($_.Name): $($_.Exception.Message)" 'AVISO'
            }
        }
        Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like "*$p*" -and $_.DisplayName -notmatch $manter } | ForEach-Object {
            Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue | Out-Null
        }
    }
    # Widgets: so o pacote MicrosoftWindows.Client.WebExperience. Os outros MicrosoftWindows.Client.*
    # ficam (sao o menu Iniciar e a barra de tarefas). Volta pela Store: "Windows Web Experience Pack".
    Get-AppxPackage -AllUsers -Name 'MicrosoftWindows.Client.WebExperience' -ErrorAction SilentlyContinue | ForEach-Object {
        $pkg = $_
        # fecha o que roda de dentro do pacote (no 26H2 e o WidgetBoard), senao a remocao pode falhar
        if ($pkg.InstallLocation) {
            Get-Process -ErrorAction SilentlyContinue |
                Where-Object { $_.Path -and $_.Path.StartsWith($pkg.InstallLocation, [StringComparison]::OrdinalIgnoreCase) } |
                Stop-Process -Force -ErrorAction SilentlyContinue
        }
        try {
            Remove-AppxPackage -Package $pkg.PackageFullName -AllUsers -ErrorAction Stop
            if (-not (Test-NoLedger 'apps' $pkg.Name)) { $script:Ledger += [pscustomobject]@{ Tipo='apps'; Chave=$pkg.Name } }
            Write-Log "removido: Widgets ($($pkg.Name))" 'OK'
        } catch { Write-Log "Widgets nao removidos: $($_.Exception.Message)" 'AVISO' }
    }
    Write-Log "debloat concluido (protegidos intactos)" 'OK'
} else { Write-Log "removeria: $($remover -join ', '), Widgets" 'MOSTRAR' }

# ---------------------------------------------------------------------------
# 18. Fim
# ---------------------------------------------------------------------------
if ($aplicando) { Save-Ledger }
Write-Log "CONCLUIDO ($Modo)." 'TITULO'
if ($aplicando) {
    Write-Log "Ledger de desfazer: $LedgerFile" 'OK'
    Write-Log "Para reverter: rode o Otimizador-Windows.bat e escolha Desfazer (ou -Modo Desfazer)." 'OK'
    Write-Log "REINICIE o computador para aplicar tudo." 'AVISO'
}
if (-not $SemPausa) { Read-Host "ENTER para sair" }
