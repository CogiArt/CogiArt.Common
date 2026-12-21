// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// What a server said about itself when the connection was opened: its name, its version, the protocol version agreed on and the
/// scopes it reported for the token (null: not reported).
/// </summary>
public sealed record McpClientServerInfo(string? Name, string? Version, string? ProtocolVersion, IReadOnlyList<string>? Scopes = null);
