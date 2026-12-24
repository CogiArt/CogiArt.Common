// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Tools;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>The tools of the fixed list another app changed since they were accepted.</summary>
/// <param name="Result">Ready when none changed, ToolsOpen when some did, else why they could not be looked at</param>
/// <param name="Tools">The changed tools with their accepted and their present text</param>
public sealed record McpClientToolChanges(McpClientSetupResult Result, IReadOnlyList<McpClientToolSummary> Tools);
