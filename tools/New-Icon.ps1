<#
.SYNOPSIS
  Gera assets/swapwindows.ico (dois quadrados trocando de lugar, com setas).

.DESCRIPTION
  Desenha o ícone com System.Drawing em 16, 24, 32, 48, 64, 128 e 256 px e monta o
  arquivo .ico com imagens PNG (formato aceito do Windows Vista em diante).
  Não precisa de nenhuma dependência além do Windows PowerShell / PowerShell 7 no Windows.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools/New-Icon.ps1
#>
param(
    [string]$Saida = (Join-Path $PSScriptRoot '..\assets\swapwindows.ico')
)

Add-Type -AssemblyName System.Drawing

function New-Frame([int]$tamanho) {
    $bmp = New-Object System.Drawing.Bitmap($tamanho, $tamanho, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [single]$tamanho
    $lado = $s * 0.42
    $raio = $s * 0.08
    $azul = [System.Drawing.Color]::FromArgb(255, 0, 120, 212)
    $laranja = [System.Drawing.Color]::FromArgb(255, 255, 140, 0)

    function Add-Retangulo($grafico, $cor, [single]$x, [single]$y, [single]$l, [single]$r) {
        $caminho = New-Object System.Drawing.Drawing2D.GraphicsPath
        $d = $r * 2
        $caminho.AddArc($x, $y, $d, $d, 180, 90)
        $caminho.AddArc($x + $l - $d, $y, $d, $d, 270, 90)
        $caminho.AddArc($x + $l - $d, $y + $l - $d, $d, $d, 0, 90)
        $caminho.AddArc($x, $y + $l - $d, $d, $d, 90, 90)
        $caminho.CloseFigure()
        $pincel = New-Object System.Drawing.SolidBrush($cor)
        $grafico.FillPath($pincel, $caminho)
        $pincel.Dispose()
        $caminho.Dispose()
    }

    $margem = $s * 0.08
    Add-Retangulo $g $azul $margem $margem $lado $raio
    Add-Retangulo $g $laranja ($s - $margem - $lado) ($s - $margem - $lado) $lado $raio

    if ($tamanho -ge 32) {
        # Duas setas curvas cinza: uma no canto superior direito, outra no inferior esquerdo.
        $espessura = [Math]::Max(2.0, $s * 0.055)
        $caneta = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 90, 90, 90), $espessura)
        $caneta.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $caneta.CustomEndCap = New-Object System.Drawing.Drawing2D.AdjustableArrowCap(3.2, 3.2, $true)

        $arco = $s * 0.40
        $g.DrawArc($caneta, $s * 0.50, $s * 0.10, $arco, $arco, 200, 130)
        $g.DrawArc($caneta, $s * 0.10, $s * 0.50, $arco, $arco, 20, 130)
        $caneta.Dispose()
    }

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$tamanhos = 256, 128, 64, 48, 32, 24, 16
$imagens = foreach ($t in $tamanhos) { , (New-Frame $t) }

$ms = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($ms)
$w.Write([uint16]0)               # reservado
$w.Write([uint16]1)               # tipo: ícone
$w.Write([uint16]$tamanhos.Count) # quantidade de imagens

$deslocamento = 6 + 16 * $tamanhos.Count
for ($i = 0; $i -lt $tamanhos.Count; $i++) {
    $t = $tamanhos[$i]
    $dados = $imagens[$i]
    $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t })))  # largura (0 = 256)
    $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t })))  # altura
    $w.Write([byte]0)             # paleta
    $w.Write([byte]0)             # reservado
    $w.Write([uint16]1)           # planos
    $w.Write([uint16]32)          # bits por pixel
    $w.Write([uint32]$dados.Length)
    $w.Write([uint32]$deslocamento)
    $deslocamento += $dados.Length
}
foreach ($dados in $imagens) { $w.Write($dados) }
$w.Flush()

$destino = [System.IO.Path]::GetFullPath($Saida)
New-Item -ItemType Directory -Force -Path ([System.IO.Path]::GetDirectoryName($destino)) | Out-Null
[System.IO.File]::WriteAllBytes($destino, $ms.ToArray())
Write-Output "Icone gerado: $destino ($($ms.Length) bytes, $($tamanhos.Count) tamanhos)"
