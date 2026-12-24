// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// The rule a connection's base URL must meet when it is saved: an absolute http or https URL without user info, query or fragment, at
/// most <see cref="McpClientFieldLimits.BaseUrlLength"/> characters (the path is kept as given: it is the MCP endpoint itself); plain
/// http only to this computer (<c>localhost</c>, <c>127.0.0.0/8</c>, <c>[::1]</c>) and not at all in server mode, https only to a host the
/// app listed; never the app's own address (a loopback URL on one of the app's own ports, or one of its own origins). The same rule is enforced again when a
/// connection is opened (<see cref="McpClientConnectRule"/>), because a name can resolve elsewhere later.
/// </summary>
public static class McpClientAddressRule
{
    private const string LocalhostName = "localhost";
    private const string OriginFormat = "{0}://{1}";

    /// <param name="address">The base URL as entered</param>
    /// <param name="allowedHttpsHosts">The app's https host list</param>
    /// <param name="self">The app's own loopback ports and origins</param>
    /// <param name="normalized">The URL to store when the verdict is <see cref="McpClientAddressCheck.Ok"/></param>
    /// <param name="refusePlainHttp">True in server mode: any program on the server can listen on a loopback port</param>
    public static McpClientAddressCheck Check(
        string? address, IReadOnlyList<string> allowedHttpsHosts, McpClientSelfAddresses self, out string? normalized, bool refusePlainHttp = false)
    {
        normalized = null;
        var trimmed = address?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > McpClientFieldLimits.BaseUrlLength
            || trimmed.Contains('?')
            || trimmed.Contains('#')
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || string.IsNullOrEmpty(uri.Host))
        {
            return McpClientAddressCheck.Invalid;
        }

        if (uri.Scheme == Uri.UriSchemeHttp && refusePlainHttp)
        {
            return McpClientAddressCheck.HttpRefused;
        }

        var loopback = IsLoopbackHost(uri.DnsSafeHost);
        if (uri.Scheme == Uri.UriSchemeHttp && !loopback)
        {
            return McpClientAddressCheck.NotLoopback;
        }

        if (uri.Scheme == Uri.UriSchemeHttps && !loopback && !allowedHttpsHosts.Contains(uri.DnsSafeHost, StringComparer.OrdinalIgnoreCase))
        {
            return McpClientAddressCheck.HostNotAllowed;
        }

        var origin = string.Format(System.Globalization.CultureInfo.InvariantCulture, OriginFormat, uri.Scheme, uri.Authority);
        if ((loopback && self.LoopbackPorts.Contains(uri.Port)) || self.Origins.Contains(origin, StringComparer.OrdinalIgnoreCase))
        {
            return McpClientAddressCheck.IsSelf;
        }

        normalized = uri.AbsoluteUri;
        return normalized.Length > McpClientFieldLimits.BaseUrlLength ? McpClientAddressCheck.Invalid : McpClientAddressCheck.Ok;
    }

    /// <param name="host">A host name or address without brackets</param>
    /// <returns>True for <c>localhost</c> and loopback addresses</returns>
    public static bool IsLoopbackHost(string host) =>
        string.Equals(host, LocalhostName, StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip));
}
