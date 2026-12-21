// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// The optional cleanup of a dictated German text by the local cleanup service (OpenWhispr text edit 2B on llama.cpp): fillers,
/// repetitions and self-corrections out, punctuation in. It runs only when a cleanup address is configured
/// (<see cref="KcSpeechOptions.NormalizedCleanupUrl"/>; where that address may point is the app's rule), the speech is German and the
/// text is short enough for the guard (<see cref="SpeechCleanupGuard.CanJudge"/>, so a longer one is never sent); the text goes to that
/// service unmasked. Like every other model call it counts against the app's token budget (<see cref="ILlmUsageMeter"/>): the budget
/// is checked before with the estimate of the request plus the output cap of <see cref="SpeechOutputTokenCap"/> (a refusal skips the
/// call); a call that answered or ran into the time limit is charged with the tokens the service reported (an estimate when it
/// reported none), a call that failed without an answer or was cancelled by the caller is not. An answer is taken only when it passes
/// <see cref="SpeechCleanupGuard"/> with the terms of the name list. No service, another language, a text too long or the budget give
/// <see cref="SpeechStepOutcome.Skipped"/>; the time limit the caller gives <see cref="SpeechStepOutcome.TimedOut"/>; a failure or a
/// refusal of the guard <see cref="SpeechStepOutcome.Failed"/>; an equal answer <see cref="SpeechStepOutcome.Unchanged"/>. Whether a
/// call ran into the time limit goes to <see cref="SpeechCleanupSlownessTally"/>. The log names outcomes, the rule of a refusal and
/// counts only, never text.
/// </summary>
/// <param name="options">The configured cleanup address and model</param>
/// <param name="client">Talks to the cleanup service</param>
/// <param name="tally">Remembers the recent time-outs for the hint of the settings</param>
/// <param name="usage">Checks the budget and records the tokens</param>
/// <param name="time">Drives the time limit</param>
/// <param name="logger">Receives outcomes and counts only</param>
public sealed class SpeechCleaner(
    IOptions<CogiArtCommonOptions> options,
    ILocalCleanupClient client,
    SpeechCleanupSlownessTally tally,
    ILlmUsageMeter usage,
    TimeProvider time,
    ILogger<SpeechCleaner> logger) : ISpeechCleaner
{
    private const string NotConfigured = "no service";
    private const string OtherLanguage = "language";
    private const string Refused = "budget or usage refused";
    private const string Timeout = "time limit";
    private const string FailedOutcome = "failed";
    private const string Cleaned = "cleaned";
    private const string UnchangedOutcome = "unchanged";
    private const string TooLong = "too long";

    public async Task<SpeechStepResult> CleanAsync(
        string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken cancellationToken)
    {
        var speech = options.Value.Speech;
        if (speech.NormalizedCleanupUrl is not { } serviceUrl)
        {
            return Ended(NotConfigured, SpeechStepResult.Skipped);
        }

        if (!string.Equals(language, SpeechCleanupServiceLimits.Language, StringComparison.Ordinal))
        {
            return Ended(OtherLanguage, SpeechStepResult.Skipped);
        }

        if (!SpeechCleanupGuard.CanJudge(text))
        {
            return Ended(TooLong, SpeechStepResult.Skipped);
        }

        var request = SpeechCleanupPrompt.Build(speech.CleanupModel, text, terms);
        var requestChars = SpeechCleanupPrompt.CountChars(request);
        if (!await usage.MayCallAsync(UsageEstimate.Tokens(requestChars) + request.MaxTokens, cancellationToken))
        {
            return Ended(Refused, Step(null, SpeechStepOutcome.Skipped));
        }

        SpeechCleanupCompletion? completion = null;
        var timedOut = false;
        try
        {
            (completion, timedOut) = await CallAsync(serviceUrl, request, timeLimit, cancellationToken);
        }
        finally
        {
            if (timedOut || completion is { Content: not null } or { InputTokens: > 0 } or { OutputTokens: > 0 })
            {
                await RecordAsync(completion, requestChars);
            }
        }

        tally.Record(timedOut);
        if (completion?.Content is not { } content)
        {
            return timedOut ? Ended(Timeout, Step(null, SpeechStepOutcome.TimedOut)) : Ended(FailedOutcome, Step(null, SpeechStepOutcome.Failed));
        }

        var cleaned = TextSanitizer.CleanName(content, SpeechRules.MaxTextLength);
        var verdict = SpeechCleanupGuard.Judge(text, cleaned, terms);
        if (!verdict.Accepted)
        {
            logger.LogInformation("A speech cleanup was refused by rule {Rule}", verdict.Rule);
            return Step(null, SpeechStepOutcome.Failed);
        }

        return string.Equals(cleaned, text, StringComparison.Ordinal)
            ? Ended(UnchangedOutcome, Step(null, SpeechStepOutcome.Unchanged))
            : Ended(Cleaned, Step(cleaned, SpeechStepOutcome.Changed));

        SpeechStepResult Step(string? stepText, SpeechStepOutcome outcome) => new(stepText, outcome, speech.CleanupModel);
    }

    private async Task<(SpeechCleanupCompletion? Completion, bool TimedOut)> CallAsync(
        string serviceUrl, SpeechCleanupRequest request, TimeSpan timeLimit, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(timeLimit, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return (await client.CompleteAsync(serviceUrl, request, linked.Token), false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (null, true);
        }
    }

    private Task RecordAsync(SpeechCleanupCompletion? completion, int requestChars) =>
        completion is { InputTokens: > 0 } or { OutputTokens: > 0 }
            ? usage.RecordAsync(completion.InputTokens, completion.OutputTokens)
            : usage.RecordAsync(UsageEstimate.Tokens(requestChars), UsageEstimate.Tokens(completion?.Content?.Length ?? 0));

    private SpeechStepResult Ended(string outcome, SpeechStepResult result)
    {
        logger.LogInformation("A speech cleanup ended: {Outcome}, {Length} characters", outcome, result.Text?.Length ?? 0);
        return result;
    }
}
