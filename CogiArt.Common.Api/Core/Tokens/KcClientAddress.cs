// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Core.Tokens;

/// <summary>
/// The key a bearer failure brake (<see cref="KcBearerFailureBrake"/>) counts a client by: <c>HttpContext.Connection.RemoteIpAddress</c>, which behind a reverse proxy is the
/// client's address only when the app runs <c>UseForwardedHeaders</c> with its trusted proxies before authentication (the library never
/// reads <c>X-Forwarded-For</c> itself, a client could forge it). An IPv4 address mapped into IPv6 counts as the IPv4 address; an IPv6
/// address counts by its /64 network (one client usually owns a whole /64 and could otherwise change address per attempt); no address
/// counts as one shared key. On a loopback address (127.0.0.0/8, ::1) every local tool shares the address, so one misbehaving tool
/// would lock out the owner's others: there a well-formed token gets a key of its own, the address plus a keyed hash of the token
/// (HMAC-SHA-256 with a key drawn per process, so the key is neither the token nor its stored hash); without a well-formed token the
/// loopback address stays the key.
/// </summary>
public static class KcClientAddress
{
    public const string Unknown = "unknown";
    private const int NetworkPrefixBytes = 8;
    private const string NetworkSuffix = "/64";
    private const string TokenSeparator = "#";
    private const int ProcessKeyBytes = 32;
    private static readonly byte[] ProcessKey = RandomNumberGenerator.GetBytes(ProcessKeyBytes);

    /// <param name="context">The request</param>
    public static string KeyOf(HttpContext context) => KeyOf(context, null);

    /// <param name="context">The request</param>
    /// <param name="wellFormedToken">The presented token when it has the app's shape; null otherwise. Used only on loopback, never stored.</param>
    public static string KeyOf(HttpContext context, string? wellFormedToken)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (wellFormedToken is not null && IPAddress.IsLoopback(address))
        {
            return address + TokenSeparator
                + Convert.ToHexStringLower(HMACSHA256.HashData(ProcessKey, Encoding.UTF8.GetBytes(wellFormedToken)));
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, NetworkPrefixBytes, bytes.Length - NetworkPrefixBytes);
        return new IPAddress(bytes) + NetworkSuffix;
    }
}
