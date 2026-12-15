$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$src=[Drawing.Image]::FromFile("$PSScriptRoot\..\assets\MacPort.png")
$sizes=16,20,24,32,40,48,64,96,128,256
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\assets\MacPort.ico"))
try{
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Length)
 $pos=6+16*$sizes.Length
 $frames=[Collections.Generic.List[byte[]]]::new()
 foreach($n in $sizes){
  $img=[Drawing.Bitmap]::new($n,$n,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g=[Drawing.Graphics]::FromImage($img)
  $g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='HighQuality'
  $g.DrawImage($src,0,0,$n,$n);$g.Dispose()
  $ms=[IO.MemoryStream]::new();$img.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
  $data=$ms.ToArray();$frames.Add($data)
  $writer.Write([byte]($n%256));$writer.Write([byte]($n%256));$writer.Write([uint16]0)
  $writer.Write([uint16]1);$writer.Write([uint16]32)
  $writer.Write([int]$data.Length);$writer.Write([int]$pos);$pos+=$data.Length
  $ms.Dispose();$img.Dispose()
 }
 foreach($frame in $frames){$writer.Write($frame)}
}finally{$writer.Dispose();$src.Dispose()}
