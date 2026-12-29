// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Makes the test database look like an app's database without the tables of one area: every command that names a table with the
/// prefix fails like a missing table would, so a host without that area proves it never touches them.
/// </summary>
/// <param name="tablePrefix">The table prefix of the area, for example <see cref="Llm"/> or <see cref="Speech"/></param>
internal sealed class TableRefusingInterceptor(string tablePrefix) : DbCommandInterceptor
{
    internal const string Llm = "llm_";

    internal const string Speech = "speech_";

    /// <summary>True lets every command through: the tables are there now.</summary>
    internal bool Repaired { get; set; }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
        Refuse(command, result);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Refuse(command, result));

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result) =>
        Refuse(command, result);

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Refuse(command, result));

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result) =>
        Refuse(command, result);

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Refuse(command, result));

    private T Refuse<T>(DbCommand command, T result) =>
        !Repaired && command.CommandText.Contains(tablePrefix, StringComparison.OrdinalIgnoreCase)
            ? throw new InvalidOperationException($"relation {tablePrefix}… does not exist")
            : result;
}
