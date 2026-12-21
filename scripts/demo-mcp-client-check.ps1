# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks the McpClient area of the running demo API end to end against the demo's peer MCP server (a second host of the demo process
# on its own loopback port, see Demo:McpClient): signs the demo owner in (kc-auth-helpers.ps1), proves that the demo's own address is
# refused, adds the peer (tools arrive New and Off, the token never comes back, only its last four characters; the token scopes the peer
# reports are stored as information), accepts the read-only
# tool as Allowed and the writing tool as Confirm (Allowed for the writing tool is refused), reads the catalogue, calls the read tool
# (framed as untrusted), calls the writing tool (waits for the owner), confirms it once (a second confirmation is not found), proves the
# repeated-write refusal, the secret scan and an unknown tool, reads the audit without any secret, and deletes the connection again.
# The token is never printed. Usage:
# pwsh scripts/demo-mcp-client-check.ps1 [-BaseUrl http://127.0.0.1:5180] [-PeerUrl http://127.0.0.1:5182/mcp]
param(
    [string]$BaseUrl = 'http://127.0.0.1:5180',
    [string]$PeerUrl = 'http://127.0.0.1:5182/mcp',
    [string]$PeerToken = 'demo_peer_token_not_secret_1234',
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

function Invoke-Kc([string]$method, [string]$path, $body = $null) {
    $arguments = @{ Uri = "$BaseUrl/$path"; Method = $method; Headers = $demoHeader; SkipHttpErrorCheck = $true; UseBasicParsing = $true }
    if ($null -ne $body) { $arguments['Body'] = ($body | ConvertTo-Json -Depth 10 -Compress); $arguments['ContentType'] = 'application/json' }
    Invoke-WebRequest @arguments
}

function Get-Text($response) {
    if ($response.Content -is [byte[]]) { return [System.Text.Encoding]::UTF8.GetString($response.Content) }
    return "$($response.Content)"
}

function Invoke-Call($runId, [string]$toolKey, $arguments) {
    $response = Invoke-Kc Post 'api/demo/mcp-client/call' @{ runId = $runId; toolKey = $toolKey; arguments = $arguments }
    $response.Content | ConvertFrom-Json
}

$anonymous = Invoke-WebRequest "$BaseUrl/api/mcp-client/connections" -SkipHttpErrorCheck -UseBasicParsing
Test-Step 'connections need the owner cookie (401)' ($anonymous.StatusCode -eq 401) "status $($anonymous.StatusCode)"

$settings = Invoke-Kc Get 'api/mcp-client/settings'
Test-Step 'settings (200, 10 calls per run)' ($settings.StatusCode -eq 200 -and ($settings.Content | ConvertFrom-Json).maxToolCallsPerRun -eq 10) "status $($settings.StatusCode)"

foreach ($old in (Invoke-Kc Get 'api/mcp-client/connections').Content | ConvertFrom-Json) {
    if ($old.key -eq 'peer') { Invoke-Kc Delete "api/mcp-client/connections/$($old.id)" | Out-Null }
}

$self = Invoke-Kc Post 'api/mcp-client/connections' @{ key = 'self'; name = 'Myself'; baseUrl = "$BaseUrl/mcp"; token = $PeerToken }
Test-Step "the demo's own address is refused (400 BaseUrl)" ($self.StatusCode -eq 400 -and (Get-Text $self) -match '"BaseUrl"') "status $($self.StatusCode)"

$added = Invoke-Kc Post 'api/mcp-client/connections' @{ key = 'peer'; name = 'Demo peer'; baseUrl = $PeerUrl; token = $PeerToken }
$connection = $added.Content | ConvertFrom-Json
Test-Step 'add the peer (201, Ok, two new tools, last four only)' ($added.StatusCode -eq 201 -and $connection.lastStatus -eq 'Ok' -and $connection.toolCounts.new -eq 2 -and $connection.displaySuffix -eq $PeerToken.Substring($PeerToken.Length - 4) -and -not $added.Content.Contains($PeerToken)) "status $($added.StatusCode)"
Test-Step 'the seen server name is the peer' ($connection.serverName -eq 'cogiart-common-demo-peer') "$($connection.serverName)"
Test-Step 'the token scopes the peer reported are stored (information only)' ((@($connection.scopesSeen) -join ',') -eq 'items') "$(@($connection.scopesSeen) -join ',')"

$tools = (Invoke-Kc Get "api/mcp-client/connections/$($connection.id)/tools").Content | ConvertFrom-Json
$read = $tools | Where-Object name -eq 'peer_list_items'
$write = $tools | Where-Object name -eq 'peer_create_draft'
Test-Step 'both tools are New and Off' ($read.state -eq 'New' -and $write.state -eq 'New' -and $read.effectivePolicy -eq 'Off' -and $write.effectivePolicy -eq 'Off')

$refused = Invoke-Kc Put "api/mcp-client/tools/$($write.id)/policy" @{ policy = 'Allowed'; fingerprint = $write.seenFingerprint }
Test-Step 'Allowed for the writing tool is refused (400)' ($refused.StatusCode -eq 400) "status $($refused.StatusCode)"
$acceptRead = Invoke-Kc Put "api/mcp-client/tools/$($read.id)/policy" @{ policy = 'Allowed'; fingerprint = $read.seenFingerprint }
$acceptWrite = Invoke-Kc Put "api/mcp-client/tools/$($write.id)/policy" @{ policy = 'Confirm'; fingerprint = $write.seenFingerprint }
Test-Step 'accept read Allowed, write Confirm (204, 204)' ($acceptRead.StatusCode -eq 204 -and $acceptWrite.StatusCode -eq 204) "status $($acceptRead.StatusCode)/$($acceptWrite.StatusCode)"

$catalog = (Invoke-Kc Get 'api/demo/mcp-client/catalog').Content | ConvertFrom-Json
Test-Step 'catalogue offers both tools' (@($catalog.tools).Count -eq 2 -and (@($catalog.tools.toolKey) -contains 'peer__peer_list_items')) "$(@($catalog.tools).Count) tools"

$listed = Invoke-Call $null 'peer__peer_list_items' @{}
Test-Step 'read tool runs, framed as untrusted' ($listed.result.outcome -eq 'Ok' -and $listed.result.content.untrustedExternalContent -eq $true -and $listed.result.content.source.connection -eq 'Demo peer') "$($listed.result.outcome)"
$runId = $listed.runId

$waiting = Invoke-Call $runId 'peer__peer_create_draft' @{ text = 'from the demo check' }
Test-Step 'write tool waits for the owner' ($waiting.result.outcome -eq 'RequiresConfirmation' -and $waiting.result.pending.arguments.text -eq 'from the demo check') "$($waiting.result.outcome)"
$confirmed = (Invoke-Kc Post 'api/demo/mcp-client/confirm' @{ runId = $runId; pendingId = $waiting.result.pending.id; confirm = $true }).Content | ConvertFrom-Json
Test-Step 'confirmed call runs' ($confirmed.result.outcome -eq 'Ok' -and "$($confirmed.result.content.data[0])" -match 'from the demo check') "$($confirmed.result.outcome)"
$twice = (Invoke-Kc Post 'api/demo/mcp-client/confirm' @{ runId = $runId; pendingId = $waiting.result.pending.id; confirm = $true }).Content | ConvertFrom-Json
Test-Step 'a second confirmation is not found' ($twice.result.outcome -eq 'PendingNotFound') "$($twice.result.outcome)"
$repeated = Invoke-Call $runId 'peer__peer_create_draft' @{ text = 'from the demo check' }
Test-Step 'the same write again is refused' ($repeated.result.outcome -eq 'RepeatedWriteRefused') "$($repeated.result.outcome)"

$secret = Invoke-Call $runId 'peer__peer_list_items' @{ filter = "see $PeerToken" }
Test-Step 'a stored token in the arguments is refused' ($secret.result.outcome -eq 'SecretInArguments') "$($secret.result.outcome)"
$unknown = Invoke-Call $runId 'peer__nothing' @{}
Test-Step 'an unknown tool is refused' ($unknown.result.outcome -eq 'ToolUnknown') "$($unknown.result.outcome)"

$audit = Invoke-Kc Get "api/mcp-client/audit?page=1&pageSize=100&connectionId=$($connection.id)"
$auditInfo = $audit.Content | ConvertFrom-Json
Test-Step 'audit holds the calls with HMACs, no secret' ($audit.StatusCode -eq 200 -and $auditInfo.total -ge 6 -and (@($auditInfo.items.outcome) -contains 'RequiresConfirmation') -and -not $audit.Content.Contains($PeerToken) -and -not $audit.Content.Contains('from the demo check')) "status $($audit.StatusCode)"

$deleted = Invoke-Kc Delete "api/mcp-client/connections/$($connection.id)"
Test-Step 'delete the connection (204)' ($deleted.StatusCode -eq 204) "status $($deleted.StatusCode)"

if ($failures -gt 0) { Write-Host "$failures step(s) failed"; exit 1 }
Write-Host 'all steps passed'
