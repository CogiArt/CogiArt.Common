// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Devices.Store;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// One device as the owner's list shows it: names, platform, scope, the last four characters of its token, state, times, the address of
/// the last written use (or of the pairing) and the browser origin it is bound to; never the token or its hash.
/// </summary>
public sealed record DeviceSummary(
    Guid Id,
    string Name,
    string? Label,
    string? Os,
    string? Arch,
    string Scope,
    string DisplaySuffix,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DeviceState>))] DeviceState State,
    DateTime CreatedUtc,
    DateTime? LastUsedUtc,
    DateTime? RevokedUtc,
    string? LastSeenIp,
    string? Origin);
