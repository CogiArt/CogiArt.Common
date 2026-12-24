// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The emergency links in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class EmergencyLinkRepository<TContext>(TContext context) : IEmergencyLinkRepository
    where TContext : DbContext
{
    private DbSet<EmergencyLink> Links => context.Set<EmergencyLink>();

    public Task<bool> IsReadyAsync(CancellationToken cancellationToken) =>
        AppConnectionSchema.HasAsync(Links.Select(link => link.Id), cancellationToken);

    public async Task AddAsync(EmergencyLink link)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(context);
        await EmergencyLinkLifecycle.InvalidateOpenAsync(context, link.CreatedUtc);
        await SaveAsync(link, Entry(SignInEventKind.EmergencyLinkCreated, link.CreatedUtc));
        await transaction.CommitAsync(CancellationToken.None);
    }

    public async Task<bool> UseAsync(string valueHash, OwnerSession session, bool atHouseBySetting)
    {
        var now = session.CreatedUtc;
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(context);
        if (!await context.Set<OwnerAccount>()
                .AnyAsync(owner => owner.Id == session.OwnerId && (atHouseBySetting || owner.SignInAtHouse), CancellationToken.None))
        {
            return false;
        }

        var used = await Links
            .Where(link => link.ValueHash == valueHash && link.UsedUtc == null && link.InvalidatedUtc == null
                && link.CreatedUtc <= now && link.ExpiresUtc > now)
            .ExecuteUpdateAsync(
                set => set.SetProperty(link => link.UsedUtc, now).SetProperty(link => link.SessionId, session.Id), CancellationToken.None);
        if (used != 1)
        {
            return false;
        }

        await EmergencyLinkLifecycle.EndSessionsAsync(context, now);
        var entry = Entry(SignInEventKind.EmergencyLinkUsed, now);
        (entry.Ip, entry.DevicePlatform, entry.DeviceBrowser, entry.SessionId) =
            (session.CreatedIp, session.DevicePlatform, session.DeviceBrowser, session.Id);
        await SaveAsync(session, entry);
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    public async Task<int> RevokeAllAsync(DateTime nowUtc)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(context);
        var ended = await EmergencyLinkLifecycle.EndAllAsync(context, nowUtc);
        await transaction.CommitAsync(CancellationToken.None);
        return ended;
    }

    public Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken) =>
        Links.AsNoTracking().Where(link => link.UsedUtc != null && link.SeenUtc == null).OrderBy(link => link.UsedUtc)
            .ToListAsync(cancellationToken);

    public async Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc) =>
        await Links.Where(link => link.Id == id && link.UsedUtc != null && link.SeenUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(link => link.SeenUtc, seenUtc), CancellationToken.None) == 1;

    public Task TidyAsync(DateTime nowUtc)
    {
        var old = nowUtc - EmergencyLinkRules.Retention;
        var veryOld = nowUtc - EmergencyLinkRules.UnreportedRetention;
        return Links
            .Where(link => link.UsedUtc == null
                ? link.ExpiresUtc < old
                : link.SeenUtc < veryOld || (link.SeenUtc < old && link.ReportedUtc < old))
            .ExecuteDeleteAsync(CancellationToken.None);
    }

    private static SignInEvent Entry(SignInEventKind kind, DateTime occurredUtc) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = occurredUtc, Kind = kind, Outcome = SignInEventOutcome.Succeeded,
        Method = OwnerAuthMethod.EmergencyLink, DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
    };

    private async Task SaveAsync(params object[] rows)
    {
        context.AddRange(rows);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            foreach (var row in rows)
            {
                context.Entry(row).State = EntityState.Detached;
            }
        }
    }
}
