# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Helpers of the demo check scripts for the Auth area (dot-sourced): the authenticator code of a Base32 test secret (RFC 6238, SHA-1,
# 6 digits, 30 s; the secret comes from the demo's own enrolment answer, never a real key) and the owner sign-in of the local demo
# (setup when no owner exists, else sign-in; with -ResetOwner the owner is reset first through the demo's --reset-owner --confirm).
# Nothing here prints a password, a secret or a code.

function ConvertFrom-KcBase32([string]$text) {
    $alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
    $bytes = New-Object System.Collections.Generic.List[byte]
    $buffer = 0; $bits = 0
    foreach ($character in $text.ToUpperInvariant().TrimEnd('=').ToCharArray()) {
        $buffer = ($buffer -shl 5) -bor $alphabet.IndexOf($character)
        $bits += 5
        if ($bits -ge 8) { $bits -= 8; $bytes.Add([byte](($buffer -shr $bits) -band 0xFF)) }
    }
    return ,$bytes.ToArray()
}

function Get-KcTotpCode([string]$base32Secret, [long]$stepOffset = 0) {
    $step = [long][Math]::Floor([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() / 30) + $stepOffset
    $counter = [BitConverter]::GetBytes($step)
    if ([BitConverter]::IsLittleEndian) { [Array]::Reverse($counter) }
    $hmac = [System.Security.Cryptography.HMACSHA1]::new((ConvertFrom-KcBase32 $base32Secret))
    $hash = $hmac.ComputeHash($counter)
    $offset = $hash[19] -band 0x0F
    $value = (([int]($hash[$offset] -band 0x7F)) -shl 24) -bor (([int]$hash[$offset + 1]) -shl 16) -bor (([int]$hash[$offset + 2]) -shl 8) -bor [int]$hash[$offset + 3]
    return ($value % 1000000).ToString('000000')
}

function Get-KcSessionCookie($response) {
    foreach ($value in @($response.Headers['Set-Cookie'])) {
        $pair = "$value".Split(';')[0]
        if ($pair -match 'owner_session=.+') { return $pair }
    }
    return $null
}

function Invoke-KcJson([string]$url, [string]$method, $body, [hashtable]$headers) {
    $json = if ($null -ne $body) { $body | ConvertTo-Json -Compress } else { $null }
    Invoke-WebRequest $url -Method $method -Body $json -ContentType 'application/json' -Headers $headers -SkipHttpErrorCheck -UseBasicParsing
}

function Connect-KcDemoOwner([string]$BaseUrl, [string]$Password, [string]$DemoDll) {
    $headers = @{ 'X-Kc-Demo-Request' = '1'; 'Sec-Fetch-Site' = 'same-origin' }
    $state = (Invoke-WebRequest "$BaseUrl/api/session" -UseBasicParsing).Content | ConvertFrom-Json
    if ($state.state -ne 'SetupRequired' -and $state.secondFactorRequired) {
        throw 'The demo owner has an authenticator; run "dotnet CogiArt.Common.Demo.Api.dll --reset-owner --confirm" in the demo bin folder first (the demo API keeps running).'
    }

    $route = if ($state.state -eq 'SetupRequired') { 'setup' } else { 'login' }
    $response = Invoke-KcJson "$BaseUrl/api/session/$route" 'Post' @{ password = $Password } $headers
    if ($response.StatusCode -eq 401 -and $DemoDll) {
        Push-Location (Split-Path $DemoDll)
        dotnet $DemoDll --reset-owner --confirm | Out-Null
        Pop-Location
        $response = Invoke-KcJson "$BaseUrl/api/session/setup" 'Post' @{ password = $Password } $headers
    }

    if ($response.StatusCode -ne 204) { throw "The demo owner sign-in failed with status $($response.StatusCode)." }
    return Get-KcSessionCookie $response
}