// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>The single row of <c>owner_profile_setting</c>.</summary>
public class OwnerProfile
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public byte[]? Picture { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
