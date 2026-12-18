param(
    [string]$AssetsDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

New-Item -ItemType Directory -Path $AssetsDir -Force | Out-Null

$masterPath = Join-Path $AssetsDir 'einkdock-calligraphy.png'
if (-not (Test-Path -LiteralPath $masterPath)) {
    throw "Master calligraphy artwork not found: $masterPath"
}

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    if ($d -le 0) {
        $p.AddRectangle((New-Object System.Drawing.RectangleF($x, $y, $w, $h)))
        return $p
    }
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Render-IconFrame {
    param([System.Drawing.Bitmap]$master, [int]$size)

    # Supersample small sizes (4x) for ultra-clean anti-aliased strokes and rounded corners
    $ss = if ($size -le 64) { $size * 4 } else { $size }
    $hi = New-Object System.Drawing.Bitmap($ss, $ss, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($hi)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$ss
    # Slight outer margin on larger sizes; tighter edge-to-edge fill on tiny tray sizes for max legibility
    $pad = if ($size -le 24) { $s * 0.03 } else { $s * 0.055 }
    $tile = $s - ($pad * 2)
    $radius = $tile * 0.22

    $clipPath = New-RoundedRectPath $pad $pad $tile $tile $radius
    $state = $g.Save()
    $g.SetClip($clipPath)

    # Crop gently inward so the bold brush character fills the rounded tile with clean margins
    $cropFrac = if ($size -le 24) { 0.76 } elseif ($size -le 48) { 0.80 } else { 0.84 }
    $srcW = [float]$master.Width * $cropFrac
    $srcH = [float]$master.Height * $cropFrac
    $srcX = ([float]$master.Width - $srcW) * 0.5
    $srcY = ([float]$master.Height - $srcH) * 0.5
    $srcRect = New-Object System.Drawing.RectangleF($srcX, $srcY, $srcW, $srcH)
    $dstRect = New-Object System.Drawing.RectangleF($pad, $pad, $tile, $tile)

    $ia = New-Object System.Drawing.Imaging.ImageAttributes
    $ia.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
    if ($size -le 24) {
        # Boost ink contrast slightly on tiny 16px/24px tray icons so strokes stay razor-sharp
        $c = 1.18
        $t = (1.0 - $c) * 0.5
        $cm = New-Object System.Drawing.Imaging.ColorMatrix
        $cm.Matrix00 = $c; $cm.Matrix11 = $c; $cm.Matrix22 = $c
        $cm.Matrix40 = $t; $cm.Matrix41 = $t; $cm.Matrix42 = $t
        $ia.SetColorMatrix($cm)
    }

    $g.DrawImage($master, [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF($dstRect.Left, $dstRect.Top)),
        (New-Object System.Drawing.PointF($dstRect.Right, $dstRect.Top)),
        (New-Object System.Drawing.PointF($dstRect.Left, $dstRect.Bottom))
    ), $srcRect, [System.Drawing.GraphicsUnit]::Pixel, $ia)
    $ia.Dispose()
    $g.Restore($state)

    # Crisp subtle dark-ink border so the rice-paper tile stands out cleanly on light AND dark taskbars
    $borderAlpha = if ($size -le 32) { 125 } else { 85 }
    $borderWidth = [Math]::Max(1.2, $s * $(if ($size -le 32) { 0.028 } else { 0.014 }))
    $half = $borderWidth * 0.5
    $borderPath = New-RoundedRectPath ($pad + $half) ($pad + $half) ($tile - $borderWidth) ($tile - $borderWidth) ([Math]::Max(1, $radius - $half))
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb($borderAlpha, 28, 30, 34), $borderWidth)
    $g.DrawPath($borderPen, $borderPath)

    $borderPen.Dispose()
    $borderPath.Dispose()
    $clipPath.Dispose()
    $g.Dispose()

    if ($ss -eq $size) {
        return $hi
    }

    $out = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $go = [System.Drawing.Graphics]::FromImage($out)
    $go.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $go.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $go.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $go.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $go.Clear([System.Drawing.Color]::Transparent)
    $go.DrawImage($hi, 0, 0, $size, $size)
    $go.Dispose()
    $hi.Dispose()
    return $out
}

$master = [System.Drawing.Bitmap]::FromFile($masterPath)
try {
    $sizes = @(16, 24, 32, 48, 64, 256)
    $pngBlobs = @()

    foreach ($sz in $sizes) {
        $bmp = Render-IconFrame $master $sz
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bytes = $ms.ToArray()
        $ms.Dispose()
        $pngBlobs += [PSCustomObject]@{ Size = $sz; Bytes = $bytes }

        if ($sz -eq 256) {
            $pngPath = Join-Path $AssetsDir 'einkdock.png'
            $bmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        $bmp.Dispose()
    }
} finally {
    $master.Dispose()
}

# Write standard Vista+ multi-resolution ICO with embedded PNG frames
$icoPath = Join-Path $AssetsDir 'einkdock.ico'
$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$pngBlobs.Count)

    $offset = 6 + (16 * $pngBlobs.Count)
    foreach ($item in $pngBlobs) {
        $dim = if ($item.Size -ge 256) { [byte]0 } else { [byte]$item.Size }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$item.Bytes.Length)
        $bw.Write([UInt32]$offset)
        $offset += $item.Bytes.Length
    }
    foreach ($item in $pngBlobs) {
        $bw.Write($item.Bytes)
    }
} finally {
    $bw.Dispose()
    $fs.Dispose()
}

Get-Item -LiteralPath (Join-Path $AssetsDir 'einkdock.ico'), (Join-Path $AssetsDir 'einkdock.png') |
    Select-Object FullName, Length | Format-Table -AutoSize
