// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Llm.Clients;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// Probes a catalogue endpoint with one GET of "models" below it, without any key, through the discovery client (no redirects, small
/// answer cap, whatever the app's <see cref="ILlmHttpClientCustomizer"/> adds) and a limit of
/// <see cref="LlmHttpClientLimits.DiscoveryTimeoutSeconds"/> seconds; the body is never read. 2xx is Reachable, 401 and 403
/// ReachableNeedsKey, any other answer (a redirect included, it is not followed) Unknown; no answer (refused, refused by the app,
/// timed out, TLS failure) Unreachable. Only the host and the kind of a failure are logged.
/// </summary>
/// <param name="httpClientFactory">Supplies the discovery client</param>
/// <param name="logger">Receives the kind of a failed probe</param>
public sealed class ConnectivityProbeLlmProviderClient(
    IHttpClientFactory httpClientFactory, ILogger<ConnectivityProbeLlmProviderClient> logger)
{
    private const string ModelsPath = "models";

    /// <param name="baseUrl">Catalogue endpoint with a trailing slash</param>
    public async Task<ProviderConnectivity> ProbeAsync(string baseUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) || !WebScheme.Is(baseUri))
        {
            return ProviderConnectivity.Unreachable;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(LlmHttpClientLimits.DiscoveryTimeoutSeconds));
        try
        {
            using var client = httpClientFactory.CreateClient(LlmHttpClientNames.Discovery);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, ModelsPath));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return Classify(response.StatusCode);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The catalogue endpoint on {Host} did not answer ({ExceptionType})", baseUri.Host, exception.GetType().Name);
            return ProviderConnectivity.Unreachable;
        }
    }

    private static ProviderConnectivity Classify(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ProviderConnectivity.ReachableNeedsKey,
        >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => ProviderConnectivity.Reachable,
        _ => ProviderConnectivity.Unknown,
    };
}
