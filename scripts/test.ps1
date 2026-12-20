#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [ValidateSet('All', 'BuildingBlocks', 'RepoChecks', 'Identity', 'Product', 'Inventory', 'Order', 'Gateway')]
    [string]$Suite = 'All'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path $PSScriptRoot -Parent

$suites = [ordered]@{
    BuildingBlocks = @{ Feed = $null; Solution = 'src/building-blocks/BuildingBlocks.slnx' }
    RepoChecks     = @{ Feed = $null; Solution = 'tools/RepoChecks.slnx' }
    Identity       = @{ Feed = 'identity'; Solution = 'src/services/identity/Identity.slnx' }
    Product        = @{ Feed = 'product'; Solution = 'src/services/product/Product.slnx' }
    Inventory      = @{ Feed = 'inventory'; Solution = 'src/services/inventory/Inventory.slnx' }
    Order          = @{ Feed = 'order'; Solution = 'src/services/order/Order.slnx' }
    Gateway        = @{ Feed = $null; Solution = 'src/gateway/Gateway.slnx' }
}

$sdkLine = Select-String -Path (Join-Path $repoRoot 'deploy/versions.env') -Pattern '^DOTNET_SDK_IMAGE=(.+)$'
if (-not $sdkLine) { throw 'DOTNET_SDK_IMAGE is missing from deploy/versions.env.' }
$sdkImage = $sdkLine.Matches[0].Groups[1].Value.Trim()

function Invoke-Suite([string]$name, [hashtable]$suite) {
    if ($suite.Feed) {
        & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'restore-feed.ps1') -Service $suite.Feed | Out-Host
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Restoring the package feed for $($suite.Feed) failed." -ErrorAction Continue
            return $false
        }
    }

    $container = 'iao-tests-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
    $copy = "mkdir /work && tar -C /repo --exclude=./.git --exclude=./src/web --exclude=./tests/e2e/node_modules --exclude='*/bin' --exclude='*/obj' -cf - . | tar -C /work -xf -"
    $script = "set -e; apk add --no-cache --quiet docker-cli; $copy; cd /work; dotnet test --solution $($suite.Solution)"
    $arguments = @(
        'run', '--rm', '--name', $container, '--label', "iao.test-run=$name",
        '-v', "${repoRoot}:/repo:ro",
        '-v', '/var/run/docker.sock:/var/run/docker.sock',
        '-e', 'TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal',
        '-e', 'DOTNET_NOLOGO=1',
        '-e', 'DOTNET_CLI_TELEMETRY_OPTOUT=1',
        $sdkImage, 'sh', '-c', $script
    )

    try {
        & docker @arguments | Out-Host
        return $LASTEXITCODE -eq 0
    }
    finally {
        & docker rm -f $container *> $null
    }
}

$selected = if ($Suite -eq 'All') { @($suites.Keys) } else { @($Suite) }
$results = [System.Collections.Generic.List[string]]::new()
$exitCode = 0
try {
    foreach ($name in $selected) {
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        $passed = Invoke-Suite $name $suites[$name]
        $line = '{0} {1} ({2:mm\:ss})' -f $(if ($passed) { 'PASS' } else { 'FAIL' }), $name, $watch.Elapsed
        $results.Add($line)
        Write-Host $line
        if (-not $passed) { $exitCode = 1 }
    }
}
finally {
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'check-test-cleanup.ps1')
    if ($LASTEXITCODE -ne 0) { $exitCode = 1 }
}

if ($results.Count -gt 1) {
    Write-Host ''
    $results | ForEach-Object { Write-Host $_ }
}

exit $exitCode
