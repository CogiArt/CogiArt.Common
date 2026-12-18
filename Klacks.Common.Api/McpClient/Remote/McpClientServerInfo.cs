// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Remote;

/// <summary>
/// What a server said about itself when the connection was opened: its name, its version and the protocol version agreed on.
/// </summary>
public sealed record McpClientServerInfo(string? Name, string? Version, string? ProtocolVersion);
