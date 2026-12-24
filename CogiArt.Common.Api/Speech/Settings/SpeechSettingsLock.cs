// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>Holds the changes apart with a lock of the database that ends with the transaction the change is stored in.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SpeechSettingsLock<TContext>(TContext context) : ISpeechSettingsLock
    where TContext : DbContext
{
    // An advisory lock and not a row lock, because the first change finds no row to lock.
    private const string LockSql = "SELECT pg_advisory_xact_lock(hashtextextended('speech_settings', 0))";

    public async Task<T> RunAsync<T>(Func<Task<T>> change, CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await context.Database.ExecuteSqlRawAsync(LockSql, cancellationToken);
        var result = await change();
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }
}
