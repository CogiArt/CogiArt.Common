// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Stands in for the socket of the client that stays on this machine: the dialer's rule, then the test server.</summary>
internal sealed class ThisMachineStandIn(AppLinkThisMachineDialer dialer, HttpMessageHandler wire) : DelegatingHandler(wire)
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await dialer.AddressesAsync(request.RequestUri!.DnsSafeHost, cancellationToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
