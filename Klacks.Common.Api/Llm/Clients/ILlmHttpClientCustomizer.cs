// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm.Clients;

/// <summary>
/// Lets the app put its own rules on the four named clients of the LLM area (<see cref="LlmHttpClientNames"/>): its own primary
/// handler (for example a connect guard for private addresses, approvals or a proxy) and extra handlers. The library itself refuses no
/// destination; <see cref="IsRefusedDestination"/> tells the model test which failure was the app's refusal.
/// </summary>
public interface ILlmHttpClientCustomizer
{
    /// <summary>The primary handler of the named client, or null for the library's default (no redirect, no proxy).</summary>
    /// <param name="clientName">One of <see cref="LlmHttpClientNames"/></param>
    /// <param name="services">The app's service provider</param>
    HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services);

    /// <summary>Extra handlers of the named client, outermost first; empty for none.</summary>
    /// <param name="clientName">One of <see cref="LlmHttpClientNames"/></param>
    /// <param name="services">The app's service provider</param>
    IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services);

    /// <summary>True when the failure of a request is the app's refusal of its destination.</summary>
    /// <param name="exception">The failure of a request</param>
    bool IsRefusedDestination(Exception exception);
}