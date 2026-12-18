param(
    [string]$AssetsDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

New-Item -ItemType Directory -Path $AssetsDir -Force | Out-Null

function Render-EInkDockBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 256.0
    function RR([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
        $p = New-Object System.Drawing.Drawing2D.GraphicsPath
        $rr = [Math]::Max(0.5, [Math]::Min($r, [Math]::Min($w, $h) / 2.0))
        $d = $rr * 2.0
        $p.AddArc($x, $y, $d, $d, 180, 90)
        $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
        $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
        $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
        $p.CloseFigure()
        return $p
    }

    # Tile background
    $tilePath = RR (14 * $s) (14 * $s) (228 * $s) (228 * $s) (52 * $s)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF($size, $size)),
        [System.Drawing.Color]::FromArgb(255, 32, 37, 44),
        [System.Drawing.Color]::FromArgb(255, 17, 20, 24)
    )
    $g.FillPath($bgBrush, $tilePath)
    $tilePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 64, 73, 86), [Math]::Max(1.0, 5.0 * $s))
    $g.DrawPath($tilePen, $tilePath)
    $tilePen.Dispose(); $bgBrush.Dispose(); $tilePath.Dispose()

    # Screen frame (paper white left + dark slate right)
    $scrPath = RR (44 * $s) (50 * $s) (168 * $s) (122 * $s) (18 * $s)
    $paperBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 246, 246, 243))
    $g.FillPath($paperBrush, $scrPath)

    # Clip to screen interior and fill right half dark
    $state = $g.Save()
    $g.SetClip($scrPath)
    $darkBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 28, 33, 40))
    $g.FillRectangle($darkBrush, [float](128 * $s), [float](48 * $s), [float](90 * $s), [float](128 * $s))
    $darkBrush.Dispose()

    # Crisp ink text lines on left half
    if ($size -ge 24) {
        $inkBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 20, 24, 28))
        $mutedBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 76, 84, 96))
        foreach ($row in @(@(78, 48, $inkBrush), @(104, 48, $inkBrush), @(130, 34, $mutedBrush))) {
            $lp = RR (62 * $s) ($row[0] * $s) ($row[1] * $s) (11 * $s) (5 * $s)
            $g.FillPath($row[2], $lp)
            $lp.Dispose()
        }
        $inkBrush.Dispose(); $mutedBrush.Dispose()
    }

    # Fluent blue orb on right half
    $accBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF([float](144 * $s), [float](88 * $s))),
        (New-Object System.Drawing.PointF([float](194 * $s), [float](138 * $s))),
        [System.Drawing.Color]::FromArgb(255, 96, 205, 255),
        [System.Drawing.Color]::FromArgb(255, 0, 120, 212)
    )
    $g.FillEllipse($accBrush, [float](144 * $s), [float](87 * $s), [float](48 * $s), [float](48 * $s))
    $coreBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 20, 26, 33))
    $g.FillEllipse($coreBrush, [float](159 * $s), [float](102 * $s), [float](18 * $s), [float](18 * $s))
    $coreBrush.Dispose()
    $g.Restore($state)

    $scrPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 14, 17, 20), [Math]::Max(1.0, 5.0 * $s))
    $g.DrawPath($scrPen, $scrPath)
    $scrPen.Dispose(); $paperBrush.Dispose(); $scrPath.Dispose()

    # Dock bar accent underneath (dedicated gradient matching bar bounds)
    $dockPath = RR (82 * $s) (190 * $s) (92 * $s) (15 * $s) (7.5 * $s)
    $dockBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF([float](82 * $s), [float](190 * $s))),
        (New-Object System.Drawing.PointF([float](174 * $s), [float](205 * $s))),
        [System.Drawing.Color]::FromArgb(255, 96, 205, 255),
        [System.Drawing.Color]::FromArgb(255, 0, 120, 212)
    )
    $g.FillPath($dockBrush, $dockPath)
    $dockBrush.Dispose(); $dockPath.Dispose(); $accBrush.Dispose()

    $g.Dispose()
    return $bmp
}

# Save 256px PNG preview
$pngBmp = Render-EInkDockBitmap 256
$pngPath = Join-Path $AssetsDir 'einkdock.png'
$pngBmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBmp.Dispose()

# Build multi-resolution PNG-encoded ICO (16, 24, 32, 48, 64, 256)
$sizes = @(16, 24, 32, 48, 64, 256)
$frames = @()
foreach ($sz in $sizes) {
    $b = Render-EInkDockBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += ,@($sz, $ms.ToArray())
    $ms.Dispose(); $b.Dispose()
}

$icoPath = Join-Path $AssetsDir 'einkdock.ico'
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($out)
$bw.Write([UInt16]0)             # Reserved
$bw.Write([UInt16]1)             # Type = ICO
$bw.Write([UInt16]$frames.Count) # Image count

$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $sz = [int]$f[0]
    $data = [byte[]]$f[1]
    $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
    $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
    $bw.Write([byte]0)           # Palette
    $bw.Write([byte]0)           # Reserved
    $bw.Write([UInt16]1)         # Color planes
    $bw.Write([UInt16]32)        # BPP
    $bw.Write([UInt32]$data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($f in $frames) { $bw.Write([byte[]]$f[1]) }
$bw.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $out.ToArray())
$bw.Dispose(); $out.Dispose()

Write-Output "Generated original icon assets:"
Get-Item -LiteralPath $pngPath, $icoPath | Select-Object FullName, Length | Format-Table -AutoSize
