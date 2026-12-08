[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Destination,
    [Parameter(Mandatory)] [string] $KeyDestination,
    [string] $Project
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VitalSyncHosting.psm1') -Force

Assert-SeparateDestinations -Destination $Destination -KeyDestination $KeyDestination

$Project = Resolve-ComposeProject -Project $Project
$postgres = Get-ServiceContainer -Project $Project -Service 'postgres'
$all = Get-ApplicationDatabases -Container $postgres
$hasKeyStore = $all -contains $KeyStoreDatabase
if (-not $hasKeyStore) {
    Write-Warning "The PostgreSQL server of '$Project' holds no key store '$KeyStoreDatabase' yet. Only the data is backed up."
}

$databases = @($all | Where-Object { $_ -ne $KeyStoreDatabase })
if ($databases.Count -eq 0) {
    throw "The PostgreSQL server of '$Project' holds no application database besides the key store, so there is nothing to back up."
}

$data = Save-Backup -Container $postgres -Project $Project -Databases $databases -Destination $Destination -Prefix 'vitalsync'
Remove-ExpiredBackups -Destination $Destination -Prefix 'vitalsync' -RetentionDays 30
Write-Host "Backed up $($databases.Count) databases to $data"

if ($hasKeyStore) {
    $keys = Save-Backup -Container $postgres -Project $Project -Databases @($KeyStoreDatabase) -Destination $KeyDestination -Prefix $KeyStoreDatabase
    Remove-ExpiredBackups -Destination $KeyDestination -Prefix $KeyStoreDatabase -RetentionDays 7
    Write-Host "Backed up the key store to $keys"
}