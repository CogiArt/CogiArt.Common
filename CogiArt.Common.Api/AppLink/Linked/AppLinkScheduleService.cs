// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Checks the source at start and then every <c>AppLink.CheckInterval</c>. A failure never stops the app.</summary>
/// <param name="scopes">Creates the scope of one check</param>
/// <param name="options">The interval</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the failure type</param>
public sealed class AppLinkScheduleService(
    IServiceScopeFactory scopes, IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<AppLinkScheduleService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().RefreshAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("The scheduled check of the source failed ({ExceptionType})", exception.GetType().Name);
            }

            await Task.Delay(options.Value.AppLink.CheckInterval, time, stoppingToken);
        }
    }
}
