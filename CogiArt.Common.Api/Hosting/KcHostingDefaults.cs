// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Fixed values of the hosting area: the configuration keys the start check reads (binding URLs, port settings, Kestrel endpoints,
/// allowed hosts), how a Unix domain socket and a named pipe listener are written (<c>http://unix:/path</c>, <c>http://pipe:/name</c>,
/// the forms Kestrel reads), the loopback host names, how many proxies are trusted in a row, the smallest accepted prefix of a trusted
/// proxy network per address family (a Docker network is a /16 or narrower), the private ranges such a network must lie in (RFC 1918
/// and the IPv6 unique local range), the loopback forms that are refused as a proxy network, the file mode of the socket (0660: the
/// service user and its group, which the reverse proxy alone shares) and the log category of the area.
/// </summary>
public static class KcHostingDefaults
{
    public const string UrlsKey = "urls";
    public const string HttpPortsKey = "http_ports";
    public const string HttpsPortsKey = "https_ports";
    public const string KestrelEndpointsKey = "Kestrel:Endpoints";
    public const string KestrelEndpointUrlKey = "Url";
    public const string ForwardedHeadersEnabledKey = "ForwardedHeaders_Enabled";
    public const string AllowedHostsKey = "AllowedHosts";
    public const char ListSeparator = ';';
    public const string AnyHost = "*";
    public const string LocalhostName = "localhost";
    public const string SchemeDelimiter = "://";
    public const string UnixSocketHostPrefix = "unix:/";
    public const string UnixSocketAddressPrefix = "unix:";
    public const string NamedPipeHostPrefix = "pipe:/";
    public const char UnixSocketPathEnd = ':';
    public const int ForwardLimit = 1;
    public const int MinTrustedProxyPrefixLengthIPv4 = 16;
    public const int MinTrustedProxyPrefixLengthIPv6 = 64;
    public const string LoopbackProxyNetworkIPv4 = "127.0.0.1/32";
    public const string LoopbackProxyNetworkIPv6 = "::1/128";
    public const string LogCategory = "CogiArt.Common.Api.Hosting";
    public const int ForwardedHeadersLeftoverQuietMinutes = 15;
    public static readonly TimeSpan ForwardedHeadersLeftoverQuietPeriod = TimeSpan.FromMinutes(ForwardedHeadersLeftoverQuietMinutes);
    public const UnixFileMode UnixSocketFileMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite;

    public static readonly string[] PrivateNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];

    public static readonly string[] LoopbackHostNames = [LocalhostName, "127.0.0.1", "[::1]", "::1"];
}
