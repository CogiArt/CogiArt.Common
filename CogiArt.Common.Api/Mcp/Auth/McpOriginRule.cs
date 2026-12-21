// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// The browser-origin rule of the MCP route (<see cref="McpOriginMode"/>): by default every request with an <c>Origin</c> header is
/// refused; with the allow-list mode one whose origin is listed (compared without letter case) passes. A request without the header
/// always passes this rule (MCP clients send none).
/// </summary>
public static class McpOriginRule
{
    /// <param name="request">The incoming request</param>
    /// <param name="options">The MCP options</param>
    public static bool IsRefused(HttpRequest request, KcMcpOptions options)
    {
        if (!request.Headers.TryGetValue(HeaderNames.Origin, out var origins))
        {
            return false;
        }

        return options.OriginMode != McpOriginMode.AllowList
            || origins.Count != 1
            || !options.AllowedOrigins.Contains(origins[0], StringComparer.OrdinalIgnoreCase);
    }
}
