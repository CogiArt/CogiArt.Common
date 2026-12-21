// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Auth;

/// <summary>
/// Marks a route that a paired device calls with its token (set by <see cref="KcDeviceEndpoints.RequireDevice{TBuilder}"/>). Only on
/// such a route does the device scheme read the <c>Authorization</c> header. <see cref="Scope"/> is the scope a device must hold; null
/// on the library's own self routes, which every device may call.
/// </summary>
/// <param name="scope">The scope the route needs, or null for any scope</param>
public sealed class KcDeviceEndpointMetadata(string? scope)
{
    public string? Scope { get; } = scope;
}
