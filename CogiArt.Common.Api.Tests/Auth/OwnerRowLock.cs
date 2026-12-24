// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>Holds the owner row against a request under way, so a test decides what changes before the request may store.</summary>
internal static class OwnerRowLock
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    /// <summary>Sends the request while another transaction holds the owner row, which then makes its change and commits.</summary>
    internal static async Task<HttpResponseMessage> SendWhileHeldAsync(Func<Task<HttpResponseMessage>> send, Func<AuthTestDbContext, Task> change)
    {
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, 1).ToListAsync();
        var sending = send();
        await WaitForWaiterAsync(sending);
        await change(context);
        await transaction.CommitAsync();
        return await sending;
    }

    /// <summary>Returns when something waits for a lock, or when <paramref name="running"/> ended without waiting.</summary>
    internal static async Task WaitForWaiterAsync(Task running)
    {
        await using var context = TestDatabase.CreateAuthContext();
        var watch = Stopwatch.StartNew();
        while (!running.IsCompleted
               && await context.Database.SqlQueryRaw<int>(
                       "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync() == 0)
        {
            watch.Elapsed.ShouldBeLessThan(WaitLimit, "Nothing waits for the owner row.");
            await Task.Delay(20);
        }
    }
}
