// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Common.Api.Devices.Store;

/// <summary>
/// One row of the device audit, in <c>device_event</c>: when, what, which device (id and the name it paired with, when there is one) and
/// the lower-hex SHA-256 of the client's address key (<see cref="IpHash"/>, a pseudonym: it tells "same network or not", it does not
/// hide an IPv4 address from someone who tries them all). It never holds a pairing code, a token, a hash of either or a plain address.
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
