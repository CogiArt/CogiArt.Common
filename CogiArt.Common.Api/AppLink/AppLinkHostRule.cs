// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Tells whether an address only means something on the source's own machine or network: this computer, a literal private or otherwise
/// non-public address, a single-label name or a name below a local suffix. On another machine such an address is a different computer,
/// so a provider behind it never travels and is never taken over.
/// </summary>
public static class AppLinkHostRule
{
    private const char LabelSeparator = '.';

    private static readonly string[] LocalSuffixes = [".localhost", ".local", ".internal", ".lan", ".home.arpa"];

    /// <returns>True also for an address that cannot be read</returns>
    public static bool IsLocalToItsMachine(string? baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || !WebScheme.Is(uri))
        {
            return true;
        }

        var host = uri.DnsSafeHost;
        if (LocalMachineHostRule.IsThisMachine(host))
        {
            return true;
        }

        if (IPAddress.TryParse(host, out var address))
        {
            return KcAddressRanges.Restricted(address) is not null;
        }

        var name = KcHostNames.Normalize(host);
        return name is null
            || !name.Contains(LabelSeparator)
            || LocalSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
    }
}
