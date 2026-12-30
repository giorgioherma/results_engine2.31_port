[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'src\RttiDiffExplorer.Desktop.Wpf\Assets\RTTIDiffExplorer.ico')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = [System.Collections.Generic.List[byte[]]]::new()

foreach ($size in $sizes) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $margin = [Math]::Max(1.0, $size * 0.13)
        $center = $size / 2.0
        $points = @(
            [System.Drawing.PointF]::new($center, $margin),
            [System.Drawing.PointF]::new($size - $margin, $center),
            [System.Drawing.PointF]::new($center, $size - $margin),
            [System.Drawing.PointF]::new($margin, $center)
        )
        $bounds = [System.Drawing.RectangleF]::new($margin, $margin, $size - 2 * $margin, $size - 2 * $margin)
        $fill = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
            $bounds,
            [System.Drawing.Color]::FromArgb(255, 209, 60, 255),
            [System.Drawing.Color]::FromArgb(255, 111, 44, 255),
            45.0)
        $outlineWidth = [Math]::Max(1.0, $size / 28.0)
        $outline = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(230, 246, 240, 255), $outlineWidth)
        try {
            $graphics.FillPolygon($fill, $points)
            if ($size -ge 24) { $graphics.DrawPolygon($outline, $points) }
        }
        finally {
            $fill.Dispose()
            $outline.Dispose()
        }

        $stream = [System.IO.MemoryStream]::new()
        try {
            $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
            $images.Add($stream.ToArray())
        }
        finally { $stream.Dispose() }
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

$parent = Split-Path $OutputPath -Parent
[System.IO.Directory]::CreateDirectory($parent) | Out-Null
$file = [System.IO.FileStream]::new($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$writer = [System.IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + (16 * $images.Count)
    for ($index = 0; $index -lt $images.Count; $index++) {
        $size = $sizes[$index]
        $encodedSize = if ($size -eq 256) { 0 } else { $size }
        $writer.Write([byte]$encodedSize)
        $writer.Write([byte]$encodedSize)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$index].Length)
        $writer.Write([uint32]$offset)
        $offset += $images[$index].Length
    }
    foreach ($image in $images) { $writer.Write($image) }
}
finally {
    $writer.Dispose()
    $file.Dispose()
}

Write-Output "Generated $OutputPath with $($images.Count) embedded sizes."
