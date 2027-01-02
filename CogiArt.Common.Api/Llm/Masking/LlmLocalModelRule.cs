// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Tells whether a model answers on this machine or in the own network, a tailnet address and the local name suffixes of
/// <see cref="AppLinkHostRule"/> included, so that its texts stay there and need no masking. A model whose id ends in "cloud" is never
/// local, because a local model service passes it on, and neither is an address or a name that cannot be read, or a single
/// word with a point behind it, which is a name of the public internet.
/// </summary>
internal static class LlmLocalModelRule
{
    private const string CloudModelSuffix = "cloud";
    private const char Dot = '.';

    /// <param name="baseUrl">The address the client really talks to; null is the service of the provider's maker</param>
    /// <param name="modelId">The model id of the call</param>
    internal static bool IsLocal(string? baseUrl, string modelId)
    {
        if (modelId.TrimEnd().EndsWith(CloudModelSuffix, StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.DnsSafeHost;
        if (LocalMachineHostRule.IsThisMachine(host.TrimEnd(Dot)))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var address)
            ? KcAddressRanges.Restricted(address) is KcOutboundAddressCategory.Loopback or KcOutboundAddressCategory.LinkLocal or KcOutboundAddressCategory.Private
            : KcHostNames.Normalize(host) is not null && !IsTopLevelName(host) && AppLinkHostRule.IsLocalName(host);
    }

    private static bool IsTopLevelName(string host) => host.IndexOf(Dot) == host.Length - 1;
}
