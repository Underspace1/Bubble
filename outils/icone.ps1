# Dessine l'icône de Bulle (œil « guetteur » remixé : iris en bulle de chewing-gum qui coule)
# et l'écrit en .ico multi-tailles (entrées PNG). -Apercu : enregistre aussi la version 256 px.
param([string]$Sortie = (Join-Path $PSScriptRoot '..\app.ico'), [string]$Apercu = '', [string]$Favicon = '')
Add-Type -AssemblyName System.Drawing

function Couleur($a, $r, $g, $b) { [Drawing.Color]::FromArgb($a, $r, $g, $b) }

function Pt([single]$x, [single]$y) { New-Object Drawing.PointF $x, $y }

# « Le Guetteur » remixé : œil en amande, iris en bulle de chewing-gum, coulure de gum sous la paupière.
function Dessiner([int]$t) {
    $b = New-Object Drawing.Bitmap $t, $t, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([Drawing.Color]::Transparent)
    $rose = Couleur 255 255 95 162; $blanc = Couleur 255 246 246 248; $nuit = Couleur 255 19 18 24
    # tuile arrondie
    $m = [Math]::Max(0.5, $t * 0.035); $r = $t * 0.24
    $rect = New-Object Drawing.RectangleF $m, $m, ($t - 2 * $m), ($t - 2 * $m)
    $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = $r * 2
    $p.AddArc($rect.X, $rect.Y, $d, $d, 180, 90); $p.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $p.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90); $p.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90); $p.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush $nuit), $p)
    if ($t -ge 32) { $g.DrawPath((New-Object Drawing.Pen (Couleur 46 255 255 255), ([Math]::Max(1, $t / 110))), $p) }

    $cx = $t * 0.5; $cy = $t * 0.45; $w = $t * 0.74; $h = $t * 0.44
    $ep = [Math]::Max(1.3, $t * $(if ($t -le 24) { 0.085 } else { 0.062 }))
    # iris (bulle de chewing-gum) + coulure
    $ri = $t * $(if ($t -le 24) { 0.17 } else { 0.165 })
    $g.FillEllipse((New-Object Drawing.SolidBrush $rose), ($cx - $ri), ($cy - $ri), 2 * $ri, 2 * $ri)
    # paupières (amande)
    $L = Pt ($cx - $w / 2) $cy; $R = Pt ($cx + $w / 2) $cy
    $oeil = New-Object Drawing.Drawing2D.GraphicsPath
    $oeil.AddBezier($L, (Pt ($cx - $w * 0.2) ($cy - $h * 0.78)), (Pt ($cx + $w * 0.2) ($cy - $h * 0.78)), $R)
    $oeil.AddBezier($R, (Pt ($cx + $w * 0.2) ($cy + $h * 0.78)), (Pt ($cx - $w * 0.2) ($cy + $h * 0.78)), $L)
    $oeil.CloseFigure()
    $stylo = New-Object Drawing.Pen $blanc, $ep
    $stylo.LineJoin = 'Round'
    $g.DrawPath($stylo, $oeil)
    if ($t -ge 32) {
        # coulure de gum : évasée sous l'iris, effilée, puis une goutte ronde ; passe par-dessus la paupière
        $lc = $t * 0.056; $x0 = $cx + $ri * 0.34; $yb = $t * 0.735; $rg = $t * 0.05
        $c = New-Object Drawing.Drawing2D.GraphicsPath
        $c.AddBezier((Pt ($cx - $ri * 0.62) ($cy + $ri * 0.5)), (Pt ($x0 - $lc * 0.5) ($cy + $ri * 0.95)), (Pt ($x0 - $lc / 2) ($cy + $ri * 1.05)), (Pt ($x0 - $lc / 2) ($cy + $ri * 1.5)))
        $c.AddLine((Pt ($x0 - $lc / 2) ($cy + $ri * 1.5)), (Pt ($x0 - $lc / 2) ($yb - $rg)))
        $c.AddLine((Pt ($x0 + $lc / 2) ($yb - $rg)), (Pt ($x0 + $lc / 2) ($cy + $ri * 1.5)))
        $c.AddBezier((Pt ($x0 + $lc / 2) ($cy + $ri * 1.5)), (Pt ($x0 + $lc / 2) ($cy + $ri * 1.05)), (Pt ($x0 + $lc * 0.5) ($cy + $ri * 0.95)), (Pt ($cx + $ri * 0.62) ($cy + $ri * 0.5)))
        $c.CloseFigure()
        $g.FillPath((New-Object Drawing.SolidBrush $rose), $c)
        $g.FillEllipse((New-Object Drawing.SolidBrush $rose), ($x0 - $rg), ($yb - $rg), 2 * $rg, 2 * $rg)
        # amas de gum posé sur la paupière du bas
        $ya = $cy + $h * 0.39
        $g.FillEllipse((New-Object Drawing.SolidBrush $rose), ($cx - $ri * 0.2), ($ya - $ri * 0.3), $ri * 1.05, $ri * 0.6)
        $g.FillEllipse((New-Object Drawing.SolidBrush $rose), ($cx - $ri * 0.62), ($ya - $ri * 0.36), $ri * 0.7, $ri * 0.55)
        $g.FillEllipse((New-Object Drawing.SolidBrush (Couleur 150 255 255 255)), ($x0 - $rg * 0.45), ($yb - $rg * 0.55), $rg * 0.5, $rg * 0.42)
        # pupille + reflet
        $rp = $ri * 0.42
        $g.FillEllipse((New-Object Drawing.SolidBrush $nuit), ($cx - $rp), ($cy - $rp), 2 * $rp, 2 * $rp)
        $rr = $ri * 0.2
        $g.FillEllipse((New-Object Drawing.SolidBrush $blanc), ($cx - $ri * 0.62), ($cy - $ri * 0.66), 2 * $rr, 2 * $rr)
    } else {
        $rp = $ri * 0.4
        $g.FillEllipse((New-Object Drawing.SolidBrush $nuit), ($cx - $rp), ($cy - $rp), 2 * $rp, 2 * $rp)
    }
    $g.Dispose()
    return $b
}
$tailles = 16, 24, 32, 48, 64, 128, 256
# 256 px en PNG ; les autres en bitmap 32 bits classique (BITMAPINFOHEADER + pixels BGRA de bas en haut + masque AND),
# que toutes les API Windows et .NET savent lire.
function EnDib($b) {
    $t = $b.Width
    $ms = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $ms
    $w.Write([uint32]40); $w.Write([int32]$t); $w.Write([int32]($t * 2)); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]0); $w.Write([uint32]0); $w.Write([int32]0); $w.Write([int32]0); $w.Write([uint32]0); $w.Write([uint32]0)
    for ($y = $t - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $t; $x++) { $c = $b.GetPixel($x, $y); $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A) }
    }
    $ligne = [int]([Math]::Ceiling($t / 32.0) * 4)
    $w.Write((New-Object byte[] ($ligne * $t)))
    $w.Flush()
    return , $ms.ToArray()
}
$pngs = foreach ($t in $tailles) {
    $b = Dessiner $t
    if ($Apercu -and $t -eq 256) { $b.Save($Apercu) }
    if ($Favicon -and $t -eq 128) { $b.Save($Favicon) }
    if ($t -ge 256) { $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $o = $ms.ToArray() }
    else { $o = EnDib $b }
    $b.Dispose()
    , $o
}
$f = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $f
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tailles.Count)
$decalage = 6 + 16 * $tailles.Count
for ($i = 0; $i -lt $tailles.Count; $i++) {
    $t = $tailles[$i]
    $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t }))); $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$decalage)
    $decalage += $pngs[$i].Length
}
foreach ($o in $pngs) { $w.Write($o) }
$w.Flush()
[IO.File]::WriteAllBytes((Resolve-Path (Split-Path $Sortie -Parent)).Path + '\' + (Split-Path $Sortie -Leaf), $f.ToArray())
"Icone ecrite : $Sortie ($($f.Length) octets)"
