// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Status;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Speech.Install;

/// <summary>
/// Installs the models of the local speech service by itself, so speech works after a fresh installation without anyone doing
/// anything: a pass of <see cref="SpeechModelInstaller"/> runs when the app starts and again until the needed models are there. After a
/// failed pass (no internet, the speech service not up yet, a key that may not install) the next one waits
/// <see cref="SpeechModelInstallRules.RetryDelay(int, TimeSpan?)"/> (at least the <c>Retry-After</c> the service sent, capped); while the service installs a model for someone else it looks again after
/// <see cref="SpeechModelInstallRules.RecheckWhileInProgressSeconds"/> seconds without growing that wait; with speech switched off or
/// without a local speech service after <see cref="SpeechModelInstallRules.RecheckWhileOffSeconds"/> seconds. Once the models are ready
/// (or a needed model needs the service's admin key, or the service refused one for good) it only waits for the next request of <see cref="SpeechModelInstallTrigger"/> (a settings change, or a list of models that no longer
/// matches), which also cuts every other wait short. A pass that throws is logged by exception type only and counts as failed; no
/// exception leaves the loop (it would stop the host), and the service ends quietly when the application stops.
/// </summary>
/// <param name="scopes">Opens a scope per pass for the scoped installer</param>
/// <param name="status">Receives the failed state of a pass that threw</param>
/// <param name="trigger">Asks for a pass at once</param>
/// <param name="retryHint">The <c>Retry-After</c> of the last pass, cleared before each pass</param>
/// <param name="timeProvider">Drives the waits between passes</param>
/// <param name="logger">Logs a pass that threw, by exception type</param>
public sealed class SpeechModelInstallService(
    IServiceScopeFactory scopes,
    SpeechModelInstallStatus status,
    SpeechModelInstallTrigger trigger,
    SpeechModelInstallRetryHint retryHint,
    TimeProvider timeProvider,
    ILogger<SpeechModelInstallService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var failures = 0;
            while (true)
            {
                var state = await RunPassAsync(stoppingToken);
                switch (state)
                {
                    case SpeechModelInstallState.Ready:
                    case SpeechModelInstallState.NeedsAdminKey:
                    case SpeechModelInstallState.Refused:
                        failures = 0;
                        await trigger.WaitAsync(stoppingToken);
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

    private async Task WaitAsync(TimeSpan wait, CancellationToken stoppingToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var first = await Task.WhenAny(Task.Delay(wait, timeProvider, over.Token), trigger.WaitAsync(over.Token));
        await over.CancelAsync();
        await first;
    }

    private async Task<SpeechModelInstallState> RunPassAsync(CancellationToken stoppingToken)
    {
        try
        {
            retryHint.Take();
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SpeechModelInstaller>().RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("A pass of the speech model installation failed ({ExceptionType})", exception.GetType().Name);
            status.Set(SpeechModelInstallState.FailedWillRetry);
            return SpeechModelInstallState.FailedWillRetry;
        }
    }
}
