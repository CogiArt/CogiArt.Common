// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// Deletes McpClient audit rows older than <see cref="KcMcpClientOptions.AuditRetentionDays"/> days: at the start and then every
/// <see cref="Interval"/> on the app's clock. A failing run is logged by its exception type only and never stops the host.
/// </summary>
/// <param name="scopes">Creates the scope of each run</param>
/// <param name="options">The retention</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the type of a failure</param>
internal sealed class McpClientAuditSweepService(
    IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<McpClientAuditSweepService> logger)
    : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private const string FailedMessage = "The McpClient audit sweep failed ({ExceptionType}); it runs again after its interval.";

    /// <summary>Runs one sweep and returns the number of deleted rows.</summary>
    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var cutoff = time.GetUtcNow().UtcDateTime.AddDays(-options.Value.McpClient.AuditRetentionDays);
        return await scope.ServiceProvider.GetRequiredService<IMcpClientRepository>().DeleteAuditBeforeAsync(cutoff, cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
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
