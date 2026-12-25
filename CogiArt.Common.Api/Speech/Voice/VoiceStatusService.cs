// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Synthesis;

namespace CogiArt.Common.Api.Speech.Voice;

/// <summary>
/// Tells whether the voice can be used now. With the local engine (stored, or the default when nothing is stored) the list of models
/// is refreshed (<see cref="SpeechModelInventory"/>, at most once per <see cref="SpeechModelInventory.FreshSeconds"/> seconds) while,
/// at the same time, the configured speech service is asked whether it lists the voice model, so a hanging service costs one models
/// time limit and not two; with speech switched off the answer is
/// <see cref="SpeechFailureKind.NotConfigured"/> and nothing is asked; an app without a local speech service has no voice
/// (<see cref="SpeechFailureKind.NoLocalService"/>, models not needed, nothing asked). The switch for spoken replies and the voice that apply are
/// always part of the answer and never decide whether the voice is ready, and so is the state of the models; while they are still on
/// their way or after their installation failed, a missing voice or a refusal is reported as
/// <see cref="SpeechFailureKind.ModelsInstalling"/> or <see cref="SpeechFailureKind.ModelsInstallRetrying"/>. Because of the refresh a
/// missing voice reads as <see cref="SpeechFailureKind.VoiceNotInstalled"/> once the service lists the recognition model.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address and the defaults</param>
/// <param name="client">Talks to the voice of the local speech service</param>
/// <param name="models">Which speech models the service listed</param>
/// <param name="inventory">Refreshes the installed models</param>
public sealed class VoiceStatusService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalTtsClient client,
    SpeechModelInstallStatus models,
    SpeechModelInventory inventory)
{
    public async Task<VoiceStatus> GetAsync(CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (!target.LocalAvailable)
        {
            return new VoiceStatus(
                false, SpeechFailureKind.NoLocalService, settings.SpokenReplies, settings.ReplyVoice, SpeechModelInstallState.NotNeeded,
                settings.SpokenRepliesChosen);
        }

        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return new VoiceStatus(
                false, SpeechFailureKind.NotConfigured, settings.SpokenReplies, settings.ReplyVoice, models.Current, settings.SpokenRepliesChosen);
        }

        var refresh = inventory.RefreshAsync(cancellationToken);
        var check = client.CheckVoiceInstalledAsync(target.Address, cancellationToken);
        await Task.WhenAll(refresh, check);
        var reason = await check;
        return new VoiceStatus(
            reason is null,
            reason is { } kind ? models.Explain(kind, SpeechModelIds.Voice) : null,
            settings.SpokenReplies,
            settings.ReplyVoice,
            models.Current,
            settings.SpokenRepliesChosen);
    }
}
