[CmdletBinding()]
param(
    [string]$Owner = "leha-os",
    [ValidateSet("private", "public")]
    [string]$Visibility = "private"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Assert-Command($name) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
        throw "Required tool '$name' was not found in PATH. Install it and retry."
    }
}

Assert-Command "git"
Assert-Command "gh"

# Verify GitHub CLI authentication
gh auth status | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "GitHub CLI is not authenticated. Run 'gh auth login' first."
}

if (-not (Test-Path "version.json")) {
    throw "version.json not found. Run this script from the root of the LEHA Guard project."
}

$meta = Get-Content "version.json" -Raw | ConvertFrom-Json
$appName = $meta.productName
$repoName = $meta.repository
$version = $meta.versionName
$tag = "v$version"

Write-Host "Preparing release for $appName $tag..." -ForegroundColor Cyan

# Initialize git if needed
if (-not (Test-Path ".git")) {
    git init
    git branch -M main
}

# Detect or configure remote repository
$originUrl = ""
try { $originUrl = (git remote get-url origin 2>$null) } catch {}

$fullRepo = "$Owner/$repoName"
if (-not [string]::IsNullOrWhiteSpace($originUrl)) {
    if ($originUrl -match "github\.com[:/]([^/]+/[^/.]+)") {
        $fullRepo = $Matches[1]
    }
} else {
    $repoExists = $false
    try {
        gh repo view $fullRepo 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { $repoExists = $true }
    } catch {}

    if (-not $repoExists) {
        Write-Host "Creating GitHub repository $fullRepo ($Visibility)..." -ForegroundColor Yellow
        gh repo create $fullRepo --$Visibility --description "Workstation keep-awake and multi-monitor protection overlay with silent intrusion evidence for Windows 10 and 11."
    }
    git remote add origin "https://github.com/$fullRepo.git"
}

# Commit clean source files
git add -A
$status = git status --porcelain
if (-not [string]::IsNullOrWhiteSpace($status)) {
    git commit -m "Release $appName $tag"
}

git push -u origin main

# Tag handling: never overwrite an existing tag pointing to a different commit
$headSha = (git rev-parse HEAD).Trim()
$existingTagSha = ""
try { $existingTagSha = (git rev-list -n 1 $tag 2>$null) } catch {}

if (-not [string]::IsNullOrWhiteSpace($existingTagSha)) {
    if ($existingTagSha.Trim() -ne $headSha) {
        throw "Tag $tag already exists on a different commit ($existingTagSha). Run .\BUMP_VERSION.ps1 to increase the version before releasing."
    }
} else {
    git tag -a $tag -m "$appName $tag"
}

git push origin $tag

# Set repository metadata and topics where permissions allow
try {
    gh repo edit $fullRepo --description "Workstation keep-awake and multi-monitor protection overlay with silent intrusion evidence for Windows 10 and 11." `
        --add-topic "lehaguard" --add-topic "keepawake" --add-topic "windows" --add-topic "workstationsecurity" --add-topic "productivity" 2>$null
} catch {
    Write-Host "Note: Could not update repository topics automatically." -ForegroundColor DarkYellow
}

Write-Host "Actions URL: https://github.com/$fullRepo/actions" -ForegroundColor Green
Write-Host "Waiting for GitHub Actions workflow to complete..." -ForegroundColor Cyan

Start-Sleep -Seconds 6
$runId = (gh run list --repo $fullRepo --workflow "release.yml" --limit 1 --json databaseId --jq ".[0].databaseId")
if ([string]::IsNullOrWhiteSpace($runId)) {
    throw "Could not locate triggered workflow run. Check https://github.com/$fullRepo/actions"
}

gh run watch $runId --repo $fullRepo --exit-status
if ($LASTEXITCODE -ne 0) {
    Write-Host "Workflow failed. Inspect: https://github.com/$fullRepo/actions/runs/$runId" -ForegroundColor Red
    exit 1
}

# Download finished Setup EXE and SHA256SUMS beside the project
$outDir = Join-Path (Split-Path (Get-Location) -Parent) "LEHA-Guard-Releases\$tag"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
gh release download $tag --repo $fullRepo --pattern "LEHA-Guard-Setup.exe" --pattern "SHA256SUMS.txt" --dir $outDir --clobber

$setupPath = Join-Path $outDir "LEHA-Guard-Setup.exe"
$sumsPath = Join-Path $outDir "SHA256SUMS.txt"
$expectedLine = (Get-Content $sumsPath | Where-Object { $_ -match "LEHA-Guard-Setup\.exe" } | Select-Object -First 1)
$expectedHash = ($expectedLine -split "\s+")[0].Trim().ToLowerInvariant()
$actualHash = (Get-FileHash $setupPath -Algorithm SHA256).Hash.ToLowerInvariant()

if ($actualHash -ne $expectedHash) {
    throw "SHA-256 verification failed for downloaded installer! Expected $expectedHash, got $actualHash."
}

Write-Host ""
Write-Host "Release published and verified successfully." -ForegroundColor Green
Write-Host "Setup EXE : $setupPath"
Write-Host "SHA-256   : $actualHash"
Write-Host "Release   : https://github.com/$fullRepo/releases/tag/$tag"
Write-Host "Social Preview Note: Upload docs/assets/social-preview.png manually under GitHub Repository Settings -> General -> Social preview." -ForegroundColor Yellow
