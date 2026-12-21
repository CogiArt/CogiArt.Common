// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// One name the app knows by itself (from <see cref="KcSpeechOptions.BuiltInGlossary"/>), with its mishearings of every language.
/// </summary>
/// <param name="Term">The name as it is written</param>
/// <param name="Mishearings">The ways the recognition mishears it</param>
public sealed record SpeechGlossaryBuiltInSummary(string Term, IReadOnlyList<string> Mishearings);
