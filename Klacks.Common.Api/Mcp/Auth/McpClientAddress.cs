// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;

namespace Klacks.Common.Api.Mcp.Auth;

/// <summary>
/// The key the failure brake counts a client by: <c>HttpContext.Connection.RemoteIpAddress</c>, which behind a reverse proxy is the
/// client's address only when the app runs <c>UseForwardedHeaders</c> with its trusted proxies before authentication (the library never
/// reads <c>X-Forwarded-For</c> itself, a client could forge it). An IPv4 address mapped into IPv6 counts as the IPv4 address; an IPv6
/// address counts by its /64 network (one client usually owns a whole /64 and could otherwise change address per attempt); no address
/// counts as one shared key.
/// </summary>
public static class McpClientAddress
{
    public const string Unknown = "unknown";
    private const int NetworkPrefixBytes = 8;
    private const string NetworkSuffix = "/64";

    /// <param name="context">The request</param>
    public static string KeyOf(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, NetworkPrefixBytes, bytes.Length - NetworkPrefixBytes);
        return new IPAddress(bytes) + NetworkSuffix;
    }
}
