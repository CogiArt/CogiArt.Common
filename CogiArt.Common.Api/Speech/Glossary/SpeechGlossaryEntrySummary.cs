// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// One entry of the owner in the name list, as stored (cleaned).
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Term">The name as it is written</param>
/// <param name="Mishearings">The ways the recognition mishears it</param>
/// <param name="Overridden">True while a linked app has the same term; its entry is used instead</param>
public sealed record SpeechGlossaryEntrySummary(Guid Id, string Term, IReadOnlyList<string> Mishearings, bool Overridden = false);
