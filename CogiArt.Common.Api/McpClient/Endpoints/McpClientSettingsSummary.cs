// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// The area's settings the owner's page shows. Plain http is allowed to this computer only and not at all in server mode.
/// </summary>
public sealed record McpClientSettingsSummary(
    IReadOnlyList<string> AllowedHttpsHosts, int CallDeadlineSeconds, int MaxResponseBytes, int MaxToolCallsPerRun, int MaxConcurrentCalls,
    int MaxConnections, bool PlainHttpAllowed);
