// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// Thrown by the connect step when a host resolves to an address outside the area's rule (DNS rebinding, a hosts file entry, a name
/// that points elsewhere). It names no address. It is no <see cref="IOException"/>, so nothing retries it as a network error.
/// </summary>
public sealed class McpClientAddressRefusedException() : Exception(RefusedMessage)
{
    public const string RefusedMessage = "The address of the MCP server is outside the allowed range; no connection was opened.";
}
