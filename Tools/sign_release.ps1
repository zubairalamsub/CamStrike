# Signs Builds\CamStrike.apk with your own release key.
# The first run makes the key. You type the password here; it is not saved or shown anywhere.
# Keep the key file and its password safe: every update of the game must be signed with the same key.
param(
    [string]$Apk = "$PSScriptRoot\..\Builds\CamStrike.apk",
    [string]$Out = "$PSScriptRoot\..\Builds\CamStrike-release.apk",
    [string]$Key = "$PSScriptRoot\..\..\CamStrike-key\camstrike-release.jks",
    [string]$Jdk = "D:\Unity\Editors\6000.0.85f2\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK",
    [string]$BuildTools = "$env:LOCALAPPDATA\Android\Sdk\build-tools\36.0.0"
)
$Apk = [IO.Path]::GetFullPath($Apk)
$Out = [IO.Path]::GetFullPath($Out)
$Key = [IO.Path]::GetFullPath($Key)
$java = "$Jdk\bin\java.exe"
$signer = "$BuildTools\lib\apksigner.jar"
foreach ($f in $Apk, $java, $signer) {
    if (-not (Test-Path $f)) { Write-Host "Not found: $f" -ForegroundColor Red; exit 1 }
}

if (-not (Test-Path $Key)) {
    New-Item -ItemType Directory -Force (Split-Path $Key) | Out-Null
    Write-Host "`nSTEP 1: choose a password for your new key (6 letters or more), then type it again." -ForegroundColor Yellow
    Write-Host "Nothing appears while you type. That is normal.`n"
    & "$Jdk\bin\keytool.exe" -genkeypair -keystore $Key -storetype PKCS12 -alias camstrike -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=CamStrike"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $Key)) { Write-Host "The key was not made. Run this again." -ForegroundColor Red; exit 1 }
}

Write-Host "`nSTEP 2: type the key's password to sign the game.`n" -ForegroundColor Yellow
$temp = "$Out.tmp"
& $java -jar $signer sign --ks $Key --ks-key-alias camstrike --v4-signing-enabled false --out $temp $Apk
if ($LASTEXITCODE -ne 0) {
    if (Test-Path $temp) { Remove-Item $temp }
    Write-Host "Not signed. Was the password right? Run this again." -ForegroundColor Red
    exit 1
}
& $java -jar $signer verify --min-sdk-version 26 $temp
if ($LASTEXITCODE -ne 0) { Remove-Item $temp; Write-Host "The signature check failed." -ForegroundColor Red; exit 1 }
Move-Item -Force $temp $Out
Write-Host "`nDONE. Signed game file: $Out" -ForegroundColor Green
Write-Host "Copy this key to a safe second place, such as a USB stick: $Key"
