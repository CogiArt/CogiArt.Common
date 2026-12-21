// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// One entry of <see cref="KcOutboundAddressGuardOptions.AllowedPrivateEndpoints"/>: a host name (<c>ollama.lan</c>,
/// <c>localhost:11434</c>), an address (<c>192.168.1.20:11434</c>, <c>fd00::5</c>, <c>[fd00::5]:11434</c>) or a network in CIDR form
/// without a port (<c>192.168.1.0/24</c>, <c>fd00::/8</c>). A port, when given, must match the request's port, so allowing a model
/// server's port does not open the database on the same machine; an entry without a port allows every port of that machine. A host
/// name (stored in its ASCII form without a trailing dot, <see cref="KcHostNames"/>) matches the host of the request (case ignored)
/// and then trusts that name's DNS for loopback and private addresses (never for link-local, unspecified, multicast or reserved ones); an address or network matches each resolved address (an IPv4-mapped address as its IPv4 form),
/// also of a request to a name that is not listed.
/// </summary>
/// <param name="Host">The host name; null for an address or network</param>
/// <param name="Network">The address (a full-length prefix) or network; null for a host name</param>
/// <param name="Port">The port; null for any</param>
public sealed record KcAllowedEndpoint(string? Host, IPNetwork? Network, int? Port)
{
    private const char PortSeparator = ':';
    private const char NetworkSeparator = '/';
    private const char OpenBracket = '[';
    private const string CloseBracket = "]";
    private const string CloseBracketWithPort = "]:";
    private const int MinPort = 1;
    private const int MaxPort = 65535;
    private const int BitsPerByte = 8;

    /// <param name="value">The entry as configured</param>
    /// <param name="endpoint">The parsed entry</param>
    /// <returns>False for an empty or malformed entry</returns>
    public static bool TryParse(string? value, out KcAllowedEndpoint? endpoint)
    {
        endpoint = null;
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (text.Contains(NetworkSeparator))
        {
            if (!IPNetwork.TryParse(text, out var network))
            {
                return false;
            }

            endpoint = new KcAllowedEndpoint(null, network, null);
            return true;
        }

        if (!TrySplit(text, out var host, out var port))
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var address))
        {
            var normalized = KcAddressRanges.Normalize(address);
            endpoint = new KcAllowedEndpoint(null, new IPNetwork(normalized, normalized.GetAddressBytes().Length * BitsPerByte), port);
            return true;
        }

        var normalizedHost = KcHostNames.Normalize(host);
        if (normalizedHost is null || Uri.CheckHostName(normalizedHost) != UriHostNameType.Dns)
        {
            return false;
        }

        endpoint = new KcAllowedEndpoint(normalizedHost, null, port);
        return true;
    }

    /// <param name="host">The host of the request, normalised by <see cref="KcHostNames.Normalize"/></param>
    /// <param name="port">The port of the request</param>
    public bool MatchesHost(string host, int port) =>
        Host is not null && string.Equals(Host, host, StringComparison.OrdinalIgnoreCase) && PortMatches(port);

    /// <summary>True for an entry that names a whole network (a prefix shorter than a single address).</summary>
    public bool IsNetwork => Network is { } network && network.PrefixLength < network.BaseAddress.GetAddressBytes().Length * BitsPerByte;

    /// <param name="address">A resolved or literal address</param>
    /// <param name="port">The port of the request</param>
    public bool MatchesAddress(IPAddress address, int port) =>
        Network is { } network && network.Contains(KcAddressRanges.Normalize(address)) && PortMatches(port);

    private bool PortMatches(int port) => Port is null || Port == port;

    private static bool TrySplit(string text, out string host, out int? port)
    {
        host = text;
        port = null;
        string? portText = null;
        if (text[0] == OpenBracket)
        {
            var close = text.IndexOf(CloseBracket, StringComparison.Ordinal);
            if (close < 0)
            {
                return false;
            }

            host = text[1..close];
            var rest = text[close..];
            if (rest.Length > CloseBracket.Length)
            {
                if (!rest.StartsWith(CloseBracketWithPort, StringComparison.Ordinal))
                {
                    return false;
                }

                portText = rest[CloseBracketWithPort.Length..];
            }
        }
        else if (text.Count(character => character == PortSeparator) == 1)
        {
            var separator = text.IndexOf(PortSeparator);
            host = text[..separator];
            portText = text[(separator + 1)..];
        }

        if (portText is null)
        {
            return host.Length > 0;
        }

        if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number is < MinPort or > MaxPort)
        {
            return false;
        }

        port = number;
        return host.Length > 0;
    }
}
