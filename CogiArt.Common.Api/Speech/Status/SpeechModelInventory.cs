// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Keeps the installed models of <see cref="SpeechModelInstallStatus"/> in step with the models the local speech service lists, without
/// ever installing one and without setting the installation state (that is the installer's). Only the status and voice routes call it,
/// never a transcription, so recognition gets no extra round trip. It asks the service at most once per <see cref="FreshSeconds"/>
/// seconds: the first list (also an empty one, of a service that came up after the app), or one that differs from the known models (one appeared, for example installed by another app or the service's admin, or
/// one vanished) replaces them and wakes the installer (<see cref="SpeechModelInstallTrigger"/>), which then decides the state; an
/// unchanged list and no answer change nothing.
/// </summary>
/// <param name="client">Lists the models of the speech service</param>
/// <param name="target">The configured address of the speech service</param>
/// <param name="status">The shared install state</param>
/// <param name="trigger">Wakes the installer</param>
/// <param name="time">Measures the age of the last question</param>
public sealed class SpeechModelInventory(
    ILocalSpeechModelsClient client, LocalSpeechTarget target, SpeechModelInstallStatus status, SpeechModelInstallTrigger trigger, TimeProvider time)
{
    public const int FreshSeconds = 30;

    private readonly Lock _gate = new();
    private long? _lastAsked;

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_lastAsked is { } last && time.GetElapsedTime(last) < TimeSpan.FromSeconds(FreshSeconds))
            {
                return;
            }

            _lastAsked = time.GetTimestamp();
        }

        if (await client.ListInstalledAsync(target.Address, cancellationToken) is not { } installed)
        {
            return;
        }

        if (status.Listed && installed.SetEquals(status.Installed))
        {
            return;
        }

        status.SetInstalled(installed);
        trigger.Request();
    }
}
