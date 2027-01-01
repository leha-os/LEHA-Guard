[CmdletBinding()]
param(
    [string]$CertificatePath = "",
    [string]$CertificatePassword = ""
)

$ErrorActionPreference = "Stop"
$meta = Get-Content "version.json" -Raw | ConvertFrom-Json
$ver = $meta.versionName

Write-Host "Running unit tests..." -ForegroundColor Cyan
dotnet test tests/LEHA.Guard.Tests/LEHA.Guard.Tests.csproj -c Release

Write-Host "Publishing LEHA Guard v$ver (win-x64)..." -ForegroundColor Cyan
dotnet publish src/LEHA.Guard.App/LEHA.Guard.App.csproj -c Release -r win-x64 --self-contained true `
    -p:Version=$ver -p:AssemblyVersion="$ver.0" -p:FileVersion="$ver.0" -o dist/publish

$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1 -ExpandProperty FullName
if (-not [string]::IsNullOrWhiteSpace($CertificatePath) -and (Test-Path $CertificatePath) -and $signtool) {
    Write-Host "Signing LEHA-Guard.exe..." -ForegroundColor Yellow
    & $signtool sign /fd SHA256 /f $CertificatePath /p $CertificatePassword /tr http://timestamp.digicert.com /td SHA256 "dist/publish/LEHA-Guard.exe"
}

$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (Test-Path $iscc) {
    Write-Host "Building LEHA-Guard-Setup.exe..." -ForegroundColor Cyan
    & $iscc "/DMyAppVersion=$ver" installer/LEHA-Guard.iss
    if (-not [string]::IsNullOrWhiteSpace($CertificatePath) -and (Test-Path $CertificatePath) -and $signtool) {
        & $signtool sign /fd SHA256 /f $CertificatePath /p $CertificatePassword /tr http://timestamp.digicert.com /td SHA256 "dist/installer/LEHA-Guard-Setup.exe"
    }
} else {
    Write-Host "Inno Setup 6 not found. Skipping Setup EXE creation." -ForegroundColor Yellow
}

New-Item -ItemType Directory -Force -Path dist/portable | Out-Null
Copy-Item "dist/publish/*" "dist/portable/" -Recurse -Force
"Portable mode enabled." | Out-File -FilePath "dist/portable/portable.txt" -Encoding ascii
Compress-Archive -Path "dist/portable/*" -DestinationPath "dist/LEHA-Guard-v$ver-Portable-x64.zip" -Force

Write-Host "Local build complete." -ForegroundColor Green
