param(
    [Parameter(Mandatory = $true)]
    [string]$OutputDir
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
}

function Save-FluentTilePng([string]$path, [int]$width, [int]$height) {
    $bmp = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $iconSize = [float]([Math]::Min($width, $height) * 0.80)
        $ox = [float](($width - $iconSize) / 2.0)
        $oy = [float](($height - $iconSize) / 2.0)

        $pad = [float]($iconSize * 0.06)
        $yPad = [float]($iconSize * 0.12)
        $w = [float]($iconSize - $pad * 2)
        $h = [float]($iconSize - $yPad * 2)
        $r = [float]($iconSize * 0.22)
        $d = $r * 2.0

        $x0 = $ox + $pad
        $y0 = $oy + $yPad

        $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $gp.AddArc($x0, $y0, $d, $d, 180, 90)
        $gp.AddArc($x0 + $w - $d, $y0, $d, $d, 270, 90)
        $gp.AddArc($x0 + $w - $d, $y0 + $h - $d, $d, $d, 0, 90)
        $gp.AddArc($x0, $y0 + $h - $d, $d, $d, 90, 90)
        $gp.CloseFigure()

        $rect = New-Object System.Drawing.RectangleF($x0, $y0, $w, $h)
        $c1 = [System.Drawing.Color]::FromArgb(255, 0, 112, 208)
        $c2 = [System.Drawing.Color]::FromArgb(255, 64, 196, 255)
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $c1, $c2, [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
        $g.FillPath($bgBrush, $gp)

        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(95, 255, 255, 255), [Math]::Max(1.0, $iconSize * 0.025))
        $g.DrawPath($borderPen, $gp)

        $cy = [float]($oy + $iconSize * 0.50)
        $x1 = [float]($ox + $iconSize * 0.24)
        $x2 = [float]($ox + $iconSize * 0.76)
        $xMid = [float]($ox + $iconSize * 0.60)
        $stroke = [Math]::Max(1.6, [float]($iconSize * 0.095))

        $trackPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(120, 255, 255, 255), $stroke)
        $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($trackPen, $x1, $cy, $x2, $cy)

        $activePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $stroke)
        $activePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $activePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($activePen, $x1, $cy, $xMid, $cy)

        $knobR = [Math]::Max(2.2, [float]($iconSize * 0.115))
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
        $gp.Dispose()

        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
    }
}

$tiles = @(
    @{ Name = "StoreLogo.png";         W = 50;  H = 50  },
    @{ Name = "Square44x44Logo.png";   W = 44;  H = 44  },
    @{ Name = "SmallTile.png";         W = 71;  H = 71  },
    @{ Name = "Square150x150Logo.png"; W = 150; H = 150 },
    @{ Name = "Wide310x150Logo.png";   W = 310; H = 150 },
    @{ Name = "LargeTile.png";         W = 310; H = 310 }
)

foreach ($t in $tiles) {
    Save-FluentTilePng -path (Join-Path $OutputDir $t.Name) -width $t.W -height $t.H
}

Write-Host "Generated $($tiles.Count) MSIX visual assets in $OutputDir" -ForegroundColor Green
