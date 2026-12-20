# Makes the theme logos and the app icon from the source pictures in icon-src\
# (night.png, nether.png, overworld.png, deep.png: square pictures of a rounded frame on black).
# The black area outside the frame is found by a flood fill from the picture's edges and made transparent,
# then each picture is scaled to 256x256:
#   night     -> icon-256.png (window/sidebar logo) and icon.ico (16-256, the exe's file icon)
#   nether    -> logo-nether.png, overworld -> logo-overworld.png, deep -> logo-deep.png
# Only needs to run again when the pictures change (build.ps1 runs it when an output is missing).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$srcDir = Join-Path $PSScriptRoot 'icon-src'
$ico = Join-Path $PSScriptRoot 'icon.ico'

# Cuts the picture along its frame: dark pixels reachable from the border become transparent.
function Cut([string]$path) {
  $image = New-Object Drawing.Bitmap $path
  $w = $image.Width; $h = $image.Height
  $bmp = New-Object Drawing.Bitmap $w, $h, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [Drawing.Graphics]::FromImage($bmp); $g.DrawImage($image, 0, 0, $w, $h); $g.Dispose(); $image.Dispose()
  $rect = New-Object Drawing.Rectangle 0, 0, $w, $h
  $data = $bmp.LockBits($rect, 'ReadWrite', ([Drawing.Imaging.PixelFormat]::Format32bppArgb))
  $px = New-Object int[] ($w * $h)
  [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $px, 0, $px.Length)
  $dark = 60
  $seen = New-Object bool[] ($w * $h)
  $stack = New-Object 'Collections.Generic.Stack[int]'
  for ($x = 0; $x -lt $w; $x++) { $stack.Push($x); $stack.Push(($h - 1) * $w + $x) }
  for ($y = 0; $y -lt $h; $y++) { $stack.Push($y * $w); $stack.Push($y * $w + $w - 1) }
  while ($stack.Count -gt 0) {
    $i = $stack.Pop()
    if ($seen[$i]) { continue }
    $c = $px[$i]
    $r = ($c -shr 16) -band 255; $gg = ($c -shr 8) -band 255; $b = $c -band 255
    if ([Math]::Max($r, [Math]::Max($gg, $b)) -gt $dark) { continue }
    $seen[$i] = $true
    $px[$i] = 0
    $x = $i % $w; $y = [int][Math]::Floor($i / $w)
    if ($x -gt 0) { $stack.Push($i - 1) }
    if ($x -lt $w - 1) { $stack.Push($i + 1) }
    if ($y -gt 0) { $stack.Push($i - $w) }
    if ($y -lt $h - 1) { $stack.Push($i + $w) }
  }
  [Runtime.InteropServices.Marshal]::Copy($px, 0, $data.Scan0, $px.Length)
  $bmp.UnlockBits($data)

  # Crop to a square around the frame so the logo fills the whole icon and stays centred.
  $minX = $w; $minY = $h; $maxX = -1; $maxY = -1
  for ($i = 0; $i -lt $px.Length; $i++) {
    if ($px[$i] -eq 0) { continue }
    $x = $i % $w; $y = [int][Math]::Floor($i / $w)
    if ($x -lt $minX) { $minX = $x }; if ($x -gt $maxX) { $maxX = $x }
    if ($y -lt $minY) { $minY = $y }; if ($y -gt $maxY) { $maxY = $y }
  }
  $side = [Math]::Max($maxX - $minX, $maxY - $minY) + 1
  $sq = New-Object Drawing.Bitmap $side, $side, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [Drawing.Graphics]::FromImage($sq); $g.Clear([Drawing.Color]::Transparent)
  $cw = $maxX - $minX + 1; $ch = $maxY - $minY + 1
  $dest = New-Object Drawing.Rectangle ([int](($side - $cw) / 2)), ([int](($side - $ch) / 2)), $cw, $ch
  $g.DrawImage($bmp, $dest, $minX, $minY, $cw, $ch, [Drawing.GraphicsUnit]::Pixel)
  $g.Dispose(); $bmp.Dispose()
  return $sq
}

function Resize([Drawing.Bitmap]$bmp, [int]$size) {
  $out = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $gg = [Drawing.Graphics]::FromImage($out)
  $gg.InterpolationMode = 'HighQualityBicubic'; $gg.PixelOffsetMode = 'HighQuality'; $gg.CompositingQuality = 'HighQuality'
  $attr = New-Object Drawing.Imaging.ImageAttributes
  $attr.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)   # no dark fringe at the edges
  $gg.DrawImage($bmp, (New-Object Drawing.Rectangle 0, 0, $size, $size), 0, 0, $bmp.Width, $bmp.Height, 'Pixel', $attr)
  $gg.Dispose(); $attr.Dispose()
  return $out
}

$targets = @{ 'nether' = 'logo-nether.png'; 'overworld' = 'logo-overworld.png'; 'deep' = 'logo-deep.png'; 'night' = 'icon-256.png' }
foreach ($kind in 'night', 'nether', 'overworld', 'deep') {
  $master = Cut (Join-Path $srcDir "$kind.png")
  $png = Resize $master 256
  $png.Save((Join-Path $PSScriptRoot $targets[$kind]), [Drawing.Imaging.ImageFormat]::Png)
  $png.Dispose()
  if ($kind -ne 'night') { $master.Dispose(); continue }

  # The exe's file icon: the night logo in sizes 16-256.
  $sizes = 256, 64, 48, 32, 24, 16
  $blobs = @()
  foreach ($s in $sizes) {
    $bmp = Resize $master $s
    $ms = New-Object IO.MemoryStream
    if ($s -eq 256) {
      $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)       # 256 is stored as PNG
    } else {
      # small sizes - classic 32-bit DIB with a mask, understood by every Windows version
      $bw = New-Object IO.BinaryWriter $ms
      $bw.Write([uint32]40); $bw.Write([int32]$s); $bw.Write([int32]($s * 2)); $bw.Write([uint16]1); $bw.Write([uint16]32)
      $bw.Write([uint32]0); $bw.Write([uint32]0); $bw.Write([int32]0); $bw.Write([int32]0); $bw.Write([uint32]0); $bw.Write([uint32]0)
      for ($y = $s - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $s; $x++) { $c = $bmp.GetPixel($x, $y); $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A) } }
      $maskRow = [int]([Math]::Ceiling($s / 32.0) * 4)
      $bw.Write((New-Object byte[] ($maskRow * $s)))
      $bw.Flush()
    }
    $blobs += , $ms.ToArray()
    $bmp.Dispose()
  }
  $master.Dispose()

  $fs = [IO.File]::Create($ico)
  $w = New-Object IO.BinaryWriter $fs
  $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
  $offset = 6 + 16 * $sizes.Count
  for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$blobs[$i].Length); $w.Write([uint32]$offset)
    $offset += $blobs[$i].Length
  }
  foreach ($b in $blobs) { $w.Write($b) }
  $w.Close()
}
"OK: icon.ico, icon-256.png, logo-nether.png, logo-overworld.png, logo-deep.png"
