// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Entity Framework storage of <see cref="SignInOwnSignOutState"/>.</summary>
/// <param name="context">The app's database context</param>
public sealed class SignInOwnSignOutRepository<TContext>(TContext context) : ISignInOwnSignOutRepository
    where TContext : DbContext
{
    public Task<SignInOwnSignOutState?> ReadAsync() =>
        context.Set<SignInOwnSignOutState>().AsNoTracking().FirstOrDefaultAsync(CancellationToken.None);

    public async Task StartAsync(Guid linkId, DateTime appliedUtc)
    {
        var replaced = await context.Set<SignInOwnSignOutState>().Where(row => row.LinkId != linkId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.LinkId, linkId).SetProperty(row => row.AppliedUtc, appliedUtc)
                    .SetProperty(row => row.OwnEndedUtc, (DateTime?)null).SetProperty(row => row.KeptUtc, (DateTime?)null)
                    .SetProperty(row => row.CredentialVersion, (long?)null).SetProperty(row => row.ChangeTriedUtc, (DateTime?)null)
                    .SetProperty(row => row.SilentUtc, (DateTime?)null).SetProperty(row => row.SilentKind, (OwnerSecurityNoticeKind?)null)
                    .SetProperty(row => row.SilentHouseName, (string?)null)
                    .SetProperty(row => row.SilentNoticeId, (Guid?)null).SetProperty(row => row.BackNoticeId, (Guid?)null),
                CancellationToken.None);
        if (replaced > 0)
        {
            return;
        }

        var state = new SignInOwnSignOutState { Id = SignInOwnSignOutState.SingleId, LinkId = linkId, AppliedUtc = appliedUtc };
        context.Set<SignInOwnSignOutState>().Add(state);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (DbUpdateException)
        {
            // Another request stored the first state of this link.
        }
        finally
        {
            context.Entry(state).State = EntityState.Detached;
        }
    }

    public async Task<bool> TryMoveAsync(DateTime expectedAppliedUtc, SignInOwnSignOutState next) =>
        await context.Set<SignInOwnSignOutState>()
            .Where(row => row.LinkId == next.LinkId && row.AppliedUtc == expectedAppliedUtc)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.AppliedUtc, next.AppliedUtc).SetProperty(row => row.OwnEndedUtc, next.OwnEndedUtc)
                    .SetProperty(row => row.KeptUtc, next.KeptUtc),
                CancellationToken.None) == 1;

    public async Task<bool> TryFollowCredentialsAsync(Guid linkId, long? expected, long version, SignInHouseNotice? notice)
    {
        var row = context.Set<SignInOwnSignOutState>().Where(state => state.LinkId == linkId && state.CredentialVersion == expected);
        return notice is null
            ? await row.ExecuteUpdateAsync(set => set.SetProperty(state => state.CredentialVersion, version), CancellationToken.None) == 1
            : await row.ExecuteUpdateAsync(
                set => set.SetProperty(state => state.CredentialVersion, version)
                    .SetProperty(state => state.ChangeHouseName, notice.HouseName)
                    .SetProperty(state => state.ChangeNoticeId, notice.NoticeId)
                    .SetProperty(state => state.ChangeNoticeUtc, notice.OccurredUtc),
                CancellationToken.None) == 1;
    }

    public Task MarkSilentAsync(Guid linkId, string houseName, OwnerSecurityNoticeKind kind, DateTime sinceUtc)
    {
        var replaces = kind == OwnerSecurityNoticeKind.HouseCredentialsNotNamed;
        var silentNoticeId = Guid.NewGuid();
        var backNoticeId = Guid.NewGuid();
        return context.Set<SignInOwnSignOutState>()
            .Where(state => state.LinkId == linkId && (state.SilentUtc == null || (replaces && state.SilentKind != kind)))
            .ExecuteUpdateAsync(
                set => set.SetProperty(state => state.SilentUtc, sinceUtc).SetProperty(state => state.SilentKind, kind)
                    .SetProperty(state => state.SilentHouseName, houseName)
                    .SetProperty(state => state.SilentNoticeId, silentNoticeId).SetProperty(state => state.BackNoticeId, backNoticeId),
                CancellationToken.None);
    }

    public async Task<bool> ChangeTriedAsync(Guid noticeId, DateTime triedUtc) =>
        await context.Set<SignInOwnSignOutState>().Where(state => state.ChangeNoticeId == noticeId)
            .ExecuteUpdateAsync(set => set.SetProperty(state => state.ChangeTriedUtc, triedUtc), CancellationToken.None) == 1;

    public Task EndToldAsync(Guid noticeId) =>
        context.Set<SignInOwnSignOutState>().Where(state => state.EndedNoticeId == noticeId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(state => state.EndedNoticeId, (Guid?)null).SetProperty(state => state.EndedNoticeUtc, (DateTime?)null)
                    .SetProperty(state => state.EndedHouseName, (string?)null),
                CancellationToken.None);

    public Task ChangeToldAsync(Guid noticeId) =>
        context.Set<SignInOwnSignOutState>().Where(state => state.ChangeNoticeId == noticeId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(state => state.ChangeNoticeId, (Guid?)null).SetProperty(state => state.ChangeNoticeUtc, (DateTime?)null)
                    .SetProperty(state => state.ChangeHouseName, (string?)null),
                CancellationToken.None);

    public Task SilenceToldAsync(Guid noticeId) =>
        context.Set<SignInOwnSignOutState>().Where(state => state.SilentNoticeId == noticeId)
            .ExecuteUpdateAsync(set => set.SetProperty(state => state.SilentNoticeId, (Guid?)null), CancellationToken.None);

    public Task BackToldAsync(Guid noticeId) =>
        context.Set<SignInOwnSignOutState>().Where(state => state.BackNoticeId == noticeId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(state => state.SilentUtc, (DateTime?)null).SetProperty(state => state.SilentNoticeId, (Guid?)null)
                    .SetProperty(state => state.BackNoticeId, (Guid?)null).SetProperty(state => state.SilentKind, (OwnerSecurityNoticeKind?)null)
                    .SetProperty(state => state.SilentHouseName, (string?)null),
                CancellationToken.None);
}
