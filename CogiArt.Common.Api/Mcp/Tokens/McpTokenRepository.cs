// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The MCP tokens in the app's database context. Adding counts the owner's active tokens and inserts under a table lock in one
/// transaction (the caller's when one is open), so parallel creations never pass the limit. The lookup
/// reads by the unique hash index, active tokens only.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class McpTokenRepository<TContext>(TContext context) : IMcpTokenRepository
    where TContext : DbContext
{
    public async Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var ownerId = token.OwnerId;
        var active = await Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).CountAsync(stored => stored.OwnerId == ownerId, cancellationToken);
        if (active >= maxActive)
        {
            return false;
        }

        await AddAsync(token, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return true;
    }

    public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        FindActiveAsync(tokenHash, nowUtc, nowUtc - McpAccessToken.RenewalWindow, cancellationToken);

    public Task<McpAccessToken?> FindIssuedForAsync(string issuedFor, CancellationToken cancellationToken) =>
        Tokens().FirstOrDefaultAsync(token => token.IssuedFor == issuedFor, cancellationToken);

    public async Task<McpAppTokenIssue> IssueForAppAsync(
        McpAccessToken token, bool again, int maxActive, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var stored = await FindIssuedForAsync(token.IssuedFor!, cancellationToken);
        var state = stored?.StateAt(nowUtc);
        if (state == McpTokenState.Active && stored!.LastUsedUtc is not null)
        {
            return new McpAppTokenIssue(McpAppTokenOutcome.AlreadyActive);
        }

        var refill = state is McpTokenState.Expired or McpTokenState.Active && stored!.OwnerId == token.OwnerId && stored.Scope == token.Scope;
        if (stored is not null && !refill && !again)
        {
            return new McpAppTokenIssue(McpAppTokenOutcome.ConsentNeeded);
        }

        var ownerId = token.OwnerId;
        if (await Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).CountAsync(
                other => other.OwnerId == ownerId && other.IssuedFor != token.IssuedFor, cancellationToken) >= maxActive)
        {
            return new McpAppTokenIssue(McpAppTokenOutcome.TooManyTokens);
        }

        if (refill)
        {
            await RefillAsync(stored!.Id, token, nowUtc, cancellationToken);
        }
        else
        {
            if (stored is not null)
            {
                var replaced = stored.Id;
                await context.Set<McpAccessToken>().Where(row => row.Id == replaced).ExecuteDeleteAsync(cancellationToken);
            }

            await AddAsync(token, cancellationToken);
        }

        var id = refill ? stored!.Id : token.Id;
        await LogAsync(McpAppTokenEventKind.Issued, token.IssuedFor!, id, nowUtc, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new McpAppTokenIssue(McpAppTokenOutcome.Done, id);
    }

    public async Task DenyAppAsync(McpAccessToken revoked, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var app = revoked.IssuedFor;
        var rows = context.Set<McpAccessToken>().Where(token => token.IssuedFor == app);
        var stored = await rows.Select(token => (Guid?)token.Id).FirstOrDefaultAsync(cancellationToken);
        if (stored is not null)
        {
            await RevokeAsync(rows, revoked.RevokedUtc!.Value, cancellationToken);
        }
        else
        {
            await AddAsync(revoked, cancellationToken);
        }

        await LogAsync(McpAppTokenEventKind.Denied, app!, stored ?? revoked.Id, revoked.RevokedUtc!.Value, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<bool> KnowsAppTokensAsync(CancellationToken cancellationToken) =>
        AppConnectionSchema.HasAsync(context.Set<McpAccessToken>().Select(token => token.IssuedFor), cancellationToken);

    public async Task<int> RevokeAllIssuedAsync(IReadOnlyList<McpAccessToken> revoked, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var issued = await Tokens().Where(token => token.IssuedFor != null).ToListAsync(cancellationToken);
        await RevokeAsync(context.Set<McpAccessToken>().Where(token => token.IssuedFor != null), revokedUtc, cancellationToken);
        foreach (var token in issued.Where(token => token.RevokedUtc is null))
        {
            await LogAsync(McpAppTokenEventKind.RevokedWithAll, token.IssuedFor!, token.Id, revokedUtc, cancellationToken);
        }

        foreach (var token in revoked.Where(token => issued.All(known => known.IssuedFor != token.IssuedFor)))
        {
            await AddAsync(token, cancellationToken);
            await LogAsync(McpAppTokenEventKind.RevokedWithAll, token.IssuedFor!, token.Id, revokedUtc, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return issued.Count(token => token.RevokedUtc is null);
    }

    public async Task<bool> OfferRenewalAsync(
        Guid id, string issuedFor, string? scope, string renewalHash, string renewalSuffix, DateTime renewalExpiresUtc, DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var offered = await context.Set<McpAccessToken>()
            .Where(McpAccessToken.ActiveAt(nowUtc))
            .Where(token => token.Id == id && token.IssuedFor == issuedFor && token.Scope == scope)
            .Where(_ => !context.Set<McpAccessToken>().Any(other => other.TokenHash == renewalHash))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.RenewalHash, renewalHash)
                    .SetProperty(token => token.RenewalSuffix, renewalSuffix)
                    .SetProperty(token => token.RenewalExpiresUtc, renewalExpiresUtc)
                    .SetProperty(token => token.RenewalSetUtc, nowUtc),
                cancellationToken) == 1;
        if (offered)
        {
            await LogAsync(McpAppTokenEventKind.RenewalOffered, issuedFor, id, nowUtc, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return offered;
    }

    public async Task<bool> TakeOverRenewalAsync(Guid id, string renewalHash, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var lapsedUtc = nowUtc - McpAccessToken.RenewalWindow;
        return await context.Set<McpAccessToken>()
            .Where(McpAccessToken.ActiveAt(nowUtc))
            .Where(token => token.Id == id && token.RenewalHash == renewalHash && token.RenewalSetUtc > lapsedUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.TokenHash, token => token.RenewalHash!)
                    .SetProperty(token => token.DisplaySuffix, token => token.RenewalSuffix!)
                    .SetProperty(token => token.ExpiresUtc, token => token.RenewalExpiresUtc!.Value)
                    .SetProperty(token => token.RenewedUtc, nowUtc)
                    .SetProperty(token => token.RenewalHash, (string?)null)
                    .SetProperty(token => token.RenewalSuffix, (string?)null)
                    .SetProperty(token => token.RenewalExpiresUtc, (DateTime?)null)
                    .SetProperty(token => token.RenewalSetUtc, (DateTime?)null),
                cancellationToken) == 1;
    }

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).AnyAsync(token => token.Id == id, cancellationToken);

    public Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        context.Set<McpAccessToken>()
            .Where(token => token.Id == id && (token.LastUsedUtc == null || token.LastUsedUtc < touchedBeforeUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.LastUsedUtc, usedUtc), cancellationToken);

    public async Task<IReadOnlyList<McpAccessToken>> ListAsync(
        Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken) =>
        await Tokens().Where(visible).OrderByDescending(token => token.CreatedUtc).ThenBy(token => token.Id).Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(
        Guid id, Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var changed = await RevokeAsync(
            context.Set<McpAccessToken>().Where(visible).Where(token => token.Id == id), revokedUtc, cancellationToken);
        return changed == 1 || await Tokens().Where(visible).AnyAsync(token => token.Id == id, cancellationToken);
    }

    public Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken) =>
        RevokeAsync(context.Set<McpAccessToken>().Where(token => token.OwnerId == ownerId), revokedUtc, cancellationToken);

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.Set<McpAccessToken>()
            .Where(token => token.IssuedFor == null)
            .Where(token => (token.RevokedUtc != null && token.RevokedUtc < cutoffUtc) || token.ExpiresUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    private async Task LogAsync(McpAppTokenEventKind kind, string app, Guid tokenId, DateTime occurredUtc, CancellationToken cancellationToken)
    {
        var entry = new McpAppTokenEvent { OccurredUtc = occurredUtc, App = app, TokenId = tokenId, Kind = kind };
        context.Set<McpAppTokenEvent>().Add(entry);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(entry).State = EntityState.Detached;
    }

    private async Task AddAsync(McpAccessToken token, CancellationToken cancellationToken)
    {
        context.Set<McpAccessToken>().Add(token);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(token).State = EntityState.Detached;
    }

    private Task<int> RefillAsync(Guid id, McpAccessToken token, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var (hash, suffix, expiresUtc, label) = (token.TokenHash, token.DisplaySuffix, token.ExpiresUtc, token.Label);
        return context.Set<McpAccessToken>().Where(stored => stored.Id == id).ExecuteUpdateAsync(
            setters => setters
                .SetProperty(stored => stored.TokenHash, hash)
                .SetProperty(stored => stored.DisplaySuffix, suffix)
                .SetProperty(stored => stored.ExpiresUtc, expiresUtc)
                .SetProperty(stored => stored.Label, label)
                .SetProperty(stored => stored.RenewedUtc, nowUtc)
                .SetProperty(stored => stored.LastUsedUtc, (DateTime?)null)
                .SetProperty(stored => stored.RenewalHash, (string?)null)
                .SetProperty(stored => stored.RenewalSuffix, (string?)null)
                .SetProperty(stored => stored.RenewalExpiresUtc, (DateTime?)null)
                .SetProperty(stored => stored.RenewalSetUtc, (DateTime?)null),
            cancellationToken);
    }

    private Task<McpAccessToken?> FindActiveAsync(string hash, DateTime nowUtc, DateTime lapsedUtc, CancellationToken cancellationToken) =>
        Tokens().Where(McpAccessToken.ActiveAt(nowUtc))
            .FirstOrDefaultAsync(token => token.TokenHash == hash || (token.RenewalHash == hash && token.RenewalSetUtc > lapsedUtc), cancellationToken);

    internal static Task<int> RevokeAsync(IQueryable<McpAccessToken> chosen, DateTime revokedUtc, CancellationToken cancellationToken) =>
        chosen.Where(token => token.RevokedUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.RevokedUtc, revokedUtc)
                    .SetProperty(token => token.RenewalHash, (string?)null)
                    .SetProperty(token => token.RenewalSuffix, (string?)null)
                    .SetProperty(token => token.RenewalExpiresUtc, (DateTime?)null)
                    .SetProperty(token => token.RenewalSetUtc, (DateTime?)null),
                cancellationToken);

    private IQueryable<McpAccessToken> Tokens() => context.Set<McpAccessToken>().AsNoTracking();
}
