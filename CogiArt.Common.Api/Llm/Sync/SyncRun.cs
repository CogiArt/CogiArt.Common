// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// State of one model update that spans the providers.
/// </summary>
/// <param name="takenModelIds">Every stored model id, and the ids this update stored</param>
internal sealed class SyncRun(HashSet<string> takenModelIds)
{
    internal HashSet<string> TakenModelIds { get; } = takenModelIds;

    internal bool BudgetUsedUp { get; set; }
}
