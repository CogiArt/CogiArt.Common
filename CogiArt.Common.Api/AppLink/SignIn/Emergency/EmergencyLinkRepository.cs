// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The emergency links of an app with the library's sessions.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class EmergencyLinkRepository<TContext>(TContext context) : EmergencyLinkRows<TContext>(context), IEmergencyLinkAccountRepository
    where TContext : DbContext
{
    public async Task AddAsync(EmergencyLink link)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(Context);
        await EmergencyLinkLifecycle.InvalidateOpenAsync(Context, link.CreatedUtc);
        await SaveAsync(link, Entry(SignInEventKind.EmergencyLinkCreated, link.CreatedUtc));
        await OwnerNoticeWriter.WriteAsync(Context, OwnerSecurityNoticeKind.EmergencyLinkCreated, link.CreatedUtc);
        await transaction.CommitAsync(CancellationToken.None);
    }

    public async Task<bool> UseAsync(string valueHash, OwnerSession session, bool atHouseBySetting)
    {
        var now = session.CreatedUtc;
        await using var transaction = await Context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(Context);
        if (!await Context.Set<OwnerAccount>()
                .AnyAsync(owner => owner.Id == session.OwnerId && (atHouseBySetting || owner.SignInAtHouse), CancellationToken.None))
        {
            return false;
        }

        var used = await OpenLinks(valueHash, now)
            .ExecuteUpdateAsync(
                set => set.SetProperty(link => link.UsedUtc, now).SetProperty(link => link.SessionId, session.Id), CancellationToken.None);
        if (used != 1)
        {
            return false;
        }

        await EmergencyLinkLifecycle.EndSessionsAsync(Context, now);
        var entry = Entry(SignInEventKind.EmergencyLinkUsed, now);
        (entry.Ip, entry.DevicePlatform, entry.DeviceBrowser, entry.SessionId) =
            (session.CreatedIp, session.DevicePlatform, session.DeviceBrowser, session.Id);
        await SaveAsync(session, entry);
        await OwnerNoticeWriter.WriteAsync(Context, OwnerSecurityNoticeKind.EmergencyLinkUsed, now);
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    public async Task<int> RevokeAllAsync(DateTime nowUtc)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(Context);
        var ended = await EmergencyLinkLifecycle.EndAllAsync(Context, nowUtc);
        await transaction.CommitAsync(CancellationToken.None);
        return ended;
    }

    private static SignInEvent Entry(SignInEventKind kind, DateTime occurredUtc) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = occurredUtc, Kind = kind, Outcome = SignInEventOutcome.Succeeded,
        Method = OwnerAuthMethod.EmergencyLink, DevicePlatform = DevicePlatform.Unknown, DeviceBrowser = DeviceBrowser.Other,
    };
}
