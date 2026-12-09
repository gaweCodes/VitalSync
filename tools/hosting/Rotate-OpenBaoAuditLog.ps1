[CmdletBinding()]
param(
    [string] $Project,
    [ValidateRange(1, 3650)] [int] $RetentionDays = 30
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'VitalSyncHosting.psm1') -Force

$Project = Resolve-ComposeProject -Project $Project
$openBao = Get-ServiceContainer -Project $Project -Service 'openbao'
$rotated = 'audit-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log'

$moved = Invoke-Docker -Arguments @('exec', $openBao, 'sh', '-c', "test -f /openbao/logs/audit.log || exit 3; test -s /openbao/logs/audit.log || exit 4; mv /openbao/logs/audit.log /openbao/logs/$rotated") -AllowFailure
if ($moved.ExitCode -eq 0) {
    Invoke-Docker -Arguments @('compose', '-p', $Project, 'kill', '-s', 'HUP', 'openbao') | Out-Null
    Write-Host "Rotated the audit log of OpenBao to $rotated"
}
elseif ($moved.ExitCode -eq 3) {
    Invoke-Docker -Arguments @('compose', '-p', $Project, 'kill', '-s', 'HUP', 'openbao') | Out-Null
    Write-Warning "OpenBao in '$Project' had no audit.log; it has been told to open a new one."
}
elseif ($moved.ExitCode -eq 4) {
    Write-Warning "OpenBao in '$Project' has written no audit entry since the last rotation."
}
else {
    throw "The audit log of OpenBao could not be rotated:$([Environment]::NewLine)$($moved.Output)"
}

Invoke-Docker -Arguments @('exec', $openBao, 'find', '/openbao/logs', '-name', 'audit-*.log', '-type', 'f', '-mtime', "+$RetentionDays", '-print', '-delete') |
    ForEach-Object { $_.Output -split "`r?`n" } |
    Where-Object { $_ } |
    ForEach-Object { Write-Host "Removed the old audit log $_" }
