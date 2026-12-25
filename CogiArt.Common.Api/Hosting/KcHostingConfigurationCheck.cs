// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The configuration part of the start check of the server mode (fail closed): it names every setting that is missing or wrong, and the
/// start stops when it names one. The reverse proxy is trusted in exactly one of two ways. A proxy on
/// the same server reaches the API over a Unix domain socket: every listener is such a socket and <c>TrustedProxyNetwork</c> is empty;
/// only a process that may open the socket file (the proxy) can send forwarded headers. A proxy elsewhere (a Docker network) connects
/// over TCP from a private network of its own (RFC 1918 or IPv6 unique local, not wider than a /16 or a /64), and no listener is a
/// socket. Loopback (<c>127.0.0.1/32</c>, <c>::1/128</c>) is never trusted: every process of the server can open a loopback port and would
/// set the client address the brakes count. A named pipe is refused (its connections have no address either, so they would pass as the
/// socket). The Development environment is refused (detailed error pages). Without a web server (a headless host) the listener, proxy,
/// origin and host rules do not apply. The local mode is refused for a listener beyond this computer without <c>AllowLanAccess</c>,
/// with <c>AllowLanAccess</c> also for the host switch <c>ForwardedHeaders_Enabled</c> (any LAN device could claim to be this computer),
/// and for <c>OmitLoopbackHosts</c> without a counted LAN host; both modes refuse a malformed <c>AllowedOrigins</c>, <c>AllowedCookieOrigins</c> (also a wildcard there), <c>FrameOrigins</c> (also an origin of another list) or <c>LanHosts</c> entry.
/// </summary>
public static class KcHostingConfigurationCheck
{
    public const string StartRefusedPrefix = "The app does not start in the server mode: ";
    public const string LocalStartRefusedPrefix = "The app does not start in the local mode: ";
    public const string ProblemSeparator = " ";

