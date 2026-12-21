// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// Opens a TCP connection to the first of the given, already checked addresses that answers. A connect rule resolves a name once,
/// checks every address and then dials only those, so the name is never resolved a second time to somewhere else (DNS rebinding).
/// </summary>
public static class KcCheckedConnector
{
    /// <param name="addresses">The checked addresses, at least one</param>
    /// <param name="port">The port of the request</param>
    /// <param name="cancellationToken">The call's token</param>
    public static async ValueTask<Stream> ConnectAsync(IReadOnlyList<IPAddress> addresses, int port, CancellationToken cancellationToken)
    {
        Exception? last = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception)
            {
                socket.Dispose();
                last = exception;
            }
        }

        throw last ?? new SocketException((int)SocketError.HostNotFound);
    }
}
