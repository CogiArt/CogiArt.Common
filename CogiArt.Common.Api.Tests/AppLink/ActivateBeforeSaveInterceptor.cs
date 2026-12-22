// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Once armed, connects the waiting link just before the next save, as a concurrent exchange would.</summary>
internal sealed class ActivateBeforeSaveInterceptor : SaveChangesInterceptor
{
    internal bool Armed { get; set; }

    internal int Activated { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Armed)
        {
            Armed = false;
            await using var other = TestDatabase.CreateAppLinkSourceContext();
            Activated = await other.Database.ExecuteSqlRawAsync(
                "UPDATE app_link_client SET state = 'Active' WHERE state = 'Waiting'", cancellationToken);
        }

        return result;
    }
}
