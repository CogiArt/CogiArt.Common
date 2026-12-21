// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// A job as its token sees it.
/// </summary>
/// <param name="JobId">The job's id</param>
/// <param name="State">Where it stands</param>
/// <param name="Result">The result of a finished job; null otherwise</param>
/// <param name="StartedUtc">When it started</param>
/// <param name="FinishedUtc">When it ended; null while running</param>
public sealed record McpJobStatus(Guid JobId, McpJobState State, JsonNode? Result, DateTime StartedUtc, DateTime? FinishedUtc);
