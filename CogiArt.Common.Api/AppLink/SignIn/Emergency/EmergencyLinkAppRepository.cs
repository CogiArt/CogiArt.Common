// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Core.Notices;
using System.Linq.Expressions;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The emergency links in the database context of an app with sessions of its own. A use and an end are one statement on the same row, so
/// either the use comes first and is ended, or it finds its link ended.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="app">The app's sessions</param>
public sealed class EmergencyLinkAppRepository<TContext>(TContext context, ISignInAppSessions app)
    : EmergencyLinkRows<TContext>(context), IEmergencyLinkAppRepository
    where TContext : DbContext
{
    // Two links created at the same moment: the later one has to see the earlier one to end it.
    private const string LockSql = $"LOCK TABLE {SignInTables.EmergencyLink} IN SHARE ROW EXCLUSIVE MODE";

    public async Task AddAsync(EmergencyLink link)
    {
        await using (var transaction = await Context.Database.BeginTransactionAsync(CancellationToken.None))
        {
            await Context.Database.ExecuteSqlRawAsync(LockSql, CancellationToken.None);
            await EmergencyLinkLifecycle.InvalidateOpenAsync(Context, link.CreatedUtc);
            await SaveAsync(link);
            await OwnerNoticeWriter.WriteAsync(Context, OwnerSecurityNoticeKind.EmergencyLinkCreated, link.CreatedUtc);
            await transaction.CommitAsync(CancellationToken.None);
        }

        await app.EmergencyLinkCreatedAsync(link.CreatedUtc);
    }

    // Told with the claim: should the app then give no session, the owner hears of a use that opened nothing, never of one too few.
    public async Task<bool> ClaimAsync(string valueHash, Guid sessionId, DateTime nowUtc)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(CancellationToken.None);
        var claimed = await OpenLinks(valueHash, nowUtc).ExecuteUpdateAsync(
            set => set.SetProperty(link => link.UsedUtc, nowUtc).SetProperty(link => link.SessionId, sessionId), CancellationToken.None) == 1;
        if (claimed)
        {
            await OwnerNoticeWriter.WriteAsync(Context, OwnerSecurityNoticeKind.EmergencyLinkUsed, nowUtc);
            await transaction.CommitAsync(CancellationToken.None);
        }

        return claimed;
    }

    // Creating a link locks the table, so this either sees the newer link or is seen by it.
    public Task ReleaseAsync(Guid sessionId, DateTime nowUtc) =>
        Links.Where(link => link.SessionId == sessionId && link.InvalidatedUtc == null).ExecuteUpdateAsync(
            set => set.SetProperty(link => link.UsedUtc, (DateTime?)null).SetProperty(link => link.SessionId, (Guid?)null)
                .SetProperty(
                    link => link.InvalidatedUtc,
                    link => Links.Any(other => other.Id != link.Id && other.CreatedUtc >= link.CreatedUtc) ? nowUtc : (DateTime?)null),
            CancellationToken.None);

    public Task<bool?> HoldsAsync(Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var openedAfter = nowUtc - EmergencyLinkRules.SessionLifetime;
        return Links.Where(link => link.SessionId == sessionId)
            .Select(link => (bool?)(link.InvalidatedUtc == null && link.UsedUtc <= nowUtc && link.UsedUtc > openedAfter))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task EndOthersAsync(Guid sessionId, DateTime nowUtc) =>
        EndAsync(link => link.SessionId != null && link.SessionId != sessionId, nowUtc);

    public Task EndSessionAsync(Guid sessionId, DateTime nowUtc) => EndAsync(link => link.SessionId == sessionId, nowUtc);

    public Task EndCreatedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc) =>
        EndAsync(link => link.CreatedUtc <= createdUntilUtc, nowUtc);

    public async Task<int> RevokeAllAsync(DateTime nowUtc)
    {
        var ended = await InvalidateAsync(_ => true, nowUtc);
        // Every session the rows name, also of rows ended before: a run that stopped between the two steps left those sessions alive.
        await RevokeSessionsAsync(Links);
        return ended;
    }

    private async Task<int> EndAsync(Expression<Func<EmergencyLink, bool>> which, DateTime nowUtc)
    {
        var ended = await InvalidateAsync(which, nowUtc);
        if (ended > 0)
        {
            await RevokeSessionsAsync(Links.Where(link => link.InvalidatedUtc == nowUtc).Where(which));
        }

        return ended;
    }

    private Task<int> InvalidateAsync(Expression<Func<EmergencyLink, bool>> which, DateTime nowUtc) =>
        Links.Where(link => link.InvalidatedUtc == null).Where(which)
            .ExecuteUpdateAsync(set => set.SetProperty(link => link.InvalidatedUtc, nowUtc), CancellationToken.None);

    private async Task RevokeSessionsAsync(IQueryable<EmergencyLink> links)
    {
        var sessions = await links.Where(link => link.SessionId != null).Select(link => link.SessionId!.Value)
            .ToListAsync(CancellationToken.None);
        foreach (var session in sessions)
        {
            await app.RevokeEmergencyAsync(session);
        }
    }
}
