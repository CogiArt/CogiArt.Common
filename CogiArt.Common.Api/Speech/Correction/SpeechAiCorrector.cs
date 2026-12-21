// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// The AI correction of a recognised text. It asks the app's model (<see cref="ISpeechCorrectionModelResolver"/>) with the correction
/// request (<see cref="SpeechCorrectionPrompt"/>) and takes an answer only when <see cref="SpeechCorrectionGuard"/> accepts it; masking,
/// names, budget, time limit, charging and the outcomes follow <see cref="SpeechModelStep"/>. The log names outcomes and counts only,
/// never text.
/// </summary>
/// <param name="resolver">Gives the app's model</param>
/// <param name="names">Reads the app's names, only for a model that masks nothing</param>
/// <param name="usage">Checks the budget and records the tokens</param>
/// <param name="time">Drives the time limit of the model call</param>
/// <param name="logger">Receives outcomes and counts only</param>
public sealed class SpeechAiCorrector(
    ISpeechCorrectionModelResolver resolver,
    ISpeechGlossaryNameSource names,
    ILlmUsageMeter usage,
    TimeProvider time,
    ILogger<SpeechAiCorrector> logger) : ISpeechAiCorrector
{
    private const string StepName = "speech correction";

    private readonly SpeechModelStep _step = new(
        names,
        usage,
        time,
        logger,
        StepName,
        SpeechCorrectionPrompt.Build,
        (text, answer, _, _) => SpeechCorrectionGuard.Accept(text, answer));

    public Task<SpeechStepResult> CorrectAsync(
        string text,
        string language,
        IReadOnlyList<string> terms,
        TimeSpan timeLimit,
        Action<string>? modelAsked,
        CancellationToken cancellationToken) =>
        _step.RunAsync(resolver.ResolveAsync, text, language, terms, timeLimit, modelAsked, cancellationToken);
}
