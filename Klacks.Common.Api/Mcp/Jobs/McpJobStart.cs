// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Jobs;

/// <summary>
/// The answer to a job start and, when started, the job's id.
/// </summary>
/// <param name="Outcome">What became of the start</param>
/// <param name="JobId">The new job's id; null unless started</param>
public sealed record McpJobStart(McpJobStartOutcome Outcome, Guid? JobId);
