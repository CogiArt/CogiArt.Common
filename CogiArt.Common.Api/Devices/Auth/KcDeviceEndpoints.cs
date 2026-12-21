// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// Opens an app route to paired devices: <see cref="RequireDevice{TBuilder}"/> marks the route for the device scheme, pins it to that
/// scheme alone and requires the given scope. A device without the scope gets 403, a request without a valid device token 401. Read the
/// caller with <see cref="KcDeviceCallerReader.Read"/>. A device route never carries the owner's cookie rules (the Devices guards refuse
/// a route that has both).
/// </summary>
public static class KcDeviceEndpoints
{
    public const string MissingScopeMessage = "A device route needs the scope a device must hold.";

    /// <param name="builder">The route (or group) devices may call</param>
    /// <param name="scope">The scope a device must hold; one of <see cref="KcDevicesOptions.Scopes"/></param>
    public static TBuilder RequireDevice<TBuilder>(this TBuilder builder, string scope)
        where TBuilder : IEndpointConventionBuilder
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentException(MissingScopeMessage, nameof(scope));
        }

        return Pinned(builder, scope);
    }

    /// <summary>The library's self routes: any active device, whatever its scope.</summary>
    internal static TBuilder RequireAnyDevice<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder => Pinned(builder, null);

    private static TBuilder Pinned<TBuilder>(TBuilder builder, string? scope)
        where TBuilder : IEndpointConventionBuilder
    {
        var policy = new AuthorizationPolicyBuilder(KcDevicesAuthentication.SchemeName).RequireAuthenticatedUser();
        if (scope is not null)
        {
            policy.RequireClaim(DeviceClaimTypes.Scope, scope);
        }

        return builder
            .WithMetadata(new KcDeviceEndpointMetadata(scope))
            .WithMetadata(new AuthorizeAttribute { AuthenticationSchemes = KcDevicesAuthentication.SchemeName })
            .RequireAuthorization(policy.Build());
    }
}
