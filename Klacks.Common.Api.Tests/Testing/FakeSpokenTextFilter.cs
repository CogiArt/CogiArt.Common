// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Synthesis;

namespace Klacks.Common.Api.Tests.Testing;

/// <summary>
/// An app's spoken-text filter for tests, as a pseudonymising app would register one: it replaces the token <see cref="Token"/> by
/// the withheld word and records every text and language it was given.
/// </summary>
/// <param name="withheld">The word that replaces the token</param>
internal sealed class FakeSpokenTextFilter(string withheld = FakeSpokenTextFilter.DefaultWithheld) : ISpokenTextFilter
{
    internal const string Token = "NAME-0001";
    internal const string DefaultWithheld = "unknown";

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
