// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The tools of the owner's connections that may run now, and the state of every connection.
/// </summary>
public sealed record McpClientCatalog(IReadOnlyList<McpClientToolDescriptor> Tools, IReadOnlyList<McpClientConnectionState> Connections);
