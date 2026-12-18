# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks the server mode of the demo API on Windows: builds the demo into artifacts/demo-server, starts it with the server profile
# (ASPNETCORE_ENVIRONMENT=Server, appsettings.Server.json, http://127.0.0.1:5181, key ring under C:\ProgramData\Klacks.Common.Demo\keyring
# protected with DPAPI), proves the host filter (a request for 127.0.0.1 is 400, the public host passes), the security headers, the
# Origin rule (a write with a foreign Origin is 403) and the leftover warning (a loopback caller's X-Forwarded-For is not applied and is
# logged once), then stops the process it started; a second start with a public origin outside example.org/example.com must be refused
# (the demo's DemoOwner scheme signs in every request). It does not touch the local demo on 5180. No reverse proxy and no Unix socket here:
# a real proxy sits in TrustedProxyNetwork or connects over Hosting.UnixSocketPath (Linux, README section 10).
# Usage: pwsh scripts/demo-server-check.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'artifacts/demo-server'
$log = Join-Path $root 'artifacts/demo-server.log'
$baseUrl = 'http://127.0.0.1:5181'
$publicHost = 'demo.klacks-common.example.org'
$probe = "$baseUrl/fake-llm/v1/models"
$failures = 0

function Test-Step([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name $detail"; $script:failures++ }
}

function Invoke-Probe([string]$url, [hashtable]$headers, [string]$method = 'Get') {
    Invoke-WebRequest $url -Method $method -Headers $headers -SkipHttpErrorCheck -UseBasicParsing
}

dotnet build (Join-Path $root 'demo/Klacks.Common.Demo.Api') "-p:OutDir=$out/" --nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'The demo build failed.' }

$env:ASPNETCORE_ENVIRONMENT = 'Server'
$process = Start-Process dotnet -ArgumentList 'Klacks.Common.Demo.Api.dll' -WorkingDirectory $out -RedirectStandardOutput $log -PassThru -NoNewWindow
try {
    $started = $false
    for ($i = 0; $i -lt 60 -and -not $started; $i++) {
        Start-Sleep -Milliseconds 500
        if ($process.HasExited) { break }
        $started = (Get-Content $log -Raw -ErrorAction SilentlyContinue) -match 'Application started'
    }
    Test-Step 'starts in the server mode' $started (Get-Content $log -Raw -ErrorAction SilentlyContinue)
    if ($started) {
        $wrongHost = Invoke-Probe $probe @{}
        Test-Step 'a request for 127.0.0.1 is refused by the host filter' ($wrongHost.StatusCode -eq 400) $wrongHost.StatusCode

        $public = Invoke-Probe $probe @{ Host = $publicHost }
        Test-Step 'the public host passes the host filter' ($public.StatusCode -ne 400) $public.StatusCode
        Test-Step 'security headers are sent' (
            $public.Headers['X-Frame-Options'] -eq 'DENY' -and $public.Headers['X-Content-Type-Options'] -eq 'nosniff' `
                -and $public.Headers['Referrer-Policy'] -eq 'no-referrer' -and $public.Headers['Content-Security-Policy'])
        Test-Step 'the demo opts its own page into the microphone' ("$($public.Headers['Permissions-Policy'])" -eq 'microphone=(self), camera=(), geolocation=()') "$($public.Headers['Permissions-Policy'])"
        Test-Step 'no HSTS on plain http' (-not $public.Headers['Strict-Transport-Security'])

        $foreign = Invoke-Probe "$baseUrl/fake-cleanup/" @{ Host = $publicHost; Origin = 'https://evil.example' } 'Post'
        Test-Step 'a write with a foreign Origin is 403' ($foreign.StatusCode -eq 403) $foreign.StatusCode

        Invoke-Probe $probe @{ Host = $publicHost; 'X-Forwarded-For' = '192.0.2.1' } | Out-Null
        Invoke-Probe $probe @{ Host = $publicHost; 'X-Forwarded-For' = '192.0.2.2' } | Out-Null
        Start-Sleep -Milliseconds 500
        $warnings = @(Select-String $log -Pattern 'after the forwarded-headers step').Count
        Test-Step 'forwarded headers from loopback are not applied and warned once' ($warnings -eq 1) $warnings
    }
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    Remove-Item Env:ASPNETCORE_ENVIRONMENT
}

$env:ASPNETCORE_ENVIRONMENT = 'Server'
$env:Demo__Hosting__PublicOrigin = 'https://notes.real-company.ch'
$guardLog = Join-Path $root 'artifacts/demo-server-guard.log'
$guarded = Start-Process dotnet -ArgumentList 'Klacks.Common.Demo.Api.dll' -WorkingDirectory $out -RedirectStandardOutput $guardLog -RedirectStandardError "$guardLog.err" -PassThru -NoNewWindow
try {
    $exited = $guarded.WaitForExit(30000)
    $guardText = (Get-Content $guardLog -Raw -ErrorAction SilentlyContinue) + (Get-Content "$guardLog.err" -Raw -ErrorAction SilentlyContinue)
    Test-Step 'the demo refuses the server mode for a public origin outside example.org/example.com' (
        $exited -and $guarded.ExitCode -ne 0 -and $guardText -match 'DemoOwner') "exited=$exited"
}
finally {
    if (-not $guarded.HasExited) { Stop-Process -Id $guarded.Id -Force }
    Remove-Item Env:ASPNETCORE_ENVIRONMENT
    Remove-Item Env:Demo__Hosting__PublicOrigin
}

if ($failures -gt 0) { Write-Host "$failures check(s) failed"; exit 1 }
Write-Host 'server mode checks passed'
