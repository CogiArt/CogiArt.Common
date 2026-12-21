// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// One paired device, in <c>paired_device</c>. Only the lower-case hex SHA-256 of its device token is stored (<see cref="TokenHash"/>);
/// <see cref="DisplaySuffix"/> is the token's last four characters. <see cref="Name"/> is the line the client sent at pairing,
/// <see cref="Label"/> the owner's name for it, <see cref="Os"/>/<see cref="Arch"/> the platform words it reported (null when unknown),
/// <see cref="Scope"/> the one app-declared scope it may use, <see cref="Origin"/> the browser origin it is bound to (null without a
/// binding), <see cref="LastSeenIp"/> the address of the pairing and then of the last written use (shown to the owner only). A device is
/// refused once revoked or expired (<see cref="KcDevicesOptions.IdleExpiryDays"/> without use, or <see cref="KcDevicesOptions.MaxLifetimeDays"/>
/// after pairing). The string form names the type only.
/// </summary>
public class PairedDevice
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(DevicesFieldLimits.NameLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(DevicesFieldLimits.LabelLength)]
    public string? Label { get; set; }

    [MaxLength(DevicesFieldLimits.PlatformLength)]
    public string? Os { get; set; }

    [MaxLength(DevicesFieldLimits.PlatformLength)]
    public string? Arch { get; set; }

    [MaxLength(DevicesFieldLimits.HashLength)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(DevicesFieldLimits.DisplaySuffixLength)]
    public string DisplaySuffix { get; set; } = string.Empty;

    [MaxLength(DevicesFieldLimits.ScopeLength)]
    public string Scope { get; set; } = string.Empty;

    [MaxLength(DevicesFieldLimits.OriginLength)]
    public string? Origin { get; set; }

    [MaxLength(DevicesFieldLimits.IpAddressLength)]
    public string? LastSeenIp { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }

    /// <summary>The one rule of the device state: a revocation wins, then the two expiry limits.</summary>
    /// <param name="expiry">The limits at the moment the state is taken at</param>
    public DeviceState StateAt(DeviceExpiry expiry) =>
        RevokedUtc is not null ? DeviceState.Revoked
        : (LastUsedUtc ?? CreatedUtc) <= expiry.IdleCutoffUtc || CreatedUtc <= expiry.LifetimeCutoffUtc ? DeviceState.Expired
        : DeviceState.Active;

    /// <summary>The query form of <see cref="StateAt"/> equal to <see cref="DeviceState.Active"/>.</summary>
    /// <param name="expiry">The limits at the moment the state is taken at</param>
    public static Expression<Func<PairedDevice, bool>> ActiveAt(DeviceExpiry expiry)
    {
        var idle = expiry.IdleCutoffUtc;
        var lifetime = expiry.LifetimeCutoffUtc;
        return device => device.RevokedUtc == null && (device.LastUsedUtc ?? device.CreatedUtc) > idle && device.CreatedUtc > lifetime;
    }

    public override string ToString() => nameof(PairedDevice);
}
