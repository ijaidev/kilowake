<#
.SYNOPSIS
    Generates a crisp multi-resolution Windows icon (assets\PowerGuard.ico) matching the PowerGuard brand shield.
#>

[CmdletBinding()]
param(
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

if (-not $OutputPath) {
    $root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
    $OutputPath = Join-Path $root 'assets\PowerGuard.ico'
}

$outDir = Split-Path -Parent $OutputPath
if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

function New-BrandBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 64.0

    # Shield polygon matching ui/src/components/BrandLogo.tsx
    $shield = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF([float](32 * $s), [float](5 * $s))),
        (New-Object System.Drawing.PointF([float](55 * $s), [float](14 * $s))),
        (New-Object System.Drawing.PointF([float](55 * $s), [float](31 * $s))),
        (New-Object System.Drawing.PointF([float](49 * $s), [float](46 * $s))),
        (New-Object System.Drawing.PointF([float](32 * $s), [float](59 * $s))),
        (New-Object System.Drawing.PointF([float](15 * $s), [float](46 * $s))),
        (New-Object System.Drawing.PointF([float](9 * $s), [float](31 * $s))),
        (New-Object System.Drawing.PointF([float](9 * $s), [float](14 * $s)))
    )
    $shield.AddPolygon($pts)

    $rect = New-Object System.Drawing.RectangleF(0, 0, [float]$size, [float]$size)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 28, 32, 42),
        [System.Drawing.Color]::FromArgb(255, 10, 12, 17),
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical
    )
    $g.FillPath($bgBrush, $shield)
    $bgBrush.Dispose()

    # Subtle emerald top specular accent
    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse([float](14 * $s), [float](8 * $s), [float](36 * $s), [float](24 * $s))
    $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
    $glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(60, 52, 211, 153)
    $glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 52, 211, 153))
    $g.SetClip($shield)
    $g.FillPath($glowBrush, $glowPath)
    $g.ResetClip()
    $glowBrush.Dispose()
    $glowPath.Dispose()

    # Crisp specular shield rim
    $rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 228, 228, 235), [Math]::Max(1.2, [float](2.2 * $s)))
    $rimPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($rimPen, $shield)
    $rimPen.Dispose()
    $shield.Dispose()

    # Clean precision lightning bolt
    $boltPts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF([float](35.5 * $s), [float](15.5 * $s))),
        (New-Object System.Drawing.PointF([float](21.5 * $s), [float](34.5 * $s))),
        (New-Object System.Drawing.PointF([float](31.0 * $s), [float](34.5 * $s))),
        (New-Object System.Drawing.PointF([float](28.5 * $s), [float](48.5 * $s))),
        (New-Object System.Drawing.PointF([float](42.5 * $s), [float](29.5 * $s))),
        (New-Object System.Drawing.PointF([float](33.0 * $s), [float](29.5 * $s)))
    )
    $boltBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 250, 252))
    $g.FillPolygon($boltBrush, $boltPts)
    $boltBrush.Dispose()

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 256)
$pngBlobs = @()
foreach ($sz in $sizes) {
    $bmp = New-BrandBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBlobs += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Open($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR header
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $data = $pngBlobs[$i]
        $bw.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
        $bw.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$data.Length)
        $bw.Write([UInt32]$offset)
        $offset += $data.Length
    }

    foreach ($data in $pngBlobs) {
        $bw.Write($data)
    }
} finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Host "Generated brand icon: $OutputPath ($((Get-Item $OutputPath).Length) bytes)" -ForegroundColor Green
