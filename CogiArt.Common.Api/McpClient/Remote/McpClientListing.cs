// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// A server's tool list as received (every page, at most one more tool than the area allows, so "too many" can be told apart) and
/// what it said about itself.
/// </summary>
public sealed record McpClientListing(McpClientServerInfo Server, IReadOnlyList<Tool> Tools);
