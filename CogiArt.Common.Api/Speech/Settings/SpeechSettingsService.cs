// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Install;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// Reads and changes the speech settings. Reading answers the ones that apply now (the stored row, or the defaults of
/// <see cref="LocalSpeechTarget"/>), never an address; for the local cleanup it says whether a cleanup service is configured and, only
/// then, whether it answers its health check, and whether the recent cleanups were often too slow; it names the cloud models that can
/// be chosen. A change is partial: only what the request names is written (the engine always), so a request with the engine alone
/// never turns a default into a stored choice. A voice outside <see cref="SpeechVoiceIds.All"/>, a recognition model outside
/// <see cref="SpeechModelIds.RecognitionChoices"/> or a cloud model whose provider is not usable is refused, and nothing is stored then.
/// The cleanup may be switched on while no cleanup service is configured; it then does nothing. The time of a change is the UTC
/// system time. A saved change wakes the installation of the speech models (<see cref="SpeechModelInstallTrigger"/>), so a newly chosen
/// local model or a switched-on engine is installed at once; the save itself never waits for it. An app without a local speech service (<see cref="LocalSpeechTarget.LocalAvailable"/>)
/// offers and accepts only cloud models and answers the cloud model that applies
/// (<see cref="LocalSpeechTarget.Resolve"/>).
/// </summary>
/// <param name="repository">Reads and stores the single settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="options">The configured cleanup address</param>
/// <param name="cleanupClient">Asks the cleanup service for its health</param>
/// <param name="slowness">The recent time-outs of the cleanup</param>
/// <param name="cloudProviders">Knows which cloud models have a usable provider</param>
/// <param name="installTrigger">Wakes the installation of the speech models after a change</param>
/// <param name="time">Names the time of a change</param>
/// <param name="shared">The settings taken from a linked source</param>
/// <param name="consent">What of them waits for the owner's consent</param>
public sealed class SpeechSettingsService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    IOptions<CogiArtCommonOptions> options,
    ILocalCleanupClient cleanupClient,
    SpeechCleanupSlownessTally slowness,
    CloudSpeechProviders cloudProviders,
    SpeechModelInstallTrigger installTrigger,
    TimeProvider time,
    SharedSpeechReader shared,
    SharedSpeechConsentService? consent = null)
{
    public async Task<SpeechSettingsSummary> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.FindAsync(cancellationToken);
        var fromSource = await shared.ReadAsync(cancellationToken);
        var settings = target.Resolve(stored);
        var verdict = consent is null ? null : await consent.VerdictAsync(cancellationToken);
        return new SpeechSettingsSummary(
            settings.Engine,
            settings.SpokenReplies,
            settings.ReplyVoice,
            settings.AiCorrection,
            settings.Cleanup,
            await CleanupServiceAsync(cancellationToken),
            slowness.OftenSlow,
            settings.RecognitionModel,
            await cloudProviders.ListUsableAsync(cancellationToken),
            target.LocalAvailable,
            options.Value.Speech.PostProcessing == SpeechPostProcessingMode.Merged,
            stored?.SpeechPauseMs,
            fromSource is not null,
            fromSource is not null && shared.LocalServiceMissing(fromSource),
            options.Value.Speech.SettingsOnly,
            verdict?.Questions is { Count: > 0 } questions ? questions : null,
            verdict?.Agreed is { Count: > 0 } agreed ? agreed : null);
    }

    /// <param name="input">The change; its engine is set (the endpoint validated it)</param>
    public async Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input, CancellationToken cancellationToken)
    {
        if (await shared.ReadAsync(cancellationToken) is not null)
        {
            return UpdateSpeechSettingsResult.ManagedElsewhere;
        }

        if (input.ReplyVoice is not null && !SpeechVoiceIds.All.Contains(input.ReplyVoice, StringComparer.Ordinal))
        {
            return UpdateSpeechSettingsResult.ReplyVoiceNotAllowed;
        }

        if (input.RecognitionModel is not null && !await IsAllowedAsync(input.RecognitionModel, cancellationToken))
        {
            return UpdateSpeechSettingsResult.RecognitionModelNotAllowed;
        }

        await repository.SaveAsync(
            input.Engine!.Value, input.SpokenReplies, input.ReplyVoice, input.AiCorrection, input.Cleanup, input.RecognitionModel,
            time.GetUtcNow().UtcDateTime, cancellationToken);
        // The owner's explicit choice is the permission for this provider at its present host; no other write records one.
        if (input.RecognitionModel is { } chosen && consent is not null)
        {
            await consent.RememberAsync(chosen, cancellationToken);
        }

        if (input.PauseMs is { } pauseMs)
        {
            await repository.UpdatePauseAsync(pauseMs, cancellationToken);
        }

        installTrigger.Request();
        return UpdateSpeechSettingsResult.Updated;
    }

    private async Task<SpeechCleanupServiceState> CleanupServiceAsync(CancellationToken cancellationToken)
    {
        if (options.Value.Speech.NormalizedCleanupUrl is not { } serviceUrl)
        {
            return SpeechCleanupServiceState.NotConfigured;
        }

        return await cleanupClient.IsReadyAsync(serviceUrl, cancellationToken)
            ? SpeechCleanupServiceState.Ready
            : SpeechCleanupServiceState.Unreachable;
    }

    private async Task<bool> IsAllowedAsync(string model, CancellationToken cancellationToken) =>
        CloudSpeechModels.Find(model) is { } cloudModel
            ? await cloudProviders.FindUsableAsync(cloudModel, cancellationToken)
            : target.LocalAvailable && SpeechModelIds.RecognitionChoices.Contains(model, StringComparer.Ordinal);
}
