// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The warnings the local mode writes to the log at the start; they never stop it. With the library's host filter switched off
/// (<see cref="KcHostingOptions.LocalHostFilteringEnabled"/>), an <c>AllowedHosts</c> with <c>*</c> answers any host name (DNS rebinding).
/// An app that writes that warning itself switches the library's off (<see cref="KcHostingOptions.WarnOnWildcardAllowedHosts"/>), so
/// it appears once. A listener beyond this computer is no warning but a start refusal (<see cref="KcHostingConfigurationCheck.LanAccessRequiredProblem"/>).
/// The server mode writes none of these (its start check refuses instead).
/// </summary>
public static class KcHostingWarnings
{
    public const string AllowedHostsWildcardWarning =
        "AllowedHosts contains '*': the local API answers any host name, which opens it to DNS rebinding. Use localhost;127.0.0.1.";

    /// <param name="options">The hosting options</param>
    /// <param name="allowedHosts">The configured <c>AllowedHosts</c></param>
    public static IReadOnlyList<string> Find(KcHostingOptions options, string? allowedHosts)
    {
        if (options.IsServer)
        {
            return [];
        }

        return options.WarnOnWildcardAllowedHosts
            && !options.LocalHostFilteringEnabled
            && KcListeners.Split(allowedHosts).Any(host => host.Contains(KcHostingDefaults.AnyHost, StringComparison.Ordinal))
                ? [AllowedHostsWildcardWarning]
                : [];
    }
}
