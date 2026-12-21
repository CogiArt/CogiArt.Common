// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// Lets the app put its own rules on the four named clients of the LLM area (<see cref="LlmHttpClientNames"/>): its own primary
/// handler (for example its own connect guard, approvals or a proxy) and extra handlers. By default the library refuses no destination;
/// with the opt-in outbound address guard on (<c>OutboundAddressGuard.Enabled</c>) a primary handler given here must be a
/// <see cref="SocketsHttpHandler"/> without a connect step and without a proxy (the guard adds its own step), otherwise the client fails closed.
/// <see cref="IsRefusedDestination"/> tells the model test which failure was the app's refusal (the guard's own refusal is recognised
/// by the library).
/// </summary>
public interface ILlmHttpClientCustomizer
{
    /// <summary>
    /// The primary handler of the named client, or null for the library's default (no redirect, no proxy). Return a NEW instance on
    /// every call: the client factory disposes a handler when it rotates it, and with the outbound address guard on the library puts
    /// its connect step on the returned handler (a shared instance would already carry it on the next call and fail closed).
    /// </summary>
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