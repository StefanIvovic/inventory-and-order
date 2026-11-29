#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [string]$Project = 'inventory-and-order',
    [string]$File
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $File) { $File = Join-Path $repoRoot 'deploy/infra/rabbitmq/topology.json' }

function Format-Arguments($arguments) {
    if ($null -eq $arguments) { return '{}' }
    $pairs = @($arguments.PSObject.Properties | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" })
    return '{' + ($pairs -join ',') + '}'
}

function Test-Internal([string]$name) {
    return $name -like '*.permission-assignments' -or $name -like '*.permission-assignments.*' -or $name -like 'wolverine.response.*'
}

function Get-Topology($definitions) {
    $exchanges = @($definitions.exchanges |
        Where-Object { $_.name -and -not $_.name.StartsWith('amq.') -and $_.durable -and -not $_.auto_delete -and -not (Test-Internal $_.name) } |
        ForEach-Object { "exchange $($_.name) type=$($_.type) arguments=$(Format-Arguments $_.arguments)" })
    $queues = @($definitions.queues |
        Where-Object { $_.durable -and -not $_.auto_delete -and -not (Test-Internal $_.name) } |
        ForEach-Object { "queue $($_.name) arguments=$(Format-Arguments $_.arguments)" })
    $bindings = @($definitions.bindings |
        Where-Object { $_.source -and -not (Test-Internal $_.source) -and -not (Test-Internal $_.destination) } |
        ForEach-Object { "binding $($_.source) -> $($_.destination_type) $($_.destination) key=$($_.routing_key) arguments=$(Format-Arguments $_.arguments)" })
    return @($exchanges + $queues + $bindings | Sort-Object -Unique)
}

if (-not (Test-Path $File)) {
    Write-Error "Topology file not found: $File" -ErrorAction Continue
    exit 1
}

$container = & docker ps --filter "label=com.docker.compose.project=$Project" --filter 'label=com.docker.compose.service=rabbitmq' --format '{{.ID}}' | Select-Object -First 1
if (-not $container) {
    Write-Error "No running rabbitmq container in compose project '$Project'." -ErrorAction Continue
    exit 1
}

$export = & docker exec $container sh -c 'RABBITMQADMIN_USERNAME="$RABBITMQ_DEFAULT_USER" RABBITMQADMIN_PASSWORD="$RABBITMQ_DEFAULT_PASS" rabbitmqadmin --non-interactive definitions export_from_vhost --stdout'
if ($LASTEXITCODE -ne 0) {
    Write-Error "Exporting the broker's definitions failed." -ErrorAction Continue
    exit 1
}

$expected = Get-Topology (Get-Content -Raw -Path $File | ConvertFrom-Json)
$actual = Get-Topology (($export -join "`n") | ConvertFrom-Json)

$missing = @($expected | Where-Object { $_ -notin $actual })
$extra = @($actual | Where-Object { $_ -notin $expected })

if ($missing.Count -eq 0 -and $extra.Count -eq 0) {
    Write-Output 'Topology matches.'
    exit 0
}

foreach ($line in $missing) { Write-Output "missing on broker: $line" }
foreach ($line in $extra) { Write-Output "not in topology.json: $line" }
Write-Error "The broker and $File disagree." -ErrorAction Continue
exit 1
