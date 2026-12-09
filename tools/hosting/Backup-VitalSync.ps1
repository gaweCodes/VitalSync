[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Destination,
    [Parameter(Mandatory)] [string] $KeyDestination,
    [string] $OpenBaoDestination,
    [string] $OpenBaoLogin,
    [string] $Project
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VitalSyncHosting.psm1') -Force

if ([bool]$OpenBaoDestination -ne [bool]$OpenBaoLogin) {
    throw 'Pass -OpenBaoDestination and -OpenBaoLogin together, or neither.'
}

Assert-SeparateDestinations -Paths @(@($Destination, $KeyDestination, $OpenBaoDestination) | Where-Object { $_ })

$Project = Resolve-ComposeProject -Project $Project
$postgres = Get-ServiceContainer -Project $Project -Service 'postgres'
$openBao = Get-ServiceContainer -Project $Project -Service 'openbao' -Optional
if ($openBao -and -not $OpenBaoDestination) {
    throw "'$Project' runs OpenBao, which holds the master key of the key store. Pass -OpenBaoDestination and -OpenBaoLogin so that it is backed up too. Nothing was backed up."
}
if (-not $openBao -and $OpenBaoDestination) {
    Write-Warning "'$Project' runs no OpenBao yet. Only the databases are backed up."
}
if ($openBao) {
    $login = Read-OpenBaoLogin -Path $OpenBaoLogin
}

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

if ($openBao) {
    $snapshot = Save-OpenBaoSnapshot -Container $openBao -Project $Project -Login $login -Destination $OpenBaoDestination -Prefix $OpenBaoBackupPrefix
    Remove-ExpiredBackups -Destination $OpenBaoDestination -Prefix $OpenBaoBackupPrefix -RetentionDays 7
    Write-Host "Backed up OpenBao to $snapshot"
}