// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// One pass of the installation of the speech models. It is the one place that asks the speech service to install: without
/// <see cref="KcSpeechOptions.AutoInstallModels"/> (the default) it posts only a model the owner asked for
/// (<see cref="SpeechModelInstallStatus.Request"/>), once per request, and otherwise only lists and ends with
/// <see cref="SpeechModelInstallState.NotInstalled"/> while a needed model is missing; a service that does not list its models uses up
/// the open requests, so nothing is downloaded later by itself. The rest of this text describes a pass with the automatic
/// installation on; an asked-for model is installed by the same rules. Without a local speech service
/// (<see cref="KcSpeechOptions.LocalSttAvailable"/> off) or with speech switched off nothing is asked and the state is
/// <see cref="SpeechModelInstallState.NotNeeded"/>. Otherwise the local speech service at the configured address is asked which models
/// it has, and the needed ones that are missing are installed one after the other, in this order: the chosen recognition model (none
/// for a cloud model; a recognition model that was not chosen is never loaded), the voice (unless
/// <see cref="KcSpeechOptions.InstallVoiceModel"/> is off) and the app's <see cref="KcSpeechOptions.AdditionalModelIds"/>, each id once.
/// A listed model is never posted, nothing is ever uninstalled and nothing global of the service is changed, so several apps can share
/// one service. The state and the installed models in <see cref="SpeechModelInstallStatus"/> follow each step. A model the service
/// does not install does not stop the next one (a broken download of the recognition model must not cost the voice), and Parakeet is
/// installed in place of a chosen Ribbon that failed, so the speech input works; a service that does not answer ends the pass. After
/// a service error (5xx, 408, 429) or no answer the pass ends with <see cref="SpeechModelInstallState.FailedWillRetry"/> (the caller waits and tries
/// again); after a refusal for good (unknown id, a 4xx other than 408 and 429) with <see cref="SpeechModelInstallState.Refused"/> (not tried again until a
/// request). An installation carries <see cref="KcSpeechOptions.InstallKey"/>; without it the installation is posted without any key
/// (a Klacks.Stt without keys installs it), never with the api key. Once the service answered 401/403 for that key, or for the keyless
/// installation (remembered by fingerprint for this process; a refused key never falls back to keyless), a missing model ends the pass
/// with <see cref="SpeechModelInstallState.NeedsAdminKey"/> and nothing more is posted; with every needed model listed the pass is ready
/// without any key. A model the
/// service is installing right now (another app may have started it) is no failure, and the pass then ends with
/// <see cref="SpeechModelInstallState.Installing"/>. Every installation call writes one Information line (<see cref="DurationTemplate"/>):
/// the model id, the milliseconds and the outcome, never the address or the key.
/// </summary>
/// <param name="repository">Reads the speech settings</param>
/// <param name="target">Supplies the address, the defaults and whether a local speech service exists</param>
/// <param name="client">Lists and installs the models of the speech service</param>
/// <param name="status">Receives the state of each step</param>
/// <param name="options">Says whether the voice is installed and which extra models the app needs</param>
/// <param name="time">Measures each installation call</param>
/// <param name="logger">Receives the duration line of each installation call</param>
public sealed class SpeechModelInstaller(
    ISpeechSettingsRepository repository,
    LocalSpeechTarget target,
    ILocalSpeechModelsClient client,
    SpeechModelInstallStatus status,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<SpeechModelInstaller> logger)
{
    public const string DurationTemplate = "Speech model install: {ModelId} {InstallMs} ms, outcome {Outcome}";

    public async Task<SpeechModelInstallState> RunOnceAsync(CancellationToken cancellationToken)
    {
        if (!target.LocalAvailable)
        {
            status.KeepRequested([]);
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            status.KeepRequested([]);
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var installed = await client.ListInstalledAsync(target.Address, cancellationToken);
        if (installed is null)
        {
            status.FailRequested(SpeechModelInstallFailure.Unreachable);
            return Report(SpeechModelInstallState.FailedWillRetry);
        }

        status.SetInstalled(installed);
        var present = new HashSet<string>(installed, StringComparer.Ordinal);
        var asked = new HashSet<string>(StringComparer.Ordinal);
        var all = SpeechModelNeeds.For(settings.RecognitionModel, options.Value.Speech);
        status.KeepRequested(all.Where(id => !present.Contains(id)));
        var automatic = options.Value.Speech.AutoInstallModels;
        var needed = new Queue<string>(all);
        var installKey = options.Value.Speech.HasInstallKey ? options.Value.Speech.InstallKey : null;
        var failed = false;
        var refused = false;
        var inProgress = false;
        while (needed.TryDequeue(out var modelId))
        {
            if (present.Contains(modelId) || !asked.Add(modelId))
            {
                continue;
            }

            if (status.IsInstallKeyRefused(installKey))
            {
                status.FailRequested(SpeechModelInstallFailure.NeedsAdminKey);
                return Report(SpeechModelInstallState.NeedsAdminKey);
            }

            if (!automatic && !status.IsRequested(modelId))
            {
                continue;
            }

            Report(SpeechModelInstallState.Installing);
            status.Begin(modelId);
            var outcome = await InstallAsync(modelId, cancellationToken);
            status.End();
            switch (outcome)
            {
                case SpeechModelInstallOutcome.Installed:
                    present.Add(modelId);
                    status.SetInstalled(new HashSet<string>(present, StringComparer.Ordinal));
                    status.Succeeded(modelId);
                    continue;
                case SpeechModelInstallOutcome.InProgress:
                    inProgress = true;
                    continue;
                case SpeechModelInstallOutcome.Unreachable:
                    status.Failed(modelId, SpeechModelInstallFailure.Unreachable);
                    status.FailRequested(SpeechModelInstallFailure.Unreachable);
                    return Report(automatic ? SpeechModelInstallState.FailedWillRetry : SpeechModelInstallState.NotInstalled);
                case SpeechModelInstallOutcome.NotAllowed:
                    status.MarkInstallKeyRefused(installKey);
                    status.Failed(modelId, SpeechModelInstallFailure.NeedsAdminKey);
                    status.FailRequested(SpeechModelInstallFailure.NeedsAdminKey);
                    return Report(SpeechModelInstallState.NeedsAdminKey);
                case SpeechModelInstallOutcome.ServiceError:
                    failed = true;
                    status.Failed(modelId, SpeechModelInstallFailure.ServiceError);
                    break;
                default:
                    refused = true;
                    status.Failed(modelId, outcome == SpeechModelInstallOutcome.UnknownModel
                        ? SpeechModelInstallFailure.UnknownModel
                        : SpeechModelInstallFailure.Refused);
                    break;
            }

            if (modelId == SpeechModelIds.Ribbon && settings.RecognitionModel == SpeechModelIds.Ribbon)
            {
                needed.Enqueue(SpeechModelIds.Recognition);
            }
        }

        if (!automatic)
        {
            return Report(inProgress ? SpeechModelInstallState.Installing
                : all.All(present.Contains) ? SpeechModelInstallState.Ready
                : SpeechModelInstallState.NotInstalled);
        }

        return Report(failed ? SpeechModelInstallState.FailedWillRetry
            : refused ? SpeechModelInstallState.Refused
            : inProgress ? SpeechModelInstallState.Installing
            : SpeechModelInstallState.Ready);
    }

    /// <summary>
    /// Looks whether the models a refused installation (<paramref name="blocked"/>: <see cref="SpeechModelInstallState.NeedsAdminKey"/>
    /// or <see cref="SpeechModelInstallState.Refused"/>) still waits for are there now, e.g. installed by an admin: one list call, never
    /// an installation. Every needed model listed: <see cref="SpeechModelInstallState.Ready"/>; otherwise, also when the list fails, the
    /// state stays <paramref name="blocked"/>. Without a local speech service or with speech off it is
    /// <see cref="SpeechModelInstallState.NotNeeded"/>, as in <see cref="RunOnceAsync"/>.
    /// </summary>
    /// <param name="blocked">The state the last full pass ended with</param>
    public async Task<SpeechModelInstallState> RecheckAsync(SpeechModelInstallState blocked, CancellationToken cancellationToken)
    {
        if (!target.LocalAvailable)
        {
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var settings = target.Resolve(await repository.FindAsync(cancellationToken));
        if (settings.Engine != SpeechEngine.LocalStt)
        {
            return Report(SpeechModelInstallState.NotNeeded);
        }

        var installed = await client.ListInstalledAsync(target.Address, cancellationToken);
        if (installed is null)
        {
            return Report(blocked);
        }

        status.SetInstalled(installed);
        return Report(SpeechModelNeeds.For(settings.RecognitionModel, options.Value.Speech).All(installed.Contains) ? SpeechModelInstallState.Ready : blocked);
    }

    private async Task<SpeechModelInstallOutcome> InstallAsync(string modelId, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        var outcome = await client.InstallAsync(target.Address, modelId, cancellationToken);
        logger.LogInformation(DurationTemplate, modelId, (long)time.GetElapsedTime(started).TotalMilliseconds, outcome);
        return outcome;
    }

    private SpeechModelInstallState Report(SpeechModelInstallState state)
    {
        status.Set(state);
        return state;
    }
}
