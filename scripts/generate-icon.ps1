<#
.SYNOPSIS
    Generates a crisp multi-resolution Windows icon (assets\PowerGuard.ico) matching the exact
    curved shield + lightning bolt geometry of ui/src/components/BrandLogo.tsx.
    Includes 20x20 and 24x24 sizes for razor-sharp 125%/150% DPI Windows 11 system tray rendering.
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

    # Exact BrandLogo.tsx coordinate space (36x36 viewBox)
    $s = $size / 36.0

    # Shield path: M18 2.5 L31 8.6 V18.8 C31 26.2 25.4 31.4 18 33.8 C10.6 31.4 5 26.2 5 18.8 V8.6 L18 2.5 Z
    $shield = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shield.AddLine([float](18.0 * $s), [float](2.5 * $s),  [float](31.0 * $s), [float](8.6 * $s))
    $shield.AddLine([float](31.0 * $s), [float](8.6 * $s),  [float](31.0 * $s), [float](18.8 * $s))
    $shield.AddBezier(
        [float](31.0 * $s), [float](18.8 * $s),
        [float](31.0 * $s), [float](26.2 * $s),
        [float](25.4 * $s), [float](31.4 * $s),
        [float](18.0 * $s), [float](33.8 * $s)
    )
    $shield.AddBezier(
        [float](18.0 * $s), [float](33.8 * $s),
        [float](10.6 * $s), [float](31.4 * $s),
        [float](5.0 * $s),  [float](26.2 * $s),
        [float](5.0 * $s),  [float](18.8 * $s)
    )
    $shield.AddLine([float](5.0 * $s), [float](18.8 * $s), [float](5.0 * $s), [float](8.6 * $s))
    $shield.CloseFigure()

    # Dark Liquid Glass shield fill (high contrast on both dark & light Windows taskbars)
    $rect = New-Object System.Drawing.RectangleF(0, 0, [float]$size, [float]$size)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 34, 38, 48),
        [System.Drawing.Color]::FromArgb(255, 11, 13, 19),
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical
    )
    $g.FillPath($bgBrush, $shield)
    $bgBrush.Dispose()

    # Specular metallic shield rim matching BrandLogo.tsx gradient stroke
    $rimBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF([float](4 * $s), [float](2 * $s))),
        (New-Object System.Drawing.PointF([float](32 * $s), [float](34 * $s))),
        [System.Drawing.Color]::FromArgb(255, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(210, 200, 204, 214)
    )
    $strokeW = [Math]::Max(1.35, [float](1.75 * $s))
    $rimPen = New-Object System.Drawing.Pen($rimBrush, $strokeW)
    $rimPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($rimPen, $shield)
    $rimPen.Dispose()
    $rimBrush.Dispose()
    $shield.Dispose()

    # Exact BrandLogo.tsx lightning bolt: M19.8 8.8 L12.2 19 H17.6 L16.2 27.2 L23.8 17 H18.4 L19.8 8.8 Z
    $boltPts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF([float](19.8 * $s), [float](8.8 * $s))),
        (New-Object System.Drawing.PointF([float](12.2 * $s), [float](19.0 * $s))),
        (New-Object System.Drawing.PointF([float](17.6 * $s), [float](19.0 * $s))),
        (New-Object System.Drawing.PointF([float](16.2 * $s), [float](27.2 * $s))),
        (New-Object System.Drawing.PointF([float](23.8 * $s), [float](17.0 * $s))),
        (New-Object System.Drawing.PointF([float](18.4 * $s), [float](17.0 * $s)))
    )
    $boltBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF([float](14 * $s), [float](8 * $s))),
        (New-Object System.Drawing.PointF([float](22 * $s), [float](28 * $s))),
        [System.Drawing.Color]::FromArgb(255, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(255, 212, 212, 216)
    )
    $g.FillPolygon($boltBrush, $boltPts)
    $boltBrush.Dispose()

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 20, 24, 32, 48, 64, 256)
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

Write-Host "Generated unified brand icon: $OutputPath ($((Get-Item $OutputPath).Length) bytes)" -ForegroundColor Green
