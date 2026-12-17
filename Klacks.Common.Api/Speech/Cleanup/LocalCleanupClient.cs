// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Speech.Cleanup;

/// <summary>
/// Talks to the local cleanup service (llama.cpp <c>llama-server</c>) through its named client (no redirects, no proxy, no key, no log
/// lines of its own). The health check is one <c>GET health</c> within <see cref="SpeechCleanupServiceLimits.HealthTimeoutSeconds"/>
/// seconds, the body not read. Only the type of an exception is logged: never the address, the transcript or the answer.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the cleanup service</param>
/// <param name="logger">Receives the type of a failure</param>
/// <param name="time">Times the health check</param>
public sealed class LocalCleanupClient(IHttpClientFactory httpClientFactory, ILogger<LocalCleanupClient> logger, TimeProvider time)
    : ILocalCleanupClient
{
    public async Task<bool> IsReadyAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechCleanupServiceLimits.HealthTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalCleanupContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalCleanupContract.HealthRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local cleanup service did not answer the health check ({ExceptionType})", exception.GetType().Name);
            return false;
        }
    }
}
