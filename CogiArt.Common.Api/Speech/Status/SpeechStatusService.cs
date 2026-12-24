// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Tells whether speech input can be used now. With the local engine (stored, or the default when nothing is stored) the health
/// route of the configured speech service is asked and, when it answers, the list of its models is refreshed
/// (<see cref="SpeechModelInventory"/>) so the answer says whether the chosen recognition model is installed; with speech switched off
/// the answer is <see cref="SpeechFailureKind.NotConfigured"/> and nothing is asked. With a cloud model the answer says whether the app
/// names its provider as usable; neither the provider nor the local service is asked. Without a local speech service speech is only on with a chosen cloud model
/// (<see cref="LocalSpeechTarget.Resolve"/>), so the local service is never asked.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the local speech service</param>
/// <param name="cloudProviders">Knows which cloud providers are usable</param>
/// <param name="models">Knows which speech models are installed</param>
/// <param name="inventory">Refreshes the installed models</param>
/// <param name="shared">The settings taken from a linked source</param>
/// <param name="consent">What of them waits for the owner's consent</param>
public sealed class SpeechStatusService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSttClient client,
    CloudSpeechProviders cloudProviders,
    SpeechModelInstallStatus models,
    SpeechModelInventory inventory,
    SharedSpeechReader shared,
    SharedSpeechConsentService? consent = null)
{
    public async Task<SpeechStatus> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.FindAsync(cancellationToken);
        var status = await StatusOfAsync(target.Resolve(stored), stored?.Engine == SpeechEngine.None, cancellationToken);
        var waiting = consent is not null && (await consent.PendingAsync(cancellationToken)).Any(question => question.Kind == SpeechCloudKinds.Recognition);
        return status with { PauseMs = stored?.SpeechPauseMs, CloudConsentNeeded = waiting };
    }

    private async Task<SpeechStatus> StatusOfAsync(EffectiveSpeechSettings settings, bool switchedOff, CancellationToken cancellationToken)
    {
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            var missing = (!target.LocalAvailable && !switchedOff)
                || (await shared.ReadAsync(cancellationToken) is { } fromSource && shared.LocalServiceMissing(fromSource));
            return new SpeechStatus(
                settings.Engine, false, missing ? SpeechFailureKind.NoLocalService : SpeechFailureKind.NotConfigured,
                SpeechModelInstallState.NotNeeded);
        }

        var recognitionModel = settings.RecognitionModel;
        if (CloudSpeechModels.Find(recognitionModel) is { } cloudModel)
        {
            var usable = await cloudProviders.FindUsableAsync(cloudModel, cancellationToken);
            var reason = usable ? (SpeechFailureKind?)null
                : await cloudProviders.IsRestingAsync(cloudModel, cancellationToken) ? SpeechFailureKind.ProviderResting
                : SpeechFailureKind.CloudKeyMissing;
            return new SpeechStatus(settings.Engine, usable, reason, SpeechModelInstallState.NotNeeded);
        }

        var health = await client.CheckHealthAsync(target.Address, cancellationToken);
        if (health is null)
        {
            await inventory.RefreshAsync(cancellationToken);
        }

        return new SpeechStatus(settings.Engine, health is null, health, models.StateOf(settings.RecognitionModel));
    }
}
