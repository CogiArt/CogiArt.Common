// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// A tool and its connection read for one call; either is null when unknown.
/// </summary>
public sealed record McpClientResolvedTool(McpClientConnection? Connection, McpClientTool? Tool);
