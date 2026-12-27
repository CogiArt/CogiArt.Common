// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// One row of <c>owner_about_me</c>: one fact. A kind with a single value uses its key as the id, so the table holds it once.
/// One further row without a kind holds nothing but the date of the last change.
/// </summary>
public class OwnerAboutMe
{
    public string Id { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    /// <summary>A short label of the owner's choice, empty for none.</summary>
    public string Label { get; set; } = string.Empty;

    public DateTime ChangedUtc { get; set; }

    public string Origin { get; set; } = string.Empty;
}
