# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks the MCP area of the running demo API end to end: signs the demo owner in (Auth area: setup when no owner exists, else the
# demo password; a stale owner is reset through --reset-owner --confirm), creates a token on the owner route, lists and calls the demo tools on the
# MCP route, checks that initialize reports the token's scopes (capability cogiart-common/token-scope), proves the refusals (browser origin 403 with and without a token, no token 401, other method 405) and that a revoked token is refused at once.
# The token is never printed (only prefix and last four characters). Usage: pwsh scripts/demo-mcp-check.ps1 [-BaseUrl http://127.0.0.1:5180]
param(
    [string]$BaseUrl = 'http://127.0.0.1:5180',
    [string]$OwnerPassword = 'demo owner password',
    [string]$DemoDll = (Join-Path (Split-Path -Parent $PSScriptRoot) 'demo/CogiArt.Common.Demo.Api/bin/Debug/net10.0/CogiArt.Common.Demo.Api.dll')
)
. (Join-Path $PSScriptRoot 'kc-auth-helpers.ps1')

$ErrorActionPreference = 'Stop'
$cookie = Connect-KcDemoOwner $BaseUrl $OwnerPassword $DemoDll
$demoHeader = @{ 'X-Kc-Demo-Request' = '1'; 'Sec-Fetch-Site' = 'same-origin'; 'Cookie' = $cookie }
$accept = 'application/json, text/event-stream'
$failures = 0

function Test-Step([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name $detail"; $script:failures++ }
}

function Invoke-Mcp([string]$body, [string]$token, [hashtable]$extra = @{}) {
    $headers = @{ 'Accept' = $accept } + $extra
    if ($token) { $headers['Authorization'] = "Bearer $token" }
    Invoke-WebRequest "$BaseUrl/mcp" -Method Post -Body $body -ContentType 'application/json' -Headers $headers -SkipHttpErrorCheck -UseBasicParsing
}

function Read-SseJson($response) {
    $line = ($response.Content -split "`n" | Where-Object { $_ -like 'data: *' } | Select-Object -First 1)
    if (-not $line) { return $null }
    $line.Substring(6) | ConvertFrom-Json -Depth 20
}

$created = Invoke-WebRequest "$BaseUrl/api/mcp/tokens" -Method Post -Body '{"label":"demo check"}' -ContentType 'application/json' `
    -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'create token (201, no-store)' ($created.StatusCode -eq 201 -and "$($created.Headers['Cache-Control'])" -match 'no-store') "status $($created.StatusCode)"
$tokenInfo = $created.Content | ConvertFrom-Json
$token = $tokenInfo.token
Write-Host "     token $($tokenInfo.prefix)…$($tokenInfo.displaySuffix)"

$anonymous = Invoke-WebRequest "$BaseUrl/api/mcp/tokens" -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'token routes need the owner cookie (401)' ($anonymous.StatusCode -eq 401) "status $($anonymous.StatusCode)"

$list = Invoke-WebRequest "$BaseUrl/api/mcp/tokens" -Headers $demoHeader -UseBasicParsing
Test-Step 'list holds no secret' ($list.StatusCode -eq 200 -and -not $list.Content.Contains($token))

$init = Invoke-Mcp '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"demo-check","version":"1"}}}' $token
$capability = (Read-SseJson $init).result.capabilities.experimental.'cogiart-common/token-scope'
$expectedScopes = @($tokenInfo.scope | Where-Object { $_ })
Test-Step 'initialize reports the token scopes as a list (cogiart-common/token-scope)' ($init.StatusCode -eq 200 -and $null -ne $capability -and $capability.scopes -is [array] -and (@($capability.scopes) -join ',') -eq ($expectedScopes -join ',')) "status $($init.StatusCode) scopes $(@($capability.scopes) -join ',')"

$tools = Invoke-Mcp '{"jsonrpc":"2.0","id":1,"method":"tools/list"}' $token
$toolList = (Read-SseJson $tools).result.tools
$read = $toolList | Where-Object name -eq 'demo_list_notes'
$destructive = $toolList | Where-Object name -eq 'demo_delete_note'
Test-Step 'tools/list (200, two tools)' ($tools.StatusCode -eq 200 -and @($toolList).Count -eq 2) "status $($tools.StatusCode)"
Test-Step 'demo_list_notes is read-only' ($read.annotations.readOnlyHint -eq $true -and $read.annotations.destructiveHint -eq $false)
Test-Step 'demo_delete_note is destructive' ($destructive.annotations.readOnlyHint -eq $false -and $destructive.annotations.destructiveHint -eq $true)

$call = Invoke-Mcp '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"demo_list_notes","arguments":{}}}' $token
$callText = (Read-SseJson $call).result.content[0].text | ConvertFrom-Json
Test-Step 'demo_list_notes answers in the untrusted frame' ($callText.untrustedExternalContent -eq $true -and @($callText.data).Count -ge 1)

$refused = Invoke-Mcp '{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"demo_delete_note","arguments":{"id":999}}}' $token
$refusedResult = (Read-SseJson $refused).result
Test-Step 'demo_delete_note of an unknown note is refused' ($refusedResult.isError -eq $true -and $refusedResult.content[0].text -match 'not_found')

$origin = Invoke-Mcp '{"jsonrpc":"2.0","id":4,"method":"tools/list"}' $token @{ 'Origin' = 'https://evil.example' }
Test-Step 'browser origin is 403' ($origin.StatusCode -eq 403) "status $($origin.StatusCode)"

$originNoToken = Invoke-Mcp '{"jsonrpc":"2.0","id":7,"method":"tools/list"}' $null @{ 'Origin' = 'https://evil.example' }
Test-Step 'browser origin without a token is 403 (refused before the brake counts)' ($originNoToken.StatusCode -eq 403 -and -not "$($originNoToken.Headers['WWW-Authenticate'])") "status $($originNoToken.StatusCode)"

$noToken = Invoke-Mcp '{"jsonrpc":"2.0","id":5,"method":"tools/list"}' $null
Test-Step 'no token is 401 with the bearer challenge' ($noToken.StatusCode -eq 401 -and "$($noToken.Headers['WWW-Authenticate'])" -eq 'Bearer') "status $($noToken.StatusCode)"

$get = Invoke-WebRequest "$BaseUrl/mcp" -Method Get -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'GET is 405 with Allow: POST' ($get.StatusCode -eq 405 -and "$($get.Headers['Allow'])" -eq 'POST') "status $($get.StatusCode)"

$revoke = Invoke-WebRequest "$BaseUrl/api/mcp/tokens/$($tokenInfo.id)" -Method Delete -Headers $demoHeader -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'revoke (204)' ($revoke.StatusCode -eq 204) "status $($revoke.StatusCode)"

$after = Invoke-Mcp '{"jsonrpc":"2.0","id":6,"method":"tools/list"}' $token
Test-Step 'revoked token is 401' ($after.StatusCode -eq 401) "status $($after.StatusCode)"

if ($failures -gt 0) { Write-Host "$failures step(s) failed"; exit 1 }
Write-Host 'all steps passed'
