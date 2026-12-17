// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Stt;

namespace Klacks.Common.Api.Speech.Status;

/// <summary>
/// Keeps <see cref="SpeechModelInstallStatus"/> in step with the models the local speech service lists, without ever installing one.
/// Only the status route calls it, never a transcription, so recognition gets no extra round trip. It asks the service at most once
/// per <see cref="FreshSeconds"/> seconds: a list sets the installed models and, when every model of <see cref="SpeechModelIds.Required"/>
/// is in it, the state <see cref="SpeechModelInstallState.Ready"/>; no answer changes nothing.
/// </summary>
/// <param name="client">Lists the models of the speech service</param>
/// <param name="target">The configured address of the speech service</param>
/// <param name="status">The shared install state</param>
/// <param name="time">Measures the age of the last question</param>
public sealed class SpeechModelInventory(
    ILocalSpeechModelsClient client, LocalSpeechTarget target, SpeechModelInstallStatus status, TimeProvider time)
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

        status.SetInstalled(installed);
        if (SpeechModelIds.Required.All(installed.Contains))
        {
            status.Set(SpeechModelInstallState.Ready);
        }
    }
}
