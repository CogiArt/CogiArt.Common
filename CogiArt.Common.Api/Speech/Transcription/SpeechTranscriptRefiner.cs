// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// Improves a recognised text in up to three steps. First the name list, always and at no cost: the owner's entries (they win over a
/// built-in mishearing) and the built-in rules of <see cref="KcSpeechOptions.BuiltInGlossary"/> rewrite known mishearings as whole words
/// (<see cref="SpeechGlossaryApplier"/>). Then, only when the caller asks for it, the local cleanup (<see cref="ISpeechCleaner"/>): when
/// it changes the text, that text is the result, the text before it goes along, and the AI correction does not run on top. Otherwise
/// the AI correction runs when it is asked for (<see cref="ISpeechAiCorrector"/>). Cleanup and correction share one time budget of
/// <see cref="SpeechPostProcessingLimits.Deadline"/>, counted from the end of the name list: the cleanup gets all of it, the correction
/// what is left, and is not started when less than <see cref="SpeechPostProcessingLimits.MinCorrection"/> is left. Each step gets the
/// caller's token and its limit, so it can tell its own time-out (and tally and charge it) from a cancellation of the caller; the
/// refiner stops waiting at the same limit, so a step that ignores its limit cannot pass the deadline; the corrector reports the model it
/// asks before the call, so a correction cut off that way still names its model in <see cref="RefinedTranscript.CorrectionModelId"/>. Whatever fails, the text of the name list stays (the recognised text when the
/// name list itself fails), and <see cref="RefinedTranscript.Correction"/> says what came of it (<see cref="SpeechCorrectionOutcomes"/>).
/// Only the type of an exception is logged, never text. With <see cref="SpeechPostProcessingMode.Merged"/>
/// (<see cref="KcSpeechOptions.PostProcessing"/>) the cleanup and the correction are replaced by one merged step
/// (<see cref="ISpeechPostProcessor"/>), started by the correction wish alone and given the whole deadline; a text it changed is the
/// result with the text of the name list as the text before it, and its time and model are reported as those of the correction.
/// </summary>
/// <param name="glossary">Reads the owner's entries</param>
/// <param name="options">Supplies the built-in rules of the name list</param>
/// <param name="cleaner">Asks the local cleanup service</param>
/// <param name="corrector">Asks the app's correction model</param>
/// <param name="postProcessor">Asks the model of the merged post-processing</param>
/// <param name="logger">Receives the type of an exception of a step, never text</param>
/// <param name="time">Measures the steps and their shared budget</param>
/// <param name="linked">The names taken from a linked app</param>
public sealed class SpeechTranscriptRefiner(
    ISpeechGlossaryRepository glossary,
    IOptions<CogiArtCommonOptions> options,
    ISpeechCleaner cleaner,
    ISpeechAiCorrector corrector,
    ISpeechPostProcessor postProcessor,
    ILogger<SpeechTranscriptRefiner> logger,
    TimeProvider time,
    SharedGlossaryReader linked) : ISpeechTranscriptRefiner
{
    private const string StepCleanup = "cleanup";
    private const string StepCorrection = "AI correction";
    private const string StepPostProcess = "post-processing";

    public async Task<RefinedTranscript> RefineAsync(string text, string language, bool correct, bool cleanup, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new RefinedTranscript(text, null, SpeechCorrectionOutcomes.Skipped);
        }

        var builtIn = options.Value.Speech.BuiltInGlossary;
        IReadOnlyList<SpeechGlossaryEntry> own;
        string named;
        try
        {
            own = await linked.MergeAsync(await glossary.ListAsync(cancellationToken), cancellationToken);
            var rules = own.Select(entry => new SpeechGlossaryRule(entry.Term, entry.Mishearings)).Concat(builtIn);
            named = SpeechGlossaryApplier.Apply(text, language, rules);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The name list of a recognised text failed: {ExceptionType}", exception.GetType().Name);
            return new RefinedTranscript(text, null, SpeechCorrectionOutcomes.UncorrectedError);
        }

        if (!correct && !cleanup)
        {
            return new RefinedTranscript(named, null, SpeechCorrectionOutcomes.Skipped);
        }

        var terms = own.Select(entry => entry.Term)
            .Concat(builtIn.Select(rule => rule.Term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (options.Value.Speech.PostProcessing == SpeechPostProcessingMode.Merged)
        {
            return correct
                ? await PostProcessAsync(named, language, terms, cancellationToken)
                : new RefinedTranscript(named, null, SpeechCorrectionOutcomes.Skipped);
        }

        var started = time.GetTimestamp();
        var cleanupResult = SpeechStepResult.Skipped;
        var cleanupTime = TimeSpan.Zero;
        if (cleanup)
        {
            cleanupResult = await RunAsync(
                (limit, token) => cleaner.CleanAsync(named, language, terms, limit, token),
                SpeechPostProcessingLimits.Deadline,
                StepCleanup,
                cancellationToken);
            cleanupTime = time.GetElapsedTime(started);
            if (cleanupResult is { Outcome: SpeechStepOutcome.Changed, Text: { } cleaned })
            {
                return new RefinedTranscript(
                    cleaned, string.Equals(cleaned, named, StringComparison.Ordinal) ? null : named, SpeechCorrectionOutcomes.Corrected, cleanupTime);
            }
        }

        var correctionResult = SpeechStepResult.Skipped;
        var correctionTime = TimeSpan.Zero;
        string? askedModelId = null;
        if (correct)
        {
            var left = SpeechPostProcessingLimits.Deadline - time.GetElapsedTime(started);
            if (left < SpeechPostProcessingLimits.MinCorrection)
            {
                correctionResult = SpeechStepResult.TimedOut;
            }
            else
            {
                var correctionStarted = time.GetTimestamp();
                correctionResult = await RunAsync(
                    (limit, token) => corrector.CorrectAsync(named, language, terms, limit, modelId => askedModelId = modelId, token),
                    left,
                    StepCorrection,
                    cancellationToken);
                correctionTime = time.GetElapsedTime(correctionStarted);
            }
        }

        var corrected = correctionResult is { Outcome: SpeechStepOutcome.Changed, Text: { } fixedText } ? fixedText : named;
        return new RefinedTranscript(
            corrected, null, Outcome(cleanupResult, correctionResult), cleanupTime, correctionTime, correctionResult.ModelId ?? askedModelId);
    }

    private async Task<RefinedTranscript> PostProcessAsync(
        string named, string language, IReadOnlyList<string> terms, CancellationToken cancellationToken)
    {
        string? askedModelId = null;
        var started = time.GetTimestamp();
        var result = await RunAsync(
            (limit, token) => postProcessor.PostProcessAsync(named, language, terms, limit, modelId => askedModelId = modelId, token),
            SpeechPostProcessingLimits.Deadline,
            StepPostProcess,
            cancellationToken);
        var elapsed = time.GetElapsedTime(started);
        var changed = result is { Outcome: SpeechStepOutcome.Changed, Text: { } processed } ? processed : null;
        return new RefinedTranscript(
            changed ?? named,
            changed is null || string.Equals(changed, named, StringComparison.Ordinal) ? null : named,
            Outcome(SpeechStepResult.Skipped, result),
            TimeSpan.Zero,
            elapsed,
            result.ModelId ?? askedModelId);
    }

    private static string Outcome(SpeechStepResult cleanup, SpeechStepResult correction)
    {
        SpeechStepOutcome[] outcomes = [cleanup.Outcome, correction.Outcome];
        if (outcomes.Any(outcome => outcome is SpeechStepOutcome.Changed or SpeechStepOutcome.Unchanged))
        {
            return SpeechCorrectionOutcomes.Corrected;
        }

        if (outcomes.Contains(SpeechStepOutcome.TimedOut))
        {
            return SpeechCorrectionOutcomes.UncorrectedTimeout;
        }

        return outcomes.Contains(SpeechStepOutcome.Failed) ? SpeechCorrectionOutcomes.UncorrectedError : SpeechCorrectionOutcomes.Skipped;
    }

    private async Task<SpeechStepResult> RunAsync(
        Func<TimeSpan, CancellationToken, Task<SpeechStepResult>> step, TimeSpan limit, string name, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(limit, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            return await step(limit, cancellationToken).WaitAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The {Step} of a recognised text ran out of time", name);
            return SpeechStepResult.TimedOut;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The {Step} of a recognised text failed: {ExceptionType}", name, exception.GetType().Name);
            return SpeechStepResult.Failed;
        }
    }
}
