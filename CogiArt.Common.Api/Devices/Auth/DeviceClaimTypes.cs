// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// The claims a device sign-in carries: the device, its owner and its scope.
/// </summary>
public static class DeviceClaimTypes
{
    public const string DeviceId = "cogiart-common:device:id";
    public const string OwnerId = "cogiart-common:device:owner-id";
    public const string Scope = "cogiart-common:device:scope";
    public const string DeviceIdFormat = "D";
}
