// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Stores the MCP access tokens in the app's database.
/// </summary>
public interface IMcpTokenRepository
{
    /// <summary>Adds the token unless its owner already has <paramref name="maxActive"/> active ones; one step under a table lock.</summary>
    Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken);

    Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Writes the last use only when the stored one is missing or older than <paramref name="touchedBeforeUtc"/>.</summary>
    Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<McpAccessToken>> ListAsync(Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken);

    /// <summary>Revokes a visible token; true when it is (now or already) revoked, false when no visible token has the id.</summary>
    Task<bool> RevokeAsync(Guid id, Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes every not yet revoked token of the owner (expired ones included) and returns how many it revoked.</summary>
    Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Deletes every token revoked or expired before <paramref name="cutoffUtc"/> and returns how many it deleted.</summary>
    Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
