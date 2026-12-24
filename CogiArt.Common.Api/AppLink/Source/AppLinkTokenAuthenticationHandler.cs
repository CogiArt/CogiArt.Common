// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// Signs in the section route by the link token, and nothing else. A request with an <c>Origin</c> header is refused before anything
/// is counted. Only a token with the app's link prefix is looked up (an MCP or device token is malformed here); only its SHA-256 is
/// used. A revoked link signs in too, so the route can tell it the revocation sealed; it is given nothing else. Neither header nor
/// token is logged.
/// </summary>
public sealed class AppLinkTokenAuthenticationHandler(
    IOptionsMonitor<AppLinkTokenSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAppLinkClientRepository clients,
    AppLinkFailureBrake brake,
    IOptions<CogiArtCommonOptions> options)
    : AuthenticationHandler<AppLinkTokenSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string FailureMessage = "The link token is missing or not valid.";

    private const char Space = ' ';
    private static readonly object BrakedKey = new();
    private static readonly object OriginRefusedKey = new();

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<AppLinkEndpointMetadata>() is null)
        {
            return AuthenticateResult.NoResult();
        }

        if (Request.Headers.ContainsKey(HeaderNames.Origin))
        {
            Context.Items[OriginRefusedKey] = true;
            return AuthenticateResult.Fail(FailureMessage);
        }

        var wellFormed = TryReadToken(Request.Headers.Authorization, options.Value.AppLink.TokenPrefix, out var token);
        var clientKey = KcClientAddress.KeyOf(Context, wellFormed ? token : null);
        if (brake.IsBlocked(clientKey) || (!wellFormed && Request.Headers.Authorization.Count > 0 && brake.RefusesMalformed(clientKey)))
        {
            Context.Items[BrakedKey] = true;
            return AuthenticateResult.Fail(FailureMessage);
        }

        if (Request.Headers.Authorization.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }

        var link = wellFormed ? await clients.FindByTokenHashAsync(KcTokenGenerator.Hash(token), CancellationToken.None) : null;
        if (link is null)
        {
            var overCeiling = wellFormed && brake.LookupCeilingReached();
            brake.RegisterFailure(clientKey, wellFormed);
            if (overCeiling)
            {
                Context.Items[BrakedKey] = true;
            }

            return AuthenticateResult.Fail(FailureMessage);
        }

        // Paired by root on this machine: the token is worth nothing from elsewhere.
        if (link.PairedByRoot && !KcThisServerRequest.Is(Context))
        {
            return AuthenticateResult.Fail(FailureMessage);
        }

        var identity = new ClaimsIdentity(
            [new Claim(KcAppLinkAuthentication.LinkIdClaim, link.Id.ToString())], KcAppLinkAuthentication.SchemeName);
        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), KcAppLinkAuthentication.SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        if (Context.Items.ContainsKey(OriginRefusedKey))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        else if (Context.Items.ContainsKey(BrakedKey))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
        }
        else
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers.WWWAuthenticate = KcAppLinkAuthentication.BearerScheme;
        }

        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static bool TryReadToken(StringValues headers, string prefix, out string token)
    {
        token = string.Empty;
        var value = headers.Count == 1 ? headers[0]?.Trim() : null;
        var gap = value?.IndexOf(Space) ?? -1;
        if (value is null || gap <= 0
            || !string.Equals(value[..gap], KcAppLinkAuthentication.BearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = value[gap..].Trim();
        if (!KcTokenGenerator.IsWellFormed(candidate, prefix))
        {
            return false;
        }

        token = candidate;
        return true;
    }
}
