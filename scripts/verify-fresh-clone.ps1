# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Proves that a fresh clone builds and tests without any local state: it clones the repository into a new folder under
# C:\Repos\_verify\<timestamp>, runs the .NET tests through this checkout's scripts\test.ps1 (PostgreSQL on localhost:5434, and the
# test-database lock of this checkout's folder, not of _verify), builds the demo API and runs npm ci,
# ng build, ng test and ng lint in demo/CogiArt.Common.Demo.Ui only. CogiArt.Common.Ui gets no node_modules of its own, so the build
# also proves that the library sources resolve their packages from the demo app's node_modules. Exits non-zero on the first failure.
#
#   scripts\verify-fresh-clone.ps1                                            # origin/main of GitHub
#   scripts\verify-fresh-clone.ps1 -Source C:\Repos\CogiArt.Common -Ref <sha>  # a local commit before it is pushed

[CmdletBinding()]
param(
    [string]$Source = 'https://github.com/HeribertG/CogiArt.Common.git',
    [string]$Ref = 'origin/main',
    [string]$VerifyRoot = 'C:\Repos\_verify'
)

$ErrorActionPreference = 'Stop'
$nodeHome = 'C:\Program Files\nodejs'
if (Test-Path (Join-Path $nodeHome 'node.exe')) {
    $env:Path = "$nodeHome;$env:Path"
}

function Invoke-Step {
    param([string]$Name, [string]$Directory, [scriptblock]$Command)
    Write-Host "==> $Name ($Directory)" -ForegroundColor Cyan
    Push-Location $Directory
    try {
        & $Command
        if ($LASTEXITCODE -ne 0) {
            throw "Step '$Name' failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }
}

function Assert-NoLibraryNodeModules {
    param([string]$Clone)
    $libraryModules = Join-Path $Clone 'CogiArt.Common.Ui\node_modules'
    if (Test-Path $libraryModules) {
        throw "CogiArt.Common.Ui\node_modules exists in the clone; the check must run without it."
    }
}

try {
    $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $clone = Join-Path $VerifyRoot $timestamp
    New-Item -ItemType Directory -Force $VerifyRoot | Out-Null

    Invoke-Step 'git clone' $VerifyRoot { git clone --quiet $Source $clone }
    Invoke-Step "git checkout $Ref" $clone { git checkout --quiet --detach $Ref }
    $commit = (git -C $clone rev-parse HEAD).Trim()
    Write-Host "Verifying commit $commit in $clone"
    Assert-NoLibraryNodeModules $clone

    $demoUi = Join-Path $clone 'demo\CogiArt.Common.Demo.Ui'
    Invoke-Step 'dotnet test (scripts/test.ps1, shared DB lock)' $clone { pwsh -NoProfile -File (Join-Path $PSScriptRoot 'test.ps1') -Target (Join-Path $clone 'CogiArt.Common.slnx') }
    Invoke-Step 'dotnet build demo API' $clone { dotnet build demo\CogiArt.Common.Demo.Api }
    Invoke-Step 'npm ci (demo UI only)' $demoUi { npm ci --no-audit --no-fund }
    Invoke-Step 'ng build' $demoUi { npx ng build }
    Invoke-Step 'ng test' $demoUi { npx ng test --watch=false }
    Invoke-Step 'ng lint' $demoUi { npx ng lint }
    Assert-NoLibraryNodeModules $clone

    Write-Host "Fresh clone OK: commit $commit, folder $clone" -ForegroundColor Green
    exit 0
}
catch {
    Write-Host "Fresh clone FAILED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
