// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// What the owner's settings card needs to know about the Devices area.
/// </summary>
public sealed record DevicesSettingsSummary(
    string ServerOrigin,
    string? LinkScheme,
    IReadOnlyList<string> Scopes,
    string? DefaultScope,
    int PairingCodeLifetimeMinutes,
    int MaxActiveDevices,
    int IdleExpiryDays);
