// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The names of the link token sign-in: its own scheme, accepted on the section route only, never the app's default.
/// </summary>
public static class KcAppLinkAuthentication
{
    public const string SchemeName = "CogiArtCommonAppLinkToken";
    public const string PolicyName = "CogiArtCommonAppLinkTokenPolicy";
    public const string BearerScheme = "Bearer";
    public const string NoStore = "no-store";
    public const string LinkIdClaim = "kc_app_link_id";
}
