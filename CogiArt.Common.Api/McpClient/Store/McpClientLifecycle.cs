// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The owner reset of the McpClient area: every connection goes (with it every stored token and, by cascade, every tool); the audit
/// stays. For a connection a setup made the owner's no stays too, so no setup connects again without a new yes. Does nothing when the app's model has no McpClient tables.
/// </summary>
public static class McpClientLifecycle
{
    /// <param name="context">The app's database context, inside the reset's transaction</param>
    /// <param name="occurredUtc">The moment of the reset</param>
    public static async Task DeleteAllAsync(DbContext context, DateTime occurredUtc)
    {
        if (context.Model.FindEntityType(typeof(McpClientConnection)) is not null)
        {
            var refused = await context.Set<McpClientConnection>().AsNoTracking()
                .Where(row => row.RemoteTokenId != null)
                .Where(row => !context.Set<McpClientAppRefusal>().Any(known => known.OwnerId == row.OwnerId && known.App == row.Key))
                .Select(row => new McpClientAppRefusal { OwnerId = row.OwnerId, App = row.Key, OccurredUtc = occurredUtc })
                .ToListAsync(CancellationToken.None);
            context.Set<McpClientAppRefusal>().AddRange(refused);
            await context.SaveChangesAsync(CancellationToken.None);
            await context.Set<McpClientConnection>().ExecuteDeleteAsync(CancellationToken.None);
        }
    }
}
