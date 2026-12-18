// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core.Outbound;
using Microsoft.Extensions.Hosting;

namespace Klacks.Common.Api.Llm.Clients;

/// <summary>
/// Stops the start when the outbound address guard is on and the app's <see cref="ILlmHttpClientCustomizer"/> gives one of the four
/// LLM-area clients a primary handler the guard cannot check (<see cref="KcOutboundAddressGuard.CanGuard"/>), so the misconfiguration
/// shows at the start and not as a failure of the first model call. With the guard off it asks nothing. The handlers it asks for are
/// disposed at once.
/// </summary>
/// <param name="guard">The outbound address guard</param>
/// <param name="customizer">The app's client rules</param>
/// <param name="services">The app's service provider, passed to the customizer</param>
public sealed class OutboundAddressGuardStartCheck(
    KcOutboundAddressGuard guard, ILlmHttpClientCustomizer customizer, IServiceProvider services) : IHostedService
{
    private static readonly string[] GuardedNames =
        [LlmHttpClientNames.Llm, LlmHttpClientNames.Sync, LlmHttpClientNames.Discovery, LlmHttpClientNames.CloudStt];

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!guard.IsOn)
        {
            return Task.CompletedTask;
        }

        foreach (var name in GuardedNames)
        {
            using var handler = customizer.CreatePrimaryHandler(name, services);
            if (handler is not null && !KcOutboundAddressGuard.CanGuard(handler))
            {
                throw new InvalidOperationException(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
