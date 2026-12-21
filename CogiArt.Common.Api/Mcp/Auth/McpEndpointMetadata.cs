// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// Marks the MCP route. The token handler signs in only on an endpoint that carries it, so a token opens nothing else even when the
/// token scheme is the app's only (and thereby default) scheme.
/// </summary>
public sealed class McpEndpointMetadata;
