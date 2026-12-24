// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>Does something once, right after a query was sent whose text contains <see cref="Fragment"/>: that query does not see it.</summary>
internal sealed class AfterReadInterceptor : DbCommandInterceptor
{
    private Func<Task>? _then;

    internal string Fragment { get; private set; } = string.Empty;

    internal bool Done => _then is null;

    internal void Once(string fragment, Func<Task> then)
    {
        Fragment = fragment;
        _then = then;
    }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (_then is { } then && command.CommandText.Contains(Fragment, StringComparison.OrdinalIgnoreCase))
        {
            _then = null;
            await then();
        }

        return result;
    }
}
