// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Devices.Auth;

/// <summary>
/// The names of the device token sign-in: the scheme, the bearer word of the <c>Authorization</c> header and the cache rule of every
/// device answer.
/// </summary>
public static class KcDevicesAuthentication
{
    public const string SchemeName = "KlacksCommonDevice";
    public const string BearerScheme = "Bearer";
    public const string NoStore = "no-store";
}
