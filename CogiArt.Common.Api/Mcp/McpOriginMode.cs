// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// How the MCP route treats a request with an <c>Origin</c> header (browsers send one on every POST, MCP clients such as command line
/// tools send none). <c>RefuseAny</c> (the default): every request with an <c>Origin</c> is refused with 403, whatever its value, which
/// closes cross-site requests and DNS rebinding from a web page. <c>AllowList</c>: a request with an <c>Origin</c> passes only when
/// that origin is one of <see cref="KcMcpOptions.AllowedOrigins"/>; a request without one passes.
/// </summary>
public enum McpOriginMode
{
    RefuseAny = 0,
    AllowList = 1,
}
