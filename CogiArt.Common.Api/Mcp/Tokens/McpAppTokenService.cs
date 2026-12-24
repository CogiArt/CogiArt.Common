// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Issues, renews and denies the tokens for the apps of <see cref="KcMcpOptions.AppPartners"/>, at most one row per app. A renewal
/// changes the secret of the same row and never issues a token: id, owner, scope and label stay, a revoked, expired or missing token stays
/// what it is. The current secret works until the renewed one is used for the first time; a renewed one nobody uses lapses after
/// <see cref="McpAccessToken.RenewalWindow"/>. Issuing fills an expired row anew (the app keeps its id and what hangs on
/// it), and so an active one whose secret nobody used yet, because it may have been lost on its way; a revoked row
/// is the owner's lasting no, and only a new yes replaces it, with a new id. For a command on the server; it has no route and asks no
/// visibility hook. Logs name the app and never a secret.
/// </summary>
/// <param name="tokens">The token store</param>
/// <param name="owner">The owner of a token whose partner names none</param>
/// <param name="options">The partners, the token prefix and the limit</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives what was issued, renewed, denied or refused</param>
public sealed class McpAppTokenService(
    IMcpTokenRepository tokens, ICurrentOwnerId owner, IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<McpAppTokenService> logger)
{
    /// <summary>How long a token for another app lives, from its issue and from each renewal.</summary>
    public const int LifetimeDays = 90;

    private const string IssueMessage = "App token for {App}: issue {Outcome}";
    private const string RenewMessage = "App token for {App}: renewal {Outcome}";
    private const string RevokedAllMessage = "App tokens: {Count} revoked, every app needs a new yes";
    private const string DeniedMessage = "App token for {App}: denied by the owner";

    public bool Knows(string app) => Partner(app) is not null;

    /// <param name="app">The partner's key</param>
    /// <param name="again">The user gave a new yes after a no, a revocation or a change of what the app may do</param>
    /// <param name="cancellationToken">Ends the write early</param>
    public async Task<McpAppTokenResult> IssueAsync(string app, bool again, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return new McpAppTokenResult(McpAppTokenOutcome.UnknownApp);
        }

        var now = Now();
        var (token, plainKey) = NewToken(partner, now);
        var issued = await tokens.IssueForAppAsync(token, again, options.Value.Mcp.MaxActiveTokensPerOwner, now, cancellationToken);
        logger.LogInformation(IssueMessage, partner.App, issued.Outcome);
        return issued is { Outcome: McpAppTokenOutcome.Done, TokenId: { } id }
            ? new McpAppTokenResult(issued.Outcome, new McpTokenRenewal(id, token.DisplaySuffix, token.ExpiresUtc, plainKey))
            : new McpAppTokenResult(issued.Outcome);
    }

    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the write early</param>
    public async Task<McpAppTokenResult> RenewAsync(string app, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return new McpAppTokenResult(McpAppTokenOutcome.UnknownApp);
        }

        var row = await tokens.FindIssuedForAsync(partner.App, cancellationToken);
        var renewed = row is null ? null : await RenewAsync(row.Id, partner.App, partner.Scope, cancellationToken);
        var outcome = renewed is null ? McpAppTokenOutcome.NotRenewable : McpAppTokenOutcome.Done;
        logger.LogInformation(RenewMessage, partner.App, outcome);
        return new McpAppTokenResult(outcome, renewed);
    }

    /// <summary>Writes the owner's no: revokes the app's token, or keeps a revoked row whose secret nobody ever saw.</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <returns>False when the app declares no such partner</returns>
    public async Task<bool> DenyAsync(string app, CancellationToken cancellationToken)
    {
        if (Partner(app) is not { } partner)
        {
            return false;
        }

        await tokens.DenyAppAsync(No(partner, Now()), cancellationToken);
        logger.LogInformation(DeniedMessage, partner.App);
        return true;
    }

    /// <summary>False for a restored database from before the tokens for other apps, until the app's migration ran.</summary>
    /// <param name="cancellationToken">Ends the read early</param>
    public Task<bool> IsStoreReadyAsync(CancellationToken cancellationToken) => tokens.KnowsAppTokensAsync(cancellationToken);

    /// <summary>
    /// For after a restore, before the app starts, when old rows count again: revokes every token issued for another app and writes a no for
    /// every partner without one, so only a new yes issues again.
    /// </summary>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <returns>How many tokens it revoked</returns>
    public async Task<int> RevokeAllAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        var revoked = await tokens.RevokeAllIssuedAsync(
            options.Value.Mcp.AppPartners.Select(partner => No(partner, now)).ToList(), now, cancellationToken);
        logger.LogInformation(RevokedAllMessage, revoked);
        return revoked;
    }

    /// <summary>The app's token without a secret or a hash; null when none was ever issued or denied.</summary>
    /// <param name="app">The partner's key</param>
    /// <param name="cancellationToken">Ends the read early</param>
    public async Task<McpAppTokenStatus?> StatusAsync(string app, CancellationToken cancellationToken) =>
        await tokens.FindIssuedForAsync(app, cancellationToken) is { } row
            ? new McpAppTokenStatus(row.Id, row.StateAt(Now()), row.DisplaySuffix, row.ExpiresUtc, row.LastUsedUtc, row.RenewedUtc)
            : null;

    /// <param name="id">The token</param>
    /// <param name="issuedFor">The app it was issued for; a token of another app or of the owner is not renewed</param>
    /// <param name="scope">The scope the app may have; a token with any other scope is not renewed</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <returns>The renewed secret, or null when no such token is active</returns>
    public async Task<McpTokenRenewal?> RenewAsync(Guid id, string issuedFor, string? scope, CancellationToken cancellationToken)
    {
        var now = Now();
        var expires = now.AddDays(LifetimeDays);
        var generated = McpTokenGenerator.Generate(options.Value.Mcp.TokenPrefix);
        return await tokens.OfferRenewalAsync(id, issuedFor, scope, generated.Hash, generated.DisplaySuffix, expires, now, cancellationToken)
            ? new McpTokenRenewal(id, generated.DisplaySuffix, expires, generated.PlainKey)
            : null;
    }

    private KcMcpAppPartner? Partner(string app) =>
        options.Value.Mcp.AppPartners.FirstOrDefault(partner => string.Equals(partner.App, app, StringComparison.Ordinal));

    private McpAccessToken No(KcMcpAppPartner partner, DateTime now)
    {
        var (token, _) = NewToken(partner, now);
        token.RevokedUtc = now;
        return token;
    }

    private (McpAccessToken Token, string PlainKey) NewToken(KcMcpAppPartner partner, DateTime now)
    {
        var generated = McpTokenGenerator.Generate(options.Value.Mcp.TokenPrefix);
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = partner.OwnerId ?? owner.Value,
            Label = partner.Label,
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Scope = partner.Scope,
            IssuedFor = partner.App,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(LifetimeDays),
        };
        return (token, generated.PlainKey);
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
