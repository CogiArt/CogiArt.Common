// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// Signs in a request on the MCP route by its token. Off the route (an endpoint without <see cref="McpEndpointMetadata"/>) it does
/// nothing. On the route, first the browser-origin rule (<see cref="McpOriginRule"/>): a request whose <c>Origin</c> the rule refuses
/// is answered 403 without a challenge before anything is read, counted or looked up, so a cross-site page cannot spend the failure
/// window of its visitor's address with no-cors POSTs. Then the failure brake: a client whose own failure window is full is refused with 429 before its token is
/// hashed or looked up (the header is only parsed for its shape, because on loopback a well-formed token is its own client, see
/// <see cref="McpClientAddress"/>). A request without any <c>Authorization</c> header is no guess: it gets the 401 challenge and is never
/// counted (behind a proxy without working forwarded headers every client shares one address, and header-less requests, for example a
/// browser's, must not lock it out). While the malformed window over all clients is full (or the client cannot be tracked) a malformed
/// token is refused with 429 too, but a well-formed one still goes to the lookup, so a spray from many addresses cannot lock out
/// legitimate clients; above the failed-lookup ceiling a failing lookup is answered 429 after the configured delay, a succeeding one
/// passes. Then exactly one <c>Authorization</c> header, scheme <c>Bearer</c> in any letter case, a well-formed token of the app's
/// prefix; its SHA-256 is looked up through the unique index and only a token neither revoked nor expired at this moment, whose owner
/// the app's <see cref="IMcpOwnerGate"/> calls active, signs in (an inactive owner's token fails like an unknown one).
/// A renewed secret that still waits takes the token over here, after the origin and owner checks (<see cref="IMcpTokenRepository.TakeOverRenewalAsync"/>).
/// Every failure with a header present (two headers, another scheme, a bearer without token, wrong shape, unknown, revoked or expired token)
/// counts for the brake; every refusal gets the same answer: 401 with <c>WWW-Authenticate: Bearer</c> and an empty body. The last use
/// is written at most once per interval. Neither header nor token nor hash is logged. Every failure is counted before any wait the
/// client could cancel (the lookup itself ignores the client's abort), so aborting a request never saves a guess. Off the route the
/// challenge is a plain 401 and nothing is counted. A blocked client's 429 carries no challenge; the library lowers this handler's log
/// category to Warning so the framework's per-request lines stay out.
/// </summary>
public sealed class McpTokenAuthenticationHandler(
    IOptionsMonitor<McpTokenSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMcpTokenRepository tokens,
    IMcpOwnerGate owners,
    McpFailureBrake brake,
    IOptions<Core.CogiArtCommonOptions> options,
    TimeProvider time)
    : AuthenticationHandler<McpTokenSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string FailureMessage = "The MCP token is missing or not valid.";

    private const char Space = ' ';
    private static readonly object BrakedKey = new();
    private static readonly object OriginRefusedKey = new();

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!IsMcpRoute())
        {
            return AuthenticateResult.NoResult();
        }

        var mcp = options.Value.Mcp;
        if (McpOriginRule.IsRefused(Request, mcp))
        {
            Context.Items[OriginRefusedKey] = true;
            return AuthenticateResult.Fail(FailureMessage);
        }

        var wellFormed = TryReadToken(Request.Headers.Authorization, mcp.TokenPrefix, out var plainKey);
        var clientKey = McpClientAddress.KeyOf(Context, wellFormed ? plainKey : null);
        if (brake.IsBlocked(clientKey))
        {
            Context.Items[BrakedKey] = true;
            return AuthenticateResult.Fail(FailureMessage);
        }

        if (Request.Headers.Authorization.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }

        if (!wellFormed && brake.RefusesMalformed(clientKey))
        {
            Context.Items[BrakedKey] = true;
            return AuthenticateResult.Fail(FailureMessage);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hash = wellFormed ? McpTokenGenerator.Hash(plainKey) : string.Empty;
        var token = wellFormed ? await tokens.FindActiveByHashAsync(hash, now, CancellationToken.None) : null;
        if (token is not null && !await owners.IsOwnerActiveAsync(token.OwnerId, CancellationToken.None))
        {
            token = null;
        }

        if (token is not null && token.TokenHash != hash && !await tokens.TakeOverRenewalAsync(token.Id, hash, now, CancellationToken.None))
        {
            // Another request took the renewed secret over first (then it is the token's secret now), or it was revoked or replaced.
            token = await tokens.FindActiveByHashAsync(hash, now, CancellationToken.None);
            token = token?.TokenHash == hash ? token : null;
        }

        if (token is null)
        {
            var overCeiling = wellFormed && brake.LookupCeilingReached();
            brake.RegisterFailure(clientKey, wellFormed);
            if (overCeiling)
            {
                Context.Items[BrakedKey] = true;
                await DelayAsync(mcp.Limits.FailedLookupDelayMilliseconds);
            }

            return AuthenticateResult.Fail(FailureMessage);
        }

        await tokens.TouchLastUsedAsync(
            token.Id, now, now.AddSeconds(-mcp.LastUsedWriteIntervalSeconds), Context.RequestAborted);
        return AuthenticateResult.Success(new AuthenticationTicket(McpCallerReader.Create(token), KcMcpAuthentication.SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcMcpAuthentication.NoStore;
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
        Response.Headers.WWWAuthenticate = KcMcpAuthentication.BearerScheme;
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = KcMcpAuthentication.NoStore;
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private async Task DelayAsync(int milliseconds)
    {
        if (milliseconds > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(milliseconds), time, Context.RequestAborted);
        }
    }

    private bool IsMcpRoute() => Context.GetEndpoint()?.Metadata.GetMetadata<McpEndpointMetadata>() is not null;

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
            || !string.Equals(trimmed[..gap], KcMcpAuthentication.BearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = trimmed[gap..].Trim();
        if (!McpTokenGenerator.IsWellFormed(candidate, prefix))
        {
            return false;
        }

        plainKey = candidate;
        return true;
    }
}
