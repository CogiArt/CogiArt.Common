// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// The merged post-processing of a recognised text: one call of the model of <see cref="ISpeechPostProcessModelResolver"/> with
/// <see cref="SpeechPostProcessPrompt"/> (fillers out, mishearings and names fixed, temperature 0, the output cap of the correction);
/// an answer is taken only when <see cref="SpeechPostProcessGuard"/> accepts it. Without a model it is skipped and never asks another
/// model. Masking, names, budget, time limit, charging and the outcomes follow <see cref="SpeechModelStep"/>; the log names outcomes and
/// counts only, never text.
/// </summary>
/// <param name="resolver">Gives the model of the post-processing</param>
/// <param name="names">Reads the app's names, only for a model that masks nothing</param>
/// <param name="usage">Checks the budget and records the tokens</param>
/// <param name="time">Drives the time limit of the model call</param>
/// <param name="logger">Receives outcomes and counts only</param>
public sealed class SpeechPostProcessor(
    ISpeechPostProcessModelResolver resolver,
    ISpeechGlossaryNameSource names,
    ILlmUsageMeter usage,
    TimeProvider time,
    ILogger<SpeechPostProcessor> logger) : ISpeechPostProcessor
{
    private const string StepName = "speech post-processing";

    private readonly SpeechModelStep _step = new(
        names, usage, time, logger, StepName, SpeechPostProcessPrompt.Build, SpeechPostProcessGuard.Accept);

    public Task<SpeechStepResult> PostProcessAsync(
        string text,
        string language,
        IReadOnlyList<string> terms,
        TimeSpan timeLimit,
        Action<string>? modelAsked,
        CancellationToken cancellationToken) =>
        _step.RunAsync(resolver.ResolveAsync, text, language, terms, timeLimit, modelAsked, cancellationToken);
}
