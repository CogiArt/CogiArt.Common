// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// One row of the device audit, in <c>device_event</c>: when, what, which device (id and the name it paired with, when there is one) and
/// the audit value of the client's address (<see cref="IpHash"/>: a keyed HMAC-SHA256 of the address key, see
/// <c>DeviceAddressPseudonym</c>; it tells "same network or not" and cannot be turned back into the address without the app's key ring). It never holds a pairing code, a token, a hash of either or a plain address.
/// The device id is a plain value without a foreign key, so the audit outlives swept devices and an owner reset.
/// </summary>
public class DeviceEvent
{
    public Guid Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    public DeviceEventKind Kind { get; set; }

    public Guid? DeviceId { get; set; }

    [MaxLength(DevicesFieldLimits.NameLength)]
    public string? DeviceName { get; set; }

    [MaxLength(DevicesFieldLimits.HashLength)]
    public string? IpHash { get; set; }

    public override string ToString() => nameof(DeviceEvent);
}
