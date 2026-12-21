// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Devices.Store;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// One row of the device audit as the owner reads it: the address only as <see cref="DeviceEventAddress"/> against the device's last
/// address (null without an address, without a device or when the device is gone), never the stored value.
/// </summary>
public sealed record DeviceEventSummary(Guid Id, DateTime OccurredUtc, [property: JsonConverter(typeof(JsonStringEnumConverter<DeviceEventKind>))] DeviceEventKind Kind, Guid? DeviceId, string? DeviceName,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DeviceEventAddress>))] DeviceEventAddress? Address);
