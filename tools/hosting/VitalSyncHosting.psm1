Set-StrictMode -Version Latest

function Invoke-Docker {
    param([Parameter(Mandatory)] [string[]] $Arguments, [switch] $AllowFailure)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & docker @Arguments 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }

    $text = ($output | ForEach-Object { "$_" }) -join [Environment]::NewLine
    if ($exitCode -ne 0 -and -not $AllowFailure) {
        throw "docker $($Arguments[0..1] -join ' ') failed with exit code ${exitCode}:$([Environment]::NewLine)$text"
    }

    [pscustomobject]@{ ExitCode = $exitCode; Output = $text }
}

function Resolve-ComposeProject {
    param([string] $Project)

    if ($Project) {
        return $Project
    }

    $names = @((Invoke-Docker -Arguments @('compose', 'ls', '--all', '--format', 'json')).Output |
            ConvertFrom-Json |
            ForEach-Object { $_.Name } |
            Where-Object { $_ -like 'aspire-vitalsync-*' })

    if ($names.Count -ne 1) {
        throw "Expected exactly one VitalSync Compose project, found $($names.Count): $($names -join ', '). Pass -Project explicitly."
    }

    $names[0]
}

function Get-ServiceContainer {
    param([Parameter(Mandatory)] [string] $Project, [Parameter(Mandatory)] [string] $Service)

    $id = (Invoke-Docker -Arguments @('compose', '-p', $Project, 'ps', '-q', $Service)).Output.Trim()
    if (-not $id) {
        throw "The Compose project '$Project' has no running '$Service' container."
    }

    $id
}

function Invoke-InPostgres {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] [string] $Command)

    if ($Command.Contains('"')) {
        throw 'Commands run inside PostgreSQL must not contain double quotes; Windows PowerShell does not pass them through to docker intact.'
    }

    (Invoke-Docker -Arguments @('exec', $Container, 'sh', '-c', ('PGPASSWORD=$POSTGRES_PASSWORD ' + $Command))).Output
}

function Get-ApplicationDatabases {
    param([Parameter(Mandatory)] [string] $Container)

    $query = 'psql -U postgres -At -c ''SELECT datname FROM pg_database WHERE NOT datistemplate AND datname <> $$postgres$$ ORDER BY datname'''
    @((Invoke-InPostgres -Container $Container -Command $query) -split "`r?`n" | Where-Object { $_ })
}

function Get-Roles {
    param([Parameter(Mandatory)] [string] $Container)

    $query = 'psql -U postgres -At -c ''SELECT rolname FROM pg_roles ORDER BY rolname'''
    @((Invoke-InPostgres -Container $Container -Command $query) -split "`r?`n" | Where-Object { $_ })
}

function Get-TableCount {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] [string] $Database)

    $query = "psql -U postgres -At --dbname '$Database' -c " +
        '''SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ($$pg_catalog$$, $$information_schema$$)'''
    [int](Invoke-InPostgres -Container $Container -Command $query).Trim()
}

function Get-LatestBackup {
    param([Parameter(Mandatory)] [string] $Destination, [Parameter(Mandatory)] [string] $Prefix)

    $pattern = '^' + [regex]::Escape($Prefix) + '-\d{8}-\d{6}$'
    $latest = Get-ChildItem -LiteralPath $Destination -Directory |
        Where-Object { $_.Name -match $pattern } |
        Sort-Object Name -Descending |
        Select-Object -First 1

    if (-not $latest) {
        throw "No backup named '$Prefix-<timestamp>' was found in '$Destination'."
    }

    $latest.FullName
}

function Get-RowCount {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] [string] $Database)

    $query = "psql -U postgres -At --dbname '$Database' -c " +
        '''SELECT coalesce(sum((xpath($$/row/c/text()$$, query_to_xml(format($$SELECT count(*) AS c FROM %I.%I$$, schemaname, tablename), false, true, $$$$)))[1]::text::bigint), 0) FROM pg_tables WHERE schemaname NOT IN ($$pg_catalog$$, $$information_schema$$)'''
    [long](Invoke-InPostgres -Container $Container -Command $query).Trim()
}

