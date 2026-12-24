// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The addresses a host name leads to on this machine, hosts file included. A type of its own so a test can stand in.</summary>
internal class AppLinkNameResolver
{
    internal virtual Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(host, cancellationToken);
}
