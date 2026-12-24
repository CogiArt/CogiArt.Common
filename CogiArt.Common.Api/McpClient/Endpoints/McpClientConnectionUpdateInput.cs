// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// A connection's label and whether it is switched on.
/// </summary>
public sealed record McpClientConnectionUpdateInput(string? Name, bool Enabled, bool? ReachesOutside = null);
