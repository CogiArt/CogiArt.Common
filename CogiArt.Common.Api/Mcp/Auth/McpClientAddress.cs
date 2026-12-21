// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Tokens;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// The key the MCP failure brake counts a client by: the shared <see cref="KcClientAddress"/> (remote address, IPv4-mapped as IPv4,
/// IPv6 by /64, on loopback a well-formed token is its own client).
/// </summary>
public static class McpClientAddress
{
    public const string Unknown = KcClientAddress.Unknown;

    /// <param name="context">The request</param>
    public static string KeyOf(HttpContext context) => KcClientAddress.KeyOf(context);

    /// <param name="context">The request</param>
    /// <param name="wellFormedToken">The presented token when it has the app's shape; null otherwise. Used only on loopback, never stored.</param>
    public static string KeyOf(HttpContext context, string? wellFormedToken) => KcClientAddress.KeyOf(context, wellFormedToken);
}
