# VideoD - Native Messaging host'unu Chrome/Edge'e kaydeder.
# Once cozumu derleyin: dotnet build desktop\VideoDownloader.sln
# Kullanim: powershell -ExecutionPolicy Bypass -File scripts\install-native-host.ps1

$ErrorActionPreference = "Stop"

$root  = Split-Path -Parent $PSScriptRoot
$extId = "ebmnplmojihclcmmgadpoloaeokgacif"   # extension/manifest.json icindeki "key" alanindan turetilen sabit kimlik
$hostName = "com.videod.host"

$hostExe = Join-Path $root "desktop\VideoDownloader.NativeHost\bin\Debug\net9.0\VideoDownloader.NativeHost.exe"
$appExe  = Join-Path $root "desktop\VideoDownloader.App\bin\Debug\net9.0-windows\VideoDownloader.App.exe"

if (-not (Test-Path $hostExe)) { throw "Host exe yok. Once derleyin: dotnet build desktop\VideoDownloader.sln" }
if (-not (Test-Path $appExe))  { throw "Uygulama exe yok. Once derleyin: dotnet build desktop\VideoDownloader.sln" }

# Host, uygulamayi nereden baslatacagini buradan ogrenir
$appPathFile = Join-Path (Split-Path $hostExe) "apppath.txt"
[IO.File]::WriteAllText($appPathFile, $appExe, (New-Object Text.UTF8Encoding($false)))
Write-Host "apppath.txt yazildi: $appExe"

# Native messaging manifest'i (BOM'suz UTF-8 olmali)
$manifestDir = Join-Path $root "desktop\host-manifest"
New-Item -ItemType Directory -Force $manifestDir | Out-Null
$manifestPath = Join-Path $manifestDir "$hostName.json"

$manifest = [ordered]@{
    name            = $hostName
    description     = "VideoD video indirici koprusu"
    path            = $hostExe
    type            = "stdio"
    allowed_origins = @("chrome-extension://$extId/")
} | ConvertTo-Json

[IO.File]::WriteAllText($manifestPath, $manifest, (New-Object Text.UTF8Encoding($false)))
Write-Host "Manifest yazildi: $manifestPath"

# Kayit defteri (kullanici duzeyi - yonetici gerekmez)
foreach ($browserKey in @(
    "HKCU:\Software\Google\Chrome\NativeMessagingHosts",
    "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts"
)) {
    $key = "$browserKey\$hostName"
    New-Item -Path $key -Force | Out-Null
    Set-ItemProperty -Path $key -Name "(default)" -Value $manifestPath
    Write-Host "Kayit eklendi: $key"
}

Write-Host ""
Write-Host "Kurulum tamam. Eklenti kimligi: $extId"
Write-Host "Chrome'da chrome://extensions > 'Paketlenmemis ogeleri yukle' ile 'extension' klasorunu secin."
