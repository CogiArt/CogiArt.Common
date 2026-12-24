// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The connected apps in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AppLinkClientRepository<TContext>(TContext context) : IAppLinkClientRepository
    where TContext : DbContext
{
    public async Task ReplaceWaitingAsync(AppLinkClient client, CancellationToken cancellationToken)
    {
        await context.Set<AppLinkClient>()
            .Where(stored => stored.State == AppLinkClientState.Waiting)
            .ExecuteDeleteAsync(cancellationToken);
        context.Set<AppLinkClient>().Add(client);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(client).State = EntityState.Detached;
    }

    public Task<AppLinkClient?> FindWaitingAsync(string codeHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Clients().FirstOrDefaultAsync(
            client => client.CodeHash == codeHash && client.State == AppLinkClientState.Waiting && client.CodeExpiresUtc > nowUtc,
            cancellationToken);

    public async Task<bool> ActivateAsync(
        Guid id, string label, string tokenHash, string protectedLinkKey, DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.Set<AppLinkClient>()
            .Where(client => client.Id == id && client.State == AppLinkClientState.Waiting && client.CodeExpiresUtc > nowUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(client => client.State, AppLinkClientState.Active)
                    .SetProperty(client => client.Label, label)
                    .SetProperty(client => client.TokenHash, tokenHash)
                    .SetProperty(client => client.ProtectedLinkKey, protectedLinkKey)
                    .SetProperty(client => client.CodeHash, (string?)null)
                    .SetProperty(client => client.ProtectedCodeSecret, (string?)null)
                    .SetProperty(client => client.CodeExpiresUtc, (DateTime?)null),
                cancellationToken) == 1;

    public Task<AppLinkClient?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Clients().FirstOrDefaultAsync(
            client => client.TokenHash == tokenHash && client.State != AppLinkClientState.Waiting, cancellationToken);

    public Task<AppLinkClient?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Clients().FirstOrDefaultAsync(client => client.Id == id, cancellationToken);

    public Task<List<AppLinkClient>> ListAsync(CancellationToken cancellationToken) =>
        Clients().OrderByDescending(client => client.CreatedUtc).ThenBy(client => client.Id).ToListAsync(cancellationToken);

    public Task TouchAsync(Guid id, DateTime usedUtc, CancellationToken cancellationToken) =>
        context.Set<AppLinkClient>().Where(client => client.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.LastUsedUtc, usedUtc), cancellationToken);

    public async Task<bool> ReplaceSectionsAsync(Guid id, string expected, string next, CancellationToken cancellationToken) =>
        await context.Set<AppLinkClient>()
            .Where(client => client.Id == id && client.State != AppLinkClientState.Revoked && client.AllowedSections == expected)
            .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.AllowedSections, next), cancellationToken) == 1;

    public async Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken)
    {
        // A restore asks before the start: a database from before the links has none to end.
        if (!await AppConnectionSchema.HasAsync(context.Set<AppLinkClient>().Select(client => client.State), cancellationToken))
        {
            return 0;
        }

        var deleted = await context.Set<AppLinkClient>()
            .Where(client => client.State == AppLinkClientState.Waiting)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted + await context.Set<AppLinkClient>()
            .Where(client => client.State == AppLinkClientState.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(client => client.State, AppLinkClientState.Revoked)
                    .SetProperty(client => client.RevokedUtc, revokedUtc),
                cancellationToken);
    }

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        if (await context.Set<AppLinkClient>()
                .Where(client => client.Id == id && client.State == AppLinkClientState.Waiting)
                .ExecuteDeleteAsync(cancellationToken) == 1)
        {
            return true;
        }

        await context.Set<AppLinkClient>()
            .Where(client => client.Id == id && client.State == AppLinkClientState.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(client => client.State, AppLinkClientState.Revoked)
                    .SetProperty(client => client.RevokedUtc, revokedUtc),
                cancellationToken);
        return await Clients().AnyAsync(client => client.Id == id, cancellationToken);
    }

    public Task PurgeAsync(DateTime nowUtc, DateTime revokedBeforeUtc, CancellationToken cancellationToken) =>
        context.Set<AppLinkClient>()
            .Where(client =>
                (client.State == AppLinkClientState.Waiting && client.CodeExpiresUtc <= nowUtc)
                || (client.State == AppLinkClientState.Revoked && client.RevokedUtc < revokedBeforeUtc))
            .ExecuteDeleteAsync(cancellationToken);

    private IQueryable<AppLinkClient> Clients() => context.Set<AppLinkClient>().AsNoTracking();
}
