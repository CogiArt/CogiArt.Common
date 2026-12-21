// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// One language-model step over a recognised text, shared by the AI correction and the merged post-processing; they differ only in
/// their request and in the rule that accepts an answer. The step asks the model the caller resolves, which masks the text when it
/// must (<see cref="ISpeechCorrectionModel.MasksText"/>); the names of the app's name source go along only when nothing is masked, and
/// a term goes along only when the model may carry it. No model or a budget that does not fit (<see cref="ILlmUsageMeter"/>) is
/// <see cref="SpeechStepOutcome.Skipped"/>; the time limit is <see cref="SpeechStepOutcome.TimedOut"/>; a failure, an answer that is
/// empty, cut off, only thinking, still holds a trace of the masking or is refused by the accepting rule is
/// <see cref="SpeechStepOutcome.Failed"/>. An accepted answer equal to the text is <see cref="SpeechStepOutcome.Unchanged"/>, another
/// one <see cref="SpeechStepOutcome.Changed"/>. The budget is checked with the estimate of the request plus its output cap, and the
/// tokens of every call that was made are recorded, whatever came of it. The log names the step, outcomes and counts only, never text.
/// </summary>
/// <param name="names">Reads the app's names, only for a model that masks nothing</param>
/// <param name="usage">Checks the budget and records the tokens</param>
/// <param name="time">Drives the time limit of the model call</param>
/// <param name="logger">Receives outcomes and counts only</param>
/// <param name="stepName">The name of the step in the log</param>
/// <param name="build">Builds the request from the language, the (masked) text and the terms that may reach the model</param>
/// <param name="accept">Decides whether the cleaned answer may replace the text: the text, the answer, the language and the terms sent</param>
internal sealed class SpeechModelStep(
    ISpeechGlossaryNameSource names,
    ILlmUsageMeter usage,
    TimeProvider time,
    ILogger logger,
    string stepName,
    Func<string, string, IReadOnlyList<string>, SpeechCorrectionRequest> build,
    Func<string, string, string, IReadOnlyList<string>, bool> accept)
{
    private const string NoModel = "no model";
    private const string Refused = "budget or usage refused";
    private const string Timeout = "time limit";
    private const string FailedOutcome = "failed";
    private const string Rejected = "rejected";
    private const string Corrected = "corrected";
    private const string UnchangedOutcome = "unchanged";

    internal async Task<SpeechStepResult> RunAsync(
        Func<CancellationToken, Task<ISpeechCorrectionModel?>> resolve,
        string text,
        string language,
        IReadOnlyList<string> terms,
        TimeSpan timeLimit,
        Action<string>? modelAsked,
        CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(timeLimit, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        string? askedModelId = null;
        try
        {
            return await RunWithinAsync(
                resolve,
                text,
                language,
                terms,
                modelId =>
                {
                    askedModelId = modelId;
                    modelAsked?.Invoke(modelId);
                },
                linked.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return Ended(Timeout, new SpeechStepResult(null, SpeechStepOutcome.TimedOut, askedModelId));
        }
    }

    private async Task<SpeechStepResult> RunWithinAsync(
        Func<CancellationToken, Task<ISpeechCorrectionModel?>> resolve,
        string text,
        string language,
        IReadOnlyList<string> terms,
        Action<string> modelAsked,
        CancellationToken cancellationToken)
    {
        var model = await ResolveAsync(resolve, cancellationToken);
        if (model is null)
        {
            return Ended(NoModel, SpeechStepResult.Skipped);
        }

        modelAsked(model.ModelId);

        IReadOnlyList<string> offered = model.MasksText
            ? terms
            : [.. terms, .. await names.ListLocalModelNamesAsync(SpeechGlossaryLimits.MaxSenderNames, cancellationToken)];
        var sent = ModelSafeTerms(model, offered);
        var request = build(language, model.Mask(text), sent);
        var requestChars = SpeechCorrectionPrompt.CountChars(request);
        if (!await usage.MayCallAsync(UsageEstimate.Tokens(requestChars) + request.MaxOutputTokens, cancellationToken))
        {
            return Ended(Refused, new SpeechStepResult(null, SpeechStepOutcome.Skipped, model.ModelId));
        }

        SpeechCorrectionAnswer? answer = null;
        try
        {
            answer = await model.CompleteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model call of a {Step} failed: {ExceptionType}", stepName, exception.GetType().Name);
        }
        finally
        {
            await RecordAsync(answer, requestChars);
        }

        if (answer is null)
        {
            return Ended(FailedOutcome, new SpeechStepResult(null, SpeechStepOutcome.Failed, model.ModelId));
        }

        var accepted = Judge(model, text, language, sent, answer);
        if (accepted is null)
        {
            return Ended(Rejected, new SpeechStepResult(null, SpeechStepOutcome.Failed, model.ModelId));
        }

        return string.Equals(accepted, text, StringComparison.Ordinal)
            ? Ended(UnchangedOutcome, new SpeechStepResult(null, SpeechStepOutcome.Unchanged, model.ModelId))
            : Ended(Corrected, new SpeechStepResult(accepted, SpeechStepOutcome.Changed, model.ModelId));
    }

    private async Task<ISpeechCorrectionModel?> ResolveAsync(
        Func<CancellationToken, Task<ISpeechCorrectionModel?>> resolve, CancellationToken cancellationToken)
    {
        try
        {
            return await resolve(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The model of a {Step} could not be resolved: {ExceptionType}", stepName, exception.GetType().Name);
            return null;
        }
    }

    private static List<string> ModelSafeTerms(ISpeechCorrectionModel model, IReadOnlyList<string> terms)
    {
        var sent = new List<string>();
        var chars = 0;
        foreach (var term in terms
            .Select(term => TextSanitizer.CleanName(term, SpeechGlossaryLimits.MaxTermLength))
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (sent.Count >= SpeechCorrectionLimits.MaxTerms || chars + term.Length > SpeechCorrectionLimits.MaxTermChars)
            {
                break;
            }

            if (model.MayCarry(term))
            {
                sent.Add(term);
                chars += term.Length;
            }
        }

        return sent;
    }

    private Task RecordAsync(SpeechCorrectionAnswer? answer, int requestChars) =>
        answer is { InputTokens: > 0 } or { OutputTokens: > 0 }
            ? usage.RecordAsync(answer.InputTokens, answer.OutputTokens)
            : usage.RecordAsync(UsageEstimate.Tokens(requestChars), UsageEstimate.Tokens(answer?.Content?.Length ?? 0));

    private string? Judge(ISpeechCorrectionModel model, string text, string language, IReadOnlyList<string> terms, SpeechCorrectionAnswer answer)
    {
        if (!answer.Success || answer.ReasoningOnly || answer.Truncated || string.IsNullOrWhiteSpace(answer.Content))
        {
            return null;
        }

        var corrected = TextSanitizer.CleanName(answer.Content, SpeechRules.MaxTextLength);
        if (model.HasLeftover(corrected))
        {
            return null;
        }

        return accept(text, corrected, language, terms) ? corrected : null;
    }

    private SpeechStepResult Ended(string outcome, SpeechStepResult result)
    {
        logger.LogInformation("A {Step} ended: {Outcome}, {Length} characters", stepName, outcome, result.Text?.Length ?? 0);
        return result;
    }
}
