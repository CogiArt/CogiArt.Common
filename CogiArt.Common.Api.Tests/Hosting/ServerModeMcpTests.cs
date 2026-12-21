// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The MCP route behind the server mode: a valid MCP token sent as a script sends it (POST, no <c>Origin</c>, a stray CDN cookie)
/// passes the hosting steps and is answered by the MCP route; a browser origin is still refused by the MCP area's own rule.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ServerModeMcpTests
{
    private const string ListTools = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_valid_mcp_token_post_without_origin_passes_in_the_server_mode()
    {
        await using var host = await ServerModeHost.StartAsync(mcp: true, hosting: hosting => hosting.OriginRuleCookieNames = ["session"]);
        var token = await CreateTokenAsync(host);

        var answer = await ServerPipelineTests.PublicClient(host).SendAsync(McpRequest(token, cookie: "__cf_bm=abc"));

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_browser_origin_on_the_mcp_route_stays_refused_in_the_server_mode()
    {
        await using var host = await ServerModeHost.StartAsync(mcp: true);
        var token = await CreateTokenAsync(host);
        var request = McpRequest(token, cookie: null);
        request.Headers.TryAddWithoutValidation("Origin", "https://evil.example");

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<string> CreateTokenAsync(ServerModeHost host)
    {
        await using var scope = host.App.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<McpTokenService>().CreateAsync("probe", null, CancellationToken.None);
        return created.Token.ShouldNotBeNull().Token;
    }

    private static HttpRequestMessage McpRequest(string token, string? cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(ListTools, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Accept", McpSdkFactsTests.BothAcceptTypes);
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        return request;
    }
}
