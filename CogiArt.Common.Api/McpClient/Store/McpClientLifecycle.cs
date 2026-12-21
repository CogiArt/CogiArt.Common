// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The owner reset of the McpClient area: every connection goes (with it every stored token and, by cascade, every tool); the audit
/// stays. Does nothing when the app's model has no McpClient tables.
/// </summary>
public static class McpClientLifecycle
{
    /// <param name="context">The app's database context, inside the reset's transaction</param>
    public static async Task DeleteAllAsync(DbContext context)
    {
        if (context.Model.FindEntityType(typeof(McpClientConnection)) is not null)
        {
            await context.Set<McpClientConnection>().ExecuteDeleteAsync(CancellationToken.None);
        }
    }
}
