// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// A connection's new access token for the same address.
/// </summary>
public sealed record McpClientTokenInput(string? Token)
{
    public override string ToString() => nameof(McpClientTokenInput);
}
