// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// For an app that takes only the sign-in, which has no regular check of the house: asks at start and then every
/// <c>AppLink.CheckInterval</c>, because pages show the value.
/// </summary>
/// <param name="retention">Holds the value</param>
/// <param name="options">The interval</param>
/// <param name="time">The clock</param>
internal sealed class ConversationRetentionRefreshService(
    ConversationRetention retention, IOptions<CogiArtCommonOptions> options, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var configured = options.Value.AppLink.CheckInterval;
        var interval = configured < AppLinkLimits.MinimumCheckInterval ? AppLinkLimits.MinimumCheckInterval : configured;
        while (!stoppingToken.IsCancellationRequested)
        {
            await retention.RefreshAsync(stoppingToken);
            await Task.Delay(interval, time, stoppingToken);
        }
    }
}
