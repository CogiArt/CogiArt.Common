// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core.Tokens;

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// The column lengths of the Devices tables (the reference app's <c>vault_device</c> lengths where it has the column): the client's own
/// name of the device, the owner's label, a platform word, a lower-hex SHA-256, the shown token suffix, a scope, a bound origin and a
/// client address; plus the largest body of a Devices request.
/// </summary>
public static class DevicesFieldLimits
{
    public const int NameLength = 60;
    public const int LabelLength = 40;
    public const int PlatformLength = 16;
    public const int HashLength = 64;
    public const int DisplaySuffixLength = KcTokenGenerator.DisplaySuffixLength;
    public const int ScopeLength = 50;
    public const int OriginLength = 100;
    public const int IpAddressLength = AuthFieldLimits.IpAddressLength;
    public const int MaxBodyBytes = 16 * 1024;
}
