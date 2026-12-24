// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Service;

/// <param name="Outcome">What the step did</param>
/// <param name="Refusal">Why nothing was stored; only with <see cref="McpClientSetupOutcome.Refused"/></param>
/// <param name="Status">What the other app answered; only with <see cref="McpClientSetupOutcome.NotAnswered"/></param>
/// <param name="OpenTools">The tools of the fixed list that stay off; names from the program, never from the other app</param>
public sealed record McpClientSetupResult(
    McpClientSetupOutcome Outcome, McpClientConnectionOutcome? Refusal = null, McpClientConnectionStatus? Status = null,
    IReadOnlyList<string>? OpenTools = null);
