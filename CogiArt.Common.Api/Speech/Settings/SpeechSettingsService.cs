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
/// <param name="writes">Holds changes made at the same time apart; null where nothing is stored in a database</param>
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
    SharedSpeechConsentService? consent = null,
    ISpeechSettingsLock? writes = null)
{
    public async Task<SpeechSettingsSummary> GetAsync(CancellationToken cancellationToken)
    {
        var fromSource = await shared.ReadAsync(cancellationToken);
        // The own choice is shown as stored also while it waits for consent: saving something else must not write "off" over it.
        var stored = fromSource is null && consent is not null
            ? await consent.StoredChoiceAsync(cancellationToken)
            : await repository.FindAsync(cancellationToken);
        var settings = target.Resolve(stored);
        var verdict = consent is null ? null : await consent.VerdictAsync(cancellationToken);
        var usable = await cloudProviders.ListUsableAsync(cancellationToken);
        var hosts = fromSource is null ? await HostsAsync(usable, cancellationToken) : null;
        return new SpeechSettingsSummary(
            settings.Engine,
            settings.SpokenReplies,
            settings.ReplyVoice,
            settings.AiCorrection,
            settings.Cleanup,
            await CleanupServiceAsync(cancellationToken),
            slowness.OftenSlow,
            settings.RecognitionModel,
            usable,
            target.LocalAvailable,
            options.Value.Speech.PostProcessing == SpeechPostProcessingMode.Merged,
            stored?.SpeechPauseMs,
            fromSource is not null,
            fromSource is not null && shared.LocalServiceMissing(fromSource),
            options.Value.Speech.SettingsOnly,
            verdict?.Questions is { Count: > 0 } questions ? questions : null,
            verdict?.Agreed is { Count: > 0 } agreed ? agreed : null,
            hosts,
            fromSource is null && hosts is null ? await RecipientsAsync(usable, cancellationToken) : null);
    }

    /// <param name="input">The change; its engine is set (the endpoint validated it)</param>
    /// <summary>For code of the app itself; a request passes what its session may.</summary>
    public Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input, CancellationToken cancellationToken) =>
        UpdateAsync(input, true, true, cancellationToken);

    /// <param name="input">The change; its engine is set (the endpoint validated it)</param>
    /// <param name="mayAgree">False for a session that may not agree to a cloud service (opened with a recovery code)</param>
    /// <param name="proven">False when the change is refused with <see cref="UpdateSpeechSettingsResult.ProofNeeded"/> as soon as it would
    /// send speech, or its text for the AI correction, to a cloud service it does not go to now</param>
    /// <param name="cancellationToken">Cancels the work</param>
    public async Task<UpdateSpeechSettingsResult> UpdateAsync(
        SpeechSettingsInput input, bool mayAgree, bool proven, CancellationToken cancellationToken)
    {
        var result = writes is null
            ? await DecideAndStoreAsync(input, mayAgree, proven, cancellationToken)
            : await writes.RunAsync(() => DecideAndStoreAsync(input, mayAgree, proven, cancellationToken), cancellationToken);
        if (result is UpdateSpeechSettingsResult.Updated or UpdateSpeechSettingsResult.UpdatedAndCloudAgreed)
        {
            installTrigger.Request();
        }

        return result;
    }

    private async Task<UpdateSpeechSettingsResult> DecideAndStoreAsync(
        SpeechSettingsInput input, bool mayAgree, bool proven, CancellationToken cancellationToken)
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

        var agreement = await ChosenCloudModelAsync(input, cancellationToken);
        var agreesAnew = false;
        if (agreement is { } choice)
        {
            if (!string.Equals(choice.Host, input.RecognitionHost, StringComparison.Ordinal))
            {
                return UpdateSpeechSettingsResult.CloudHostChanged;
            }

            agreesAnew = !await consent!.IsAgreedAsync(choice, cancellationToken);
            if (agreesAnew && !mayAgree)
            {
                return UpdateSpeechSettingsResult.CloudConsentRestricted;
            }
        }

        if (!proven && await SendsOutAnewAsync(input, cancellationToken))
        {
            return UpdateSpeechSettingsResult.ProofNeeded;
        }

        await repository.SaveAsync(
            input.Engine!.Value, input.SpokenReplies, input.ReplyVoice, input.AiCorrection, input.Cleanup, input.RecognitionModel,
            time.GetUtcNow().UtcDateTime, cancellationToken);
        if (agreesAnew)
        {
            await consent!.AgreeAsync(agreement!, cancellationToken);
        }

        if (input.PauseMs is { } pauseMs)
        {
            await repository.UpdatePauseAsync(pauseMs, cancellationToken);
        }

        return agreesAnew ? UpdateSpeechSettingsResult.UpdatedAndCloudAgreed : UpdateSpeechSettingsResult.Updated;
    }

    // Asks about the choice itself and not about the agreement to it: an app may keep no agreements.
    private async Task<bool> SendsOutAnewAsync(SpeechSettingsInput input, CancellationToken cancellationToken)
    {
        if (input.Engine == SpeechEngine.None)
        {
            return false;
        }

        var stored = await StoredChoiceAsync(cancellationToken);
        var now = target.Resolve(stored);
        return (CloudSpeechModels.Find(input.RecognitionModel ?? now.RecognitionModel) is { } cloud && !IsInUse(stored, cloud.Id))
            || ((input.AiCorrection ?? now.AiCorrection) && !(now.Engine != SpeechEngine.None && now.AiCorrection)
                && consent is not null && await consent.CorrectsOutsideAsync(cancellationToken));
    }

    private Task<SpeechSetting?> StoredChoiceAsync(CancellationToken cancellationToken) =>
        consent?.StoredChoiceAsync(cancellationToken) ?? repository.FindAsync(cancellationToken);

    private bool IsInUse(SpeechSetting? stored, string recognitionModel) =>
        stored is not null && stored.Engine != SpeechEngine.None
        && string.Equals(target.Resolve(stored).RecognitionModel, recognitionModel, StringComparison.Ordinal);

    /// <summary>
    /// The cloud model this change chooses: another one than stored, or the one with which speech is switched on again. Saving the form
    /// with the model already in use chooses nothing, so an open question stays open.
    /// </summary>
    private async Task<SpeechCloudQuestion?> ChosenCloudModelAsync(SpeechSettingsInput input, CancellationToken cancellationToken)
    {
        if (consent is null || input.RecognitionModel is not { } model || input.Engine == SpeechEngine.None)
        {
            return null;
        }

        if (IsInUse(await consent.StoredChoiceAsync(cancellationToken), model))
        {
            return null;
        }

        return await consent.QuestionOfAsync(model, cancellationToken);
    }

    private async Task<IReadOnlyList<SpeechCloudModelHost>?> HostsAsync(IReadOnlyList<string> models, CancellationToken cancellationToken) =>
        consent is null ? null : await NamedAsync(models, consent.QuestionOfAsync, cancellationToken);

    private async Task<IReadOnlyList<SpeechCloudModelHost>?> RecipientsAsync(IReadOnlyList<string> models, CancellationToken cancellationToken) =>
        consent is null ? null : await NamedAsync(models, consent.RecipientOfAsync, cancellationToken);

    private static async Task<IReadOnlyList<SpeechCloudModelHost>?> NamedAsync(
        IReadOnlyList<string> models,
        Func<string, CancellationToken, Task<SpeechCloudQuestion?>> destinationOf,
        CancellationToken cancellationToken)
    {
        var hosts = new List<SpeechCloudModelHost>();
        foreach (var model in models)
        {
            if (await destinationOf(model, cancellationToken) is { } destination)
            {
                hosts.Add(new SpeechCloudModelHost(model, destination.Host));
            }
        }

        return hosts.Count > 0 ? hosts : null;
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
