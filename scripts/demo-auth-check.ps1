# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks the Auth area of the running local demo API end to end with a TEST authenticator secret (the one the demo's own enrolment
# answer returns; never a real key): signs the demo owner in (setup when no owner exists), proves the brake answer of a wrong password,
# sets up the authenticator (secret shown once, code computed here), signs in with password and code (a code works once), with a
# recovery code (once), lists the sign-in log and removes the authenticator again, so the demo is left with the password alone. Prints
# no password, secret or code. Usage: pwsh scripts/demo-auth-check.ps1 [-BaseUrl http://127.0.0.1:5180]
param(
    [string]$BaseUrl = 'http://127.0.0.1:5180',
    [string]$OwnerPassword = 'demo owner password',
    [string]$DemoDll = (Join-Path (Split-Path -Parent $PSScriptRoot) 'demo/CogiArt.Common.Demo.Api/bin/Debug/net10.0/CogiArt.Common.Demo.Api.dll')
)
. (Join-Path $PSScriptRoot 'kc-auth-helpers.ps1')

$ErrorActionPreference = 'Stop'
$failures = 0
function Test-Step([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name $detail"; $script:failures++ }
}

function Wait-NextStep {
    $step = [Math]::Floor([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() / 30)
    while ([Math]::Floor([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() / 30) -eq $step) { Start-Sleep -Milliseconds 500 }
}

$base = @{ 'X-Kc-Demo-Request' = '1'; 'Sec-Fetch-Site' = 'same-origin' }
$cookie = Connect-KcDemoOwner $BaseUrl $OwnerPassword $DemoDll
$owner = $base + @{ Cookie = $cookie }
Test-Step 'owner signed in (session cookie)' ([bool]$cookie)

$state = (Invoke-WebRequest "$BaseUrl/api/session" -Headers $owner -UseBasicParsing).Content | ConvertFrom-Json
Test-Step 'state is SignedIn' ($state.state -eq 'SignedIn') $state.state

$wrong = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = 'not the demo password' } $base
Test-Step 'a wrong password is 401' ($wrong.StatusCode -eq 401) $wrong.StatusCode

$enrolment = Invoke-KcJson "$BaseUrl/api/session/totp/enrolment" 'Post' @{} $owner
$secret = ($enrolment.Content | ConvertFrom-Json).secret
Test-Step 'enrolment answers a secret and an otpauth address' ($enrolment.StatusCode -eq 200 -and ($enrolment.Content | ConvertFrom-Json).otpAuthUri -like 'otpauth://totp/*')

$confirmed = Invoke-KcJson "$BaseUrl/api/session/totp" 'Post' @{ code = (Get-KcTotpCode $secret) } $owner
$codes = @(($confirmed.Content | ConvertFrom-Json).recoveryCodes)
Test-Step 'confirming shows ten recovery codes once' ($confirmed.StatusCode -eq 200 -and $codes.Count -eq 10) $confirmed.StatusCode

$passwordOnly = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword } $base
Test-Step 'password alone is refused (400, code required)' ($passwordOnly.StatusCode -eq 400) $passwordOnly.StatusCode

$next = Get-KcTotpCode $secret 1
$withCode = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword; code = $next } $base
Test-Step 'password and code sign in' ($withCode.StatusCode -eq 204) $withCode.StatusCode
$replay = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword; code = $next } $base
Test-Step 'the same code a second time is 401' ($replay.StatusCode -eq 401) $replay.StatusCode

$recovery = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword; recoveryCode = $codes[0] } $base
Test-Step 'a recovery code signs in' ($recovery.StatusCode -eq 204) $recovery.StatusCode
$recoveryAgain = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword; recoveryCode = $codes[0] } $base
Test-Step 'the same recovery code a second time is 401' ($recoveryAgain.StatusCode -eq 401) $recoveryAgain.StatusCode

$events = Invoke-WebRequest "$BaseUrl/api/session/events?pageSize=10" -Headers $owner -UseBasicParsing
Test-Step 'the sign-in log lists rows without session ids' ($events.StatusCode -eq 200 -and -not $events.Content.Contains('sessionId'))

Wait-NextStep
$fresh = $base + @{ Cookie = (Get-KcSessionCookie $withCode) }
$disabled = Invoke-KcJson "$BaseUrl/api/session/totp/disable" 'Post' @{ code = (Get-KcTotpCode $secret 1) } $fresh
Test-Step 'the authenticator is removed with a code' ($disabled.StatusCode -eq 204) $disabled.StatusCode

$back = Invoke-KcJson "$BaseUrl/api/session/login" 'Post' @{ password = $OwnerPassword } $base
Test-Step 'the password alone signs in again' ($back.StatusCode -eq 204) $back.StatusCode

if ($failures -gt 0) { Write-Host "$failures step(s) failed"; exit 1 }
Write-Host 'all steps passed'