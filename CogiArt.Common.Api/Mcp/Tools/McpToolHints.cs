// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// The MCP tool annotations a connected AI tool relies on to decide what needs the user's confirmation. Every tool states all four
/// itself (no defaults, so a missing one does not compile); read-only and destructive together are refused at start.
/// </summary>
/// <param name="ReadOnly">True when the tool changes nothing</param>
/// <param name="Destructive">True when the tool may delete or overwrite data</param>
/// <param name="Idempotent">True when calling it again with the same arguments changes nothing more</param>
/// <param name="OpenWorld">True when the tool reaches beyond the app (for example a language model or the internet)</param>
public sealed record McpToolHints(bool ReadOnly, bool Destructive, bool Idempotent, bool OpenWorld);
