// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Stores the MCP access tokens in the app's database.
/// </summary>
public interface IMcpTokenRepository
{
    /// <summary>Adds the token unless its owner already has <paramref name="maxActive"/> active ones; one step under a table lock.
    /// The token route calls it inside a transaction on the app's database context: join that one instead of opening another.</summary>
    Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The active token this hash opens: its own, or that of a renewed secret still waiting for its first use (then the caller
    /// takes it over with <see cref="TakeOverRenewalAsync"/> before it signs anyone in).</summary>
    Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The row issued for the app in any state; null when there is none.</summary>
    Task<McpAccessToken?> FindIssuedForAsync(string issuedFor, CancellationToken cancellationToken);

    /// <summary>Stores a token for another app, one step under a table lock: adds it when the app has no row; fills an expired row, or an
    /// active one whose secret nobody used yet (it may be lost), of the same owner and scope anew and keeps its id; replaces a revoked row,
    /// or such a one with another owner or scope, only with <paramref name="again"/>; leaves an active row in use alone.</summary>
    Task<McpAppTokenIssue> IssueForAppAsync(McpAccessToken token, bool again, int maxActive, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Revokes the app's row; without one, adds <paramref name="revoked"/> as the lasting no. One step under a table lock.</summary>
    Task DenyAppAsync(McpAccessToken revoked, CancellationToken cancellationToken);

    /// <summary>False for a restored database from before the tokens for other apps, until the app's migration ran.</summary>
    Task<bool> KnowsAppTokensAsync(CancellationToken cancellationToken);

    /// <summary>Revokes every row issued for another app and adds each of <paramref name="revoked"/> whose app has no row, as the lasting no
    /// after a restore. One step under a table lock.</summary>
    /// <returns>How many tokens were still active or expired and are revoked now</returns>
    Task<int> RevokeAllIssuedAsync(IReadOnlyList<McpAccessToken> revoked, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Puts a renewed secret beside the current one of an active token issued for <paramref name="issuedFor"/> with exactly this scope; one that still
    /// waits is replaced. False when no such token is active; nothing is changed then.</summary>
    Task<bool> OfferRenewalAsync(
        Guid id, string issuedFor, string? scope, string renewalHash, string renewalSuffix, DateTime renewalExpiresUtc, DateTime nowUtc,
        CancellationToken cancellationToken);

    /// <summary>Makes the waiting secret the only one, in one conditional update: the token is still active and exactly this secret still
    /// waits. False when it changed nothing.</summary>
    Task<bool> TakeOverRenewalAsync(Guid id, string renewalHash, DateTime nowUtc, CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Writes the last use only when the stored one is missing or older than <paramref name="touchedBeforeUtc"/>.</summary>
    Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<McpAccessToken>> ListAsync(Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken);

    /// <summary>Revokes a visible token and drops its waiting renewed secret; true when it is (now or already) revoked, false when no visible token has the id.</summary>
    Task<bool> RevokeAsync(Guid id, Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes every not yet revoked token of the owner (expired ones included) and returns how many it revoked.</summary>
    Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Deletes every token the owner created that was revoked or expired before <paramref name="cutoffUtc"/> and returns how many it
    /// deleted. A row issued for another app stays: a revoked one is the owner's lasting no.</summary>
    Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
