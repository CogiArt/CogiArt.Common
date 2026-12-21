// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Devices.Store;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// Builds the rows of the device audit. The address is passed in as its audit value (<see cref="DeviceAddressPseudonym"/>), never as
/// the address itself.
/// </summary>
public static class DeviceAudit
{
    /// <param name="kind">What happened</param>
    /// <param name="occurredUtc">When</param>
    /// <param name="ipHash">The audit value of the client address (<see cref="DeviceAddressPseudonym.OfAsync"/>), or null</param>
    public static DeviceEvent Event(DeviceEventKind kind, DateTime occurredUtc, string? ipHash) =>
        new() { Id = Guid.NewGuid(), Kind = kind, OccurredUtc = occurredUtc, IpHash = ipHash };
}
