// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// The address ranges the connect rules of the library judge a resolved address by. <see cref="Normalize"/> turns an IPv4-mapped IPv6
/// address (<c>::ffff:a.b.c.d</c>) and the NAT64 well-known prefix (<c>64:ff9b::/96</c>) into the IPv4 address they carry, so no
/// range can be passed by writing it in IPv6 form. <see cref="IsPrivate"/> is the "private" set of the McpClient area (10/8,
/// 172.16/12, 192.168/16, 100.64/10, fc00::/7, fe80::/10) and stays exactly that; <see cref="Restricted"/> is the wider set of the
/// outbound address guard.
/// </summary>
public static class KcAddressRanges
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
    private const byte LinkLocalV4First = 169;
    private const byte LinkLocalV4Second = 254;
    private const byte ThisNetworkFirst = 0;
    private const byte MulticastV4Low = 224;
    private const byte ReservedV4Low = 240;
    private const byte UniqueLocalMask = 0xFE;
    private const byte UniqueLocalPrefix = 0xFC;
    private const byte LinkLocalFirst = 0xFE;
    private const byte LinkLocalSecondMask = 0xC0;
    private const byte LinkLocalSecond = 0x80;
    private const int Ipv6Length = 16;
    private const int EmbeddedV4Offset = 12;
    private const int EmbeddedV4Length = 4;

    private static readonly byte[] Nat64Prefix = [0x00, 0x64, 0xFF, 0x9B, 0, 0, 0, 0, 0, 0, 0, 0];

    private static readonly IPNetwork[] SpecialPurposeV4 =
    [
        IPNetwork.Parse("168.63.129.16/32"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.88.99.0/24"),
        IPNetwork.Parse("198.18.0.0/15"),
    ];

    private static readonly IPNetwork[] TransitionV6 =
    [
        IPNetwork.Parse("::/96"),
        IPNetwork.Parse("::ffff:0:0:0/96"),
        IPNetwork.Parse("64:ff9b:1::/48"),
        IPNetwork.Parse("2001::/32"),
        IPNetwork.Parse("2002::/16"),
    ];

    /// <param name="address">A resolved or literal address</param>
    /// <returns>The IPv4 address an IPv4-mapped or NAT64 address carries; otherwise the address itself</returns>
    public static IPAddress Normalize(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address;
        }

        var bytes = address.GetAddressBytes();
        return bytes.Length == Ipv6Length && bytes.AsSpan(0, EmbeddedV4Offset).SequenceEqual(Nat64Prefix)
            ? new IPAddress(bytes.AsSpan(EmbeddedV4Offset, EmbeddedV4Length))
            : address;
    }

    /// <summary>The McpClient area's private set: 10/8, 172.16/12, 192.168/16, 100.64/10, fc00::/7, fe80::/10.</summary>
    /// <param name="ip">A normalised address</param>
    public static bool IsPrivate(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return IsPrivateV4(bytes);
        }

        return (bytes[0] & UniqueLocalMask) == UniqueLocalPrefix
            || (bytes[0] == LinkLocalFirst && (bytes[1] & LinkLocalSecondMask) == LinkLocalSecond);
    }

    /// <summary>
    /// The category of an address the outbound address guard refuses unless it is allowed: loopback, link-local (169.254/16, fe80::/10,
    /// the cloud metadata address among them), private (10/8, 172.16/12, 192.168/16, 100.64/10, fc00::/7, the old site-local fec0::/10),
    /// unspecified (0/8, <c>::</c>), multicast (224/4, ff00::/8) or reserved: 240/4 with the broadcast address, the special-purpose
    /// IPv4 ranges 192.0.0.0/24, 192.88.99.0/24 (6to4 relay), 198.18.0.0/15 (benchmarking) and the Azure host address 168.63.129.16, and
    /// the IPv6 transition forms that can carry an internal IPv4 address (IPv4-compatible ::/96, SIIT ::ffff:0:0:0/96, local NAT64
    /// 64:ff9b:1::/48, Teredo 2001::/32, 6to4 2002::/16) refused as a whole instead of being unpacked; null for a public address.
    /// </summary>
    /// <param name="address">A resolved or literal address</param>
    public static KcOutboundAddressCategory? Restricted(IPAddress address)
    {
        var ip = Normalize(address);
        if (IPAddress.IsLoopback(ip))
        {
            return KcOutboundAddressCategory.Loopback;
        }

        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] switch
            {
                ThisNetworkFirst => KcOutboundAddressCategory.Unspecified,
                LinkLocalV4First when bytes[1] == LinkLocalV4Second => KcOutboundAddressCategory.LinkLocal,
                >= ReservedV4Low => KcOutboundAddressCategory.Reserved,
                >= MulticastV4Low => KcOutboundAddressCategory.Multicast,
                _ when IsPrivateV4(bytes) => KcOutboundAddressCategory.Private,
                _ => SpecialPurposeV4.Any(network => network.Contains(ip)) ? KcOutboundAddressCategory.Reserved : null,
            };
        }

        if (ip.Equals(IPAddress.IPv6Any))
        {
            return KcOutboundAddressCategory.Unspecified;
        }

        if (ip.IsIPv6LinkLocal)
        {
            return KcOutboundAddressCategory.LinkLocal;
        }

        if (ip.IsIPv6Multicast)
        {
            return KcOutboundAddressCategory.Multicast;
        }

        if (ip.IsIPv6SiteLocal || (bytes[0] & UniqueLocalMask) == UniqueLocalPrefix)
        {
            return KcOutboundAddressCategory.Private;
        }

        return TransitionV6.Any(network => network.Contains(ip)) ? KcOutboundAddressCategory.Reserved : null;
    }

    private static bool IsPrivateV4(byte[] bytes) =>
        bytes[0] == PrivateA
        || (bytes[0] == PrivateB && bytes[1] is >= PrivateBLowSecond and <= PrivateBHighSecond)
        || (bytes[0] == PrivateC && bytes[1] == PrivateCSecond)
        || (bytes[0] == SharedFirst && bytes[1] is >= SharedLowSecond and <= SharedHighSecond);
}
