Set-StrictMode -Version Latest

function Invoke-Docker {
    param([Parameter(Mandatory)] [string[]] $Arguments, [switch] $AllowFailure, [string] $InputText)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        if ($InputText) {
            $output = $InputText | & docker @Arguments 2>&1
        }
        else {
            $output = & docker @Arguments 2>&1
        }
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
    param([Parameter(Mandatory)] [string] $Project, [Parameter(Mandatory)] [string] $Service, [switch] $Optional)

    $id = (Invoke-Docker -Arguments @('compose', '-p', $Project, 'ps', '-q', $Service)).Output.Trim()
    if (-not $id -and $Optional) {
        return $null
    }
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
    param([Parameter(Mandatory)] [string[]] $Paths)

    $separator = [IO.Path]::DirectorySeparatorChar
    $full = @($Paths | ForEach-Object { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($_).TrimEnd('\', '/') + $separator })

    for ($i = 0; $i -lt $full.Count; $i++) {
        for ($j = $i + 1; $j -lt $full.Count; $j++) {
            if ($full[$i].StartsWith($full[$j], [StringComparison]::OrdinalIgnoreCase) -or $full[$j].StartsWith($full[$i], [StringComparison]::OrdinalIgnoreCase)) {
                throw "The backups of the data, of the key store and of OpenBao must each lie in a folder of their own, none inside another: '$($Paths[$i])' and '$($Paths[$j])'."
            }
        }
    }
}

function Read-OpenBaoLogin {
    param([Parameter(Mandatory)] [string] $Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "The OpenBao login '$Path' does not exist."
    }

    $login = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
    $names = @(Get-Member -InputObject $login -MemberType NoteProperty | ForEach-Object { $_.Name })
    foreach ($name in @('roleId', 'secretId')) {
        if ($names -notcontains $name -or "$($login | Select-Object -ExpandProperty $name)" -notmatch '^[A-Za-z0-9-]+$') {
            throw "The OpenBao login '$Path' needs a '$name' made of letters, digits and hyphens."
        }
    }

    "$($login.roleId)`n$($login.secretId)`n"
}

function Invoke-AsOpenBaoBackup {
    param([Parameter(Mandatory)] [string] $Container, [Parameter(Mandatory)] [string] $Login, [Parameter(Mandatory)] [string] $Command)

    if ($Command.Contains('"')) {
        throw 'Commands run inside OpenBao must not contain double quotes; Windows PowerShell does not pass them through to docker intact.'
    }

    $script = 'set -- $(tr -d ''\r''); ' +
        'BAO_TOKEN=$(printf %s $2 | bao write -field=token auth/approle/login role_id=$1 secret_id=-) || exit 1; ' +
        'export BAO_TOKEN; ' + $Command + '; status=$?; ' +
        'bao token revoke -self > /dev/null 2>&1; exit $status'

    (Invoke-Docker -Arguments @('exec', '-i', $Container, 'sh', '-c', $script) -InputText $Login).Output
}

function Save-OpenBaoSnapshot {
    param(
        [Parameter(Mandatory)] [string] $Container,
        [Parameter(Mandatory)] [string] $Project,
        [Parameter(Mandatory)] [string] $Login,
        [Parameter(Mandatory)] [string] $Destination,
        [Parameter(Mandatory)] [string] $Prefix
    )

    $Destination = (New-Item -ItemType Directory -Force -Path $Destination).FullName
    $name = "$Prefix-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
    $staging = Join-Path $Destination ".$name.partial"
    $inContainer = "/tmp/$name.snap"

    New-Item -ItemType Directory -Path $staging | Out-Null
    try {
        Write-Host 'Saving a snapshot of OpenBao'
        Invoke-AsOpenBaoBackup -Container $Container -Login $Login -Command "bao operator raft snapshot save $inContainer" | Out-Null

        $snapshot = Join-Path $staging $OpenBaoSnapshotFile
        Invoke-Docker -Arguments @('cp', "${Container}:$inContainer", $snapshot) | Out-Null
        if (-not (Test-Path -LiteralPath $snapshot) -or (Get-Item -LiteralPath $snapshot).Length -eq 0) {
            throw 'The snapshot of OpenBao is missing or empty.'
        }

        $manifest = [ordered]@{
            project   = $Project
            createdAt = (Get-Date).ToString('o')
            snapshot  = $OpenBaoSnapshotFile
        }
        $manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $staging 'manifest.json') -Encoding utf8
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
        Invoke-Docker -Arguments @('exec', $Container, 'rm', '-f', $inContainer) -AllowFailure | Out-Null
    }

    Join-Path $Destination $name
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
            Invoke-InPostgres -Container $Container -Command "pg_dump -U postgres --format=custom --compress=0 --file '$file' --dbname '$database'" | Out-Null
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
$OpenBaoBackupPrefix = 'vitalsync-openbao'
$OpenBaoSnapshotFile = 'openbao.snap'
$OpenBaoKeyName = 'vitalsync-people'

Export-ModuleMember -Variable KeyStoreDatabase, OpenBaoBackupPrefix, OpenBaoSnapshotFile, OpenBaoKeyName -Function Invoke-Docker, Resolve-ComposeProject, Get-ServiceContainer, Invoke-InPostgres, Get-ApplicationDatabases, Get-Roles, Get-TableCount, Get-LatestBackup, Get-RowCount, Assert-SeparateDestinations, Read-OpenBaoLogin, Invoke-AsOpenBaoBackup, Save-OpenBaoSnapshot, Save-Backup, Remove-ExpiredBackups
