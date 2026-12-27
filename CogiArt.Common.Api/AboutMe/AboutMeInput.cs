// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// One fact to keep; an empty value deletes it. The id names one row of a kind that has several. No record, so no text form
/// holds the value.
/// </summary>
public sealed class AboutMeInput
{
    public string? Key { get; init; }

    public string? Id { get; init; }

    public string? Value { get; init; }

    /// <summary>Only for a kind whose rows carry a label.</summary>
    public string? Label { get; init; }
}
