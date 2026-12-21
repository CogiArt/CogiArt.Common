# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs the .NET tests under the shared test-database lock. All clones on a machine share the PostgreSQL database
# cogiart_common_test, so only one run may use it at a time. Two layers guard it:
#   1. this script takes a folder lock (default: <parent of the repo root>\.kc-testdb.lock, env KC_TESTDB_LOCK overrides) before
#      the test host starts and waits for it as long as needed (default up to 20 min), naming the holder;
#   2. the test fixture itself takes a PostgreSQL advisory lock before it touches the database (TestDatabaseRunLock), so even a raw
#      `dotnet test` cannot collide; it only waits 4 min, below the 5-min hang timeout, which is why long waits belong here.
# The folder lock is taken atomically (a prepared folder with the owner file is renamed into place; the rename fails if the lock
# exists). A lock whose owner process is gone (PID plus start time) or that is older than -MaxAgeMinutes is stale and is taken over
# with a warning; a lock without an owner file (older tooling, bare mkdir) only goes stale by age. The lock is released in finally,
# also on a failure or Ctrl+C. The exit code is dotnet's.
#
#   scripts\test.ps1                                   # the whole solution
#   scripts\test.ps1 --filter "FullyQualifiedName~Llm"  # extra arguments go to dotnet test
#   scripts\test.ps1 -Target C:\path\CogiArt.Common.slnx --no-build
#   scripts\test.ps1 -NoDb --filter "FullyQualifiedName~Guard"
#        # skips the folder lock only; a test that does touch the database still waits for the advisory lock
# Pass dotnet options in their long form (--verbosity q, --configuration Release): PowerShell binds short ones such as -v or -c to
# this script's own parameters (-Verbose, ...), and pwsh -File does not honour a -- separator.

[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Target,
    [int]$MaxWaitMinutes = 20,
    [int]$RetrySeconds = 30,
    [int]$MaxAgeMinutes = 90,
    [switch]$NoDb,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$DotnetArguments = @()
)

$ErrorActionPreference = 'Stop'

$LockVariable = 'KC_TESTDB_LOCK'
$LockFolderName = '.kc-testdb.lock'
$OwnerFileName = 'owner.json'
$SolutionFileName = 'CogiArt.Common.slnx'
$DefaultTestArguments = @('--blame-hang-timeout', '5m', '--blame-hang-dump-type', 'none')
$TimeFormat = 'o'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $Target) {
    $Target = Join-Path $repoRoot $SolutionFileName
}

function Get-LockPath {
    $fromEnvironment = [Environment]::GetEnvironmentVariable($LockVariable)
    if ($fromEnvironment) {
        return [IO.Path]::GetFullPath($fromEnvironment)
    }
    return Join-Path (Split-Path -Parent $repoRoot) $LockFolderName
}

function Read-LockOwner {
    param([string]$LockPath)
    $ownerFile = Join-Path $LockPath $OwnerFileName
    if (-not (Test-Path -LiteralPath $ownerFile)) {
        return $null
    }
    try {
        return Get-Content -LiteralPath $ownerFile -Raw | ConvertFrom-Json
    }
    catch {
        return $null
    }
}

function Test-OwnerAlive {
    param($Owner)
    $process = Get-Process -Id $Owner.pid -ErrorAction SilentlyContinue
    if (-not $process) {
        return $false
    }
    try {
        return $process.StartTime.ToUniversalTime().Ticks -eq [long]$Owner.processStartTicks
    }
    catch {
        return $true
    }
}

function Get-StaleReason {
    param([string]$LockPath, $Owner)
    $created = (Get-Item -LiteralPath $LockPath -Force).CreationTimeUtc
    $age = [DateTime]::UtcNow - $created
    if ($age.TotalMinutes -ge $MaxAgeMinutes) {
        return "older than $MaxAgeMinutes min (created $($created.ToString($TimeFormat)))"
    }
    if ($Owner -and -not (Test-OwnerAlive $Owner)) {
        return "owner process $($Owner.pid) is gone"
    }
    return $null
}

function Format-Owner {
    param([string]$LockPath, $Owner)
    if (-not $Owner) {
        $created = (Get-Item -LiteralPath $LockPath -Force).CreationTimeUtc
        return "unknown owner (no owner file; created $($created.ToLocalTime()))"
    }
    return "$($Owner.clone), PID $($Owner.pid), since $($Owner.started), command: $($Owner.command)"
}

