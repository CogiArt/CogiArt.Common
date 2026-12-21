// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Keeps every named LLM client of a test host off the network: each request is answered by <see cref="Respond"/>, which by default
/// fails like an unreachable host. A test sets it to script answers and reads <see cref="Requests"/>.
/// </summary>
internal sealed class ScriptedLlmHttpClientCustomizer : ILlmHttpClientCustomizer
{
    internal Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
        _ => throw new HttpRequestException("The test host has no network.");

    internal List<(string Client, Uri? Address)> Requests { get; } = [];

    public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) =>
        new FuncHttpMessageHandler((request, _) =>
        {
            lock (Requests)
            {
                Requests.Add((clientName, request.RequestUri));
            }

            return Task.FromResult(Respond(request));
        });

    public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [];

    public bool IsRefusedDestination(Exception exception) => false;
}
