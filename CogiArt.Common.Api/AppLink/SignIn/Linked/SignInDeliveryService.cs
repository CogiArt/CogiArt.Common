// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Repeats unconfirmed sign-outs and applies a noted revocation once a minute. It asks no status of a session, so a running PC never keeps
/// the source's session alive. It also clears away emergency links that are no longer needed, and runs <see cref="SignInHouseWatch"/>
/// at the start and every five minutes.
/// </summary>
/// <param name="scopes">One scope per round</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives failures</param>
public sealed class SignInDeliveryService(IServiceScopeFactory scopes, TimeProvider time, ILogger<SignInDeliveryService> logger)
    : BackgroundService
{
    private static readonly int RoundsPerQuestion = (int)(SignInLimits.HouseQuestionInterval / SignInLimits.StatusInterval);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            scope.ServiceProvider.GetService<EmergencyLinkFile>()?.Remove();
        }

        using var timer = new PeriodicTimer(SignInLimits.StatusInterval, time);
        try
        {
            await WatchHouseAsync(stoppingToken);
            var round = 0;
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
                round = (round + 1) % RoundsPerQuestion;
                if (round == 0)
                {
                    await WatchHouseAsync(stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task WatchHouseAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetService<SignInHouseWatch>() is { } watch)
            {
                await watch.RunAsync(cancellationToken);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The question to the source failed");
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetService<EmergencyLinkFile>()?.Remove(onlyExpired: true);
            var keeper = scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>();
            await keeper.ApplyRevocationAsync(cancellationToken);
            await keeper.DeliverSignOffsAsync(cancellationToken);
            await keeper.TidyAsync();
            if (scope.ServiceProvider.GetService<IEmergencyLinkRepository>() is { } emergencyLinks)
            {
                await emergencyLinks.TidyAsync(time.GetUtcNow().UtcDateTime);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The sign-in round failed");
        }
    }
}
