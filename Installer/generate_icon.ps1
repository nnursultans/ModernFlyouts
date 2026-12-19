Add-Type -AssemblyName System.Drawing

function New-FluentIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]($size * 0.07)
    $yPad = [float]($size * 0.13)
    $w = [float]($size - $pad * 2)
    $h = [float]($size - $yPad * 2)
    $r = [float]($size * 0.22)
    $d = $r * 2.0

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($pad, $yPad, $d, $d, 180, 90)
    $path.AddArc($pad + $w - $d, $yPad, $d, $d, 270, 90)
    $path.AddArc($pad + $w - $d, $yPad + $h - $d, $d, $d, 0, 90)
    $path.AddArc($pad, $yPad + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF(0, 0, $size, $size)
    $c1 = [System.Drawing.Color]::FromArgb(255, 0, 112, 208)
    $c2 = [System.Drawing.Color]::FromArgb(255, 64, 196, 255)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $c1, $c2, [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
    $g.FillPath($bgBrush, $path)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 255, 255, 255), [Math]::Max(1.0, $size * 0.03))
    $g.DrawPath($borderPen, $path)

    # Track & Active Bar
    $cy = [float]($size * 0.50)
    $x1 = [float]($size * 0.24)
    $x2 = [float]($size * 0.76)
    $xMid = [float]($size * 0.60)
    $stroke = [Math]::Max(1.6, [float]($size * 0.095))

    $trackPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(120, 255, 255, 255), $stroke)
    $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($trackPen, $x1, $cy, $x2, $cy)

    $activePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $stroke)
    $activePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $activePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($activePen, $x1, $cy, $xMid, $cy)

    # Thumb Knob
    $knobR = [Math]::Max(2.2, [float]($size * 0.115))
    $knobBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillEllipse($knobBrush, $xMid - $knobR, $cy - $knobR, $knobR * 2, $knobR * 2)

    $innerR = $knobR * 0.45
    $innerBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 0, 120, 212))
    $g.FillEllipse($innerBrush, $xMid - $innerR, $cy - $innerR, $innerR * 2, $innerR * 2)

    $innerBrush.Dispose()
    $knobBrush.Dispose()
    $activePen.Dispose()
    $trackPen.Dispose()
    $borderPen.Dispose()
    $bgBrush.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

$outPath = Join-Path $PSScriptRoot "..\ModernFlyouts.ico"
$sizes = @(16, 32, 48, 256)
$pngBuffers = New-Object System.Collections.Generic.List[byte[]]

foreach ($s in $sizes) {
    $bmp = New-FluentIconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBuffers.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR Header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $pngBuffers[$i]
    $dimByte = if ($s -ge 256) { [byte]0 } else { [byte]$s }

    $bw.Write($dimByte)            # Width
    $bw.Write($dimByte)            # Height
    $bw.Write([byte]0)             # ColorCount
    $bw.Write([byte]0)             # Reserved
    $bw.Write([uint16]1)           # Planes
    $bw.Write([uint16]32)          # BitCount
    $bw.Write([uint32]$data.Length)# BytesInRes
    $bw.Write([uint32]$offset)     # ImageOffset
    $offset += $data.Length
}

foreach ($data in $pngBuffers) {
    $bw.Write($data)
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Host "Generated multi-resolution icon: $outPath" -ForegroundColor Green
