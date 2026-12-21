// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Glossary;

/// <summary>
/// The names the app offers to the AI correction by itself, for a model that masks nothing only (never sent to a model whose session
/// masks text): for example the display names of accounts and the most frequent sender names of recent messages. The names are
/// untrusted text and are never used to rewrite a text without the model. The default <see cref="NoSpeechGlossaryNames"/> has none.
/// </summary>
public interface ISpeechGlossaryNameSource
{
    /// <param name="maxSenderNames">How many sender names at most, the most frequent first</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<IReadOnlyList<string>> ListLocalModelNamesAsync(int maxSenderNames, CancellationToken cancellationToken);
}
