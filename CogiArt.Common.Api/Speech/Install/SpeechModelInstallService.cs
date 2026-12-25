// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Status;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// Runs the passes of <see cref="SpeechModelInstaller"/> (which decides whether anything may be installed): when the app starts and
/// again until the needed models are there. While a needed model waits for the owner (<c>NotInstalled</c>) it only lists, like after a
/// refusal. After a
/// failed pass (no internet, the speech service not up yet, a key that may not install) the next one waits
/// <see cref="SpeechModelInstallRules.RetryDelay(int, TimeSpan?)"/> (at least the <c>Retry-After</c> the service sent, capped); while the service installs a model for someone else it looks again after
/// <see cref="SpeechModelInstallRules.RecheckWhileInProgressSeconds"/> seconds without growing that wait; with speech switched off or
/// without a local speech service after <see cref="SpeechModelInstallRules.RecheckWhileOffSeconds"/> seconds. Once the models are ready
/// it only waits for the next request of <see cref="SpeechModelInstallTrigger"/> (a settings change, or a list of models that no longer
/// matches), which also cuts every other wait short. While a needed model needs the service's admin key or the service refused one for
/// good it also waits for such a request, but looks every <see cref="KcSpeechOptions.EffectiveInstallRecheckInterval"/> (default 10 min)
/// whether the models are there now (<see cref="SpeechModelInstaller.RecheckAsync"/>: a list call, never an installation), so a model an
/// admin installed later is noticed without a restart or a settings change. A pass that throws is logged by exception type only and counts as failed; no
/// exception leaves the loop (it would stop the host), and the service ends quietly when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per pass for the scoped installer</param>
/// <param name="status">Receives the failed state of a pass that threw</param>
/// <param name="trigger">Asks for a pass at once</param>
/// <param name="retryHint">The <c>Retry-After</c> of the last pass, cleared before each pass</param>
/// <param name="options">Supplies the interval of the recheck after a refusal</param>
/// <param name="timeProvider">Drives the waits between passes</param>
/// <param name="logger">Logs a pass that threw, by exception type</param>
public sealed class SpeechModelInstallService(
    IServiceScopeFactory scopes,
    SpeechModelInstallStatus status,
    SpeechModelInstallTrigger trigger,
    SpeechModelInstallRetryHint retryHint,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider timeProvider,
    ILogger<SpeechModelInstallService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var failures = 0;
            SpeechModelInstallState? recheckOf = null;
            while (true)
            {
                var state = recheckOf is { } blocked
                    ? await RunPassAsync((installer, token) => installer.RecheckAsync(blocked, token), blocked, stoppingToken)
                    : await RunPassAsync((installer, token) => installer.RunOnceAsync(token), SpeechModelInstallState.FailedWillRetry, stoppingToken);
                recheckOf = null;
                switch (state)
                {
                    case SpeechModelInstallState.Ready:
                        failures = 0;
                        await trigger.WaitAsync(stoppingToken);
                        continue;
                    case SpeechModelInstallState.NeedsAdminKey:
                    case SpeechModelInstallState.Refused:
                    case SpeechModelInstallState.NotInstalled:
                        failures = 0;
                        if (!await WaitAsync(options.Value.Speech.EffectiveInstallRecheckInterval, stoppingToken))
                        {
                            recheckOf = state;
                        }

                        continue;
                    case SpeechModelInstallState.FailedWillRetry:
                        failures++;
                        await WaitAsync(SpeechModelInstallRules.RetryDelay(failures, retryHint.Take()), stoppingToken);
                        continue;
                    case SpeechModelInstallState.Installing:
                        await WaitAsync(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileInProgressSeconds), stoppingToken);
                        continue;
                    default:
                        failures = 0;
                        await WaitAsync(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileOffSeconds), stoppingToken);
                        continue;
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task<bool> WaitAsync(TimeSpan wait, CancellationToken stoppingToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var requested = trigger.WaitAsync(over.Token);
        var first = await Task.WhenAny(Task.Delay(wait, timeProvider, over.Token), requested);
        await over.CancelAsync();
        await first;
        return first == requested;
    }

    private async Task<SpeechModelInstallState> RunPassAsync(
        Func<SpeechModelInstaller, CancellationToken, Task<SpeechModelInstallState>> pass,
        SpeechModelInstallState afterException,
        CancellationToken stoppingToken)
    {
        try
        {
            retryHint.Take();
            await using var scope = scopes.CreateAsyncScope();
            return await pass(scope.ServiceProvider.GetRequiredService<SpeechModelInstaller>(), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("A pass of the speech model installation failed ({ExceptionType})", exception.GetType().Name);
            status.Set(afterException);
            return afterException;
        }
    }
}