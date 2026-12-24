// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Runs something once, right before or after a save of the link row: the other process that writes in between.</summary>
internal sealed class SourceSaveInterceptor : SaveChangesInterceptor
{
    private Func<Task>? _before;
    private Func<Task>? _after;

    internal void Before(Func<Task> action) => _before = action;

    internal void After(Func<Task> action) => _after = action;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_before is { } action && SavesTheLink(eventData.Context!))
        {
            _before = null;
            await action();
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_after is { } action && SavesTheLink(eventData.Context!))
        {
            _after = null;
            await action();
        }

        return result;
    }

    private static bool SavesTheLink(DbContext context) => context.ChangeTracker.Entries<AppLinkSource>().Any();
}
