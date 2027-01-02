// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One value of the section for replacing, as it travels. No record, so no text form holds the value.</summary>
internal sealed class AboutMeMaskEntry
{
    /// <summary>The name of a kind of <see cref="Llm.Masking.LlmMaskKind"/>.</summary>
    public string Kind { get; init; } = string.Empty;

    public string Value { get; init; } = string.Empty;
}
