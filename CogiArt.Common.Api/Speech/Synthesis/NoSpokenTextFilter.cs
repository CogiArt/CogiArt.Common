// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// The spoken-text filter of an app that has nothing to withhold: the text stays as it is.
/// </summary>
public sealed class NoSpokenTextFilter : ISpokenTextFilter
{
    public string Filter(string text, string language) => text;
}
