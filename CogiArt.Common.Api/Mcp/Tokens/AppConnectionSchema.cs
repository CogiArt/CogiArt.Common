// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Tells whether a database is older than the connections between apps: a restored backup from before their migration has none to end, but
/// no place for the owner's no either until the app has started once. Only the one column that came with them is asked for, by itself and
/// before anything else, so a database that has connections and lacks something newer never counts as older.
/// </summary>
internal static class AppConnectionSchema
{
    private const string UndefinedTable = "42P01";
    private const string UndefinedColumn = "42703";

    /// <param name="column">The column alone, as a query</param>
    /// <param name="cancellationToken">Ends the read early</param>
    internal static async Task<bool> HasAsync<T>(IQueryable<T> column, CancellationToken cancellationToken)
    {
        try
        {
            await column.Take(1).ToListAsync(cancellationToken);
            return true;
        }
        catch (DbException exception) when (exception.SqlState is UndefinedTable or UndefinedColumn)
        {
            return false;
        }
    }
}
