// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The default when the app has no rules of its own: the library's primary handler, no extra handler, no destination refused.
/// </summary>
public sealed class NoLlmHttpClientCustomizer : ILlmHttpClientCustomizer
{
    public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => null;

    public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [];

    public bool IsRefusedDestination(Exception exception) => false;
}