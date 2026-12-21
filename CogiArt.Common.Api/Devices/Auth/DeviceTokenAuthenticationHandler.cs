// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// Signs in a request on a device route (an endpoint with <see cref="KcDeviceEndpointMetadata"/>) by its device token; off such a
/// route it does nothing. First the origin rule, before anything is read or counted: a request with an <c>Origin</c> header is answered
/// 403 unless the area allows a list (<see cref="DeviceOriginMode.AllowList"/>) and the origin is on it. Then the brake (the MCP brake's
/// rule): a client whose failure window is full gets 429 before its token is hashed; a request without <c>Authorization</c> gets the
/// 401 challenge and is not counted; a malformed token above the malformed ceiling gets 429; above the failed-lookup ceiling a failing
/// lookup waits and gets 429. Then exactly one <c>Authorization: Bearer</c> header with a well-formed token of the area's prefix, looked
/// up by its SHA-256: only an active device (not revoked, not expired) whose bound origin equals the request's origin (both absent, or
/// the same) signs in; an origin mismatch is 403, every other failure counts and is one 401 with <c>WWW-Authenticate: Bearer</c> and an
/// empty body. The last use and its address are written at most once per <see cref="KcDevicesOptions.LastUsedWriteIntervalSeconds"/>.
/// Neither header nor token nor hash is logged; the library lowers this handler's log category to Warning.
/// </summary>
public sealed class DeviceTokenAuthenticationHandler(
    IOptionsMonitor<DeviceTokenSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IPairedDeviceRepository devices,
    DevicesFailureBrake brake,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time)
    : AuthenticationHandler<DeviceTokenSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string FailureMessage = "The device token is missing or not valid.";
    private const char Space = ' ';
    private static readonly object BrakedKey = new();
    private static readonly object OriginRefusedKey = new();

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<KcDeviceEndpointMetadata>() is null)
        {
            return AuthenticateResult.NoResult();
        }

        var settings = options.Value.Devices;
        if (!TryReadOrigin(settings, out var origin))
        {
            return Refuse(OriginRefusedKey);
        }

        var wellFormed = TryReadToken(Request.Headers.Authorization, settings.TokenPrefix, out var plainKey);
        var clientKey = KcClientAddress.KeyOf(Context, wellFormed ? plainKey : null);
        if (brake.IsBlocked(clientKey))
        {
            return Refuse(BrakedKey);
        }

        if (Request.Headers.Authorization.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }

        if (!wellFormed && brake.RefusesMalformed(clientKey))
        {
            return Refuse(BrakedKey);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var device = wellFormed
            ? await devices.FindActiveByHashAsync(KcTokenGenerator.Hash(plainKey), DeviceExpiry.At(now, settings), CancellationToken.None)
            : null;
        if (device is null)
        {
            var overCeiling = wellFormed && brake.LookupCeilingReached();
            brake.RegisterFailure(clientKey, wellFormed);
            if (overCeiling)
            {
                Context.Items[BrakedKey] = true;
                await DelayAsync(settings.Brake.FailedLookupDelayMilliseconds);
            }

            return AuthenticateResult.Fail(FailureMessage);
        }

        if (!string.Equals(device.Origin, origin, StringComparison.Ordinal))
        {
            return Refuse(OriginRefusedKey);
        }

        await devices.TouchAsync(
            device.Id, now, SignInDeviceReader.Read(Context).Ip, now.AddSeconds(-settings.LastUsedWriteIntervalSeconds), Context.RequestAborted);
        return AuthenticateResult.Success(new AuthenticationTicket(KcDeviceCallerReader.Create(device), KcDevicesAuthentication.SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcDevicesAuthentication.NoStore;
        if (Context.Items.ContainsKey(OriginRefusedKey))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        if (Context.Items.ContainsKey(BrakedKey))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return Task.CompletedTask;
        }

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = KcDevicesAuthentication.BearerScheme;
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcDevicesAuthentication.NoStore;
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private AuthenticateResult Refuse(object reason)
    {
        Context.Items[reason] = true;
        return AuthenticateResult.Fail(FailureMessage);
    }

    private bool TryReadOrigin(KcDevicesOptions settings, out string? origin)
    {
        origin = null;
        if (!Request.Headers.TryGetValue(HeaderNames.Origin, out var origins))
        {
            return true;
        }

        if (settings.OriginMode != DeviceOriginMode.AllowList || origins.Count != 1 || !KcAllowedOrigins.IsListed(origins[0], settings.AllowedOrigins))
        {
            return false;
        }

        origin = KcAllowedOrigins.Normalize(origins[0]);
        return true;
    }

    private async Task DelayAsync(int milliseconds)
    {
        if (milliseconds > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(milliseconds), time, Context.RequestAborted);
        }
    }

    private static bool TryReadToken(StringValues headers, string prefix, out string plainKey)
    {
        plainKey = string.Empty;
        if (headers.Count != 1)
        {
            return false;
        }

        var trimmed = headers[0]?.Trim();
        var gap = trimmed?.IndexOf(Space) ?? -1;
        if (trimmed is null || gap <= 0
            || !string.Equals(trimmed[..gap], KcDevicesAuthentication.BearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = trimmed[gap..].Trim();
        if (!KcTokenGenerator.IsWellFormed(candidate, prefix))
        {
            return false;
        }

        plainKey = candidate;
        return true;
    }
}
