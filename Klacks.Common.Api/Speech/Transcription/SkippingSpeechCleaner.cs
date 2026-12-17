// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Cleanup;

namespace Klacks.Common.Api.Speech.Transcription;

/// <summary>
/// A cleaner that never runs: every text answers <see cref="SpeechStepOutcome.Skipped"/>.
/// </summary>
public sealed class SkippingSpeechCleaner : ISpeechCleaner
{
    public Task<SpeechStepResult> CleanAsync(
        string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken cancellationToken) =>
        Task.FromResult(SpeechStepResult.Skipped);
}
