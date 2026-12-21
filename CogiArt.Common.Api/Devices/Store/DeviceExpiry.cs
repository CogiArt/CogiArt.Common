// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The two limits a device must be inside of at one moment: its last use (or, never used, its pairing) after
/// <see cref="IdleCutoffUtc"/>, and its pairing after <see cref="LifetimeCutoffUtc"/> (<see cref="DateTime.MinValue"/> without a lifetime
/// limit). A device on a limit is expired.
/// </summary>
/// <param name="IdleCutoffUtc">The moment <see cref="KcDevicesOptions.IdleExpiryDays"/> days back</param>
/// <param name="LifetimeCutoffUtc">The moment <see cref="KcDevicesOptions.MaxLifetimeDays"/> days back, or the minimum</param>
public sealed record DeviceExpiry(DateTime IdleCutoffUtc, DateTime LifetimeCutoffUtc)
{
    /// <param name="nowUtc">The moment the limits are taken at</param>
    /// <param name="options">The idle and lifetime days</param>
    public static DeviceExpiry At(DateTime nowUtc, KcDevicesOptions options) =>
        new(
            nowUtc.AddDays(-options.IdleExpiryDays),
            options.MaxLifetimeDays is { } days ? nowUtc.AddDays(-days) : DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc));
}
