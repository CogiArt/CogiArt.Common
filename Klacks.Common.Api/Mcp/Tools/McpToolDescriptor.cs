// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// One tool as it is offered on the MCP route.
/// </summary>
/// <param name="Name">The tool name: lower-case letters, digits and underscores, starting with a letter, at most 64 characters</param>
/// <param name="Description">What the tool does (English, fixed text of the app)</param>
/// <param name="InputSchema">The JSON schema of its arguments</param>
/// <param name="Hints">Its annotations, stated by the tool itself</param>
public sealed record McpToolDescriptor(string Name, string Description, JsonElement InputSchema, McpToolHints Hints);