function New-OwnerFolder {
    param([string]$LockPath, [string]$Token)
    $prepared = "$LockPath.$Token.new"
    New-Item -ItemType Directory -Path $prepared | Out-Null
    $self = Get-Process -Id $PID
    [ordered]@{
        token        = $Token
        clone        = $repoRoot
        pid          = $PID
        processStartTicks = $self.StartTime.ToUniversalTime().Ticks
        started      = [DateTime]::Now.ToString($TimeFormat)
        machine      = [Environment]::MachineName
        command      = "dotnet test $Target $($DotnetArguments -join ' ')".Trim()
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $prepared $OwnerFileName) -Encoding utf8
    return $prepared
}

function Move-Folder {
    param([string]$From, [string]$To)
    try {
        [IO.Directory]::Move($From, $To)
        return $true
    }
    catch [IO.IOException] {
        return $false
    }
    catch [UnauthorizedAccessException] {
        return $false
    }
}

function Remove-StaleLock {
    param([string]$LockPath, $JudgedOwner, [string]$Reason)
    $aside = "$LockPath.$([guid]::NewGuid().ToString('N')).stale"
    if (-not (Move-Folder $LockPath $aside)) {
        return
    }
    $movedOwner = Read-LockOwner $aside
    $sameLock = ($null -eq $JudgedOwner -and $null -eq $movedOwner) -or
        ($JudgedOwner -and $movedOwner -and $JudgedOwner.token -eq $movedOwner.token)
    if (-not $sameLock) {
        if (-not (Move-Folder $aside $LockPath)) {
            Write-Warning "A fresh lock was moved aside by mistake and could not be put back: $aside"
        }
        return
    }
    Write-Warning "Took over a stale test-database lock ($Reason): $(Format-Owner $aside $movedOwner)"
    Remove-Item -LiteralPath $aside -Recurse -Force -ErrorAction SilentlyContinue
}

function Enter-TestDbLock {
    param([string]$LockPath, [string]$Token)
    $deadline = [DateTime]::UtcNow.AddMinutes($MaxWaitMinutes)
    $parent = Split-Path -Parent $LockPath
    if (-not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    while ($true) {
        $prepared = New-OwnerFolder $LockPath $Token
        if (Move-Folder $prepared $LockPath) {
            Write-Host "Test-database lock taken: $LockPath" -ForegroundColor Cyan
            return
        }
        Remove-Item -LiteralPath $prepared -Recurse -Force -ErrorAction SilentlyContinue

        if (-not (Test-Path -LiteralPath $LockPath)) {
            continue
        }
        $owner = Read-LockOwner $LockPath
        $reason = Get-StaleReason $LockPath $owner
        if ($reason) {
            Remove-StaleLock $LockPath $owner $reason
            continue
        }
        if ([DateTime]::UtcNow -ge $deadline) {
            throw "Test-database lock still held after $MaxWaitMinutes min by $(Format-Owner $LockPath $owner) ($LockPath)."
        }
        Write-Host "Test database busy, held by $(Format-Owner $LockPath $owner); retrying in $RetrySeconds s." -ForegroundColor Yellow
        Start-Sleep -Seconds $RetrySeconds
    }
}

function Exit-TestDbLock {
    param([string]$LockPath, [string]$Token)
    $owner = Read-LockOwner $LockPath
    if ($owner -and $owner.token -eq $Token) {
        Remove-Item -LiteralPath $LockPath -Recurse -Force
        Write-Host "Test-database lock released." -ForegroundColor Cyan
    }
    elseif (Test-Path -LiteralPath $LockPath) {
        Write-Warning "The test-database lock is no longer ours (taken over as stale?); left in place: $LockPath"
    }
}

$lockPath = Get-LockPath
$token = [guid]::NewGuid().ToString('N')
$held = $false
$exitCode = 1
try {
    if ($NoDb) {
        Write-Host "-NoDb: no folder lock; tests that touch the database still wait for the advisory lock." -ForegroundColor Yellow
    }
    else {
        Enter-TestDbLock $lockPath $token
        $held = $true
    }
    $arguments = @('test', $Target) + $DefaultTestArguments + $DotnetArguments
    & dotnet @arguments
    $exitCode = $LASTEXITCODE
}
catch {
    Write-Host "Test run FAILED: $($_.Exception.Message)" -ForegroundColor Red
    $exitCode = 1
}
finally {
    if ($held) {
        Exit-TestDbLock $lockPath $token
    }
}
exit $exitCode
