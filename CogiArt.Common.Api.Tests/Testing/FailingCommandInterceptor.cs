// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>Fails a writing command that contains <see cref="Fragment"/>, as a lost database connection would.</summary>
internal sealed class FailingCommandInterceptor : DbCommandInterceptor
{
    /// <summary>The part of the command text to fail on; null fails nothing.</summary>
    internal string? Fragment { get; set; }

    internal int Failed { get; private set; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Fragment is { } fragment && command.CommandText.Contains(fragment, StringComparison.OrdinalIgnoreCase))
        {
            Failed++;
            throw new InvalidOperationException("The command failed.");
        }

        return ValueTask.FromResult(result);
    }
}
