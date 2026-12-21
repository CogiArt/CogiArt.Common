// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// Lets the host's stop wait for the MCP jobs: the app's stopping token has already cancelled them, this waits until they ended, at
/// most <see cref="KcMcpLimits.JobStopWaitSeconds"/> (<see cref="McpJobRegistry.StopAsync"/>).
/// </summary>
/// <param name="registry">The job registry</param>
internal sealed class McpJobStopService(McpJobRegistry registry) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => registry.StopAsync(cancellationToken);
}
