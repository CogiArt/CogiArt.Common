// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Tells whether a model service runs on this machine or the own network (any address that is not public, or a name
/// <see cref="AppLinkHostRule.IsLocalName"/> takes as local), so that texts stay there. Another dotted name of the own network counts
/// as not local. It only decides whether the owner is asked before such a default model is replaced; it never allows or blocks an
/// address. No address is the service of the provider's maker, so not local.
/// </summary>
internal static class AppLinkLocalModelRule
{
    /// <param name="baseUrl">The address of the service; null is the service of the provider's maker</param>
    internal static bool IsLocal(string? baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.DnsSafeHost;
        if (LocalMachineHostRule.IsThisMachine(host))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var address)
            ? KcAddressRanges.Restricted(address) is not null
            : AppLinkHostRule.IsLocalName(host);
    }
}
