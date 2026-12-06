# Regenerates assets/devlink.ico (16/24/32/48/64/128/256) and assets/devlink-256.png
# from the same geometry as assets/devlink.svg. Windows PowerShell + System.Drawing only.
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$bg = [Drawing.ColorTranslator]::FromHtml('#1F2329')
$fg = [Drawing.ColorTranslator]::FromHtml('#F2F4F7')
$ac = [Drawing.ColorTranslator]::FromHtml('#4FA3FF')

function New-Frame([int]$size) {
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 256.0; $g.ScaleTransform($s, $s)
    # Thicker strokes at tiny sizes so the glyph survives 16x16.
    $w = if ($size -le 24) { 24 } elseif ($size -le 48) { 19 } else { 16 }

    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $r = 48; $p.AddArc(0,0,2*$r,2*$r,180,90); $p.AddArc(256-2*$r,0,2*$r,2*$r,270,90)
    $p.AddArc(256-2*$r,256-2*$r,2*$r,2*$r,0,90); $p.AddArc(0,256-2*$r,2*$r,2*$r,90,90); $p.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush $bg), $p)

    $pen = New-Object Drawing.Pen $fg, $w
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $win = New-Object Drawing.Drawing2D.GraphicsPath
    $win.AddLine(190,150,190,70); $win.AddArc(146,48,44,44,0,-90); $win.AddLine(168,48,72,48)
    $win.AddArc(50,48,44,44,270,-90); $win.AddLine(50,70,50,178); $win.AddArc(50,156,44,44,180,-90)
    $win.AddLine(72,200,136,200)
    $g.DrawPath($pen, $win)
    $g.DrawLine($pen, 50, 92, 190, 92)
    if ($size -ge 32) {
        $b = New-Object Drawing.SolidBrush $fg
        foreach ($x in 78,102,126) { $g.FillEllipse($b, $x-8, 62, 16, 16) }
    }
    $cur = [Drawing.PointF[]]@((New-Object Drawing.PointF 152,140),(New-Object Drawing.PointF 162,222),
        (New-Object Drawing.PointF 180,202),(New-Object Drawing.PointF 196,228),(New-Object Drawing.PointF 210,219),
        (New-Object Drawing.PointF 194,193),(New-Object Drawing.PointF 220,188))
    $cp = New-Object Drawing.Pen $ac, 6; $cp.LineJoin = 'Round'
    $g.FillPolygon((New-Object Drawing.SolidBrush $ac), $cur); $g.DrawPolygon($cp, $cur)
    $g.Dispose(); return $bmp
}

$sizes = 16,24,32,48,64,128,256
# 256 is stored as PNG; smaller sizes as classic 32-bit DIBs, which every Windows API reads.
$pngs = foreach ($sz in $sizes) {
    $f = New-Frame $sz; $ms = New-Object IO.MemoryStream
    if ($sz -eq 256) {
        $f.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
        $f.Save("$root/assets/devlink-256.png", [Drawing.Imaging.ImageFormat]::Png)
    } else {
        $w = New-Object IO.BinaryWriter $ms
        $w.Write([UInt32]40); $w.Write([Int32]$sz); $w.Write([Int32]($sz * 2)); $w.Write([UInt16]1); $w.Write([UInt16]32)
        $w.Write([UInt32]0); $w.Write([UInt32]0); $w.Write([Int32]0); $w.Write([Int32]0); $w.Write([UInt32]0); $w.Write([UInt32]0)
        for ($y = $sz - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $sz; $x++) {
            $c = $f.GetPixel($x, $y); $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A) } }
        $maskRow = [Math]::Ceiling($sz / 32) * 4
        $w.Write((New-Object byte[] ($maskRow * $sz)))
        $w.Flush()
    }
    $f.Dispose(); ,$ms.ToArray()
}
$out = New-Object IO.MemoryStream; $bw = New-Object IO.BinaryWriter $out
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
[IO.File]::WriteAllBytes("$root/assets/devlink.ico", $out.ToArray())
Write-Host "Wrote assets/devlink.ico and assets/devlink-256.png"
