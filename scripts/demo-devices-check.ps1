# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks the Devices area of the running demo API end to end: signs the demo owner in (Auth area, see kc-auth-helpers.ps1), shows a
# pairing code on the owner route, proves that a wrong code is refused, pairs a device with the right code as a client without cookie,
# (after the one-second global pause that follows a wrong try) calls GET api/demo/device/ping with the device token, proves that a used code does not pair twice, that the list holds no secret and
# shows the last use, and that a revoked device is refused at once. Token and code are never printed. Usage:
# pwsh scripts/demo-devices-check.ps1 [-BaseUrl http://127.0.0.1:5180]
param(
    [string]$BaseUrl = 'http://127.0.0.1:5180',
    [string]$OwnerPassword = 'demo owner password',
    [string]$DemoDll = (Join-Path (Split-Path -Parent $PSScriptRoot) 'demo/CogiArt.Common.Demo.Api/bin/Debug/net10.0/CogiArt.Common.Demo.Api.dll')
)
. (Join-Path $PSScriptRoot 'kc-auth-helpers.ps1')

$ErrorActionPreference = 'Stop'
$cookie = Connect-KcDemoOwner $BaseUrl $OwnerPassword $DemoDll
$demoHeader = @{ 'X-Kc-Demo-Request' = '1'; 'Sec-Fetch-Site' = 'same-origin'; 'Cookie' = $cookie }
$failures = 0

function Test-Step([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name $detail"; $script:failures++ }
}

function Invoke-Pair([string]$code) {
    $body = @{ code = $code; name = 'demo check'; os = 'win'; arch = 'x86-64' } | ConvertTo-Json
    Invoke-WebRequest "$BaseUrl/api/devices/pair" -Method Post -Body $body -ContentType 'application/json' -SkipHttpErrorCheck -UseBasicParsing
}

function Invoke-Ping([string]$token) {
    $headers = @{}
    if ($token) { $headers['Authorization'] = "Bearer $token" }
    Invoke-WebRequest "$BaseUrl/api/demo/device/ping" -Headers $headers -SkipHttpErrorCheck -UseBasicParsing
}

$settings = Invoke-WebRequest "$BaseUrl/api/devices/settings" -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
$settingsInfo = $settings.Content | ConvertFrom-Json
Test-Step 'settings (200, scope demo, link scheme kc-demo)' ($settings.StatusCode -eq 200 -and $settingsInfo.defaultScope -eq 'demo' -and $settingsInfo.linkScheme -eq 'kc-demo') "status $($settings.StatusCode)"

$anonymous = Invoke-WebRequest "$BaseUrl/api/devices" -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'device list needs the owner cookie (401)' ($anonymous.StatusCode -eq 401) "status $($anonymous.StatusCode)"

$created = Invoke-WebRequest "$BaseUrl/api/devices/pairing-code" -Method Post -Body '{"label":"demo check"}' -ContentType 'application/json' `
    -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
$codeInfo = $created.Content | ConvertFrom-Json
Test-Step 'pairing code (201, no-store, kc-demo link)' ($created.StatusCode -eq 201 -and "$($created.Headers['Cache-Control'])" -match 'no-store' -and "$($codeInfo.link)".StartsWith('kc-demo://pair?')) "status $($created.StatusCode)"
$code = $codeInfo.code

$wrong = Invoke-Pair 'AAAA-AAAA'
Test-Step 'wrong code is refused (403)' ($wrong.StatusCode -eq 403) "status $($wrong.StatusCode)"

$status = Invoke-WebRequest "$BaseUrl/api/devices/pairing-code" -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'code still waits after one wrong try' ($status.StatusCode -eq 200 -and ($status.Content | ConvertFrom-Json).state -eq 'Waiting') "status $($status.StatusCode)"

Start-Sleep -Milliseconds 1100
$paired = Invoke-Pair $code
$pairedInfo = $paired.Content | ConvertFrom-Json
Test-Step 'pair with the right code (201, scope demo)' ($paired.StatusCode -eq 201 -and $pairedInfo.scope -eq 'demo' -and "$($pairedInfo.token)".StartsWith('demo_dev_')) "status $($paired.StatusCode)"
$token = $pairedInfo.token

$again = Invoke-Pair $code
Test-Step 'a used code does not pair twice (403)' ($again.StatusCode -eq 403) "status $($again.StatusCode)"

$ping = Invoke-Ping $token
Test-Step 'device ping with the token (200)' ($ping.StatusCode -eq 200 -and $ping.Content.Contains($pairedInfo.deviceId)) "status $($ping.StatusCode)"

$noToken = Invoke-Ping $null
Test-Step 'device ping without a token (401)' ($noToken.StatusCode -eq 401) "status $($noToken.StatusCode)"

$ownerPing = Invoke-WebRequest "$BaseUrl/api/demo/device/ping" -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'the owner cookie does not open the device route (401)' ($ownerPing.StatusCode -eq 401) "status $($ownerPing.StatusCode)"

$list = Invoke-WebRequest "$BaseUrl/api/devices" -Headers $demoHeader -UseBasicParsing
$device = ($list.Content | ConvertFrom-Json) | Where-Object id -eq $pairedInfo.deviceId
Test-Step 'list holds no secret and shows the last use' (-not $list.Content.Contains($token) -and $null -ne $device.lastUsedUtc -and $device.label -eq 'demo check')

$revoke = Invoke-WebRequest "$BaseUrl/api/devices/$($pairedInfo.deviceId)" -Method Delete -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'revoke (204)' ($revoke.StatusCode -eq 204) "status $($revoke.StatusCode)"

$after = Invoke-Ping $token
Test-Step 'revoked device is 401' ($after.StatusCode -eq 401) "status $($after.StatusCode)"

$events = Invoke-WebRequest "$BaseUrl/api/devices/events" -Headers $demoHeader -UseBasicParsing
Test-Step 'audit holds the code, the pairing and the revocation, no secret' ($events.Content -match 'CodeCreated' -and $events.Content -match 'Paired' -and $events.Content -match 'Revoked' -and -not $events.Content.Contains($token))

if ($failures -gt 0) { Write-Host "$failures step(s) failed"; exit 1 }
Write-Host 'all steps passed'
