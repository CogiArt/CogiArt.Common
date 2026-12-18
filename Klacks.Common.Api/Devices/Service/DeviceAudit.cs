// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Devices.Store;

namespace Klacks.Common.Api.Devices.Service;

/// <summary>
/// Builds the rows of the device audit. The address is kept only as the lower-hex SHA-256 of its brake key (the IPv4 address, or the
/// IPv6 /64 network): a pseudonym that tells "same network or not"; it does not hide an IPv4 address from someone who tries them all.
/// </summary>
public static class DeviceAudit
{
    /// <param name="kind">What happened</param>
    /// <param name="occurredUtc">When</param>
    /// <param name="ip">The client address of the request, or null</param>
    public static DeviceEvent Event(DeviceEventKind kind, DateTime occurredUtc, string? ip) =>
        new() { Id = Guid.NewGuid(), Kind = kind, OccurredUtc = occurredUtc, IpHash = HashOf(ip) };

    /// <param name="ip">A client address, or null</param>
    /// <returns>The pseudonym of the address, or null without one</returns>
    public static string? HashOf(string? ip) =>
        ip is null ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(AuthThrottleCounters.AddressKey(ip, string.Empty))));
}