    public const string UnknownModeProblem = "Hosting.Mode must be Local or Server.";
    public const string PublicOriginProblem =
        "Hosting.PublicOrigin must be an https address with a DNS host name of at least two labels and nothing else (no path, query, fragment, user info, IP address or localhost).";
    public const string TrustedProxyNetworkMissingProblem =
        "Hosting.TrustedProxyNetwork must name the network of the reverse proxy in CIDR form (for example 172.30.0.0/24), unless the API listens on Unix domain sockets alone (Hosting.UnixSocketPath).";
    public const string TrustedProxyNetworkTooWideProblem =
        "Hosting.TrustedProxyNetwork is too wide; it must be the reverse proxy's own network, never a whole address range.";
    public const string TrustedProxyNetworkNotPrivateProblem =
        "Hosting.TrustedProxyNetwork must lie in a private range (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16 or fc00::/7).";
    public const string LoopbackProxyProblem =
        "Hosting.TrustedProxyNetwork must not be loopback (127.0.0.1/32 or ::1/128): every process of the server can open a loopback port. A proxy on the same server connects over a Unix domain socket (Hosting.UnixSocketPath, TrustedProxyNetwork empty).";
    public const string UnixSocketWithProxyNetworkProblem =
        "Hosting.TrustedProxyNetwork must be empty when the API listens on Unix domain sockets alone; the socket is the trusted proxy.";
    public const string MixedListenersProblem =
        "The API must listen either on Unix domain sockets alone or on TCP alone in the server mode, never on both (urls, http_ports, https_ports and Kestrel:Endpoints must be empty next to Hosting.UnixSocketPath).";
    public const string UnixSocketPathProblem = "Hosting.UnixSocketPath must be an absolute path.";
    public const string NamedPipeProblem =
        "The API must not listen on a named pipe in the server mode: a pipe connection has no client address and would be trusted as the proxy.";
    public const string AllowedHostsProblem =
        "AllowedHosts must be empty, loopback names only, or exactly the host of Hosting.PublicOrigin in the server mode; the library sets it to that host.";
    public const string CodeListenerProblem =
        "A listener added in code does not fit the proxy trust: next to a trusted Unix socket only Unix sockets, next to Hosting.TrustedProxyNetwork no Unix socket or named pipe (such a connection has no client address); remove it.";
    public const string ForwardedHeadersEnabledProblem =
        "ForwardedHeaders_Enabled (ASPNETCORE_FORWARDEDHEADERS_ENABLED) must be off in the server mode: it trusts forwarded headers from every caller; the library applies them from the trusted proxy only.";
    public const string LanAccessRequiredProblem =
        "The API listens on an address other than this computer (urls, ASPNETCORE_URLS, Kestrel:Endpoints, a listener added in code, or the port settings http_ports/https_ports, e.g. ASPNETCORE_HTTP_PORTS, which listen on every interface). The local mode serves this computer only; to serve the local network set Hosting:AllowLanAccess = true (options.Hosting.AllowLanAccess) and name the LAN host names in Hosting:LanHosts, or use the server mode behind a reverse proxy.";
    public const string ResolvedAllowedHostsProblem =
        "The resolved host filter (HostFilteringOptions.AllowedHosts after every Configure and PostConfigure of the app) must allow exactly the host of Hosting.PublicOrigin in the server mode; '*', another host or an empty list (every request fails) is refused.";
    public const string LocalResolvedAllowedHostsProblem =
        "The resolved host filter (HostFilteringOptions.AllowedHosts after every Configure and PostConfigure of the app) must allow only the local hosts in the local mode: this computer's names (localhost, 127.0.0.1, [::1]; not with Hosting:OmitLoopbackHosts) and, with Hosting:AllowLanAccess, Hosting:LanHosts; '*', another host or an empty list (every request fails) is refused. An app with its own host filter switches the library's off (Hosting:LocalHostFilteringEnabled = false).";
    public const string AppForwardedHeadersTrustAllProblem =
        "The app's own ForwardedHeadersOptions apply forwarded headers with KnownProxies and KnownIPNetworks both empty, which trusts every caller; in the server mode the library applies forwarded headers from the trusted proxy itself: remove the app's ForwardedHeadersOptions and UseForwardedHeaders.";
    public const string AllowedOriginsProblem =
        "Hosting.AllowedOrigins must hold origins (scheme://host[:port], e.g. chrome-extension://<id> or http://localhost:4300) or chrome-extension://* / moz-extension://*; '*', 'null', paths and other wildcards are refused.";
    public const string AllowedCookieOriginsProblem =
        "Hosting.AllowedCookieOrigins must hold exact origins (scheme://host[:port], e.g. http://localhost:4300 or https://notes.example.org); the extension wildcards chrome-extension://* and moz-extension://*, '*', 'null', paths and other wildcards are refused there.";
    public const string FrameOriginsProblem =
        "Hosting.FrameOrigins must hold exact origins (scheme://host[:port]) that are neither Hosting.PublicOrigin nor an entry of Hosting.AllowedCookieOrigins or Hosting.AllowedOrigins; wildcards, 'null' and paths are refused.";
    public const string LanHostsProblem =
        "Hosting.LanHosts must hold host names or IP addresses only (no scheme, port, path or wildcard).";
    public const string OmitLoopbackHostsProblem =
        "Hosting.OmitLoopbackHosts needs Hosting.AllowLanAccess = true and at least one valid entry in Hosting.LanHosts; otherwise the host filter would allow no host at all.";
    public const string LanForwardedHeadersProblem =
        "The host switch ForwardedHeaders_Enabled (ASPNETCORE_FORWARDEDHEADERS_ENABLED) trusts X-Forwarded-For and X-Forwarded-Proto from every caller, so with Hosting:AllowLanAccess any device in the network could claim to be this computer. Switch it off. For a reverse proxy on the same machine set Hosting:ExplicitOwnOriginsOnly = true with the public origin in Hosting:AllowedCookieOrigins, or use the server mode (Hosting:Mode = Server), which trusts forwarded headers only from its proxy.";
    public const string DevelopmentProblem =
        "The server mode does not start in the Development environment (it shows detailed error pages).";

