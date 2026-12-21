# Draws the UtCY mark and writes the app icon and the four tray state icons.
# The mark is a U-shaped tunnel whose right arm leaves the tunnel as a direct route.
param([string]$OutDir = "$PSScriptRoot\..\v2rayN\v2rayN\Resources", [string]$PngDir)

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

function New-Mark([int]$size, [string]$top, [string]$bottom, [string]$glyph) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 64.0

    # Rounded tile
    $r = 30 * $s; $m = 1 * $s; $w = $size - 2 * $m
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tile.AddArc($m, $m, $r, $r, 180, 90)
    $tile.AddArc($m + $w - $r, $m, $r, $r, 270, 90)
    $tile.AddArc($m + $w - $r, $m + $w - $r, $r, $r, 0, 90)
    $tile.AddArc($m, $m + $w - $r, $r, $r, 90, 90)
    $tile.CloseFigure()
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.ColorTranslator]::FromHtml($top)), ([System.Drawing.ColorTranslator]::FromHtml($bottom)), 90
    $g.FillPath($fill, $tile)

    # U-shaped tunnel, right arm shorter
    $ink = [System.Drawing.ColorTranslator]::FromHtml($glyph)
    $pen = New-Object System.Drawing.Pen $ink, (8.5 * $s)
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $u = New-Object System.Drawing.Drawing2D.GraphicsPath
    $u.AddLine((20 * $s), (17 * $s), (20 * $s), (34 * $s))
    $u.AddArc((20 * $s), (22 * $s), (24 * $s), (24 * $s), 180, -180)
    $u.AddLine((44 * $s), (34 * $s), (44 * $s), (32 * $s))
    $g.DrawPath($pen, $u)

    # The point that left the tunnel
    $brush = New-Object System.Drawing.SolidBrush $ink
    $d = 10.5 * $s
    $g.FillEllipse($brush, (44 * $s - $d / 2), (17.5 * $s - $d / 2), $d, $d)

    $g.Dispose(); $pen.Dispose(); $brush.Dispose(); $fill.Dispose()
    return $bmp
}

function Save-Ico([string]$path, [string]$top, [string]$bottom, [string]$glyph) {
    $images = foreach ($size in 16, 20, 24, 32, 48, 64, 128, 256) {
        $bmp = New-Mark $size $top $bottom $glyph
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        [pscustomobject]@{ Size = $size; Data = $ms.ToArray() }
    }
    $out = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $out
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($i in $images) {
        $dim = [byte]($i.Size % 256)
        $w.Write($dim); $w.Write($dim); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$i.Data.Length); $w.Write([uint32]$offset)
        $offset += $i.Data.Length
    }
    foreach ($i in $images) { $w.Write([byte[]]$i.Data) }
    $w.Flush()
    [System.IO.File]::WriteAllBytes($path, $out.ToArray())
}

$OutDir = (Resolve-Path $OutDir).Path
Save-Ico "$OutDir\UtCY.ico" '#1FB6CF' '#0B7C93' '#FFFFFF'
# Tray states follow the system proxy mode: cleared, set, unchanged, PAC
Save-Ico "$OutDir\NotifyIcon1.ico" '#6B7A86' '#4A5762' '#FFFFFF'
Save-Ico "$OutDir\NotifyIcon2.ico" '#1FB6CF' '#0B7C93' '#FFFFFF'
Save-Ico "$OutDir\NotifyIcon3.ico" '#3F8F78' '#2B6B59' '#FFFFFF'
Save-Ico "$OutDir\NotifyIcon4.ico" '#D58A2B' '#A86414' '#FFFFFF'

if ($PngDir) {
    $bmp = New-Mark 512 '#1FB6CF' '#0B7C93' '#FFFFFF'
    $bmp.Save("$PngDir\logo.png", [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
$logo = New-Mark 128 '#1FB6CF' '#0B7C93' '#FFFFFF'
$logo.Save("$OutDir\Logo.png", [System.Drawing.Imaging.ImageFormat]::Png)
$logo.Dispose()
Write-Host "Icons written to $OutDir"
