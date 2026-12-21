// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// The connect step of a guarded client: it resolves the host once, checks every resolved address (a literal address is checked as
/// it is) and refuses the connection with <see cref="KcOutboundAddressRefusedException"/> when any of them is restricted
/// (<see cref="KcAddressRanges.Restricted"/>) and no allow-list entry matches it; a host that matches a host-name entry (compared by
/// <see cref="KcHostNames.Normalize"/>) is trusted with the loopback and private addresses it resolves to, never with link-local,
/// unspecified, multicast or reserved ones (<see cref="IsOpenedByName"/>). It then connects only to the checked addresses (<see cref="KcCheckedConnector"/>), so a name
/// that resolves to a public address first and to a private one later is checked again on every new connection and never reaches
/// the private one. A refusal is logged with the client name and the category only, never the address, the host or the URL.
/// </summary>
/// <param name="allowed">The parsed allow-list</param>
/// <param name="clientName">The named client this rule belongs to (logged)</param>
/// <param name="logger">Receives a refusal; null logs nothing</param>
/// <param name="resolve">Resolves a host name (the system resolver by default; tests pass their own)</param>
public sealed class KcOutboundAddressRule(
    IReadOnlyList<KcAllowedEndpoint> allowed,
    string clientName,
    ILogger? logger = null,
    Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
{
    private const char OpenBracket = '[';
    private const char CloseBracket = ']';

    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve = resolve ?? Dns.GetHostAddressesAsync;

    /// <param name="context">The connection the handler is about to open</param>
    /// <param name="cancellationToken">The call's token</param>
    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host.TrimStart(OpenBracket).TrimEnd(CloseBracket);
        var port = context.DnsEndPoint.Port;
        var isLiteral = IPAddress.TryParse(host, out var literal);
        var addresses = isLiteral ? [literal!] : await _resolve(host, cancellationToken);
        if (addresses.Length == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        var normalizedHost = isLiteral ? null : KcHostNames.Normalize(host);
        var trustedName = normalizedHost is not null && allowed.Any(entry => entry.MatchesHost(normalizedHost, port));
        foreach (var address in addresses)
        {
            if (KcAddressRanges.Restricted(address) is { } category
                && !(trustedName && IsOpenedByName(category))
                && !allowed.Any(entry => entry.MatchesAddress(address, port)))
            {
                logger?.LogWarning(
                    "The outbound address guard refused a connection of client {ClientName} ({Category})", clientName, category);
                throw new KcOutboundAddressRefusedException();
            }
        }

        return await KcCheckedConnector.ConnectAsync(addresses, port, cancellationToken);
    }

    /// <summary>
    /// A host-name entry trusts its name's DNS only for loopback and private addresses; link-local (cloud metadata), unspecified,
    /// multicast and reserved addresses open only through an explicit address or network entry.
    /// </summary>
    /// <param name="category">The category of a resolved address</param>
    public static bool IsOpenedByName(KcOutboundAddressCategory category) =>
        category is KcOutboundAddressCategory.Loopback or KcOutboundAddressCategory.Private;

    public override string ToString() => nameof(KcOutboundAddressRule);
}
