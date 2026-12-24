// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Repeats unconfirmed sign-outs and applies a noted revocation once a minute. It asks no status, so a running PC never keeps the
/// source's session alive.
/// </summary>
/// <param name="scopes">One scope per round</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives failures</param>
public sealed class SignInDeliveryService(IServiceScopeFactory scopes, TimeProvider time, ILogger<SignInDeliveryService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SignInLimits.StatusInterval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var keeper = scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>();
            await keeper.ApplyRevocationAsync(cancellationToken);
            await keeper.DeliverSignOffsAsync(cancellationToken);
            await keeper.TidyAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The sign-in round failed");
        }
    }
}
