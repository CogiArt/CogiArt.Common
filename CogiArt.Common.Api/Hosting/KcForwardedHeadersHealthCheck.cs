// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Health check for an app that uses the server mode: degraded while a request recently (within the quiet period) still carried forwarded headers after the library's
/// forwarded-headers step (<see cref="KcForwardedHeadersState"/>), healthy otherwise. The app adds it itself
/// (<c>AddHealthChecks().AddCheck&lt;KcForwardedHeadersHealthCheck&gt;(name)</c>); the library maps no route.
/// </summary>
/// <param name="state">The leftover flag</param>
public sealed class KcForwardedHeadersHealthCheck(KcForwardedHeadersState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(state.UnprocessedForwardedHeadersSeen
            ? HealthCheckResult.Degraded(KcForwardedHeadersState.LeftoverWarning)
            : HealthCheckResult.Healthy());
}
