// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>Writes the state file at every start.</summary>
/// <param name="state">This app's state file</param>
internal sealed class LocalAppStateStartupService(LocalAppStateFile state) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => state.RefreshAsync();

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
