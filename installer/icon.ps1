# Generate the original bell and notification badge at each Windows icon size.
param([Parameter(Mandatory)][string]$OutputFile)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = foreach ($size in $sizes) {
    $bitmap = [Drawing.Bitmap]::new($size, $size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size/64.0, $size/64.0)
    $tile = [Drawing.Drawing2D.GraphicsPath]::new()
    $tile.AddArc(1, 1, 28, 28, 180, 90)
    $tile.AddArc(35, 1, 28, 28, 270, 90)
    $tile.AddArc(35, 35, 28, 28, 0, 90)
    $tile.AddArc(1, 35, 28, 28, 90, 90)
    $tile.CloseFigure()
    $blue = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0, 0, 64, 64),
        [Drawing.Color]::FromArgb(33, 165, 248), [Drawing.Color]::FromArgb(17, 66, 187), [single]65)
    $g.FillPath($blue, $tile)
    $bell = [Drawing.Drawing2D.GraphicsPath]::new()
    $bell.AddBezier(13, 40, 19, 35, 13, 16, 30, 16)
    $bell.AddBezier(30, 16, 47, 16, 41, 35, 47, 40)
    $bell.AddBezier(47, 40, 49, 42, 47, 45, 45, 45)
    $bell.AddLine(45, 45, 15, 45)
    $bell.AddBezier(15, 45, 13, 45, 11, 42, 13, 40)
    $g.FillPath([Drawing.Brushes]::White, $bell)
    $g.FillEllipse([Drawing.Brushes]::White, 26, 12, 8, 8)
    $g.FillPie([Drawing.Brushes]::White, 24, 42, 12, 12, 0, 180)
    $g.FillEllipse($blue, 35, 7, 22, 22)
    $g.FillEllipse([Drawing.Brushes]::Gold, 38, 10, 16, 16)
    $data = [IO.MemoryStream]::new()
    $bitmap.Save($data, [Drawing.Imaging.ImageFormat]::Png)
    [PSCustomObject]@{Size = $size; Bytes = $data.ToArray()}
    foreach ($obj in @($data, $blue, $tile, $bell, $g, $bitmap)) { $obj.Dispose() }
}
$file = [IO.BinaryWriter]::new([IO.File]::Create($OutputFile))
try {
    $file.Write([uint16]0)
    $file.Write([uint16]1)
    $file.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($image in $images) {
        $file.Write([byte]($image.Size % 256))
        $file.Write([byte]($image.Size % 256))
        $file.Write([uint16]0)
        $file.Write([uint16]1)
        $file.Write([uint16]32)
        $file.Write([int]$image.Bytes.Length)
        $file.Write([int]$offset)
        $offset += $image.Bytes.Length
    }
    foreach ($image in $images) { $file.Write([byte[]]$image.Bytes) }
} finally { $file.Dispose() }