    /// <summary>The problems of the configuration; empty when the app may start.</summary>
    /// <param name="options">The hosting options</param>
    /// <param name="listeners">Where the API listens</param>
    /// <param name="configuredAllowedHosts">The configured value of <c>AllowedHosts</c></param>
    /// <param name="isDevelopment">True in the Development environment</param>
    /// <param name="hasWebServer">False for a headless host (no <c>IServer</c>): then only the mode and the environment are checked here</param>
    /// <param name="forwardedHeadersEnabled">True when the host switch <c>ForwardedHeaders_Enabled</c> is on (it trusts every caller)</param>
    public static IReadOnlyList<string> FindProblems(
        KcHostingOptions options,
        KcListeners listeners,
        string? configuredAllowedHosts,
        bool isDevelopment,
        bool hasWebServer,
        bool forwardedHeadersEnabled = false)
    {
        if (!Enum.IsDefined(options.Mode))
        {
            return [UnknownModeProblem];
        }

        var problems = new List<string>(FindOriginListProblems(options));
        if (!options.IsServer)
        {
            if (hasWebServer && !options.AllowLanAccess && ListensBeyondThisComputer(listeners))
            {
                problems.Add(LanAccessRequiredProblem);
            }

            if (hasWebServer && options.AllowLanAccess && forwardedHeadersEnabled)
            {
                problems.Add(LanForwardedHeadersProblem);
            }

            return problems;
        }

        if (isDevelopment)
        {
            problems.Add(DevelopmentProblem);
        }

        if (!hasWebServer)
        {
            return problems;
        }

        if (forwardedHeadersEnabled)
        {
            problems.Add(ForwardedHeadersEnabledProblem);
        }

        var host = KcPublicOriginRule.HostOf(options.PublicOrigin);
        if (host is null)
        {
            problems.Add(PublicOriginProblem);
        }

        if (!string.IsNullOrWhiteSpace(options.UnixSocketPath) && !KcAbsolutePath.IsAbsolute(options.UnixSocketPath))
        {
            problems.Add(UnixSocketPathProblem);
        }

        if (listeners.HasNamedPipe)
        {
            problems.Add(NamedPipeProblem);
        }

        problems.AddRange(FindProxyProblems(options.TrustedProxyNetwork, listeners));
        if (!AllowedHostsFit(configuredAllowedHosts, host))
        {
            problems.Add(AllowedHostsProblem);
        }

        return problems;
    }

    /// <summary>
    /// True when a configured listener is not only this computer: a port setting (every interface) or a URL whose host is not loopback
    /// (a Unix domain socket and a named pipe are local).
    /// </summary>
    /// <param name="listeners">Where the API listens</param>
    public static bool ListensBeyondThisComputer(KcListeners listeners) =>
        !string.IsNullOrWhiteSpace(listeners.HttpPorts)
        || !string.IsNullOrWhiteSpace(listeners.HttpsPorts)
        || listeners.ConfiguredUrls().Any(IsBeyondThisComputer);

    /// <summary>True when a binding URL or bound address is neither loopback nor a Unix domain socket nor a named pipe.</summary>
    /// <param name="url">A binding URL or a bound address</param>
    public static bool IsBeyondThisComputer(string url) =>
        !KcListeners.IsLoopbackUrl(url) && !KcListeners.IsUnixSocketUrl(url) && !KcListeners.IsUnixSocketAddress(url) && !KcListeners.IsNamedPipeUrl(url);

    /// <summary>
    /// The problems of the resolved host filter (after every Configure and PostConfigure of the app): the server mode allows exactly the
    /// public host, the local mode with the library's host filter on only its local hosts (<see cref="KcAllowedOrigins.LocalHosts"/>);
    /// a wildcard, another host and an empty list are refused. The local mode with its filter off is not judged.
    /// </summary>
    /// <param name="options">The hosting options</param>
    /// <param name="allowedHosts">The resolved <c>HostFilteringOptions.AllowedHosts</c></param>
    public static IReadOnlyList<string> FindResolvedHostProblems(KcHostingOptions options, IList<string>? allowedHosts)
    {
        var entries = (allowedHosts ?? []).Select(entry => entry.Trim()).ToList();
        if (options.IsServer)
        {
            var host = KcPublicOriginRule.HostOf(options.PublicOrigin);
            return host is not null && entries.Count > 0 && entries.All(entry => string.Equals(entry, host, StringComparison.OrdinalIgnoreCase))
                ? []
                : [ResolvedAllowedHostsProblem];
        }

        if (!options.LocalHostFilteringEnabled)
        {
            return [];
        }

        return entries.Count > 0 && entries.All(entry => !entry.Contains(KcHostingDefaults.AnyHost, StringComparison.Ordinal)
                && KcAllowedOrigins.IsLocalHost(entry, options))
            ? []
            : [LocalResolvedAllowedHostsProblem];
    }

    /// <summary>The problems of the app's own resolved <c>ForwardedHeadersOptions</c> (server mode): trusting every caller is refused.</summary>
    /// <param name="forwarded">The resolved options the app registered (or the framework defaults)</param>
    public static IReadOnlyList<string> FindAppForwardedHeadersProblems(ForwardedHeadersOptions forwarded) =>
        forwarded.ForwardedHeaders != ForwardedHeaders.None
            && forwarded.KnownProxies.Count == 0
            && forwarded.KnownIPNetworks.Count == 0
            && LegacyKnownNetworkCount(forwarded) == 0
                ? [AppForwardedHeadersTrustAllProblem]
                : [];

#pragma warning disable ASPDEPR005
    private static int LegacyKnownNetworkCount(ForwardedHeadersOptions forwarded) => forwarded.KnownNetworks.Count;
#pragma warning restore ASPDEPR005

