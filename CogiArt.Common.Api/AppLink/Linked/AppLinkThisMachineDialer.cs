// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The connect rule of the calls that may not leave this machine: the host name is looked up once, every address has to be a loopback
/// one, and exactly those are dialled.
/// </summary>
/// <param name="resolver">Looks a host name up</param>
internal sealed class AppLinkThisMachineDialer(AppLinkNameResolver resolver)
{
    internal async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken) =>
        await KcCheckedConnector.ConnectAsync(
            await AddressesAsync(context.DnsEndPoint.Host, cancellationToken), context.DnsEndPoint.Port, cancellationToken);

    /// <exception cref="HttpRequestException">The name is unknown or leads away from this machine</exception>
    internal async Task<IPAddress[]> AddressesAsync(string host, CancellationToken cancellationToken)
    {
        IPAddress[] addresses;
        try
        {
            addresses = await resolver.ResolveAsync(host, cancellationToken);
        }
        catch (SocketException exception)
        {
            throw new HttpRequestException("The name of the source of this server is not known.", exception);
        }

        return addresses.Length > 0 && addresses.All(IPAddress.IsLoopback)
            ? addresses
            : throw new HttpRequestException("The source of this server is reached on this machine only; its name leads elsewhere.");
    }
}
