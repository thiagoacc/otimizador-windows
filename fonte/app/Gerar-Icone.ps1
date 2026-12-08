# Gera o icone do app (icone.ico com varios tamanhos) usando System.Drawing.
# Quadrado arredondado com degrade violeta->ciano e um raio branco no meio.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$saida = Join-Path $PSScriptRoot 'icone.ico'
$tam = 16, 24, 32, 48, 64, 128, 256

function New-Png([int]$s) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([Drawing.Color]::Transparent)

    # quadrado arredondado
    $pad = [math]::Max(1, [int]($s * 0.055))
    $raio = [int]($s * 0.24)
    $rect = New-Object Drawing.Rectangle $pad, $pad, ($s - 2 * $pad), ($s - 2 * $pad)
    $gp = New-Object Drawing.Drawing2D.GraphicsPath
    $d = $raio * 2
    $gp.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $gp.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $gp.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $gp.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $gp.CloseFigure()

    $br = New-Object Drawing.Drawing2D.LinearGradientBrush $rect, ([Drawing.Color]::FromArgb(255, 255, 178, 74)), ([Drawing.Color]::FromArgb(255, 255, 90, 60)), 55.0
    $g.FillPath($br, $gp)

    # brilho de cima (leve)
    $topo = New-Object Drawing.Rectangle $rect.X, $rect.Y, $rect.Width, ([int]($rect.Height * 0.5))
    $brT = New-Object Drawing.Drawing2D.LinearGradientBrush $topo, ([Drawing.Color]::FromArgb(70, 255, 255, 255)), ([Drawing.Color]::FromArgb(0, 255, 255, 255)), 90.0
    $g.FillPath($brT, $gp)

    # raio branco
    $cx = $s * 0.5
    $pts = @(
        @(0.56, 0.12), @(0.30, 0.56), @(0.47, 0.56),
        @(0.42, 0.88), @(0.70, 0.42), @(0.52, 0.42)
    ) | ForEach-Object { New-Object Drawing.PointF ([single]($_[0] * $s)), ([single]($_[1] * $s)) }
    $sombra = New-Object Drawing.Drawing2D.GraphicsPath
    $sombra.AddPolygon([Drawing.PointF[]]$pts)
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(70, 20, 10, 60))), $sombra)
    $g.TranslateTransform(-$s * 0.004, -$s * 0.012)
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::White)), $sombra)
    $g.ResetTransform()

    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    return $ms.ToArray()
}

# monta o .ico a mao (cada imagem guardada como PNG; Windows Vista+ aceita)
$pngs = @{}
foreach ($t in $tam) { $pngs[$t] = [byte[]](New-Png $t) }

$bytes = New-Object Collections.Generic.List[byte]
function Add-U16([int]$v) { $bytes.AddRange([byte[]][BitConverter]::GetBytes([uint16]$v)) }
function Add-U32([int64]$v) { $bytes.AddRange([byte[]][BitConverter]::GetBytes([uint32]$v)) }

Add-U16 0; Add-U16 1; Add-U16 $tam.Count            # ICONDIR
$offset = 6 + 16 * $tam.Count
foreach ($t in $tam) {
    $len = $pngs[$t].Length
    $bytes.Add([byte]($(if ($t -ge 256) { 0 } else { $t })))   # largura
    $bytes.Add([byte]($(if ($t -ge 256) { 0 } else { $t })))   # altura
    $bytes.Add([byte]0); $bytes.Add([byte]0)                   # paleta, reservado
    Add-U16 1; Add-U16 32                                      # planos, bits
    Add-U32 $len; Add-U32 $offset
    $offset += $len
}
foreach ($t in $tam) { $bytes.AddRange($pngs[$t]) }
[IO.File]::WriteAllBytes($saida, $bytes.ToArray())
"Icone gerado: $saida ($([math]::Round((Get-Item $saida).Length/1KB,1)) KB, $($tam.Count) tamanhos)"
