// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Outbound;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The start check of the outbound address guard; with the guard off it does nothing. With it on it logs the allow-list warnings
/// (<see cref="KcOutboundAddressGuardOptions.FindWarnings"/>) and stops the start when the app's <see cref="ILlmHttpClientCustomizer"/>
/// gives one of the guarded clients a primary handler the guard cannot check (<see cref="KcOutboundAddressGuard.CanGuard"/>), so the
/// misconfiguration shows at the start and not at the first model call. It asks the customizer for one throwaway handler per client
/// and only reads it: it neither changes nor disposes it, because a customizer that breaks its contract and hands out one shared
/// instance would otherwise lose it (an unused handler holds no connection).
/// </summary>
/// <param name="guard">The outbound address guard</param>
/// <param name="customizer">The app's client rules</param>
/// <param name="services">The app's service provider, passed to the customizer</param>
/// <param name="options">The guard options (warnings)</param>
/// <param name="loggers">Creates the logger of the warnings</param>
public sealed class OutboundAddressGuardStartCheck(
    KcOutboundAddressGuard guard,
    ILlmHttpClientCustomizer customizer,
    IServiceProvider services,
    KcOutboundAddressGuardOptions options,
    ILoggerFactory loggers) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!guard.IsOn)
        {
            return Task.CompletedTask;
        }

        var logger = loggers.CreateLogger(KcOutboundAddressGuard.LogCategory);
        foreach (var warning in options.FindWarnings())
        {
            logger.LogWarning("{OutboundGuardWarning}", warning);
        }

        foreach (var name in LlmHttpClientNames.Guarded)
        {
            var handler = customizer.CreatePrimaryHandler(name, services);
            if (handler is not null && !KcOutboundAddressGuard.CanGuard(handler))
            {
                throw new InvalidOperationException(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
