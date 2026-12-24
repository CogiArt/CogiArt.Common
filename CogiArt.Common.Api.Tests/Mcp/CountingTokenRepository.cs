// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Common.Api.Mcp.Tokens;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// Passes every call to the real token store and counts the lookups by hash, so a test can prove that a refused request never reached
/// the database.
/// </summary>
/// <param name="inner">The real store</param>
/// <param name="lookups">The shared lookup counter</param>
internal sealed class CountingTokenRepository(IMcpTokenRepository inner, CountingTokenRepository.Counter lookups) : IMcpTokenRepository
{
    public Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken) =>
        inner.AddWithinLimitAsync(token, maxActive, nowUtc, cancellationToken);

    public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lookups.Increment();
        return inner.FindActiveByHashAsync(tokenHash, nowUtc, cancellationToken);
    }

    public Task<McpAccessToken?> FindIssuedForAsync(string issuedFor, CancellationToken cancellationToken) =>
        inner.FindIssuedForAsync(issuedFor, cancellationToken);

    public Task<McpAppTokenIssue> IssueForAppAsync(
        McpAccessToken token, bool again, int maxActive, DateTime nowUtc, CancellationToken cancellationToken) =>
        inner.IssueForAppAsync(token, again, maxActive, nowUtc, cancellationToken);

    public Task DenyAppAsync(McpAccessToken revoked, CancellationToken cancellationToken) => inner.DenyAppAsync(revoked, cancellationToken);

    public Task<bool> KnowsAppTokensAsync(CancellationToken cancellationToken) => inner.KnowsAppTokensAsync(cancellationToken);

    public Task<int> RevokeAllIssuedAsync(IReadOnlyList<McpAccessToken> revoked, DateTime revokedUtc, CancellationToken cancellationToken) =>
        inner.RevokeAllIssuedAsync(revoked, revokedUtc, cancellationToken);

    public Task<bool> OfferRenewalAsync(
        Guid id, string issuedFor, string? scope, string renewalHash, string renewalSuffix, DateTime renewalExpiresUtc, DateTime nowUtc,
        CancellationToken cancellationToken) =>
        inner.OfferRenewalAsync(id, issuedFor, scope, renewalHash, renewalSuffix, renewalExpiresUtc, nowUtc, cancellationToken);

    public Task<bool> TakeOverRenewalAsync(Guid id, string renewalHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        inner.TakeOverRenewalAsync(id, renewalHash, nowUtc, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        inner.IsActiveAsync(id, nowUtc, cancellationToken);

    public Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        inner.TouchLastUsedAsync(id, usedUtc, touchedBeforeUtc, cancellationToken);

    public Task<IReadOnlyList<McpAccessToken>> ListAsync(Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken) =>
        inner.ListAsync(visible, limit, cancellationToken);

    public Task<bool> RevokeAsync(Guid id, Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken) =>
        inner.RevokeAsync(id, visible, revokedUtc, cancellationToken);

    public Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken) =>
        inner.RevokeAllForOwnerAsync(ownerId, revokedUtc, cancellationToken);

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        inner.DeleteEndedBeforeAsync(cutoffUtc, cancellationToken);

    internal sealed class Counter
    {
        private int _value;

        internal int Value => Volatile.Read(ref _value);

        internal void Increment() => Interlocked.Increment(ref _value);
    }
}
