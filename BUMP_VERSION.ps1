[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$NewVersion,
    [Parameter(Mandatory = $true)]
    [int]$NewVersionCode
)

$ErrorActionPreference = "Stop"
$isoDate = (Get-Date).ToString("yyyy-MM-dd")
$displayDate = (Get-Date).ToString("dd/MM/yyyy")

# 1. version.json
$v = Get-Content "version.json" -Raw | ConvertFrom-Json
$oldVersion = $v.versionName
$v.versionName = $NewVersion
$v.versionCode = $NewVersionCode
$v.releaseDate = $isoDate
$v | ConvertTo-Json -Depth 4 | Set-Content "version.json" -Encoding utf8

# 2. AppVersion.cs
$appVerPath = "src/LEHA.Guard.Core/AppVersion.cs"
$c = Get-Content $appVerPath -Raw
$c = $c -replace 'VersionName = "[^"]+"', "VersionName = `"$NewVersion`""
$c = $c -replace 'VersionCode = \d+', "VersionCode = $NewVersionCode"
$c = $c -replace 'ReleaseDateIso = "[^"]+"', "ReleaseDateIso = `"$isoDate`""
$c = $c -replace 'ReleaseDateDisplay = "[^"]+"', "ReleaseDateDisplay = `"$displayDate`""
Set-Content $appVerPath $c -Encoding utf8

# 3. Project files & Inno Setup
foreach ($f in @("src/LEHA.Guard.Core/LEHA.Guard.Core.csproj", "src/LEHA.Guard.App/LEHA.Guard.App.csproj")) {
    $txt = Get-Content $f -Raw
    $txt = $txt -replace "<Version>[^<]+</Version>", "<Version>$NewVersion</Version>"
    $txt = $txt -replace "<AssemblyVersion>[^<]+</AssemblyVersion>", "<AssemblyVersion>$NewVersion.0</AssemblyVersion>"
    $txt = $txt -replace "<FileVersion>[^<]+</FileVersion>", "<FileVersion>$NewVersion.0</FileVersion>"
    $txt = $txt -replace "<InformationalVersion>[^<]+</InformationalVersion>", "<InformationalVersion>$NewVersion</InformationalVersion>"
    Set-Content $f $txt -Encoding utf8
}

$iss = Get-Content "installer/LEHA-Guard.iss" -Raw
$iss = $iss -replace '#define MyAppVersion "[^"]+"', "#define MyAppVersion `"$NewVersion`""
Set-Content "installer/LEHA-Guard.iss" $iss -Encoding utf8

# 4. README badges & CHANGELOG
$readme = Get-Content "README.md" -Raw
$readme = $readme -replace "version-$oldVersion-", "version-$NewVersion-"
Set-Content "README.md" $readme -Encoding utf8

$changelog = Get-Content "CHANGELOG.md" -Raw
$entry = "## [$NewVersion] — $displayDate`n`n- Version bump to $NewVersion (versionCode $NewVersionCode).`n`n"
Set-Content "CHANGELOG.md" ($entry + $changelog) -Encoding utf8

Write-Host "Bumped LEHA Guard from $oldVersion to $NewVersion (versionCode $NewVersionCode)." -ForegroundColor Green
