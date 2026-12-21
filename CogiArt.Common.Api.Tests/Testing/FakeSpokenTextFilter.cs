// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Synthesis;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// An app's spoken-text filter for tests, as a pseudonymising app would register one: it replaces the token <see cref="Token"/> by
/// the withheld word and records every text and language it was given.
/// </summary>
/// <param name="withheld">The word that replaces the token</param>
internal sealed class FakeSpokenTextFilter(string withheld = FakeSpokenTextFilter.DefaultWithheld) : ISpokenTextFilter
{
    internal const string Token = "NAME-0001";
    internal const string DefaultWithheld = "unknown";
    internal const string LongWithheld = "withheld-name-unknown";

    /// <summary>Tokens up to the input limit; with <see cref="LongWithheld"/> the prepared text is beyond the prepared limit.</summary>
    internal static readonly string TextThatGrowsBeyondTheLimit =
        string.Concat(Enumerable.Repeat(Token + " ", SpeechSynthesisRules.MaxTextChars / (Token.Length + 1)));

    /// <summary>The length of <see cref="TextThatGrowsBeyondTheLimit"/> once prepared with <see cref="LongWithheld"/>.</summary>
    internal static int GrownLength =>
        (SpeechSynthesisRules.MaxTextChars / (Token.Length + 1) * (LongWithheld.Length + 1)) - 1;

    private readonly Lock _gate = new();
    private readonly List<(string Text, string Language)> _inputs = [];

    internal IReadOnlyList<(string Text, string Language)> Inputs
    {
        get
        {
            lock (_gate)
            {
                return [.. _inputs];
            }
        }
    }

    public string Filter(string text, string language)
    {
        lock (_gate)
        {
            _inputs.Add((text, language));
        }

        return text.Replace(Token, withheld, StringComparison.Ordinal);
    }
}
