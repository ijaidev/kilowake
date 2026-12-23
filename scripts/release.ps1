<#
.SYNOPSIS
    PowerGuard local GitHub Release & Changelog promotion script.

.DESCRIPTION
    1) `-PromoteVersion X.Y.Z`: Moves items under `## [Unreleased]` in CHANGELOG.md into a new
       dated `## [X.Y.Z] - YYYY-MM-DD` section after validating strict SemVer ordering.
    2) Default mode: Parses CHANGELOG.md, validates against existing GitHub tags & releases
       (strictly greater SemVer, tag doesn't already exist, non-empty notes), builds the
       version-stamped Windows installer + portable ZIP + SHA256SUMS.txt via build.ps1,
       creates the GitHub tag, and publishes the GitHub Release with all assets attached.
    3) `-DryRun`: Runs all changelog & GitHub tag checks without modifying GitHub or creating a release.

.EXAMPLE
    .\scripts\release.ps1 -PromoteVersion 4.3.0
    .\scripts\release.ps1 -DryRun
    .\scripts\release.ps1 -Repo ijaidev/powerguard
#>

[CmdletBinding()]
param(
    [string]$Repo = 'ijaidev/powerguard',
    [string]$PromoteVersion,
    [string]$TargetBranch = 'main',
    [switch]$DryRun,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

$RootDir       = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$ChangelogPath = Join-Path $RootDir 'CHANGELOG.md'
$ParserScript  = Join-Path $RootDir 'scripts\parse-changelog.ps1'
$BuildScript   = Join-Path $RootDir 'build.ps1'
$DistDir       = Join-Path $RootDir 'dist'

function Resolve-GhCli {
    $pluginGh = Join-Path $env:USERPROFILE '.gemini\config\plugins\github\skills\github\scripts\gh.cmd'
    if (Test-Path -LiteralPath $pluginGh) { return $pluginGh }
    $sysGh = Get-Command 'gh' -ErrorAction SilentlyContinue
    if ($sysGh) { return $sysGh.Source }
    throw "GitHub CLI (gh) not found. Install gh or enable the Antigravity GitHub plugin."
}

$Gh = Resolve-GhCli

# Helper: Fetch all existing tags from GitHub
function Get-RemoteTags {
    $raw = & $Gh api --paginate "repos/$Repo/tags" --jq '.[].name' 2>&1
    if ($LASTEXITCODE -ne 0) {
        if ("$raw" -match '404') { return @() }
        throw "Failed to fetch tags from $Repo`: $raw"
    }
    return @($raw | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}

# Helper: Check if a GitHub release already exists for a tag (exit-code safe in pwsh 7+)
function Test-RemoteReleaseExists([string]$tag) {
    $list = @(& $Gh release list -R $Repo --limit 100 --json tagName --jq '.[].tagName')
    if ($LASTEXITCODE -ne 0) { return $false }
    return ($list -contains $tag)
}

# ==================== MODE 1: PROMOTE [UNRELEASED] -> [X.Y.Z] ====================
if ($PromoteVersion) {
    $ver = $PromoteVersion.Trim().TrimStart('v')
    if ($ver -notmatch '^\d+\.\d+\.\d+$') {
        throw "PromoteVersion '$PromoteVersion' must be SemVer MAJOR.MINOR.PATCH (e.g. 4.3.0)."
    }

    $existingTags = Get-RemoteTags
    $raw = Get-Content -LiteralPath $ChangelogPath -Raw -Encoding UTF8

    $mUnrel = [regex]::Match($raw, '(?ms)^## \[Unreleased\]\s*\r?\n(.*?)(?=^## \[|\z)')
    if (-not $mUnrel.Success) {
        throw "Could not locate '## [Unreleased]' section in CHANGELOG.md."
    }

    $unrelBody = $mUnrel.Groups[1].Value
    $unrelEffective = ([regex]::Replace($unrelBody, '(?s)<!--.*?-->', '')).Trim()
    if ([string]::IsNullOrWhiteSpace($unrelEffective)) {
        throw "The [Unreleased] section in CHANGELOG.md is empty. Add your changes there before promoting to v$ver."
    }

    $today = (Get-Date).ToString('yyyy-MM-dd')
    $newSection = "## [Unreleased]`r`n`r`n<!-- Add upcoming changes here. -->`r`n`r`n## [$ver] - $today`r`n`r`n$unrelEffective`r`n`r`n"
    $updated = $raw.Substring(0, $mUnrel.Index) + $newSection + $raw.Substring($mUnrel.Index + $mUnrel.Length)

    # Validate the promoted changelog before saving!
    $tmpPath = Join-Path $env:TEMP ("changelog_validate_" + [Guid]::NewGuid().ToString('N') + '.md')
    try {
        [System.IO.File]::WriteAllText($tmpPath, $updated, [System.Text.UTF8Encoding]::new($false))
        $check = & $ParserScript -ChangelogPath $tmpPath -ExistingTags $existingTags -StrictRequireNewRelease
        Write-Host "Validated promotion: $($check.Reason)" -ForegroundColor Green
        [System.IO.File]::WriteAllText($ChangelogPath, $updated, [System.Text.UTF8Encoding]::new($false))
        Write-Host "Updated CHANGELOG.md -> [$ver] - $today. Commit & push to '$TargetBranch' to trigger automated release, or run scripts\release.ps1 now." -ForegroundColor Cyan
    } finally {
        if (Test-Path -LiteralPath $tmpPath) { Remove-Item -LiteralPath $tmpPath -Force -ErrorAction SilentlyContinue }
    }
    return
}

# ==================== MODE 2: VALIDATE, BUILD, TAG & RELEASE ====================
Write-Host "Checking GitHub tags on $Repo..." -ForegroundColor Cyan
$existingTags = Get-RemoteTags
$parsed = & $ParserScript -ChangelogPath $ChangelogPath -ExistingTags $existingTags -StrictRequireNewRelease

$version = $parsed.Version
$tag     = $parsed.Tag
$notes   = $parsed.Notes

if (Test-RemoteReleaseExists $tag) {
    throw "A GitHub Release for tag '$tag' already exists on $Repo."
}

Write-Host "Validation passed!" -ForegroundColor Green
Write-Host "  Version:    $version"
Write-Host "  New Tag:    $tag"
Write-Host "  Latest Tag: $(if ($parsed.LatestTag) { $parsed.LatestTag } else { '(none — initial release)' })"

if ($DryRun) {
    Write-Host "`n[DryRun] Release notes preview:`n$notes`n" -ForegroundColor Yellow
    Write-Host "[DryRun] Skipping build, tagging, and GitHub Release creation." -ForegroundColor Yellow
    return
}

# Build version-stamped binaries + Windows installer + portable ZIP + SHA256SUMS.txt
if (-not $SkipBuild) {
    & $BuildScript -Version $version
    if ($LASTEXITCODE -ne 0) { throw "build.ps1 failed ($LASTEXITCODE)" }
}

$setupExe    = Join-Path $DistDir "PowerGuard-Setup-v$version.exe"
$portableZip = Join-Path $DistDir "PowerGuard-Portable-v$version.zip"
$shaSums     = Join-Path $DistDir 'SHA256SUMS.txt'

foreach ($asset in @($setupExe, $portableZip, $shaSums)) {
    if (-not (Test-Path -LiteralPath $asset)) { throw "Expected build artifact missing: $asset" }
}

# Resolve target commit SHA on GitHub
$headSha = (& $Gh api "repos/$Repo/git/ref/heads/$TargetBranch" --jq '.object.sha').Trim()
if (-not $headSha) { throw "Could not resolve HEAD SHA for branch '$TargetBranch' on $Repo." }

# Create annotated Git tag via GitHub Git Data API
Write-Host "Creating annotated tag '$tag' on $Repo @ $($headSha.Substring(0, 7))..." -ForegroundColor Cyan
$tmpTagJson = Join-Path $env:TEMP ("pg_tag_" + [Guid]::NewGuid().ToString('N') + '.json')
$tmpRefJson = Join-Path $env:TEMP ("pg_ref_" + [Guid]::NewGuid().ToString('N') + '.json')
$tmpNotes   = Join-Path $env:TEMP ("pg_notes_" + [Guid]::NewGuid().ToString('N') + '.md')

try {
    $tagPayload = @{
        tag     = $tag
        message = "Release PowerGuard $tag"
        object  = $headSha
        type    = 'commit'
    } | ConvertTo-Json -Compress
    [System.IO.File]::WriteAllText($tmpTagJson, $tagPayload, [System.Text.UTF8Encoding]::new($false))
    $tagObj = (& $Gh api -X POST "repos/$Repo/git/tags" --input $tmpTagJson) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or -not $tagObj.sha) { throw "Failed to create tag object for $tag" }

    $refPayload = @{
        ref = "refs/tags/$tag"
        sha = $tagObj.sha
    } | ConvertTo-Json -Compress
    [System.IO.File]::WriteAllText($tmpRefJson, $refPayload, [System.Text.UTF8Encoding]::new($false))
    $null = & $Gh api -X POST "repos/$Repo/git/refs" --input $tmpRefJson
    if ($LASTEXITCODE -ne 0) { throw "Failed to create tag ref refs/tags/$tag" }

    # Build rich release body with Changelog notes + SHA-256 verification table
    $checksumText = (Get-Content -LiteralPath $shaSums -Raw).Trim()
    $releaseBody = @"
$notes

---

### Downloads
- **`PowerGuard-Setup-v$version.exe`** — Recommended one-click Windows 11/10 installer (Start Menu, Installed Apps entry, uninstaller, preserves settings across updates).
- **`PowerGuard-Portable-v$version.zip`** — Standalone portable build (`portable.flag` included).

### SHA-256 Checksums
``````text
$checksumText
``````
"@
    [System.IO.File]::WriteAllText($tmpNotes, $releaseBody, [System.Text.UTF8Encoding]::new($false))

    Write-Host "Publishing GitHub Release PowerGuard $tag and uploading assets..." -ForegroundColor Cyan
    $relUrl = & $Gh release create $tag `
        -R $Repo `
        --title "PowerGuard $tag" `
        --notes-file $tmpNotes `
        $setupExe `
        $portableZip `
        $shaSums
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed" }

    Write-Host "Release published successfully: $relUrl" -ForegroundColor Green
} finally {
    foreach ($f in @($tmpTagJson, $tmpRefJson, $tmpNotes)) {
        if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force -ErrorAction SilentlyContinue }
    }
}
