// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Runs something once, right after a save of the link row: the other process that writes in between.</summary>
internal sealed class AfterSourceSaveInterceptor : SaveChangesInterceptor
{
    private Func<Task>? _next;

    internal void Once(Func<Task> action) => _next = action;

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_next is { } action && eventData.Context!.ChangeTracker.Entries<AppLinkSource>().Any())
        {
            _next = null;
            await action();
        }

        return result;
    }
}
