// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// Speaks one sentence with the local voice at the configured address (<see cref="LocalSpeechTarget"/>). With speech switched off
/// the result is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent, and so it is
/// <see cref="SpeechFailureKind.NoLocalService"/> for an app without a local speech service; without a stored row the local engine applies.
/// The switch for spoken replies does not matter here: it only decides whether the web UI reads answers by itself. The text is
/// prepared first (<see cref="SpokenTextPreparer"/>: markdown out, the app's filter applied); when nothing speakable is left nothing is
/// sent either and the result says so; a prepared text over <see cref="SpeechSynthesisRules.MaxPreparedChars"/> is refused as too
/// long. The voice that applies is used; a failure of the service passes through as its kind, explained by the state of the models
/// (<see cref="SpeechModelInstallStatus.Explain"/>). Nothing is asked before the voice is called (the list of models is the status
/// route's business). Every synthesis writes one duration line (<see cref="SpeechSynthesisDurationLog"/>). The text and the audio are
/// never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the voice of the local speech service</param>
/// <param name="models">Which speech models the service listed</param>
/// <param name="preparer">Makes the sentence ready for the voice</param>
/// <param name="logger">Receives the duration line</param>
/// <param name="time">Measures the synthesis</param>
public sealed class SpeechSynthesisService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalTtsClient client,
    SpeechModelInstallStatus models,
    SpokenTextPreparer preparer,
    ILogger<SpeechSynthesisService> logger,
    TimeProvider time)
{
    /// <param name="text">One sentence as the page shows it, at most <see cref="SpeechSynthesisRules.MaxTextChars"/> characters</param>
    /// <param name="language">The language of the text, one of <see cref="SpeechRules.Languages"/></param>
    /// <param name="cancellationToken">Cancels the work</param>
    public async Task<SpeechSynthesisResult> SynthesizeAsync(string text, string language, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return Logged(SpeechSynthesisResult.Failed(SpeechFailureKind.NotConfigured), TimeSpan.Zero, 0, settings.ReplyVoice);
        }

        if (!target.LocalAvailable)
        {
            return Logged(SpeechSynthesisResult.Failed(SpeechFailureKind.NoLocalService), TimeSpan.Zero, 0, settings.ReplyVoice);
        }

        var prepared = preparer.Prepare(text, language);
        if (prepared is null)
        {
            return Logged(SpeechSynthesisResult.NothingToSpeak(), TimeSpan.Zero, 0, settings.ReplyVoice);
        }

        if (prepared.Length > SpeechSynthesisRules.MaxPreparedChars)
        {
            return Logged(SpeechSynthesisResult.TooLong(), TimeSpan.Zero, prepared.Length, settings.ReplyVoice);
        }

        var started = time.GetTimestamp();
        var result = await client.SynthesizeAsync(target.Address, prepared, settings.ReplyVoice, language, cancellationToken);
        var elapsed = time.GetElapsedTime(started);
        if (result.Failure is { } kind)
        {
            result = result with { Failure = models.Explain(kind, SpeechModelIds.Voice) };
        }

        return Logged(result, elapsed, prepared.Length, settings.ReplyVoice);
    }

    private SpeechSynthesisResult Logged(SpeechSynthesisResult result, TimeSpan elapsed, int preparedChars, string voiceId)
    {
        SpeechSynthesisDurationLog.Write(
            logger, elapsed, preparedChars, result.Wav is { } wav ? WavHeaderRule.DurationSeconds(wav) : 0, OutcomeOf(result), voiceId);
        return result;
    }

    private static string OutcomeOf(SpeechSynthesisResult result) =>
        result.Failure is { } kind ? kind.ToString()
        : result.TextTooLong ? SpeechSynthesisDurationLog.TooLong
        : result.Wav is null ? SpeechSynthesisDurationLog.Nothing
        : SpeechSynthesisDurationLog.Ok;
}
