// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// The connect step of the area's primary handler: it resolves the host once, refuses the connection when any resolved address is
/// outside the rule (plain http: every address must be loopback; https: loopback or private, i.e. 10/8, 172.16/12, 192.168/16,
/// 100.64/10, fc00::/7, fe80::/10 (<see cref="KcAddressRanges.IsPrivate"/>); never a public address) and connects only to an address it
/// checked (<see cref="KcCheckedConnector"/>), so a name cannot be resolved a second time to somewhere else. With <c>httpsOnThisMachine</c>
/// (<c>McpClient.HttpsHostsOnThisMachine</c>) https is held to loopback like http and to port 443, the proxy of this machine.
/// </summary>
/// <param name="resolve">Resolves a host name (the system resolver by default; tests pass their own)</param>
public sealed class McpClientConnectRule(Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null, bool httpsOnThisMachine = false, bool refusePlainHttp = false)
{
    private const int HttpsPort = 443;

    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve = resolve ?? Dns.GetHostAddressesAsync;

    /// <param name="context">The connection the handler is about to open</param>
    /// <param name="cancellationToken">The call's token</param>
    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var https = context.InitialRequestMessage.RequestUri?.Scheme == Uri.UriSchemeHttps;
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await _resolve(host, cancellationToken);
        if ((!https && refusePlainHttp)
            || !IsAllowedPort(context.DnsEndPoint.Port, https, httpsOnThisMachine)
            || addresses.Length == 0
            || !addresses.All(address => IsAllowed(address, https, httpsOnThisMachine)))
        {
            throw new McpClientAddressRefusedException();
        }

        return await KcCheckedConnector.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
    }

    /// <param name="port">The port of the connection</param>
    /// <param name="https">True for an https connection</param>
    /// <param name="httpsOnThisMachine">True when a listed https host is a name of this machine: then port 443 only</param>
    public static bool IsAllowedPort(int port, bool https, bool httpsOnThisMachine) => !https || !httpsOnThisMachine || port == HttpsPort;

    /// <param name="address">A resolved address</param>
    /// <param name="https">True for an https connection (private addresses allowed too)</param>
    /// <param name="httpsOnThisMachine">True when a listed https host is a name of this machine: then loopback only</param>
    public static bool IsAllowed(IPAddress address, bool https, bool httpsOnThisMachine = false)
    {
        var ip = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return IPAddress.IsLoopback(ip) || (https && !httpsOnThisMachine && KcAddressRanges.IsPrivate(ip));
    }

    public override string ToString() => nameof(McpClientConnectRule);
}
