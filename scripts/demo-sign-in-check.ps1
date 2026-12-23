# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Walks through the shared sign-in with two instances of the demo API: a source and a linked app (databases
# cogiart_common_demo_signin_source and _linked, created at start). Starts both, links them, grants the sign-in right, signs the linked
# app in without its password, signs out and checks that the source session ended too; stops only the two processes it started.
# Build first: dotnet build demo/CogiArt.Common.Demo.Api. Prints no password, code, release value or cookie.
# Usage: pwsh scripts/demo-sign-in-check.ps1 [-SourceUrl http://127.0.0.1:5190] [-LinkedUrl http://127.0.0.1:5191]
param(
    [string]$SourceUrl = 'http://127.0.0.1:5190',
    [string]$LinkedUrl = 'http://127.0.0.1:5191',
    [string]$OwnerPassword = 'demo owner password',
    [string]$DemoDll = (Join-Path (Split-Path -Parent $PSScriptRoot) 'demo/CogiArt.Common.Demo.Api/bin/Debug/net10.0/CogiArt.Common.Demo.Api.dll')
)
. (Join-Path $PSScriptRoot 'kc-auth-helpers.ps1')

$ErrorActionPreference = 'Stop'
$failures = 0
function Test-Step([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name $detail"; $script:failures++ }
}

function Start-Side([string]$role, [string]$url) {
    $arguments = @($DemoDll, "--Demo:SignIn:Role=$role", "--Demo:SignIn:Address=$url", "--Kestrel:Endpoints:Http:Url=$url")
    Start-Process dotnet -ArgumentList $arguments -WorkingDirectory (Split-Path $DemoDll) -PassThru -WindowStyle Hidden
}

function Wait-Side([string]$url) {
    foreach ($attempt in 1..120) {
        try { Invoke-WebRequest "$url/api/session" -UseBasicParsing | Out-Null; return } catch { Start-Sleep -Milliseconds 500 }
    }
    throw "The demo at $url did not start."
}

$base = @{ 'X-Kc-Demo-Request' = '1'; 'Sec-Fetch-Site' = 'same-origin' }
$processes = @()
try {
    $processes += Start-Side 'Source' $SourceUrl
    $processes += Start-Side 'Linked' $LinkedUrl
    Wait-Side $SourceUrl
    Wait-Side $LinkedUrl

    $source = $base + @{ Cookie = (Connect-KcDemoOwner $SourceUrl $OwnerPassword $null) }
    $linked = $base + @{ Cookie = (Connect-KcDemoOwner $LinkedUrl $OwnerPassword $null) }

    Invoke-KcJson "$LinkedUrl/api/app-link/source" 'Delete' $null $linked | Out-Null
    $code = (Invoke-KcJson "$SourceUrl/api/app-link/codes" 'Post' @{} $source).Content | ConvertFrom-Json
    $connected = Invoke-KcJson "$LinkedUrl/api/app-link/source" 'Post' @{ code = $code.code } $linked
    Test-Step 'the linked app is connected to the source' ($connected.StatusCode -eq 200) $connected.StatusCode

    $start = Invoke-KcJson "$LinkedUrl/api/app-link/sign-in/start" 'Post' @{} $base
    Test-Step 'without the right, start is refused' ($start.StatusCode -eq 409 -and $start.Content -like '*no-right*') $start.Content

    $clients = (Invoke-KcJson "$SourceUrl/api/app-link/clients" 'Get' $null $source).Content | ConvertFrom-Json
    $linkId = @($clients.clients | Where-Object { $_.state -eq 'Active' })[0].id
    $right = "$SourceUrl/api/app-link/clients/$linkId/sign-in"
    $granted = Invoke-KcJson $right 'Put' @{} $source
    Test-Step 'the owner grants the sign-in right' ($granted.StatusCode -eq 204) $granted.StatusCode

    $start = Invoke-KcJson "$LinkedUrl/api/app-link/sign-in/start" 'Post' @{} $base
    $attempt = $start.Content | ConvertFrom-Json
    $attemptCookie = "$(@($start.Headers['Set-Cookie'])[0])".Split(';')[0]
    Test-Step 'start gives an attempt' ($start.StatusCode -eq 200) $start.StatusCode

    $approve = (Invoke-KcJson "$SourceUrl/api/app-link/sign-in/approve" 'Post' @{ request = $attempt.request } $source).Content | ConvertFrom-Json
    Test-Step 'the source says yes for its owner session' ($approve.status -eq 'done') $approve.status

    $finish = Invoke-KcJson "$LinkedUrl/api/app-link/sign-in/finish" 'Post' @{ attemptId = $attempt.attemptId; release = $approve.release } ($base + @{ Cookie = $attemptCookie })
    Test-Step 'finish signs the linked app in' ($finish.StatusCode -eq 204) $finish.StatusCode
    $session = @($finish.Headers['Set-Cookie']) | ForEach-Object { "$_".Split(';')[0] } | Where-Object { $_ -match 'session=.+' } | Select-Object -First 1
    $derived = $base + @{ Cookie = $session }

    $state = (Invoke-WebRequest "$LinkedUrl/api/session" -Headers $derived -UseBasicParsing).Content | ConvertFrom-Json
    Test-Step 'the linked app says it signed in through the source' ($state.state -eq 'SignedIn' -and $state.signedInVia -eq 'Source') "$($state.state) $($state.signedInVia)"

    $logout = Invoke-KcJson "$LinkedUrl/api/session/logout" 'Post' @{} $derived
    Test-Step 'signing out of the linked app' ($logout.StatusCode -eq 204) $logout.StatusCode
    $after = (Invoke-WebRequest "$SourceUrl/api/session" -Headers $source -UseBasicParsing).Content | ConvertFrom-Json
    Test-Step 'ended the source session too' ($after.state -eq 'SignedOut') $after.state

    $source = $base + @{ Cookie = (Connect-KcDemoOwner $SourceUrl $OwnerPassword $null) }
    $removed = Invoke-KcJson $right 'Delete' $null $source
    $start = Invoke-KcJson "$LinkedUrl/api/app-link/sign-in/start" 'Post' @{} $base
    Test-Step 'taking the right away refuses the next start' ($removed.StatusCode -eq 204 -and $start.Content -like '*no-right*') "$($removed.StatusCode) $($start.Content)"
}
finally {
    foreach ($process in $processes) { Stop-Process -Id $process.Id -ErrorAction SilentlyContinue }
}

if ($failures -gt 0) { Write-Host "$failures step(s) failed"; exit 1 }
Write-Host 'all steps passed'
