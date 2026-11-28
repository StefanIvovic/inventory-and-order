#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Service,
    [string]$Feed = 'artifacts/packages',
    [string]$PackagesProps
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$feedPath = [System.IO.Path]::GetFullPath($(if ([System.IO.Path]::IsPathRooted($Feed)) { $Feed } else { Join-Path $repoRoot $Feed }))
$props = if ($PackagesProps) { $PackagesProps } else { Join-Path $repoRoot "src/services/$Service/Directory.Packages.props" }

function Test-InFeed([string]$id, [string]$version) {
    return Test-Path (Join-Path $feedPath "$id.$version.nupkg")
}

function Test-Tag([string]$tag) {
    & git -C $repoRoot rev-parse -q --verify "refs/tags/$tag" *> $null
    return $LASTEXITCODE -eq 0
}

function Invoke-AtTag([string]$tag, [scriptblock]$action) {
    $worktree = Join-Path ([System.IO.Path]::GetTempPath()) ("iao-feed-" + [guid]::NewGuid().ToString('N'))
    try {
        & git -C $repoRoot worktree add --detach --quiet $worktree $tag
        if ($LASTEXITCODE -ne 0) { throw "git worktree add failed for $tag" }
        & $action $worktree
    }
    finally {
        if (Test-Path $worktree) {
            & git -C $repoRoot worktree remove --force $worktree *> $null
        }
        & git -C $repoRoot worktree prune *> $null
    }
}

function Restore-BuildingBlocks($pins) {
    if ($pins.Count -eq 0) {
        Write-Output "Service '$Service' pins no BuildingBlocks packages."
        return
    }

    $versions = @($pins.Version | Sort-Object -Unique)
    if ($versions.Count -ne 1) {
        throw "Service '$Service' pins different BuildingBlocks versions: $($versions -join ', ')."
    }

    $version = $versions[0]
    if ($version -notmatch '^\d+\.\d+\.\d+$') {
        throw "BuildingBlocks pin '$version' is not a tagged release (x.y.z)."
    }

    if (@($pins | Where-Object { -not (Test-InFeed $_.Id $version) }).Count -eq 0) {
        Write-Output "BuildingBlocks $version is already in the feed."
        return
    }

    $tag = "building-blocks/v$version"
    if (-not (Test-Tag $tag)) {
        throw "Tag '$tag' does not exist. Fetch tags or release BuildingBlocks $version first."
    }

    Invoke-AtTag $tag {
        param($worktree)
        & pwsh -NoProfile -File (Join-Path $worktree 'scripts/pack.ps1') -Output $feedPath
        if ($LASTEXITCODE -ne 0) { throw "Packing $tag failed" }
    }

    $stillMissing = @($pins | Where-Object { -not (Test-InFeed $_.Id $version) })
    if ($stillMissing.Count -gt 0) {
        throw "Packing $tag did not produce: $(($stillMissing.Id) -join ', ')"
    }

    Write-Output "BuildingBlocks $version packed from $tag into $feedPath."
}

function Restore-Contracts($pin) {
    $id = $pin.Id
    $version = $pin.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') {
        throw "$id pin '$version' is not a tagged release (x.y.z)."
    }

    if (Test-InFeed $id $version) {
        Write-Output "$id $version is already in the feed."
        return
    }

    $name = $id.Substring(0, $id.Length - '.Contracts'.Length)
    $owner = Join-Path $repoRoot "src/services/$($name.ToLowerInvariant())"
    $buildProps = Join-Path $owner 'Directory.Build.props'
    if (-not (Test-Path $buildProps)) {
        throw "No service folder with Directory.Build.props for $id at $owner."
    }

    [xml]$build = Get-Content -Raw -Path $buildProps
    $prefixNode = $build.SelectSingleNode('//MinVerTagPrefix')
    if ($null -eq $prefixNode -or -not $prefixNode.InnerText) {
        throw "$buildProps has no MinVerTagPrefix for $id."
    }

    $tag = "$($prefixNode.InnerText)$version"
    if (-not (Test-Tag $tag)) {
        throw "Tag '$tag' does not exist. Fetch tags or release $id $version first."
    }

    $relativeProject = "src/services/$($name.ToLowerInvariant())/$id/$id.csproj"
    Invoke-AtTag $tag {
        param($worktree)
        $project = Join-Path $worktree $relativeProject
        if (-not (Test-Path $project)) { throw "Tag $tag has no $relativeProject" }
        New-Item -ItemType Directory -Force -Path (Join-Path $worktree 'artifacts/packages') | Out-Null
        & dotnet pack $project -c Release -o $feedPath --nologo
        if ($LASTEXITCODE -ne 0) { throw "Packing $id at $tag failed" }
    }

    if (-not (Test-InFeed $id $version)) {
        throw "Packing $tag did not produce $id $version."
    }

    Write-Output "$id $version packed from $tag into $feedPath."
}

if (-not (Test-Path $props)) {
    Write-Error "No Directory.Packages.props for service '$Service' at $props." -ErrorAction Continue
    exit 1
}

[xml]$xml = Get-Content -Raw -Path $props
$all = @($xml.SelectNodes('//PackageVersion') | ForEach-Object { [pscustomobject]@{ Id = $_.Include; Version = $_.Version } })
$buildingBlocks = @($all | Where-Object { $_.Id -like 'BuildingBlocks.*' })
$contracts = @($all | Where-Object { $_.Id -like '*.Contracts' })

try {
    New-Item -ItemType Directory -Force -Path $feedPath | Out-Null
    Restore-BuildingBlocks $buildingBlocks
    foreach ($pin in $contracts) { Restore-Contracts $pin }
    exit 0
}
catch {
    Write-Error $_ -ErrorAction Continue
    exit 1
}
