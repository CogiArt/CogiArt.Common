// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Writes this start's secret once the app listens, so a second start that cannot take the port leaves the secret of the running app
/// alone. A folder that cannot be written fails the start.
/// </summary>
internal sealed class KcInstanceSecretPublisher : IHostedLifecycleService
{
    private volatile bool _published;

    /// <summary>The secret to write; null leaves the publisher with nothing to do.</summary>
    internal KcInstanceSecret? Secret { get; set; }

    /// <summary>True once the file holds <see cref="Secret"/>; before that a proof would be judged against an earlier file.</summary>
    internal bool Published => _published;

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        if (Secret is not null)
        {
            Secret.Publish();
            _published = true;
        }

        return Task.CompletedTask;
    }

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
