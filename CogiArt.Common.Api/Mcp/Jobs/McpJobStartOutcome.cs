// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// What became of a job start.
/// </summary>
public enum McpJobStartOutcome
{
    Started = 0,
    TokenBusy = 1,
    ProcessBusy = 2,
    StartLimitReached = 3,
    OwnerBusy = 4,
}
