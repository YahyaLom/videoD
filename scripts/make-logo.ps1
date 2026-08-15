# VideoD - logo uretici
# Tek kaynaktan (bu betik) eklenti ikonlarini ve uygulama .ico dosyasini uretir.
# Kullanim: powershell -ExecutionPolicy Bypass -File scripts\make-logo.ps1

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root      = Split-Path -Parent $PSScriptRoot
$iconDir   = Join-Path $root "extension\icons"
$assetDir  = Join-Path $root "assets"
$appDir    = Join-Path $root "desktop\VideoDownloader.App"
New-Item -ItemType Directory -Force $iconDir, $assetDir | Out-Null

# Marka renkleri
$colorTop    = [System.Drawing.Color]::FromArgb(240, 82, 87)   # acik kirmizi
$colorBottom = [System.Drawing.Color]::FromArgb(196, 53, 58)   # koyu kirmizi

function New-Logo([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode     = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    # Yuvarlatilmis kare govde (degradeli)
    $r = [float]($size * 0.22)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $r*2, $r*2, 180, 90)
    $path.AddArc($size-$r*2, 0, $r*2, $r*2, 270, 90)
    $path.AddArc($size-$r*2, $size-$r*2, $r*2, $r*2, 0, 90)
    $path.AddArc(0, $size-$r*2, $r*2, $r*2, 90, 90)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF(0, 0, $size, $size)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect, $colorTop, $colorBottom, 45.0)
    $g.FillPath($brush, $path)

    # Asagi bakan ucgen: hem "oynat" hem "indir" okunur
    $white = [System.Drawing.Brushes]::White
    $tri = @(
        (New-Object System.Drawing.PointF(($size*0.30), ($size*0.26))),
        (New-Object System.Drawing.PointF(($size*0.70), ($size*0.26))),
        (New-Object System.Drawing.PointF(($size*0.50), ($size*0.60)))
    )
    $g.FillPolygon($white, $tri)

    # Alt cizgi: "diske kaydet"
    $barW = $size * 0.44
    $barH = [Math]::Max(1.0, $size * 0.085)
    $barX = ($size - $barW) / 2
    $barY = $size * 0.70
    $barR = [Math]::Min($barH / 2, $barW / 2)

    $bar = New-Object System.Drawing.Drawing2D.GraphicsPath
    if ($barR -gt 0.5) {
        $bar.AddArc($barX, $barY, $barR*2, $barH, 90, 180)
        $bar.AddArc($barX+$barW-$barR*2, $barY, $barR*2, $barH, 270, 180)
        $bar.CloseFigure()
        $g.FillPath($white, $bar)
    } else {
        $g.FillRectangle($white, $barX, $barY, $barW, $barH)
    }

    $g.Dispose()
    $brush.Dispose()
    return $bmp
}

# --- Eklenti ikonlari + buyuk logo ---------------------------------------
$sizes = @(16, 32, 48, 128, 256)
$files = @{}
foreach ($s in $sizes) {
    $bmp = New-Logo $s
    $out = if ($s -eq 256) { Join-Path $assetDir "logo-256.png" }
           else { Join-Path $iconDir "icon$s.png" }
    $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    $files[$s] = $out
    $bmp.Dispose()
    Write-Host "  $out"
}

# --- Coklu cozunurluklu .ico (PNG gomulu, Vista+ bicimi) -----------------
# ICO bicimi: 6 bayt baslik + her goruntu icin 16 bayt dizin girdisi + veri
$icoSizes = @(16, 32, 48, 128, 256)
$icoPath  = Join-Path $appDir "app.ico"

$blobs = @()
foreach ($s in $icoSizes) {
    $blobs += ,([IO.File]::ReadAllBytes($files[$s]))
}

$ms = New-Object IO.MemoryStream
$bw = New-Object IO.BinaryWriter($ms)
$bw.Write([UInt16]0)                    # ayrilmis
$bw.Write([UInt16]1)                    # tur: 1 = ikon
$bw.Write([UInt16]$icoSizes.Count)

$offset = 6 + (16 * $icoSizes.Count)
for ($i = 0; $i -lt $icoSizes.Count; $i++) {
    $s = $icoSizes[$i]
    # 256 piksel, bayt alaninda 0 olarak kodlanir
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([Byte]$dim)               # genislik
    $bw.Write([Byte]$dim)               # yukseklik
    $bw.Write([Byte]0)                  # palet rengi yok
    $bw.Write([Byte]0)                  # ayrilmis
    $bw.Write([UInt16]1)                # renk duzlemi
    $bw.Write([UInt16]32)               # bit/piksel
    $bw.Write([UInt32]$blobs[$i].Length)
    $bw.Write([UInt32]$offset)
    $offset += $blobs[$i].Length
}
foreach ($b in $blobs) { $bw.Write($b) }
$bw.Flush()
[IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
$bw.Dispose(); $ms.Dispose()
Write-Host "  $icoPath"

# --- SVG kaynagi (olceklenebilir surum) ----------------------------------
$svg = @'
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">
  <defs>
    <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#F05257"/>
      <stop offset="1" stop-color="#C4353A"/>
    </linearGradient>
  </defs>
  <rect width="256" height="256" rx="56" ry="56" fill="url(#g)"/>
  <polygon points="76.8,66.6 179.2,66.6 128,153.6" fill="#fff"/>
  <rect x="71.7" y="179.2" width="112.6" height="21.8" rx="10.9" fill="#fff"/>
</svg>
'@
$svgPath = Join-Path $assetDir "logo.svg"
[IO.File]::WriteAllText($svgPath, $svg, (New-Object Text.UTF8Encoding($false)))
Write-Host "  $svgPath"

Write-Host ""
Write-Host "Logo dosyalari uretildi."
