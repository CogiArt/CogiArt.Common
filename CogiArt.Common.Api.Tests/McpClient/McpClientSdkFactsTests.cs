// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Clients;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// What the MCP SDK client (ModelContextProtocol.Core 2.4.0) does on the wire with the McpClient area's HTTP stack, pinned so an SDK
/// update that changes it fails here first: tools are listed and called against a stateless peer; a redirect is an
/// <see cref="HttpRequestException"/> and its target gets nothing; a <c>Set-Cookie</c> never comes back; an answer over the cap ends in
/// <see cref="LlmResponseTooLargeException"/> unchanged; a body that stalls after the headers ends only by the caller's token; the client
/// survives the disposal of an SDK client; two transports on one client each send only their own token; against a 2.4.0 server the
/// client connects with <c>server/discover</c> alone (no <c>initialize</c>) and no request advertises sampling, elicitation or roots; a
/// tool called by name (the area's path) copies no argument into an <c>Mcp-Param-*</c> header, also when its schema asks for it with
/// <c>x-mcp-header</c> (the proposal's spike saw the copy on another path).
/// </summary>
[TestFixture]
public class McpClientSdkFactsTests
{
    private const string Token = "peer_token_a";
    private McpPeerHost _peer = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        _peer = await McpPeerHost.StartAsync(Token);
        _client = SdkClientStack.Client();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task Tools_are_listed_and_called_and_the_client_survives_the_sdk_client()
    {
        await using (var mcp = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None))
        {
            var listed = await mcp.ListToolsAsync(new ListToolsRequestParams(), CancellationToken.None);
            listed.Tools.Select(tool => tool.Name).ShouldBe([McpPeerHost.ReadToolName, McpPeerHost.WriteToolName]);
            listed.Tools[0].Annotations!.ReadOnlyHint.ShouldBe(true);
            var called = await mcp.CallToolAsync(new CallToolRequestParams { Name = McpPeerHost.ReadToolName }, CancellationToken.None);
            called.Content.OfType<TextContentBlock>().Single().Text.ShouldBe("ok:" + McpPeerHost.ReadToolName);
            mcp.ServerInfo.Name.ShouldBe(McpPeerHost.ServerName);
        }

        await using var again = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None);
        again.ServerInfo.Version.ShouldBe(McpPeerHost.ServerVersion);
    }

    [TestCase(302)]
    [TestCase(307)]
    public async Task A_redirect_is_refused_and_its_target_gets_nothing(int status)
    {
        await using var redirect = new RawLoopbackServer(
            $"HTTP/1.1 {status} Moved\r\nLocation: {_peer.BaseUrl}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        await Should.ThrowAsync<HttpRequestException>(() => SdkClientStack.ConnectAsync(_client, redirect.Url(), Token, CancellationToken.None));

        redirect.Requests.ShouldBeGreaterThan(0);
        _peer.Requests.ShouldBe(0);
    }

    [Test]
    public async Task A_cookie_set_by_the_server_never_comes_back()
    {
        _peer.SetCookie = "trap=1; Path=/";

        await using var mcp = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None);
        await mcp.ListToolsAsync(new ListToolsRequestParams(), CancellationToken.None);

        _peer.Requests.ShouldBeGreaterThan(1);
        _peer.Cookies.ShouldBeEmpty();
    }

    [Test]
    public async Task An_answer_over_the_cap_ends_in_the_cap_exception_at_once()
    {
        _peer.Tools = [McpPeerHost.ReadTool(new string('x', SdkClientStack.DefaultCapBytes * 2))];
        await using var mcp = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None);
        var watch = Stopwatch.StartNew();

        await Should.ThrowAsync<LlmResponseTooLargeException>(() => mcp.ListToolsAsync(new ListToolsRequestParams(), CancellationToken.None).AsTask());

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Test]
    public async Task A_body_that_stalls_after_the_headers_ends_only_by_the_callers_token()
    {
        await using var stall = new RawLoopbackServer(
            "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\n\r\n", holdOpen: true);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var watch = Stopwatch.StartNew();

        await Should.ThrowAsync<OperationCanceledException>(() => SdkClientStack.ConnectAsync(_client, stall.Url(), Token, deadline.Token));

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task Two_transports_on_one_client_each_send_only_their_own_token()
    {
        await using var second = await McpPeerHost.StartAsync("peer_token_b");

        await using (await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None))
        await using (await SdkClientStack.ConnectAsync(_client, second.BaseUrl, second.Token, CancellationToken.None))
        {
        }

        _peer.Authorizations.ShouldAllBe(value => value == "Bearer " + Token);
        second.Authorizations.ShouldAllBe(value => value == "Bearer peer_token_b");
    }

    [Test]
    public async Task The_client_discovers_without_initialize_and_advertises_no_sampling_elicitation_or_roots()
    {
        await using var mcp = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None);
        await mcp.ListToolsAsync(new ListToolsRequestParams(), CancellationToken.None);

        _peer.Methods.ShouldBe(["server/discover", "tools/list"]);
        _peer.Bodies.ShouldAllBe(body => !body.Contains("sampling") && !body.Contains("elicitation") && !body.Contains("roots"));
    }

    [Test]
    public async Task A_tool_called_by_name_copies_no_argument_into_a_header()
    {
        _peer.Tools =
        [
            new Tool
            {
                Name = "peer_search",
                InputSchema = JsonDocument.Parse("{\"type\":\"object\",\"properties\":{\"q\":{\"type\":\"string\",\"x-mcp-header\":\"Query\"}}}").RootElement,
            },
        ];
        await using var mcp = await SdkClientStack.ConnectAsync(_client, _peer.BaseUrl, Token, CancellationToken.None);
        await mcp.ListToolsAsync(new ListToolsRequestParams(), CancellationToken.None);

        await mcp.CallToolAsync(
            "peer_search", new Dictionary<string, object?> { ["q"] = "needle" }, cancellationToken: CancellationToken.None);

        _peer.CallArguments.Single()!["q"]!.GetValue<string>().ShouldBe("needle");
        _peer.ParamHeaders.ShouldBeEmpty();
    }
}
