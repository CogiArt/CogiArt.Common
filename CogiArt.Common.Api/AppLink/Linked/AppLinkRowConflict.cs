// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Another process wrote the one link row first: it was rewritten under a save, or both inserted the first one.
/// </summary>
internal static class AppLinkRowConflict
{
    private const string UniqueViolation = "23505";

    internal static bool Is(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException || exception.InnerException is DbException { SqlState: UniqueViolation };
}
