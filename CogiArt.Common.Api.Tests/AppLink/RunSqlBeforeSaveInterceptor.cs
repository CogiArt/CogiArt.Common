// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Runs the given SQL on another connection just before the next save, as the owner's own input would.</summary>
internal sealed class RunSqlBeforeSaveInterceptor : SaveChangesInterceptor
{
    internal string? Sql { get; set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Sql is { } sql)
        {
            Sql = null;
            await using var other = TestDatabase.CreateAppLinkSourceContext();
            await other.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        }

        return result;
    }
}
