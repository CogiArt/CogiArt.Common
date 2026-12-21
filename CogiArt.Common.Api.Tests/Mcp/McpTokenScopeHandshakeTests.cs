// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using ModelContextProtocol.Client;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The token's scopes (capability cogiart-common/token-scope) reach a real SDK 2.4.0 client from the library's MCP server area on both
/// handshakes: the classic <c>initialize</c> (protocol 2025-11-25) and <c>server/discover</c> (2026-07-28, the client's default). A
/// handler records the JSON-RPC method of every request, so each test proves which handshake it took.
/// </summary>
public class McpTokenScopeHandshakeTests
{
    private const string Owner = "7";
    private const string InitializeVersion = "2025-11-25";
    private const string DiscoverVersion = "2026-07-28";

    private WebApplication _app = null!;
    private HttpClient _owner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            options =>
            {
                options.Scopes = ["work", "all"];
                options.DefaultScope = "work";
            });
        _owner = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        await _app.DisposeAsync();
    }

    [TestCase(InitializeVersion, "initialize")]
    [TestCase(DiscoverVersion, "server/discover")]
    [TestCase(null, "server/discover")]
    public async Task The_client_sees_the_token_scopes_on_the_handshake_it_took(string? protocolVersion, string handshake)
    {
        var token = await CreateTokenAsync("all");
        var methods = new ConcurrentQueue<string>();
        using var http = new HttpClient(new MethodRecorder(methods) { InnerHandler = _app.GetTestServer().CreateHandler() })
        {
            BaseAddress = new Uri("http://localhost"),
        };

        await using (var client = await ConnectAsync(http, token, protocolVersion))
        {
            McpClientTokenScopes.Read(client.ServerCapabilities).ShouldBe(["all"]);
            client.NegotiatedProtocolVersion.ShouldBe(protocolVersion ?? DiscoverVersion);
        }

        methods.First().ShouldBe(handshake);
        methods.Contains(handshake == "initialize" ? "server/discover" : "initialize").ShouldBeFalse();
    }

    private static async Task<ModelContextProtocol.Client.McpClient> ConnectAsync(HttpClient http, string token, string? protocolVersion)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri("http://localhost/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                EnableStandaloneGetStream = false,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
            },
            http,
            loggerFactory: null,
            ownsHttpClient: false);
        return await ModelContextProtocol.Client.McpClient.CreateAsync(
            transport,
            new McpClientOptions { ProtocolVersion = protocolVersion, InitializationTimeout = TimeSpan.FromSeconds(30) },
            null,
            CancellationToken.None);
    }

    private async Task<string> CreateTokenAsync(string scope)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, McpRoutes.Tokens) { Content = JsonContent.Create(new { label = "probe", scope }) };
        request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, Owner);
        using var response = await _owner.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<McpTokenCreated>()).ShouldNotBeNull().Token;
    }

    private sealed class MethodRecorder(ConcurrentQueue<string> methods) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post && request.Content is not null)
            {
                await request.Content.LoadIntoBufferAsync(cancellationToken);
                if (JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken))?["method"]?.GetValue<string>() is { } method)
                {
                    methods.Enqueue(method);
                }
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
