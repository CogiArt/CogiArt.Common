// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Renews the tokens that were issued for another app. A renewal changes the secret of the same row and never issues a token: id, owner,
/// scope and label stay, a revoked, expired or missing token stays what it is. The current secret works until the renewed one is used for
/// the first time; a renewed one nobody uses lapses after <see cref="McpAccessToken.RenewalWindow"/>. For a command on the server; it
/// has no route and asks no visibility hook.
/// </summary>
/// <param name="tokens">The token store</param>
/// <param name="options">The token prefix</param>
/// <param name="time">The clock</param>
public sealed class McpAppTokenService(IMcpTokenRepository tokens, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <summary>How long a token for another app lives, from its issue and from each renewal.</summary>
    public const int LifetimeDays = 90;

    /// <param name="id">The token</param>
    /// <param name="issuedFor">The app it was issued for; a token of another app or of the owner is not renewed</param>
    /// <param name="scope">The scope the app may have; a token with any other scope is not renewed</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <returns>The renewed secret, or null when no such token is active</returns>
    public async Task<McpTokenRenewal?> RenewAsync(Guid id, string issuedFor, string? scope, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var expires = now.AddDays(LifetimeDays);
        var generated = McpTokenGenerator.Generate(options.Value.Mcp.TokenPrefix);
        return await tokens.OfferRenewalAsync(id, issuedFor, scope, generated.Hash, generated.DisplaySuffix, expires, now, cancellationToken)
            ? new McpTokenRenewal(id, generated.DisplaySuffix, expires, generated.PlainKey)
            : null;
    }
}
