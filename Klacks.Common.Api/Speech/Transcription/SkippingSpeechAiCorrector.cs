// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Correction;

namespace Klacks.Common.Api.Speech.Transcription;

/// <summary>
/// A corrector that never runs: every text answers <see cref="SpeechStepOutcome.Skipped"/>.
/// </summary>
public sealed class SkippingSpeechAiCorrector : ISpeechAiCorrector
{
    public Task<SpeechStepResult> CorrectAsync(
        string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken cancellationToken) =>
        Task.FromResult(SpeechStepResult.Skipped);
}
