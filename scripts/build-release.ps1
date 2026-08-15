# VideoD - dagitim paketi uretici
# Uygulamayi yayina derler, eklentiyi zipler ve tek klasorde toplar.
# Kullanim: powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

# Compress-Archive urettigi zip'in tutamagini hemen birakmayip sonraki adimi
# kilitleyebiliyor; .NET sikistiricisi bu sorunu yasatmiyor.
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Compress-Dir([string]$sourceDir, [string]$destZip) {
    if (Test-Path $destZip) { Remove-Item -Force $destZip }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $sourceDir, $destZip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)   # kok klasoru zipin icine ekleme
}

$root    = Split-Path -Parent $PSScriptRoot
$version = "1.0.0"
$outName = "VideoD-$version"
$outDir  = Join-Path $root "release\$outName"

Write-Host "VideoD $version paketleniyor..." -ForegroundColor Cyan
Write-Host ""

# Temiz baslangic
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Force $outDir | Out-Null

# --- 1) Uygulamayi yayina derle ------------------------------------------
# Self-contained: kullanicinin .NET kurmasina gerek kalmaz
Write-Host "[1/5] Uygulama derleniyor (self-contained)..."
$appOut = Join-Path $outDir "app"
dotnet publish (Join-Path $root "desktop\VideoDownloader.App\VideoDownloader.App.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $appOut --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "Uygulama derlemesi basarisiz." }

Write-Host "[2/5] Native host derleniyor..."
dotnet publish (Join-Path $root "desktop\VideoDownloader.NativeHost\VideoDownloader.NativeHost.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -o $appOut --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "Host derlemesi basarisiz." }

# Yayin klasorundeki gereksiz dosyalari at
Get-ChildItem $appOut -Filter *.pdb | Remove-Item -Force -ErrorAction SilentlyContinue

# --- 2) Eklentiyi ziple ---------------------------------------------------
Write-Host "[3/5] Eklenti zipleniyor..."
$extStage = Join-Path $env:TEMP "videod-ext-stage"
if (Test-Path $extStage) { Remove-Item -Recurse -Force $extStage }
New-Item -ItemType Directory -Force $extStage | Out-Null

Copy-Item (Join-Path $root "extension\*") $extStage -Recurse -Force

# Eklenti kurulum aciklamasi zipin icine de girsin
Copy-Item (Join-Path $root "docs\EKLENTI-KURULUMU.md") (Join-Path $extStage "KURULUM.md") -Force

$extZip = Join-Path $outDir "VideoD-Chrome-Eklentisi.zip"
Compress-Dir $extStage $extZip
Remove-Item -Recurse -Force $extStage

# --- 3) Betikleri ve dokumanlari kopyala ---------------------------------
Write-Host "[4/5] Betikler ve dokumanlar kopyalaniyor..."
Copy-Item (Join-Path $root "scripts\setup-tools.ps1") $outDir -Force
Copy-Item (Join-Path $root "docs\KURULUM.md")         $outDir -Force
Copy-Item (Join-Path $root "docs\KULLANIM.md")        $outDir -Force
Copy-Item (Join-Path $root "README.md")               $outDir -Force
Copy-Item (Join-Path $root "assets\logo-256.png")     $outDir -Force

# Paket icin kurulum betigi: host yolunu yayin klasorune gore ayarlar
$installScript = @'
# VideoD - tek tikla kurulum (paket surumu)
$ErrorActionPreference = "Stop"
$root  = $PSScriptRoot
$extId = "ebmnplmojihclcmmgadpoloaeokgacif"
$hostName = "com.videod.host"

$hostExe = Join-Path $root "app\VideoDownloader.NativeHost.exe"
$appExe  = Join-Path $root "app\VideoDownloader.App.exe"
if (-not (Test-Path $hostExe)) { throw "app\VideoDownloader.NativeHost.exe bulunamadi." }

Write-Host "[1/2] Araclar indiriliyor (yt-dlp + ffmpeg)..." -ForegroundColor Cyan
& (Join-Path $root "setup-tools.ps1")

Write-Host ""
Write-Host "[2/2] Chrome/Edge kaydi yapiliyor..." -ForegroundColor Cyan
[IO.File]::WriteAllText((Join-Path $root "app\apppath.txt"), $appExe, (New-Object Text.UTF8Encoding($false)))

$manifestPath = Join-Path $root "app\$hostName.json"
$manifest = [ordered]@{
    name            = $hostName
    description     = "VideoD video indirici koprusu"
    path            = $hostExe
    type            = "stdio"
    allowed_origins = @("chrome-extension://$extId/")
} | ConvertTo-Json
[IO.File]::WriteAllText($manifestPath, $manifest, (New-Object Text.UTF8Encoding($false)))

foreach ($b in @("HKCU:\Software\Google\Chrome\NativeMessagingHosts",
                 "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts")) {
    $key = "$b\$hostName"
    New-Item -Path $key -Force | Out-Null
    Set-ItemProperty -Path $key -Name "(default)" -Value $manifestPath
}

Write-Host ""
Write-Host "Kurulum tamamlandi." -ForegroundColor Green
Write-Host ""
Write-Host "SON ADIM - eklentiyi Chrome'a yukleyin:" -ForegroundColor Yellow
Write-Host "  1. VideoD-Chrome-Eklentisi.zip dosyasini bir klasore cikarin"
Write-Host "  2. Chrome'da chrome://extensions adresini acin"
Write-Host "  3. Sag ustten 'Gelistirici modu'nu acin"
Write-Host "  4. 'Paketlenmemis oge yukle' -> cikardiginiz klasoru secin"
Write-Host ""
Write-Host "Ayrintili anlatim: KURULUM.md" -ForegroundColor Cyan
'@
[IO.File]::WriteAllText((Join-Path $outDir "KUR.ps1"), $installScript,
    (New-Object Text.UTF8Encoding($true)))

# Cift tiklanabilir baslatici
$cmd = @'
@echo off
powershell -ExecutionPolicy Bypass -File "%~dp0KUR.ps1"
pause
'@
[IO.File]::WriteAllText((Join-Path $outDir "KUR.bat"), $cmd, [Text.Encoding]::ASCII)

# --- 4) Tumunu ziple ------------------------------------------------------
Write-Host "[5/5] Dagitim zipi olusturuluyor..."
$finalZip = Join-Path $root "release\$outName.zip"
Compress-Dir $outDir $finalZip

$sizeMb = [math]::Round((Get-Item $finalZip).Length / 1MB, 1)
Write-Host ""
Write-Host "Paket hazir:" -ForegroundColor Green
Write-Host "  Klasor : $outDir"
Write-Host "  Zip    : $finalZip ($sizeMb MB)"
Write-Host "  Eklenti: $extZip"
