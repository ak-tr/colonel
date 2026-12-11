# Renders ../assets/icon.svg and menubar.svg into the app's .ico files in Colonel/Assets, with WPF,
# which comes with Windows. It reads only what those two SVGs use: paths, circles, <use>, transforms,
# a clip path and a mask of shapes over a white rectangle. Only run it after changing the SVGs.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Resolve-Path "$PSScriptRoot\..\.."
$out = "$root\windows\Colonel\Assets"

function Get-Matrix([string]$transform) {
    # SVG applies the rightmost transform first; WPF matrices apply left to right.
    $m = [Windows.Media.Matrix]::Identity
    $parts = [regex]::Matches("$transform", '(\w+)\(([^)]*)\)')
    for ($i = $parts.Count - 1; $i -ge 0; $i--) {
        $n = @($parts[$i].Groups[2].Value -split '[ ,]+' | Where-Object { $_ } | ForEach-Object { [double]$_ })
        switch ($parts[$i].Groups[1].Value) {
            'translate' { $m.Translate($n[0], $(if ($n.Count -gt 1) { $n[1] } else { 0 })) }
            'rotate' { if ($n.Count -gt 1) { $m.RotateAt($n[0], $n[1], $n[2]) } else { $m.Rotate($n[0]) } }
            'scale' { $m.Scale($n[0], $(if ($n.Count -gt 1) { $n[1] } else { $n[0] })) }
        }
    }
    $m
}

function Get-Shape($node, $svg) {
    # A shape's geometry in its parent's space; <use> takes the referenced shape with its own attributes.
    $target = $node
    if ($node.LocalName -eq 'use') {
        $id = $node.GetAttribute('href', 'http://www.w3.org/1999/xlink').TrimStart('#')
        $target = $svg.SelectSingleNode("//*[@id='$id']")
    }
    $geometry = switch ($target.LocalName) {
        'path' {
            $rule = if (($target.GetAttribute('fill-rule') + $target.GetAttribute('clip-rule')) -match 'evenodd') { 'F0' } else { 'F1' }
            [Windows.Media.Geometry]::Parse("$rule $($target.GetAttribute('d'))")
        }
        'circle' { [Windows.Media.EllipseGeometry]::new([Windows.Point]::new([double]$target.cx, [double]$target.cy), [double]$target.r, [double]$target.r) }
        'rect' { [Windows.Media.RectangleGeometry]::new([Windows.Rect]::new([double]$target.GetAttribute('x') + 0, [double]$target.GetAttribute('y') + 0, [double]$target.width, [double]$target.height)) }
    }
    $geometry = $geometry.Clone()
    $matrix = (Get-Matrix $target.GetAttribute('transform')) * (Get-Matrix $(if ($target -ne $node) { $node.GetAttribute('transform') }))
    $geometry.Transform = [Windows.Media.MatrixTransform]::new($matrix)
    $fill = if ($node.GetAttribute('fill')) { $node.GetAttribute('fill') } elseif ($target.GetAttribute('fill')) { $target.GetAttribute('fill') } else { '#000' }
    @{ Geometry = $geometry; Fill = $fill; Stroke = $node.GetAttribute('stroke-width') }
}

function Get-Region($node, $svg) {
    # A clip path's or mask's area. In a mask, what's drawn black is cut out of the white.
    $id = [regex]::Match($node.GetAttribute('clip-path') + $node.GetAttribute('mask'), 'url\(#(.*)\)').Groups[1].Value
    if (-not $id) { return $null }
    $def = $svg.SelectSingleNode("//*[@id='$id']")
    $region = $null
    foreach ($child in $def.ChildNodes) {
        if ($child.NodeType -ne 'Element') { continue }
        $shape = Get-Shape $child $svg
        $g = $shape.Geometry
        if ($shape.Stroke) { $g = [Windows.Media.Geometry]::Combine($g, $g.GetWidenedPathGeometry([Windows.Media.Pen]::new([Windows.Media.Brushes]::Black, [double]$shape.Stroke)), 'Union', $null) }
        if ($def.LocalName -eq 'mask' -and $shape.Fill -match '^#(000|000000)$') { $region = [Windows.Media.Geometry]::Combine($region, $g, 'Exclude', $null) }
        elseif ($null -eq $region) { $region = $g }
        else { $region = [Windows.Media.Geometry]::Combine($region, $g, 'Union', $null) }
    }
    $region
}

function Draw-Node($dc, $node, $svg, $colour) {
    foreach ($child in $node.ChildNodes) {
        if ($child.NodeType -ne 'Element' -or $child.LocalName -in 'defs', 'clipPath', 'mask') { continue }
        if ($child.LocalName -eq 'g') {
            $dc.PushTransform([Windows.Media.MatrixTransform]::new((Get-Matrix $child.GetAttribute('transform'))))
            $region = Get-Region $child $svg
            if ($region) { $dc.PushClip($region) }
            Draw-Node $dc $child $svg $colour
            if ($region) { $dc.Pop() }
            $dc.Pop()
            continue
        }
        $shape = Get-Shape $child $svg
        $brush = [Windows.Media.SolidColorBrush][Windows.Media.ColorConverter]::ConvertFromString($(if ($colour) { $colour } else { $shape.Fill }))
        $dc.DrawGeometry($brush, $null, $shape.Geometry)
    }
}

function Get-Png([string]$file, [int]$size, [string]$colour, [double]$opacity) {
    [xml]$svg = Get-Content "$root\assets\$file" -Raw
    $box = $svg.svg.viewBox -split ' ' | ForEach-Object { [double]$_ }
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushOpacity($opacity)
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / $box[2], $size / $box[3]))
    Draw-Node $dc $svg.DocumentElement $svg $colour
    $dc.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    , $stream.ToArray()
}

function Write-Ico([string]$name, [int[]]$sizes, [string]$file, [string]$colour, [double]$opacity) {
    # An .ico holding a PNG for each size, which Windows reads from Vista on.
    $pngs = @()
    foreach ($size in $sizes) {
        [byte[]]$png = Get-Png $file $size $colour $opacity
        $pngs += , $png
    }
    $writer = [IO.BinaryWriter]::new([IO.File]::Create("$out\$name.ico"))
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$side); $writer.Write([byte]$side); $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$pngs[$i].Length); $writer.Write([uint32]$offset)
        $offset += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $writer.Write([byte[]]$png) }
    $writer.Close()
    Write-Output "Wrote Colonel\Assets\$name.ico"
}

New-Item -ItemType Directory $out -Force | Out-Null
$appSizes = 16, 20, 24, 32, 40, 48, 64, 256
$traySizes = 16, 20, 24, 32, 40, 48
Write-Ico 'Colonel' $appSizes 'icon.svg' $null 1
# The tray glyph: black on light taskbars, white on dark ones, and faded when Colonel is off in the app in front.
Write-Ico 'TrayLight' $traySizes 'menubar.svg' '#000000' 1
Write-Ico 'TrayLightOff' $traySizes 'menubar.svg' '#000000' 0.4
Write-Ico 'TrayDark' $traySizes 'menubar.svg' '#FFFFFF' 1
Write-Ico 'TrayDarkOff' $traySizes 'menubar.svg' '#FFFFFF' 0.4
# For the app's own windows.
[IO.File]::WriteAllBytes("$out\Colonel.png", [byte[]](Get-Png 'icon.svg' 256 $null 1))
Write-Output 'Wrote Colonel\Assets\Colonel.png'
