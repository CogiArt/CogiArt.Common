// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;

namespace Klacks.Common.Api.McpClient.Address;

/// <summary>
/// The connect step of the area's primary handler: it resolves the host once, refuses the connection when any resolved address is
/// outside the rule (plain http: every address must be loopback; https: loopback or private, i.e. 10/8, 172.16/12, 192.168/16,
/// 100.64/10, fc00::/7, fe80::/10; never a public address) and connects only to an address it checked, so a name cannot be resolved a
/// second time to somewhere else.
/// </summary>
/// <param name="resolve">Resolves a host name (the system resolver by default; tests pass their own)</param>
public sealed class McpClientConnectRule(Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
{
    private const byte PrivateA = 10;
    private const byte PrivateB = 172;
    private const byte PrivateBLowSecond = 16;
    private const byte PrivateBHighSecond = 31;
    private const byte PrivateC = 192;
    private const byte PrivateCSecond = 168;
    private const byte SharedFirst = 100;
    private const byte SharedLowSecond = 64;
    private const byte SharedHighSecond = 127;
    private const byte UniqueLocalMask = 0xFE;
    private const byte UniqueLocalPrefix = 0xFC;
    private const byte LinkLocalFirst = 0xFE;
    private const byte LinkLocalSecondMask = 0xC0;
    private const byte LinkLocalSecond = 0x80;

    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve = resolve ?? Dns.GetHostAddressesAsync;

    /// <param name="context">The connection the handler is about to open</param>
    /// <param name="cancellationToken">The call's token</param>
    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var https = context.InitialRequestMessage.RequestUri?.Scheme == Uri.UriSchemeHttps;
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await _resolve(host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(address => IsAllowed(address, https)))
        {
            throw new McpClientAddressRefusedException();
        }

        Exception? last = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception)
            {
                socket.Dispose();
                last = exception;
            }
        }

        throw last!;
    }

    /// <param name="address">A resolved address</param>
    /// <param name="https">True for an https connection (private addresses allowed too)</param>
    public static bool IsAllowed(IPAddress address, bool https)
    {
        var ip = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return IPAddress.IsLoopback(ip) || (https && IsPrivate(ip));
    }

    public override string ToString() => nameof(McpClientConnectRule);

    private static bool IsPrivate(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] == PrivateA
                || (bytes[0] == PrivateB && bytes[1] is >= PrivateBLowSecond and <= PrivateBHighSecond)
                || (bytes[0] == PrivateC && bytes[1] == PrivateCSecond)
                || (bytes[0] == SharedFirst && bytes[1] is >= SharedLowSecond and <= SharedHighSecond);
        }

        return (bytes[0] & UniqueLocalMask) == UniqueLocalPrefix
            || (bytes[0] == LinkLocalFirst && (bytes[1] & LinkLocalSecondMask) == LinkLocalSecond);
    }
}
