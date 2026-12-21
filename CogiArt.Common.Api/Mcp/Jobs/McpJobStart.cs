// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// The answer to a job start and, when started, the job's id.
/// </summary>
/// <param name="Outcome">What became of the start</param>
/// <param name="JobId">The new job's id when started; with <see cref="McpJobStartOutcome.TokenBusy"/> the id of the token's running job
/// (the one started last when the token may run several), so the tool can hand it to the caller to wait for; null otherwise (never the
/// id of another token's job)</param>
public sealed record McpJobStart(McpJobStartOutcome Outcome, Guid? JobId);
