// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Hosting;
using CogiArt.Common.Api.Mcp;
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
    private const string Partner = "partner";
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

    [TestCase(McpServerAccess.ThisMachine, "127.0.0.1", "/mcp", HttpStatusCode.OK)]
    [TestCase(McpServerAccess.ThisMachine, "::1", "/mcp", HttpStatusCode.OK)]
    [TestCase(McpServerAccess.ThisMachine, "::ffff:127.0.0.1", "/mcp", HttpStatusCode.OK)]
    [TestCase(McpServerAccess.ThisMachine, "203.0.113.5", "/mcp", HttpStatusCode.NotFound)]
    [TestCase(McpServerAccess.ThisMachine, "10.0.0.5", "/mcp", HttpStatusCode.NotFound)]
    [TestCase(McpServerAccess.ThisMachine, null, "/mcp", HttpStatusCode.NotFound)]
    [TestCase(McpServerAccess.ThisMachine, "203.0.113.5", "//MCP/", HttpStatusCode.NotFound)]
    [TestCase(McpServerAccess.Closed, "127.0.0.1", "/mcp", HttpStatusCode.NotFound)]
    public async Task The_server_access_of_the_route(McpServerAccess access, string? client, string path, HttpStatusCode expected)
    {
        await using var host = await ServerModeHost.StartAsync(mcp: true, mcpOptions: mcp => mcp.ServerAccess = access);
        var request = McpRequest(await CreateTokenAsync(host), cookie: null, path);
        if (client is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", client);
        }

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [TestCase(McpServerAccess.Closed, HttpStatusCode.NotFound)]
    [TestCase(McpServerAccess.ThisMachine, HttpStatusCode.OK)]
    public async Task A_token_issued_for_a_partner_opens_the_route_only_when_it_is_open_to_this_machine(McpServerAccess access, HttpStatusCode expected)
    {
        await using var host = await ServerModeHost.StartAsync(mcp: true, mcpOptions: mcp =>
        {
            mcp.ServerAccess = access;
            mcp.AppPartners = [new KcMcpAppPartner(Partner, "Partner app", mcp.DefaultScope)];
        });
        await using var scope = host.App.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<McpAppTokenService>().IssueAsync(Partner, again: false, CancellationToken.None);
        var request = McpRequest(issued.Secret.ShouldNotBeNull().Token, cookie: null);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task This_machine_still_needs_a_token()
    {
        await using var host = await ServerModeHost.StartAsync(mcp: true, mcpOptions: mcp => mcp.ServerAccess = McpServerAccess.ThisMachine);
        var request = McpRequest("kc_nonsense", cookie: null);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_proxy_elsewhere_is_never_this_machine()
    {
        await using var host = await ServerModeHost.StartAsync(
            mcp: true,
            mcpOptions: mcp => mcp.ServerAccess = McpServerAccess.ThisMachine,
            hosting: hosting => hosting.TrustedProxyNetwork = "10.20.0.0/24",
            configuration: new Dictionary<string, string?> { ["urls"] = "http://10.20.0.1:5080" },
            services: services => services.AddTransient<IStartupFilter, TestCallerStartupFilter>());
        var request = McpRequest(await CreateTokenAsync(host), cookie: null);
        request.Headers.TryAddWithoutValidation(ServerPipelineTests.CallerHeader, "10.20.0.7");
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<string> CreateTokenAsync(ServerModeHost host)
    {
        await using var scope = host.App.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<McpTokenService>().CreateAsync("probe", null, CancellationToken.None);
        return created.Token.ShouldNotBeNull().Token;
    }

    private static HttpRequestMessage McpRequest(string token, string? cookie, string path = "/mcp")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(ServerModeHost.PublicOrigin + path))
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
