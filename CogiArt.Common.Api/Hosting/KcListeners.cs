// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.Extensions.Configuration;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Where the API listens, as the configuration and the library name it: the binding URLs (<c>urls</c>, also from <c>ASPNETCORE_URLS</c>
/// and <c>--urls</c>), the port settings (<c>http_ports</c>, <c>https_ports</c>, which listen on every interface), the URLs of the
/// Kestrel endpoints (<c>Kestrel:Endpoints:*:Url</c>) and the socket the library itself adds (<see cref="KcHostingOptions.UnixSocketPath"/>).
/// A binding URL is TCP (an address and a port), a Unix domain socket (<c>http://unix:/run/app/api.sock</c>) or a named pipe
/// (<c>http://pipe:/name</c>). Listeners an app adds in code (<c>Listen…</c>) are not visible here; the start check compares the bound
/// addresses after the start.
/// </summary>
/// <param name="Urls">The binding URLs separated by semicolons; null when none is configured</param>
/// <param name="HttpPorts">The configured <c>http_ports</c></param>
/// <param name="HttpsPorts">The configured <c>https_ports</c></param>
/// <param name="KestrelEndpointUrls">The URLs of the configured Kestrel endpoints</param>
/// <param name="LibrarySocketPath">The socket the library adds in the server mode; null for none</param>
public sealed record KcListeners(
    string? Urls, string? HttpPorts, string? HttpsPorts, IReadOnlyList<string> KestrelEndpointUrls, string? LibrarySocketPath = null)
{
    public static KcListeners Unknown { get; } = new(null, null, null, []);

    /// <summary>Reads the listeners from the host configuration.</summary>
    /// <param name="configuration">The host configuration</param>
    /// <param name="librarySocketPath">The socket the library adds; null for none</param>
    public static KcListeners From(IConfiguration configuration, string? librarySocketPath) => new(
        configuration[KcHostingDefaults.UrlsKey],
        configuration[KcHostingDefaults.HttpPortsKey],
        configuration[KcHostingDefaults.HttpsPortsKey],
        configuration.GetSection(KcHostingDefaults.KestrelEndpointsKey).GetChildren()
            .Select(endpoint => endpoint[KcHostingDefaults.KestrelEndpointUrlKey] ?? string.Empty)
            .ToList(),
        string.IsNullOrWhiteSpace(librarySocketPath) ? null : librarySocketPath);

    /// <summary>
    /// True only when at least one listener exists, every one of them is a Unix domain socket and no port setting is set. Such an API has
    /// no TCP port: only a process that may open the socket file can reach it.
    /// </summary>
    public bool IsUnixSocketOnly
    {
        get
        {
            var urls = ConfiguredUrls();
            return (urls.Count > 0 || LibrarySocketPath is not null)
                && string.IsNullOrWhiteSpace(HttpPorts)
                && string.IsNullOrWhiteSpace(HttpsPorts)
                && urls.All(IsUnixSocketUrl);
        }
    }

    public bool HasUnixSocket => LibrarySocketPath is not null || ConfiguredUrls().Any(IsUnixSocketUrl);

    public bool HasNamedPipe => ConfiguredUrls().Any(IsNamedPipeUrl);

    /// <summary>The socket files of all Unix domain socket listeners, the library's first.</summary>
    public IReadOnlyList<string> UnixSocketPaths =>
        (LibrarySocketPath is null ? [] : new[] { LibrarySocketPath })
            .Concat(ConfiguredUrls().Select(UnixSocketPathOf).OfType<string>())
            .ToList();

    /// <summary>Every configured binding URL and Kestrel endpoint URL (without the library's socket).</summary>
    public IReadOnlyList<string> ConfiguredUrls() =>
        Split(Urls).Concat(KestrelEndpointUrls.Where(url => !string.IsNullOrWhiteSpace(url))).ToList();

    /// <summary>True when the URL is absolute and its host is this computer.</summary>
    /// <param name="url">A binding URL</param>
    public static bool IsLoopbackUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsLoopbackHost(uri.Host);

    /// <summary>True when the URL names a Unix domain socket the way Kestrel reads it (<c>http://unix:/path</c>).</summary>
    /// <param name="url">A binding URL</param>
    public static bool IsUnixSocketUrl(string url) => UnixSocketPathOf(url) is not null;

    /// <summary>True when the URL names a named pipe (<c>http://pipe:/name</c>).</summary>
    /// <param name="url">A binding URL</param>
    public static bool IsNamedPipeUrl(string url) => HostPart(url)?.StartsWith(KcHostingDefaults.NamedPipeHostPrefix, StringComparison.Ordinal) == true;

    /// <summary>True when a bound address (as Kestrel reports it, <c>http://unix:/path</c> or <c>http://unix:C:\path</c>) is a Unix domain socket.</summary>
    /// <param name="address">A bound address</param>
    public static bool IsUnixSocketAddress(string address) =>
        HostPart(address)?.StartsWith(KcHostingDefaults.UnixSocketAddressPrefix, StringComparison.Ordinal) == true;

    /// <summary>The socket file of a Unix domain socket URL (Kestrel ends the path at the next colon); null otherwise.</summary>
    /// <param name="url">A binding URL</param>
    public static string? UnixSocketPathOf(string url)
    {
        var rest = HostPart(url);
        if (rest is null || !rest.StartsWith(KcHostingDefaults.UnixSocketHostPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var path = rest[(KcHostingDefaults.UnixSocketHostPrefix.Length - 1)..];
        var pathEnd = path.IndexOf(KcHostingDefaults.UnixSocketPathEnd);
        var socketPath = pathEnd < 0 ? path : path[..pathEnd];
        return socketPath.Length > 1 ? socketPath : null;
    }

    internal static IReadOnlyList<string> Split(string? value) =>
        (value ?? string.Empty).Split(KcHostingDefaults.ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? HostPart(string url)
    {
        var schemeEnd = url.IndexOf(KcHostingDefaults.SchemeDelimiter, StringComparison.Ordinal);
        return schemeEnd <= 0 ? null : url[(schemeEnd + KcHostingDefaults.SchemeDelimiter.Length)..];
    }

    private static bool IsLoopbackHost(string host) =>
        string.Equals(host, KcHostingDefaults.LocalhostName, StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
}
