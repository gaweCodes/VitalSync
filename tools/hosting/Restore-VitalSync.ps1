[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High', DefaultParameterSetName = 'Verify')]
param(
    [string] $Destination,
    [string] $Backup,
    [string] $KeyDestination,
    [string] $KeyBackup,
    [Parameter(ParameterSetName = 'Live', Mandatory)] [switch] $IntoRunningSystem,
    [string] $Project,
    [Parameter(ParameterSetName = 'Verify')] [string] $Image = 'postgres:18.3'
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VitalSyncHosting.psm1') -Force

$restoresData = [bool]($Destination -or $Backup)
$restoresKeys = [bool]($KeyDestination -or $KeyBackup)
if (-not $restoresData -and -not $restoresKeys) {
    throw 'Name what to restore: the data with -Destination or -Backup, the key store with -KeyDestination or -KeyBackup, or both.'
}

$inContainer = '/tmp/vitalsync-restore'

function Get-RoleName {
    param([string] $Line)

    if ($Line -cmatch '^(?:CREATE|ALTER) ROLE ("(?:[^"]|"")+"|[^\s;"]+)[\s;]') {
        $name = $Matches[1]
        if ($name.StartsWith('"')) {
            $name = $name.Substring(1, $name.Length - 2).Replace('""', '"')
        }

        $name
    }
}

function Read-Backup {
    param([string] $Destination, [string] $Path, [Parameter(Mandatory)] [string] $Prefix)

    if (-not $Path) {
        $Path = Get-LatestBackup -Destination $Destination -Prefix $Prefix
    }

    $manifestPath = Join-Path $Path 'manifest.json'
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        throw "'$Path' is not a VitalSync backup: it has no manifest.json."
    }

    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

    $invalid = @($manifest.databases | Where-Object { "$($_.name)" -cnotmatch '^[a-z0-9][a-z0-9-]*$' })
    if ($invalid.Count -gt 0) {
        $listed = ($invalid | ForEach-Object { "'$($_.name)'" }) -join ', '
        throw "The manifest of '$Path' names databases that are not VitalSync database names: $listed. Nothing was restored."
    }

    $globalsPath = Join-Path $Path 'globals.sql'
    if (-not (Test-Path -LiteralPath $globalsPath)) {
        throw "'$Path' is not a complete VitalSync backup: it has no globals.sql."
    }

    $globals = @(Get-Content -LiteralPath $globalsPath -Encoding UTF8)
    [pscustomobject]@{
        Path      = $Path
        Databases = @($manifest.databases)
        Globals   = $globals
        Roles     = @($globals | Where-Object { $_ -cmatch '^CREATE ROLE ' } | ForEach-Object { Get-RoleName -Line $_ })
    }
}

$selected = @()

if ($restoresData) {
    $data = Read-Backup -Destination $Destination -Path $Backup -Prefix 'vitalsync'
    if (@($data.Databases | Where-Object { $_.name -eq $KeyStoreDatabase }).Count -gt 0) {
        Write-Warning "The backup $($data.Path) still holds the key store '$KeyStoreDatabase'. It is left out: the key store is never restored together with the data."
        $data.Databases = @($data.Databases | Where-Object { $_.name -ne $KeyStoreDatabase })
    }
    $selected += $data
}

if ($restoresKeys) {
    $keys = Read-Backup -Destination $KeyDestination -Path $KeyBackup -Prefix $KeyStoreDatabase
    $names = @($keys.Databases | ForEach-Object { $_.name })
    if ($names.Count -ne 1 -or $names[0] -ne $KeyStoreDatabase) {
        throw "'$($keys.Path)' is not a backup of the key store: it must hold exactly '$KeyStoreDatabase', not $($names -join ', '). Nothing was restored."
    }
    $selected = @($keys) + $selected
}

function Restore-Roles {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] $Source)

    $existing = Get-Roles -Container $Container
    $kept = @($Source.Roles | Where-Object { $existing -ccontains $_ })
    $created = @($Source.Roles | Where-Object { $existing -cnotcontains $_ })
    if ($kept.Count -gt 0) {
        Write-Host "Keeping the existing roles $($kept -join ', ') as they are"
    }
    if ($created.Count -eq 0) {
        return
    }

    Write-Host "Creating the roles $($created -join ', ')"
    $statements = @($Source.Globals | Where-Object { $existing -cnotcontains (Get-RoleName -Line $_) })
    $file = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($file, (($statements -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false))
        Invoke-Docker -Arguments @('cp', $file, "${Container}:$inContainer/roles.sql") | Out-Null
    }
    finally {
        Remove-Item -LiteralPath $file -Force
    }

    Invoke-InPostgres -Container $Container -Command "psql -U postgres -X -q -v ON_ERROR_STOP=1 --file '$inContainer/roles.sql'" | Out-Null
}

