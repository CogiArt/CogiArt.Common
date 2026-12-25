// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// Takes the owner's explicit yes to install models: only ids the app offers (<see cref="SpeechModelNeeds.Offered"/>), noted in
/// <see cref="SpeechModelInstallStatus"/> for one attempt each, then the background installation is woken. A model that is already
/// noted or loading is noted once, so a second request starts nothing twice. It calls no other service itself.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the defaults and whether a local speech service exists</param>
/// <param name="status">Keeps the requested models</param>
/// <param name="trigger">Wakes the installer</param>
/// <param name="options">Says which models the app needs</param>
/// <param name="logger">Receives the requested ids</param>
public sealed class SpeechModelInstallRequestService(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    SpeechModelInstallStatus status,
    SpeechModelInstallTrigger trigger,
    IOptions<CogiArtCommonOptions> options,
    ILogger<SpeechModelInstallRequestService> logger)
{
    public async Task<SpeechModelInstallRequestResult> RequestAsync(
        IReadOnlyList<string>? modelIds, CancellationToken cancellationToken)
    {
        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (!target.LocalAvailable || settings.Engine != SpeechEngine.LocalStt)
        {
            return SpeechModelInstallRequestResult.NotAvailable;
        }

        var offered = SpeechModelNeeds.Offered(settings.RecognitionModel, options.Value.Speech);
        if (modelIds is not { Count: > 0 } || !modelIds.All(id => offered.Contains(id, StringComparer.Ordinal)))
        {
            return SpeechModelInstallRequestResult.UnknownModel;
        }

        var wanted = offered.Where(id => modelIds.Contains(id, StringComparer.Ordinal) && !status.Installed.Contains(id)).ToList();
        status.Request(wanted);
        logger.LogInformation("The owner asked to install the speech models {ModelIds}", string.Join(", ", wanted));
        trigger.Request();
        return SpeechModelInstallRequestResult.Accepted;
    }
}
