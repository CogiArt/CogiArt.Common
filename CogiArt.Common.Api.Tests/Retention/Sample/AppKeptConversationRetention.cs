// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Retention;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Retention.Sample;

public sealed class AppKeptConversationRetention(AppDbContext context) : IKeptConversationRetention
{
    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => context.Set<KeptRetention>().AsNoTracking()
        .Where(row => row.Id == 1).Select(row => row.Content).FirstOrDefaultAsync(cancellationToken);

    public async Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('kept_conversation_retention', 0))", cancellationToken);
        if (change(await ReadAsync(cancellationToken)) is { } content)
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO kept_conversation_retention (id, content) VALUES (1, {content}) ON CONFLICT (id) DO UPDATE SET content = EXCLUDED.content",
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
