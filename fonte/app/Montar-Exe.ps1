# Monta o Otimizador-Windows.exe (um unico arquivo, portatil).
# Compila com o csc.exe que ja vem no Windows (.NET Framework 4.8). Nao baixa nada.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File Montar-Exe.ps1
$ErrorActionPreference = 'Stop'
$app   = $PSScriptRoot
$proj  = Split-Path (Split-Path $app -Parent) -Parent   # ...\otimizador-windows
$ps1   = Join-Path $proj 'fonte\Otimizador-Windows.ps1'
$xaml  = Join-Path $app 'Janela.xaml'
$exe   = Join-Path $proj 'Otimizador-Windows.exe'

# 1. acha o compilador C# do Framework (64-bit de preferencia)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "csc.exe nao encontrado. O .NET Framework 4.x faz parte do Windows; algo esta fora do lugar." }

# 2. garante o script embutido, o logo e o icone (preserva icone.ico customizado se ja existir)
if (-not (Test-Path $ps1)) { throw "Script PowerShell nao encontrado: $ps1" }
$icone = Join-Path $app 'icone.ico'
$logoPng = Join-Path $app 'logo.png'
if (-not (Test-Path $icone) -or (Get-Item $icone).Length -lt 4096) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $app 'Gerar-Icone.ps1') | Write-Host
}

# 3. referencias do WPF + WMI (todas ja presentes no Windows)
$wpf = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"
if (-not (Test-Path $wpf)) { $wpf = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\WPF" }
$refs = @(
    "$wpf\PresentationFramework.dll",
    "$wpf\PresentationCore.dll",
    "$wpf\WindowsBase.dll",
    "System.Xaml.dll",
    "System.Management.dll",
    "System.dll",
    "System.Core.dll",
    "System.Xml.dll"
)

# Arquivo de resposta: evita qualquer problema com espacos no caminho "D:\Claud IA".
# Cada opcao numa linha; caminhos entre aspas.
$linhas = New-Object Collections.Generic.List[string]
$linhas.Add('/nologo')
$linhas.Add('/target:winexe')
$linhas.Add('/platform:anycpu')
$linhas.Add('/optimize+')
$linhas.Add('/warn:1')
$linhas.Add('/codepage:65001')   # fontes .cs em UTF-8 sem BOM (acentos das mensagens)
$linhas.Add('/out:"' + $exe + '"')
$linhas.Add('/win32manifest:"' + (Join-Path $app 'app.manifest') + '"')
$linhas.Add('/win32icon:"' + $icone + '"')
$linhas.Add('/resource:"' + $ps1 + '",Script.ps1')
$linhas.Add('/resource:"' + $xaml + '",Janela.xaml')
if (Test-Path $logoPng) { $linhas.Add('/resource:"' + $logoPng + '",Logo.png') }
foreach ($r in $refs) { $linhas.Add('/reference:"' + $r + '"') }
foreach ($f in Get-ChildItem $app -Filter *.cs) { $linhas.Add('"' + $f.FullName + '"') }

$rsp = Join-Path $app 'build.rsp'
[IO.File]::WriteAllLines($rsp, $linhas, (New-Object Text.UTF8Encoding $false))

Write-Host "Compilando..." -ForegroundColor Cyan
$log = & $csc "@$rsp" 2>&1
$log | Write-Host
Remove-Item $rsp -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)." }
if (-not (Test-Path $icone) -or (Get-Item $icone).Length -lt 2048) { Write-Host "Aviso: icone pequeno demais." -ForegroundColor Yellow }

$kb = [math]::Round((Get-Item $exe).Length / 1KB, 1)
Write-Host "`nGerado: $exe ($kb KB)" -ForegroundColor Green

# 4. copia para a Area de Trabalho
try {
    $desk = [Environment]::GetFolderPath('Desktop')
    Copy-Item $exe (Join-Path $desk 'Otimizador-Windows.exe') -Force
    Write-Host "Copiado para a Area de Trabalho." -ForegroundColor Green
} catch { Write-Host "Nao copiei para a Area de Trabalho: $($_.Exception.Message)" -ForegroundColor Yellow }