function Assert-SeparateDestinations {
    param([Parameter(Mandatory)] [string] $Destination, [Parameter(Mandatory)] [string] $KeyDestination)

    $separator = [IO.Path]::DirectorySeparatorChar
    $data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination).TrimEnd('\', '/') + $separator
    $keys = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($KeyDestination).TrimEnd('\', '/') + $separator

    if ($data.StartsWith($keys, [StringComparison]::OrdinalIgnoreCase) -or $keys.StartsWith($data, [StringComparison]::OrdinalIgnoreCase)) {
        throw "The backups of the key store must not lie in the same folder as the backups of the data, nor one inside the other: '$Destination' and '$KeyDestination'."
    }
}

function Save-Backup {
    param(
        [Parameter(Mandatory)] [string] $Container,
        [Parameter(Mandatory)] [string] $Project,
        [Parameter(Mandatory)] [string[]] $Databases,
        [Parameter(Mandatory)] [string] $Destination,
        [Parameter(Mandatory)] [string] $Prefix
    )

    $Destination = (New-Item -ItemType Directory -Force -Path $Destination).FullName
    $name = "$Prefix-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
    $staging = Join-Path $Destination ".$name.partial"
    $inContainer = "/tmp/$name"

    New-Item -ItemType Directory -Path $staging | Out-Null
    try {
        Invoke-Docker -Arguments @('exec', $Container, 'mkdir', '-p', $inContainer) | Out-Null
        Invoke-InPostgres -Container $Container -Command "pg_dumpall -U postgres --globals-only --file '$inContainer/globals.sql'" | Out-Null

        foreach ($database in $Databases) {
            Write-Host "Dumping $database"
            $file = "$inContainer/$database.dump"
            Invoke-InPostgres -Container $Container -Command "pg_dump -U postgres --format=custom --file '$file' --dbname '$database'" | Out-Null
            Invoke-InPostgres -Container $Container -Command "pg_restore --list '$file' > /dev/null" | Out-Null
        }

        Invoke-Docker -Arguments @('cp', "${Container}:$inContainer/.", $staging) | Out-Null

        $missing = @($Databases | Where-Object { -not (Test-Path -LiteralPath (Join-Path $staging "$_.dump")) })
        if ($missing.Count -gt 0) {
            throw "The backup is missing the dumps of: $($missing -join ', ')."
        }

        $manifest = [ordered]@{
            project   = $Project
            createdAt = (Get-Date).ToString('o')
            databases = @($Databases | ForEach-Object { [ordered]@{ name = $_; tables = Get-TableCount -Container $Container -Database $_ } })
        }
        $manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $staging 'manifest.json') -Encoding utf8
        Rename-Item -LiteralPath $staging -NewName $name
    }
    catch {
        $failure = $_
        try {
            Remove-Item -LiteralPath $staging -Recurse -Force
        }
        catch {
            Write-Warning "The incomplete backup '$staging' could not be removed: $($_.Exception.Message)"
        }
        throw $failure
    }
    finally {
        Invoke-Docker -Arguments @('exec', $Container, 'rm', '-rf', $inContainer) -AllowFailure | Out-Null
    }

    Join-Path $Destination $name
}

function Remove-ExpiredBackups {
    param(
        [Parameter(Mandatory)] [string] $Destination,
        [Parameter(Mandatory)] [string] $Prefix,
        [Parameter(Mandatory)] [int] $RetentionDays
    )

    $pattern = '^' + [regex]::Escape($Prefix) + '-(\d{8}-\d{6})$'
    $cutoff = (Get-Date).AddDays(-$RetentionDays)
    Get-ChildItem -LiteralPath $Destination -Directory |
        Where-Object {
            $_.Name -match $pattern -and
            [datetime]::ParseExact($Matches[1], 'yyyyMMdd-HHmmss', [cultureinfo]::InvariantCulture) -lt $cutoff
        } |
        ForEach-Object {
            Write-Host "Removing the old backup $($_.Name)"
            Remove-Item -LiteralPath $_.FullName -Recurse -Force
        }
}

$KeyStoreDatabase = 'vitalsync-keys'

Export-ModuleMember -Variable KeyStoreDatabase -Function Invoke-Docker, Resolve-ComposeProject, Get-ServiceContainer, Invoke-InPostgres, Get-ApplicationDatabases, Get-Roles, Get-TableCount, Get-LatestBackup, Get-RowCount, Assert-SeparateDestinations, Save-Backup, Remove-ExpiredBackups
