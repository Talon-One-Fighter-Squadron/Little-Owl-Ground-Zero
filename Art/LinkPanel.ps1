# Build the landscape radio atlas offline. Text and symbols are sampled on the
# device mesh using the same filter and never use a second camera or canvas.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$im=[Drawing.Bitmap]::new(1024,512)
$g=[Drawing.Graphics]::FromImage($im)
$g.SmoothingMode='AntiAlias'
$g.PixelOffsetMode='HighQuality'
$g.TextRenderingHint='AntiAliasGridFit'
$side=[Drawing.StringFormat]::GenericTypographic.Clone()
$side.Alignment='Center'
$side.LineAlignment='Center'
function Ink($hex){[Drawing.ColorTranslator]::FromHtml("#$hex")}
function Block($x,$y,$width,$height,$color,$radius=0){
    $brush=[Drawing.SolidBrush]::new((Ink $color))
    if($radius){
        $p=[Drawing.Drawing2D.GraphicsPath]::new()
        $d=$radius*2
        $p.AddArc($x,$y,$d,$d,180,90)
        $p.AddArc(($x+$width-$d),$y,$d,$d,270,90)
        $p.AddArc(($x+$width-$d),($y+$height-$d),$d,$d,0,90)
        $p.AddArc($x,($y+$height-$d),$d,$d,90,90)
        $p.CloseFigure()
        $g.FillPath($brush,$p)
        $p.Dispose()
    }else{$g.FillRectangle($brush,$x,$y,$width,$height)}
    $brush.Dispose()
}
# Fallback for renderers without access to the HUD face. Keep the same
# fixed pitch and cap heights as FieldPhoneDisplay so the mesh never moves.
$family=[Drawing.FontFamily]::new('Consolas')
function Mark($word,$x,$top,$width,$height,$inkColor){
    $p=[Drawing.Drawing2D.GraphicsPath]::new()
    $p.FillMode='Winding'
    $p.AddString([string]$word,$family,0,128,[Drawing.PointF]::Empty,$side)
    $b=$p.GetBounds()
    $k=[single]($height/$b.Height)
    $sx=[single][Math]::Min($k,($width/$b.Width))
    $mx=[Drawing.Drawing2D.Matrix]::new($sx,0,0,$k,[single]($x-$sx*($b.Left+$b.Width*.5)),[single]($top-$k*$b.Top))
    $p.Transform($mx)
    $brush=[Drawing.SolidBrush]::new((Ink $inkColor))
    $g.FillPath($brush,$p)
    $brush.Dispose()
    $mx.Dispose()
    $p.Dispose()
}
function Stroke($x,$y,$u,$v,$size,$color){
    $pen=[Drawing.Pen]::new((Ink $color),[single]$size)
    $g.DrawLine($pen,[single]$x,[single]$y,[single]$u,[single]$v)
    $pen.Dispose()
}
$bg='1c1c1c'
$ice='d6d6d6'
$lit='f8f8f8'
$green='91ff94'
$dim='565656'
$g.Clear((Ink $bg))
# Subtle edge falloff and sky reflection inside the gasket. Leave the status
# strip and numeral band flat so the glyphs share the same background.
Block 0 0 644 307 '141414'
Block 5 5 630 294 '090909' 26
Block 10 10 620 284 $bg 21
for($i=0;$i -lt 56;$i++){
    $alpha=[int](55*[math]::Pow((1-$i/56.0),2))
    $tint=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb([int]([math]::Max(0,($alpha-24))),132,132,132))
    $g.FillRectangle($tint,28,(11+$i),584,1)
    $tint.Dispose()
    $shade=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb([int]($alpha*2),6,6,6))
    $g.FillRectangle($shade,28,(293-$i),584,1)
    $shade.Dispose()
}
for($i=0;$i -lt 70;$i++){
    $shade=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb([int](85*[math]::Pow((1-$i/70.0),2)),6,6,6))
    $g.FillRectangle($shade,(10+$i),10,1,284)
    $g.FillRectangle($shade,(629-$i),10,1,284)
    $shade.Dispose()
}
Block 124 96 392 2 '666666'
for($code=1;$code -le 4;$code++){
    $top=46+64*($code-1)
    Mark 'CODE' 719 $top 89 27 $ice
    Mark "0$code" 799 $top 44 27 $lit
}
for($n=0;$n -le 5;$n++){
    $x=10+166*$n
    for($i=0;$i -lt 4;$i++){
        $c=if($n -eq 5 -or $i -ge $n){$dim}else{$green}
        Block ($x+7+13*$i) (346-7*$i) 9 (7+$i*7) $c
    }
    if($n -eq 0){
        Stroke ($x+4) 322 ($x+57) 356 9 $bg
        Stroke ($x+4) 322 ($x+57) 356 4 'ff7b64'
        Mark 'LOST' ($x+110) 326 88 27 'ff7b64'
    }elseif($n -eq 5){Mark 'WAIT' ($x+110) 326 88 27 'ffc16f'}
    else{Mark 'LINK' ($x+110) 326 88 27 $green}
}
# 478 is the common lower edge, including the unit on the right.
for($i=0;$i -lt 10;$i++){Mark $i (41+70*$i) 404 54 74 $lit}
Mark 'm' 947 440 44 38 $ice
$family.Dispose()
# Two-tone magnetic needle with a drilled pivot, on the link bearing.
$pen=[Drawing.Pen]::new((Ink 'a3a3a3'),2.3)
$g.DrawEllipse($pen,761,401,82,82)
$pen.Dispose()
for($i=0;$i -lt 16;$i++){
    $t=$i*[Math]::PI/8.0
    $r=if($i%4 -eq 0){34}else{37}
    Stroke (802+$r*[Math]::Cos($t)) (442+$r*[Math]::Sin($t)) (802+41*[Math]::Cos($t)) (442+41*[Math]::Sin($t)) 2.2 $ice
}
foreach($sign in -1,1){
    $col=if($sign -eq -1){'f3b878'}else{'b9b9b9'}
    $brush=[Drawing.SolidBrush]::new((Ink $col))
    $g.FillPolygon($brush,[Drawing.Point[]]@([Drawing.Point]::new(802,(442+30*$sign)),[Drawing.Point]::new(793,442),[Drawing.Point]::new(811,442)))
    $brush.Dispose()
}
Block 798 438 8 8 $bg 4
$g.Dispose()
$side.Dispose()
$im.Save((Join-Path $PSScriptRoot '../Baked/LinkPanel.png'),[Drawing.Imaging.ImageFormat]::Png)
$im.Dispose()
