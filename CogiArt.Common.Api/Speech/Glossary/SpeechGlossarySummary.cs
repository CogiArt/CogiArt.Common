// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// The name list as the settings page shows it: the built-in names (read only) and the owner's entries. The names an app hands over
/// through <see cref="ISpeechGlossaryNameSource"/> are not listed; they only help the AI correction.
/// </summary>
/// <param name="BuiltIn">The built-in names, ordered by term; empty when the app has none</param>
/// <param name="Own">The owner's entries, ordered by term</param>
/// <param name="Shared">The names taken from a linked app, ordered by term; read only here</param>
public sealed record SpeechGlossarySummary(IReadOnlyList<SpeechGlossaryBuiltInSummary> BuiltIn, IReadOnlyList<SpeechGlossaryEntrySummary> Own,
    IReadOnlyList<SpeechGlossaryBuiltInSummary> Shared);
