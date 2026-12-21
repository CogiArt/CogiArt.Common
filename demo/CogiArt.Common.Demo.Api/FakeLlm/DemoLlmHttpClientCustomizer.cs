// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;

namespace CogiArt.Common.Demo.Api.FakeLlm;

/// <summary>
/// The demo's rules for the named clients of the LLM area: the library's primary handler, plus <see cref="DemoLoopbackOnlyHandler"/>
/// on every client, so nothing leaves the machine; a refusal of that handler counts as a refused destination. With
/// <see cref="DemoSettings.LlmLoopbackOnlyKey"/> = false the demo adds no handler and the library's outbound address guard alone
/// decides (deploy/linux-check, whose networks have no way out).
/// </summary>
/// <param name="configuration">The demo's configuration (the loopback-only switch)</param>
public sealed class DemoLlmHttpClientCustomizer(IConfiguration configuration) : ILlmHttpClientCustomizer
{
    public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => null;

    public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) =>
        configuration.GetValue(DemoSettings.LlmLoopbackOnlyKey, true) ? [new DemoLoopbackOnlyHandler()] : [];

    public bool IsRefusedDestination(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DemoDestinationRefusedException)
            {
                return true;
            }
        }

        return false;
    }
}