function Restore-Backup {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] $Source)

    Invoke-Docker -Arguments @('exec', $Container, 'rm', '-rf', $inContainer) | Out-Null
    Invoke-Docker -Arguments @('cp', $Source.Path, "${Container}:$inContainer") | Out-Null

    Restore-Roles -Container $Container -Source $Source

    foreach ($database in $Source.Databases) {
        Write-Host "Restoring $($database.name)"
        $name = $database.name
        Invoke-InPostgres -Container $Container -Command "dropdb -U postgres --if-exists --force '$name'" | Out-Null
        Invoke-InPostgres -Container $Container -Command "createdb -U postgres '$name'" | Out-Null
        Invoke-InPostgres -Container $Container -Command "pg_restore -U postgres --exit-on-error --dbname '$name' '$inContainer/$name.dump'" | Out-Null
    }

    Invoke-Docker -Arguments @('exec', $Container, 'rm', '-rf', $inContainer) -AllowFailure | Out-Null
}

function Assert-Restored {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] $Source)

    $present = Get-ApplicationDatabases -Container $Container
    $failures = @()

    $roles = Get-Roles -Container $Container
    $missingRoles = @($Source.Roles | Where-Object { $roles -cnotcontains $_ })
    if ($missingRoles.Count -gt 0) {
        $failures += "the roles $($missingRoles -join ', ') are missing"
    }
    else {
        Write-Host "  roles: all $($Source.Roles.Count) of the backup present"
    }

    foreach ($database in $Source.Databases) {
        if ($present -notcontains $database.name) {
            $failures += "$($database.name) is missing"
            continue
        }

        $tables = Get-TableCount -Container $Container -Database $database.name
        if ($tables -ne $database.tables) {
            $failures += "$($database.name) has $tables tables instead of $($database.tables)"
        }
        else {
            Write-Host "  $($database.name): present, $tables tables as in the backup"
        }
    }

    if ($failures.Count -gt 0) {
        throw "The restore of $($Source.Path) does not match the backup: $($failures -join '; ')."
    }
}

function Assert-KeyStoreReplaceable {
    param([Parameter(Mandatory)] [string] $Container)

    if ((Get-ApplicationDatabases -Container $Container) -notcontains $KeyStoreDatabase) {
        return
    }

    $rows = Get-RowCount -Container $Container -Database $KeyStoreDatabase
    if ($rows -gt 0) {
        throw "The key store '$KeyStoreDatabase' is not empty: it holds $rows rows. A key store is restored only when it is lost, since an older one would bring back the keys of persons erased since. Nothing was restored."
    }
}

$paths = ($selected | ForEach-Object { $_.Path }) -join ' and '

if ($PSCmdlet.ParameterSetName -eq 'Verify') {
    $container = 'vitalsync-restore-check-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
    $password = [guid]::NewGuid().ToString('N')

    Write-Host "Checking $paths in a throwaway container; the running system is not touched"
    Invoke-Docker -Arguments @('run', '-d', '--name', $container, '-e', "POSTGRES_PASSWORD=$password", $Image) | Out-Null
    try {
        $deadline = (Get-Date).AddSeconds(90)
        while ((Invoke-Docker -Arguments @('exec', $container, 'pg_isready', '-h', '127.0.0.1', '-U', 'postgres') -AllowFailure).ExitCode -ne 0) {
            if ((Get-Date) -gt $deadline) {
                throw 'The throwaway PostgreSQL did not become ready within 90 seconds.'
            }
            Start-Sleep -Seconds 1
        }

        foreach ($source in $selected) {
            Restore-Backup -Container $container -Source $source
            Assert-Restored -Container $container -Source $source
        }
        Write-Host "$paths restore completely."
    }
    finally {
        Invoke-Docker -Arguments @('rm', '-f', '-v', $container) -AllowFailure | Out-Null
    }

    return
}

$Project = Resolve-ComposeProject -Project $Project
$postgres = Get-ServiceContainer -Project $Project -Service 'postgres'
$names = ($selected | ForEach-Object { $_.Databases } | ForEach-Object { $_.name }) -join ', '

if ($restoresKeys) {
    Assert-KeyStoreReplaceable -Container $postgres
}

if (-not $PSCmdlet.ShouldProcess("$names in '$Project'", "Replace with $paths")) {
    return
}

$services = @((Invoke-Docker -Arguments @('compose', '-p', $Project, 'ps', '--services', '--status', 'running')).Output -split "`r?`n" |
        Where-Object { $_ -and $_ -notin @('postgres', 'messaging', 'vitalsync-dashboard') })

if ($services.Count -gt 0) {
    Write-Host "Stopping $($services -join ', ')"
    Invoke-Docker -Arguments (@('compose', '-p', $Project, 'stop') + $services) | Out-Null
}

try {
    if ($restoresKeys) {
        Assert-KeyStoreReplaceable -Container $postgres
    }

    foreach ($source in $selected) {
        Restore-Backup -Container $postgres -Source $source
        Assert-Restored -Container $postgres -Source $source
    }
}
finally {
    if ($services.Count -gt 0) {
        Write-Host "Starting $($services -join ', ')"
        Invoke-Docker -Arguments (@('compose', '-p', $Project, 'start') + $services) | Out-Null
    }
}

Write-Host "Restored $names in '$Project' from $paths"