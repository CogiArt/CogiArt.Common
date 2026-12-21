// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The warnings the local mode writes to the log at the start; they never stop it. With the library's host filter switched off
/// (<see cref="KcHostingOptions.LocalHostFilteringEnabled"/>), an <c>AllowedHosts</c> with <c>*</c> answers any host name (DNS rebinding).
/// An app that writes that warning itself switches the library's off (<see cref="KcHostingOptions.WarnOnWildcardAllowedHosts"/>), so
/// it appears once. <see cref="KcHostingOptions.ExplicitOwnOriginsOnly"/> without a cookie-allowed origin refuses every cookie-signed
/// write, which a bearer-only app may want, so it is a warning too. A listener beyond this computer is no warning but a start refusal (<see cref="KcHostingConfigurationCheck.LanAccessRequiredProblem"/>).
/// The server mode writes none of these (its start check refuses instead).
/// </summary>
public static class KcHostingWarnings
{
    public const string AllowedHostsWildcardWarning =
        "AllowedHosts contains '*': the local API answers any host name, which opens it to DNS rebinding. Use localhost;127.0.0.1.";

    public const string ExplicitOwnOriginsWithoutCookieOriginWarning =
        "Hosting:ExplicitOwnOriginsOnly is on but no origin may write with the app's cookies (Hosting:AllowedCookieOrigins is empty and Hosting:AllowTauriOrigins is off): every cookie-signed write is refused (403). Bearer-only writes are not affected.";

    /// <param name="options">The hosting options</param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    public static IReadOnlyList<string> Find(KcHostingOptions options, string? allowedHosts)
    {
        if (options.IsServer)
        {
            return [];
        }

        var warnings = new List<string>();
        if (options.WarnOnWildcardAllowedHosts
            && !options.LocalHostFilteringEnabled
            && KcListeners.Split(allowedHosts).Any(host => host.Contains(KcHostingDefaults.AnyHost, StringComparison.Ordinal)))
        {
            warnings.Add(AllowedHostsWildcardWarning);
        }

        if (options.ExplicitOwnOriginsOnly && (options.AllowedCookieOrigins ?? []).Count == 0 && !options.AllowTauriOrigins)
        {
            warnings.Add(ExplicitOwnOriginsWithoutCookieOriginWarning);
        }

        return warnings;
    }
}
