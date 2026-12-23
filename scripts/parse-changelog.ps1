<#
.SYNOPSIS
    Parses and strictly validates CHANGELOG.md against SemVer rules and existing Git tags.
    Outputs a JSON object describing the top version, release notes, validation errors,
    and whether a new release should be triggered.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ChangelogPath,

    [string[]]$ExistingTags = @(),

    [string]$DiffText = '',

    [switch]$StrictRequireNewRelease,

    [switch]$AsJson
)

$ErrorActionPreference = 'Stop'

function ConvertTo-SemVerTuple([string]$v) {
    $clean = $v.Trim().TrimStart('v')
    if ($clean -notmatch '^(\d+)\.(\d+)\.(\d+)$') { return $null }
    return [PSCustomObject]@{
        Major = [int]$Matches[1]
        Minor = [int]$Matches[2]
        Patch = [int]$Matches[3]
        Text  = "$($Matches[1]).$($Matches[2]).$($Matches[3])"
    }
}

function Compare-SemVer($a, $b) {
    if ($a.Major -ne $b.Major) { return [Math]::Sign($a.Major - $b.Major) }
    if ($a.Minor -ne $b.Minor) { return [Math]::Sign($a.Minor - $b.Minor) }
    return [Math]::Sign($a.Patch - $b.Patch)
}

function Strip-HtmlComments([string]$text) {
    return ([regex]::Replace($text, '(?s)<!--.*?-->', '')).Trim()
}

if (-not (Test-Path -LiteralPath $ChangelogPath)) {
    throw "CHANGELOG.md not found at: $ChangelogPath"
}

$rawLines = Get-Content -LiteralPath $ChangelogPath -Encoding UTF8

# 1. Inspect every level-2 heading `## [...]`
$sections = @()
$seenVersions = @{}
$current = $null

for ($i = 0; $i -lt $rawLines.Count; $i++) {
    $line = $rawLines[$i]
    if ($line -match '^##\s+\[([^\]]+)\](.*)$') {
        if ($null -ne $current) { $sections += $current }
        $label = $Matches[1].Trim()
        $rest  = $Matches[2].Trim()
        $isUnreleased = ($label -ieq 'Unreleased')
        $verObj = $null
        $dateStr = ''

        if (-not $isUnreleased) {
            $verObj = ConvertTo-SemVerTuple $label
            if ($null -eq $verObj) {
                throw "Invalid version heading on line $($i + 1): '## [$label]$rest'. Expected SemVer '## [X.Y.Z]' or '## [X.Y.Z] - YYYY-MM-DD'."
            }
            if ($rest -ne '' -and $rest -notmatch '^-\s*(\d{4}-\d{2}-\d{2})$') {
                throw "Invalid date format on line $($i + 1): '$line'. Expected '## [X.Y.Z] - YYYY-MM-DD'."
            }
            if ($rest -match '^-\s*(\d{4}-\d{2}-\d{2})$') {
                $dateStr = $Matches[1]
            }
            if ($seenVersions.ContainsKey($verObj.Text)) {
                throw "Duplicate version heading '[$($verObj.Text)]' found on line $($i + 1) in CHANGELOG.md."
            }
            $seenVersions[$verObj.Text] = $true
        }

        $current = [PSCustomObject]@{
            Label        = $label
            IsUnreleased = $isUnreleased
            Version      = $verObj
            Date         = $dateStr
            LineNumber   = $i + 1
            BodyLines    = New-Object System.Collections.Generic.List[string]
        }
    }
    elseif ($null -ne $current) {
        $current.BodyLines.Add($line)
    }
}
if ($null -ne $current) { $sections += $current }

$versionSections = @($sections | Where-Object { -not $_.IsUnreleased })

# Verify descending SemVer order inside CHANGELOG.md
for ($j = 1; $j -lt $versionSections.Count; $j++) {
    $prev = $versionSections[$j - 1].Version
    $curr = $versionSections[$j].Version
    if ((Compare-SemVer $prev $curr) -le 0) {
        throw "CHANGELOG.md version order invalid: [$($prev.Text)] (line $($versionSections[$j - 1].LineNumber)) must be strictly greater than [$($curr.Text)] (line $($versionSections[$j].LineNumber))."
    }
}

