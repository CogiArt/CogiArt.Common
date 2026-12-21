// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// Deletes revoked and expired devices once their end lies more than <see cref="KcDevicesOptions.RetentionDays"/> days back, and audit
/// rows older than <see cref="KcDevicesOptions.EventRetentionDays"/> days: at the start and then every <see cref="Interval"/> on the
/// app's clock. A failing run is logged by its exception type only and never stops the host; the next run tries again.
/// </summary>
/// <param name="scopes">Creates the scope of each run (the app's database context)</param>
/// <param name="options">The retentions</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the type of a failure and the number of deleted devices</param>
internal sealed class DevicesSweepService(
    IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<DevicesSweepService> logger)
    : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private const string DeletedMessage = "Deleted {Count} revoked or expired device(s) past their retention.";
    private const string FailedMessage = "The device sweep failed ({ExceptionType}); it runs again after its interval.";

    /// <summary>Runs one sweep and returns the number of deleted devices.</summary>
    /// <param name="cancellationToken">Ends the run early</param>
    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value.Devices;
        var now = time.GetUtcNow().UtcDateTime;
        var cutoff = now.AddDays(-settings.RetentionDays);
        await using var scope = scopes.CreateAsyncScope();
        var devices = scope.ServiceProvider.GetRequiredService<IPairedDeviceRepository>();
        var deleted = await devices.DeleteEndedAsync(cutoff, DeviceExpiry.At(cutoff, settings), cancellationToken);
        await devices.DeleteEventsBeforeAsync(now.AddDays(-settings.EventRetentionDays), cancellationToken);
        return deleted;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                var deleted = await RunOnceAsync(stoppingToken);
                if (deleted > 0)
                {
                    logger.LogInformation(DeletedMessage, deleted);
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
