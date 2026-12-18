// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The warnings the local mode writes to the log at the start; they never stop it. An <c>AllowedHosts</c> with <c>*</c> answers any host
/// name (DNS rebinding), and a listener that is not only this computer (a URL or Kestrel endpoint with another host, a wildcard host, or
/// the port settings, which listen on every interface) makes the local API reachable from elsewhere. A Unix domain socket does not warn:
/// only processes of this computer can open it. The server mode writes none of these (its start check refuses instead).
/// </summary>
public static class KcHostingWarnings
{
    public const string AllowedHostsWildcardWarning =
        "AllowedHosts contains '*': the local API answers any host name, which opens it to DNS rebinding. Use localhost;127.0.0.1.";
    public const string NonLoopbackBindingWarning =
        "The app listens on an address other than this computer (urls, ASPNETCORE_URLS, Kestrel:Endpoints or the port settings); the local mode is meant for 127.0.0.1 only. Use the server mode behind a reverse proxy instead.";

    /// <param name="options">The hosting options</param>
    /// <param name="listeners">Where the API listens</param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    public static IReadOnlyList<string> Find(KcHostingOptions options, KcListeners listeners, string? allowedHosts)
    {
        if (options.IsServer)
        {
            return [];
        }

        var warnings = new List<string>();
        if (KcListeners.Split(allowedHosts).Any(host => host.Contains(KcHostingDefaults.AnyHost, StringComparison.Ordinal)))
        {
            warnings.Add(AllowedHostsWildcardWarning);
        }

        if (!string.IsNullOrWhiteSpace(listeners.HttpPorts)
            || !string.IsNullOrWhiteSpace(listeners.HttpsPorts)
            || listeners.ConfiguredUrls().Any(url => !KcListeners.IsLoopbackUrl(url) && !KcListeners.IsUnixSocketUrl(url)))
        {
            warnings.Add(NonLoopbackBindingWarning);
        }

        return warnings;
    }
}
