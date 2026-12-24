// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// The check of <see cref="OwnerCredentials"/> around a write: a change of the sign-in or a sign-out, of this session or everywhere,
/// either commits first, and nothing is stored, or its cleaning up waits for the write and finds it. A sign-in that replaces or pushes
/// out the session that asks also stops a later write, but leaves what is already stored.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">The clock</param>
internal sealed class OwnerSessionWrite<TContext>(TContext context, TimeProvider time) : IOwnerSessionWrite
    where TContext : DbContext
{
    public async Task<bool> StoreAsync(Guid sessionId, long verifiedCredentialVersion, Func<Task> store)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, sessionId, time.GetUtcNow().UtcDateTime))
        {
            return false;
        }

        await store();
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }
}
