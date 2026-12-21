// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Deletes revoked and expired MCP tokens once their revocation or expiry lies more than <see cref="KcMcpOptions.TokenRetentionDays"/>
/// days back: at the start and then every <see cref="Interval"/> on the app's clock. A failing run is logged by its exception type
/// only and never stops the host; the next run tries again.
/// </summary>
/// <param name="scopes">Creates the scope of each run (the app's database context)</param>
/// <param name="options">The retention</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the type of a failure and the number of deleted tokens</param>
internal sealed class McpTokenCleanupService(
    IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<McpTokenCleanupService> logger)
    : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private const string DeletedMessage = "Deleted {Count} revoked or expired MCP token(s) past their retention.";
    private const string FailedMessage = "The MCP token cleanup failed ({ExceptionType}); it runs again after its interval.";

    /// <summary>Runs one cleanup and returns the number of deleted tokens.</summary>
    /// <param name="cancellationToken">Ends the run early</param>
    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var cutoff = time.GetUtcNow().UtcDateTime.AddDays(-options.Value.Mcp.TokenRetentionDays);
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMcpTokenRepository>().DeleteEndedBeforeAsync(cutoff, cancellationToken);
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
