// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>The table of the profile area and the id of its only row.</summary>
public static class ProfileTables
{
    public const string Profile = "owner_profile_setting";
    public const int SingleRowId = 1;
    public const string SingleRowName = "ck_owner_profile_setting_single_row";
    public static string SingleRow { get; } = $"id = {SingleRowId}";
}