# Parse existing repo SemVer tags
$tagSet = @{}
$latestTagObj = $null
foreach ($t in $ExistingTags) {
    if ([string]::IsNullOrWhiteSpace($t)) { continue }
    $trimmed = $t.Trim()
    $tagSet[$trimmed.ToLowerInvariant()] = $true
    $sv = ConvertTo-SemVerTuple $trimmed
    if ($null -ne $sv) {
        $tagSet[("v" + $sv.Text).ToLowerInvariant()] = $true
        if ($null -eq $latestTagObj -or (Compare-SemVer $sv $latestTagObj) -gt 0) {
            $latestTagObj = $sv
        }
    }
}
$latestTagStr = if ($null -ne $latestTagObj) { "v$($latestTagObj.Text)" } else { '' }

# Check whether this commit's diff explicitly introduced a new version heading
$diffAddedVersionHeadings = @()
if (-not [string]::IsNullOrWhiteSpace($DiffText)) {
    foreach ($dl in ($DiffText -split "`r?`n")) {
        if ($dl -match '^\+##\s+\[([^\]]+)\]') {
            $lbl = $Matches[1].Trim()
            if ($lbl -ine 'Unreleased') {
                $diffAddedVersionHeadings += $lbl
            }
        }
    }
}

if ($versionSections.Count -eq 0) {
    $result = [PSCustomObject]@{
        ShouldRelease = $false
        Reason        = 'No versioned section found in CHANGELOG.md (only [Unreleased]).'
        Version       = ''
        Tag           = ''
        Date          = ''
        LatestTag     = $latestTagStr
        Notes         = ''
    }
    if ($AsJson) { $result | ConvertTo-Json -Depth 5 } else { $result }
    return
}

$top = $versionSections[0]
$topVer = $top.Version
$topTag = "v$($topVer.Text)"
$cleanNotes = Strip-HtmlComments ($top.BodyLines -join "`n")

if ([string]::IsNullOrWhiteSpace($cleanNotes)) {
    throw "Version section [$($topVer.Text)] in CHANGELOG.md has no release notes content."
}

$tagAlreadyExists = $tagSet.ContainsKey($topTag.ToLowerInvariant()) -or $tagSet.ContainsKey($topVer.Text.ToLowerInvariant())

# Case 1: The commit diff explicitly added a version heading
if ($diffAddedVersionHeadings.Count -gt 0) {
    if ($tagAlreadyExists) {
        throw "Release check failed: Tag '$topTag' already exists in the repository. Increment to a version strictly greater than '$latestTagStr'."
    }
    if ($null -ne $latestTagObj -and (Compare-SemVer $topVer $latestTagObj) -le 0) {
        throw "Release check failed: New version '$topTag' is not strictly greater than latest tag '$latestTagStr'."
    }
    $result = [PSCustomObject]@{
        ShouldRelease = $true
        Reason        = "New version '$topTag' detected in CHANGELOG.md (strictly greater than '$latestTagStr')."
        Version       = $topVer.Text
        Tag           = $topTag
        Date          = $top.Date
        LatestTag     = $latestTagStr
        Notes         = $cleanNotes
    }
}
# Case 2: No new heading in diff (e.g., only [Unreleased] edited, or local release script / first release)
elseif ($tagAlreadyExists) {
    if ($StrictRequireNewRelease) {
        throw "Tag '$topTag' already exists on GitHub. Move [Unreleased] items into a new version strictly greater than '$latestTagStr' first."
    }
    $result = [PSCustomObject]@{
        ShouldRelease = $false
        Reason        = "Top version '$topTag' is already released; no new version section was added."
        Version       = $topVer.Text
        Tag           = $topTag
        Date          = $top.Date
        LatestTag     = $latestTagStr
        Notes         = $cleanNotes
    }
}
else {
    # Top version in CHANGELOG.md has not been tagged yet!
    if ($null -ne $latestTagObj -and (Compare-SemVer $topVer $latestTagObj) -le 0) {
        throw "Release check failed: Unreleased top version '$topTag' must be strictly greater than latest existing tag '$latestTagStr'."
    }
    $result = [PSCustomObject]@{
        ShouldRelease = $true
        Reason        = if ($latestTagStr) { "Version '$topTag' is ready to release (> $latestTagStr)." } else { "Initial release '$topTag' is ready." }
        Version       = $topVer.Text
        Tag           = $topTag
        Date          = $top.Date
        LatestTag     = $latestTagStr
        Notes         = $cleanNotes
    }
}

if ($AsJson) { $result | ConvertTo-Json -Depth 5 } else { $result }
