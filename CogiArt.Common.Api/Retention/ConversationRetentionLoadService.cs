// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Retention;

/// <summary>Reads the stored value at start and tries again while there is none.</summary>
/// <param name="retention">Holds the value</param>
/// <param name="time">The clock</param>
internal sealed class ConversationRetentionLoadService(ConversationRetention retention, TimeProvider time) : BackgroundService
{
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (retention.HasOrigin && !stoppingToken.IsCancellationRequested)
        {
            if (!retention.IsLoaded)
            {
                await retention.RefreshAsync(stoppingToken);
            }

            await Task.Delay(RetryInterval, time, stoppingToken);
        }
    }
}
