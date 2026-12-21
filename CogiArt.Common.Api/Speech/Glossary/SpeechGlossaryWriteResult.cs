// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// The outcome of a change of the name list and, when it was saved, the stored entry.
/// </summary>
/// <param name="Outcome">How the change ended</param>
/// <param name="Entry">The stored entry; null unless saved</param>
public sealed record SpeechGlossaryWriteResult(SpeechGlossaryWriteOutcome Outcome, SpeechGlossaryEntrySummary? Entry = null);
