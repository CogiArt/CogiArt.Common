// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Supplies the version the MCP server reports when the app set no <see cref="KcMcpOptions.ServerVersion"/>.
/// </summary>
internal interface IMcpServerVersionSource
{
    /// <summary>The app's version, or null when none can be read.</summary>
    string? Version { get; }
}
