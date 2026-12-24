// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// A new connection: its key (the tool prefix), its label, the other app's MCP address and the access token from the other app.
/// </summary>
public sealed record McpClientConnectionInput(string? Key, string? Name, string? BaseUrl, string? Token, bool? ReachesOutside = null)
{
    public override string ToString() => nameof(McpClientConnectionInput);
}
