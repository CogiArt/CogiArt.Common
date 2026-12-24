// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
        await context.Set<SignInOwnSignOutState>().Where(row => row.LinkId != linkId).ExecuteDeleteAsync(CancellationToken.None);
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

    public async Task<bool> TryMoveAsync(Guid linkId, DateTime expectedAppliedUtc, DateTime appliedUtc, DateTime? ownEndedUtc) =>
        await context.Set<SignInOwnSignOutState>()
            .Where(row => row.LinkId == linkId && row.AppliedUtc == expectedAppliedUtc)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.AppliedUtc, appliedUtc).SetProperty(row => row.OwnEndedUtc, ownEndedUtc),
                CancellationToken.None) == 1;
}
