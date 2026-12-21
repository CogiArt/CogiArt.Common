// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Claims;
using CogiArt.Common.Api.Devices.Store;

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// Builds the principal of a device sign-in and reads it back: only an authenticated identity of the device scheme counts, so a cookie
/// or MCP principal is never taken for a device.
/// </summary>
public static class KcDeviceCallerReader
{
    /// <param name="device">The active device the request signed in as</param>
    internal static ClaimsPrincipal Create(PairedDevice device) =>
        new(new ClaimsIdentity(
            [
                new Claim(DeviceClaimTypes.DeviceId, device.Id.ToString(DeviceClaimTypes.DeviceIdFormat, CultureInfo.InvariantCulture)),
                new Claim(DeviceClaimTypes.OwnerId, device.OwnerId.ToString(CultureInfo.InvariantCulture)),
                new Claim(DeviceClaimTypes.Scope, device.Scope),
            ],
            KcDevicesAuthentication.SchemeName));

    /// <param name="user">The principal of the request</param>
    /// <returns>The device, or null when the request did not sign in as one</returns>
    public static KcDeviceCaller? Read(ClaimsPrincipal? user)
    {
        if (user?.Identities.FirstOrDefault(identity =>
                identity is { IsAuthenticated: true, AuthenticationType: KcDevicesAuthentication.SchemeName }) is not { } identity
            || !Guid.TryParseExact(identity.FindFirst(DeviceClaimTypes.DeviceId)?.Value, DeviceClaimTypes.DeviceIdFormat, out var deviceId)
            || !int.TryParse(identity.FindFirst(DeviceClaimTypes.OwnerId)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var ownerId)
            || identity.FindFirst(DeviceClaimTypes.Scope)?.Value is not { } scope)
        {
            return null;
        }

        return new KcDeviceCaller(deviceId, ownerId, scope);
    }
}
