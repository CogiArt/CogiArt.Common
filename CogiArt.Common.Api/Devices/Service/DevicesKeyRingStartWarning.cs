// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// Warns once at the start about the real state of the app's Data Protection key ring (<see cref="KcKeyRingCheck.StateOf(IServiceProvider)"/>,
/// framework defaults included): when the keys live in memory only, the key of the audit addresses is replaced after a restart and older
/// audit rows no longer compare; when they are stored unencrypted, a copy of the key folder plus the database lets someone test the audit
/// addresses. The server mode of the Hosting area already stops the start on either; this warning covers the other modes.
/// </summary>
/// <param name="services">The app's services (Data Protection provider and key management options)</param>
/// <param name="logger">Receives the warning</param>
public sealed class DevicesKeyRingStartWarning(IServiceProvider services, ILogger<DevicesKeyRingStartWarning> logger) : IHostedService
{
    public const string NotPersistedMessage =
        "The Data Protection keys live in memory only (no Data Protection, the ephemeral provider, or neither a key repository nor a user profile nor the IIS registry key); device audit addresses will not compare across restarts.";
    public const string UnprotectedAtRestMessage =
        "The Data Protection keys are stored unencrypted at rest (no ProtectKeysWith..., the framework default outside Windows); whoever reads the key folder and the database can test device audit addresses.";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var state = KcKeyRingCheck.StateOf(services);
        if (!state.Persisted)
        {
            logger.LogWarning(NotPersistedMessage);
        }
        else if (!state.ProtectedAtRest)
        {
            logger.LogWarning(UnprotectedAtRestMessage);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
