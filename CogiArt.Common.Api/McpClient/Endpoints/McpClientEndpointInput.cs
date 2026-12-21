// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// A connection's new address; a new token is required with it.
/// </summary>
public sealed record McpClientEndpointInput(string? BaseUrl, string? Token)
{
    public override string ToString() => nameof(McpClientEndpointInput);
}
