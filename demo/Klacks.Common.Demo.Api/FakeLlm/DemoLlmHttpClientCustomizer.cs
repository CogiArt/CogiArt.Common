// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Clients;

namespace Klacks.Common.Demo.Api.FakeLlm;

/// <summary>
/// The demo's rules for the named clients of the LLM area: the library's primary handler, plus <see cref="DemoLoopbackOnlyHandler"/>
/// on every client, so nothing leaves the machine; a refusal of that handler counts as a refused destination.
/// </summary>
public sealed class DemoLlmHttpClientCustomizer : ILlmHttpClientCustomizer
{
    public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => null;

    public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [new DemoLoopbackOnlyHandler()];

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
