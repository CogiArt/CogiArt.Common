// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// The state of the owner's pairing code as the dialog sees it; never the code or its hash.
/// </summary>
/// <param name="State">Where the code stands</param>
/// <param name="ExpiresUtc">When it stops working; null without a code</param>
/// <param name="DeviceId">The device made from it, once paired</param>
public sealed record PairingCodeStatus(
    [property: JsonConverter(typeof(JsonStringEnumConverter<PairingCodeState>))] PairingCodeState State, DateTime? ExpiresUtc, Guid? DeviceId);
