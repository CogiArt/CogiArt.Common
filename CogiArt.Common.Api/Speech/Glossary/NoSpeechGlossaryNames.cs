// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// The default name source of an app that offers no names of its own: always empty.
/// </summary>
public sealed class NoSpeechGlossaryNames : ISpeechGlossaryNameSource
{
    public Task<IReadOnlyList<string>> ListLocalModelNamesAsync(int maxSenderNames, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([]);
}
