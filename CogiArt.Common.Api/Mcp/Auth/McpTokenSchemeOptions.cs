// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// Options of the MCP token scheme; it has none of its own (prefix, interval and limits come from <see cref="KcMcpOptions"/>).
/// </summary>
public sealed class McpTokenSchemeOptions : AuthenticationSchemeOptions;
