// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>
/// The sweep of the Auth area, at the start and then every <see cref="SignInEventDefaults.SweepIntervalHours"/> hours on the app's clock:
/// deletes sign-in log rows older than <see cref="SignInEventDefaults.RetentionDays"/> days, sessions that ended more than
/// <see cref="OwnerSessionDefaults.RetentionDays"/> days ago and stale brake rows (never a running lock), and replaces an expired setup
/// code. A failing run is logged by its exception type only and never stops the host.
/// </summary>
/// <param name="scopes">Creates the scope of each run (the app's database context)</param>
/// <param name="gate">The setup code gate</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the counts and the type of a failure</param>
internal sealed class AuthSweepService(IServiceScopeFactory scopes, ISetupCodeGate gate, TimeProvider time, ILogger<AuthSweepService> logger)
    : BackgroundService
{
    private const string DeletedMessage = "Auth sweep deleted {Events} sign-in log row(s), {Sessions} session(s) and {ThrottleRows} brake row(s).";
    private const string FailedMessage = "The Auth sweep failed ({ExceptionType}); it runs again after its interval.";

    internal async Task<AuthSweepResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        gate.RenewIfExpired();
        var now = time.GetUtcNow().UtcDateTime;
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var events = await services.GetRequiredService<ISignInEventRepository>()
            .DeleteOlderThanAsync(now.AddDays(-SignInEventDefaults.RetentionDays), cancellationToken);
        var sessions = await services.GetRequiredService<IOwnerSessionRepository>()
            .DeleteEndedBeforeAsync(now.AddDays(-OwnerSessionDefaults.RetentionDays), cancellationToken);
        var throttle = await services.GetRequiredService<IAuthThrottleRepository>().DeleteStaleAsync(now, cancellationToken);
        return new AuthSweepResult(events, sessions, throttle);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(SignInEventDefaults.SweepIntervalHours), time);
        do
        {
            try
            {
                var result = await RunOnceAsync(stoppingToken);
                if (result.Events + result.Sessions + result.ThrottleRows > 0)
                {
                    logger.LogInformation(DeletedMessage, result.Events, result.Sessions, result.ThrottleRows);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(FailedMessage, exception.GetType().Name);
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}