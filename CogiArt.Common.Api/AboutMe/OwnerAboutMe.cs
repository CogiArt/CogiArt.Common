// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One row of <c>owner_about_me</c>: one field with a value, or the date of the last change.</summary>
public class OwnerAboutMe
{
    public string Field { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public DateTime UpdatedUtc { get; set; }
}
