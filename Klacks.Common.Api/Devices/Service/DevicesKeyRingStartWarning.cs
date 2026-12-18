// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Devices.Service;

/// <summary>
/// Warns once at the start when the app's Data Protection key ring is not persisted by the app (<see cref="KcKeyRingCheck.IsPersistedByApp"/>):
/// the key of the audit addresses would then be replaced after a restart and older audit rows no longer compare. The server mode of the
/// Hosting area already stops the start in that case; this warning covers the other modes.
/// </summary>
/// <param name="services">The app's services (Data Protection provider and key management options)</param>
/// <param name="logger">Receives the warning</param>
public sealed class DevicesKeyRingStartWarning(IServiceProvider services, ILogger<DevicesKeyRingStartWarning> logger) : IHostedService
{
    public const string NotPersistedMessage =
        "The Data Protection key ring is not persisted by the app (no PersistKeysTo..., or the ephemeral provider); device audit addresses will not compare across restarts.";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!KcKeyRingCheck.IsPersistedByApp(services))
        {
            logger.LogWarning(NotPersistedMessage);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
