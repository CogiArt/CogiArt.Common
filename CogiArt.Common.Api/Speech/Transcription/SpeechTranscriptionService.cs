// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// Turns one recording into text with the local speech service at the configured address (<see cref="LocalSpeechTarget"/>). With
/// speech switched off the result is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is sent; without a stored row the
/// local engine applies. The chosen recognition model is used once it is listed by the service, Parakeet until then
/// (<see cref="SpeechModelInstallStatus.RecognitionModelFor"/>). A chosen cloud model sends the recording to its provider and to
/// nobody else: it never falls back to the local service, nor the local service to the cloud. A caller that allows only the
/// configured service gets <see cref="SpeechFailureKind.LocalOnly"/> with a cloud model, and nothing is sent. Without a local speech service the
/// chosen cloud model is used. The text that comes back is cleaned like
/// an untrusted name (<see cref="TextSanitizer.CleanName"/>) and cut to <see cref="SpeechRules.MaxTextLength"/>, with Cyrillic and
/// Greek letters written in Latin ones for a language of Latin script (<see cref="LatinScriptSpeechRule"/>), then improved by the
/// name list and, when the caller asks for it (the input bar, never the microphone test), by the local cleanup and the AI correction,
/// each only while the owner's switch of it is on (<see cref="ISpeechTranscriptRefiner"/>); when the cleanup changed the text, the
/// text before it is answered as well, cleaned the same way; a failure of the service passes through as its kind, explained by the
/// state of the models (<see cref="SpeechModelInstallStatus.Explain"/>). Every transcription writes one duration line
/// (<see cref="SpeechDurationLog"/>). The audio is never stored or logged.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="cloudProviders">Says whether the provider of a chosen cloud model can be used</param>
/// <param name="cloudClient">Talks to the cloud provider</param>
/// <param name="models">Which speech models the service listed</param>
/// <param name="refiner">Applies the name list, the cleanup and the AI correction</param>
/// <param name="logger">Receives the duration line</param>
/// <param name="time">Measures the recognition</param>
public sealed class SpeechTranscriptionService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSttClient client,
    CloudSpeechProviders cloudProviders,
    ICloudSttClient cloudClient,
    SpeechModelInstallStatus models,
    ISpeechTranscriptRefiner refiner,
    ILogger<SpeechTranscriptionService> logger,
    TimeProvider time)
{
    /// <param name="wav">The checked recording</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="correct">True when the caller asks for the cleanup and the AI correction (the input bar); false for the
    /// microphone test</param>
    /// <param name="localOnly">True when the recording must not go to a cloud model (the conversation mode)</param>
    /// <param name="cancellationToken">Cancels the work</param>
    public async Task<SpeechTranscriptionResult> TranscribeAsync(byte[] wav, string language, bool correct, bool localOnly, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.NotConfigured);
        }

        var recognitionModel = settings.RecognitionModel;
        var cloudModel = CloudSpeechModels.Find(recognitionModel);
        if (localOnly && cloudModel is not null)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.LocalOnly);
        }

        var audioSeconds = WavHeaderRule.DurationSeconds(wav);
        var started = time.GetTimestamp();
        var modelId = cloudModel?.Id ?? models.RecognitionModelFor(recognitionModel);
        var result = cloudModel is not null
            ? await TranscribeInCloudAsync(cloudModel, wav, language, cancellationToken)
            : await TranscribeLocallyAsync(modelId, wav, language, cancellationToken);
        var transcribeTime = time.GetElapsedTime(started);
        if (result.Failure is { } failure)
        {
            SpeechDurationLog.Write(logger, transcribeTime, null, audioSeconds, failure.ToString(), modelId);
            return result;
        }

        var spoken = ShortAnswerRule.Apply(LatinScriptSpeechRule.Apply(result.Text ?? string.Empty, language), language);
        var cleaned = TextSanitizer.CleanName(spoken, SpeechRules.MaxTextLength);
        var refined = await refiner.RefineAsync(
            cleaned, language, correct && settings.AiCorrection, correct && settings.Cleanup, cancellationToken);
        var text = TextSanitizer.CleanName(refined.Text, SpeechRules.MaxTextLength);
        var beforeCleanup = refined.BeforeCleanup is { } before ? TextSanitizer.CleanName(before, SpeechRules.MaxTextLength) : null;
        SpeechDurationLog.Write(logger, transcribeTime, refined, audioSeconds, SpeechDurationLog.Ok, modelId);
        return SpeechTranscriptionResult.Transcribed(
            text, string.Equals(beforeCleanup, text, StringComparison.Ordinal) ? null : beforeCleanup, refined.Correction);
    }

    private async Task<SpeechTranscriptionResult> TranscribeInCloudAsync(
        CloudSpeechModel model, byte[] wav, string language, CancellationToken cancellationToken) =>
        await cloudProviders.FindUsableAsync(model, cancellationToken)
            ? await cloudClient.TranscribeAsync(model.ProviderId, model, wav, language, cancellationToken)
            : SpeechTranscriptionResult.Failed(SpeechFailureKind.CloudKeyMissing);

    private async Task<SpeechTranscriptionResult> TranscribeLocallyAsync(
        string model, byte[] wav, string language, CancellationToken cancellationToken)
    {
        var result = await client.TranscribeAsync(target.Address, wav, language, model, cancellationToken);
        return result.Failure is { } kind ? result with { Failure = models.Explain(kind, model) } : result;
    }
}