    private static IEnumerable<string> FindOriginListProblems(KcHostingOptions options)
    {
        if ((options.AllowedOrigins ?? []).Any(entry => !KcAllowedOrigins.IsValidEntry(entry)))
        {
            yield return AllowedOriginsProblem;
        }

        if ((options.AllowedCookieOrigins ?? []).Any(entry => !KcAllowedOrigins.IsValidCookieEntry(entry)))
        {
            yield return AllowedCookieOriginsProblem;
        }

        if ((options.FrameOrigins ?? []).Any(entry => !KcAllowedOrigins.IsValidCookieEntry(entry))
            || (options.AllowedCookieOrigins ?? []).Concat(options.AllowedOrigins ?? []).Append(options.PublicOrigin)
                .Any(entry => KcAllowedOrigins.IsFrame(entry, options)))
        {
            yield return FrameOriginsProblem;
        }

        if ((options.LanHosts ?? []).Any(host => !KcAllowedOrigins.IsValidHost(host)))
        {
            yield return LanHostsProblem;
        }

        if (!options.IsServer && options.OmitLoopbackHosts && KcAllowedOrigins.LanHostEntries(options).Count == 0)
        {
            yield return OmitLoopbackHostsProblem;
        }
    }

    /// <summary>True when the proxy is trusted by its Unix domain socket: every listener is a socket and no proxy network is set.</summary>
    /// <param name="trustedProxyNetwork">The configured network</param>
    /// <param name="listeners">Where the API listens</param>
    public static bool TrustsUnixSocketProxy(string? trustedProxyNetwork, KcListeners listeners) =>
        listeners.IsUnixSocketOnly && string.IsNullOrWhiteSpace(trustedProxyNetwork);

    /// <summary>Parses the trusted proxy network; a bare address without a prefix length is not a network.</summary>
    /// <param name="value">The configured CIDR</param>
    /// <param name="network">The parsed network</param>
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        network = default;
        return !string.IsNullOrWhiteSpace(value) && value.Contains('/') && IPNetwork.TryParse(value.Trim(), out network);
    }

    private static IEnumerable<string> FindProxyProblems(string? trustedProxyNetwork, KcListeners listeners)
    {
        if (listeners.IsUnixSocketOnly)
        {
            return string.IsNullOrWhiteSpace(trustedProxyNetwork) ? [] : [UnixSocketWithProxyNetworkProblem];
        }

        if (listeners.HasUnixSocket)
        {
            return [MixedListenersProblem];
        }

        if (!TryParseNetwork(trustedProxyNetwork, out var network))
        {
            return [TrustedProxyNetworkMissingProblem];
        }

        if (IsLoopbackProxy(network))
        {
            return [LoopbackProxyProblem];
        }

        if (network.PrefixLength < MinPrefixLength(network))
        {
            return [TrustedProxyNetworkTooWideProblem];
        }

        return IsPrivate(network) ? [] : [TrustedProxyNetworkNotPrivateProblem];
    }

    private static bool IsLoopbackProxy(IPNetwork network) =>
        network.Equals(IPNetwork.Parse(KcHostingDefaults.LoopbackProxyNetworkIPv4))
        || network.Equals(IPNetwork.Parse(KcHostingDefaults.LoopbackProxyNetworkIPv6));

    private static bool IsPrivate(IPNetwork network) =>
        KcHostingDefaults.PrivateNetworks
            .Select(IPNetwork.Parse)
            .Any(range => range.BaseAddress.AddressFamily == network.BaseAddress.AddressFamily
                && range.PrefixLength <= network.PrefixLength
                && range.Contains(network.BaseAddress));

    private static int MinPrefixLength(IPNetwork network) =>
        network.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6
            ? KcHostingDefaults.MinTrustedProxyPrefixLengthIPv6
            : KcHostingDefaults.MinTrustedProxyPrefixLengthIPv4;

    private static bool AllowedHostsFit(string? configured, string? host)
    {
        var entries = KcListeners.Split(configured);
        if (entries.Count == 0 || entries.All(entry => KcHostingDefaults.LoopbackHostNames.Contains(entry, StringComparer.OrdinalIgnoreCase)))
        {
            return true;
        }

        return host is not null && entries.Count == 1 && string.Equals(entries[0], host, StringComparison.OrdinalIgnoreCase);
    }
}
