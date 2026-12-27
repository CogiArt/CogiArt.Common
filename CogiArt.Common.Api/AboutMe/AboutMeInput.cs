// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One field to keep; an empty value deletes it. No record, so no text form holds the value.</summary>
public sealed class AboutMeInput
{
    public string? Key { get; init; }

    public string? Value { get; init; }
}
