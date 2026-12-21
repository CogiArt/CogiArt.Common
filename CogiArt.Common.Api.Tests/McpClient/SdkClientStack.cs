// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient.Remote;
using ModelContextProtocol.Client;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The SDK client as the McpClient area configures it, for the SDK fact tests: one <see cref="HttpClient"/> over the area's primary
/// handler under the size cap (no timeout of its own), and per operation a Streamable HTTP transport without the standalone GET stream,
/// with the token in its own headers, not owning the client, without a logger.
/// </summary>
internal static class SdkClientStack
{
    internal const int DefaultCapBytes = 64 * 1024;

    internal static HttpClient Client(int capBytes = DefaultCapBytes) =>
        new(new ResponseSizeCapHandler(capBytes) { InnerHandler = McpClientHttpClientSetup.PrimaryHandler() }) { Timeout = Timeout.InfiniteTimeSpan };

    internal static HttpClientTransport Transport(HttpClient client, string url, string token) =>
        new(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(url),
                TransportMode = HttpTransportMode.StreamableHttp,
                EnableStandaloneGetStream = false,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
            },
            client,
            loggerFactory: null,
            ownsHttpClient: false);

    internal static Task<ModelContextProtocol.Client.McpClient> ConnectAsync(HttpClient client, string url, string token, CancellationToken cancellationToken) =>
        ModelContextProtocol.Client.McpClient.CreateAsync(
            Transport(client, url, token), new McpClientOptions { InitializationTimeout = TimeSpan.FromSeconds(30) }, null, cancellationToken);
}
