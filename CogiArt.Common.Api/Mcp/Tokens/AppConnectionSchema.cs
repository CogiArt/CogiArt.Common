// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Tells whether a database is older than the connections between apps: a restored backup from before their migration has none to end, but
/// no place for the owner's no either until the app has started once.
/// </summary>
internal static class AppConnectionSchema
{
    private const string UndefinedTable = "42P01";
    private const string UndefinedColumn = "42703";

    internal static bool IsMissing(DbException exception) => exception.SqlState is UndefinedTable or UndefinedColumn;
}
