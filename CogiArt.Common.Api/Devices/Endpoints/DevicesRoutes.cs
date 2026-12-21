// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// The routes of the Devices area: the owner's settings, list, device, pairing code and audit routes, the anonymous pairing call and
/// the device's own self route.
/// </summary>
public static class DevicesRoutes
{
    public const string Settings = "api/devices/settings";
    public const string Devices = "api/devices";
    public const string Device = "api/devices/{deviceId:guid}";
    public const string PairingCode = "api/devices/pairing-code";
    public const string Events = "api/devices/events";
    public const string Pair = "api/devices/pair";
    public const string Self = "api/devices/self";
}
