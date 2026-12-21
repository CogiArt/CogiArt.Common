// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The area's remote client through its real handler chain (named client, connect rule, size cap): it lists, calls and reports the
/// server, and turns each failure into its kind by status code and exception type only: a wrong token, 403, a redirect, a server error,
/// an answer that is no MCP, a closed port, an answer over the cap, a body that stalls after the headers (ends at the deadline, not
/// later: plan addition C at the client level), and no free slot within the deadline.
/// </summary>
[TestFixture]
public class RemoteMcpServerClientTests
{
    private const string Token = "peer_token_remote";
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        _peer = await McpPeerHost.StartAsync(Token);
        _services = McpClientServices.Build(TimeProvider.System, options =>
        {
            options.MaxResponseBytes = 16 * 1024;
            options.MaxConcurrentCalls = 1;
        });
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task It_tests_lists_and_calls()
    {
        var test = await Client.TestAsync(_peer.BaseUrl, Token, 10, CancellationToken.None);
        test.Failure.ShouldBeNull();
        test.Value!.Name.ShouldBe(McpPeerHost.ServerName);
        test.Value.Version.ShouldBe(McpPeerHost.ServerVersion);

        var listed = await Client.ListAsync(_peer.BaseUrl, Token, 64, 10, CancellationToken.None);
        listed.Value!.Tools.Select(tool => tool.Name).ShouldBe([McpPeerHost.ReadToolName, McpPeerHost.WriteToolName]);

        var called = await Client.CallAsync(_peer.BaseUrl, Token, McpPeerHost.WriteToolName, new JsonObject { ["text"] = "hi" }, McpPeerHost.ServerName, null, 10, CancellationToken.None);
        called.Failure.ShouldBeNull();
        _peer.CallArguments.Single()!["text"]!.GetValue<string>().ShouldBe("hi");
    }

    [Test]
    public async Task A_wrong_token_is_unauthorized() =>
        (await Client.TestAsync(_peer.BaseUrl, "wrong_token", 10, CancellationToken.None)).Failure.ShouldBe(McpClientRemoteFailure.Unauthorized);

    [TestCase("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", McpClientRemoteFailure.Unauthorized)]
    [TestCase("HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:1/x\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", McpClientRemoteFailure.Redirected)]
    [TestCase("HTTP/1.1 500 Oops\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", McpClientRemoteFailure.ServerError)]
    [TestCase("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 8\r\nConnection: close\r\n\r\nnot json", McpClientRemoteFailure.ProtocolError)]
    public async Task A_raw_answer_is_classified(string answer, McpClientRemoteFailure expected)
    {
        await using var server = new RawLoopbackServer(answer);

        (await Client.TestAsync(server.Url(), Token, 10, CancellationToken.None)).Failure.ShouldBe(expected);
    }

    [Test]
    public async Task A_closed_port_is_unreachable()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        (await Client.TestAsync($"http://127.0.0.1:{port}/mcp", Token, 10, CancellationToken.None)).Failure.ShouldBe(McpClientRemoteFailure.Unreachable);
    }

    [Test]
    public async Task An_answer_over_the_cap_is_too_large()
    {
        _peer.Tools = [McpPeerHost.ReadTool(new string('x', 40 * 1024))];

        (await Client.ListAsync(_peer.BaseUrl, Token, 64, 10, CancellationToken.None)).Failure.ShouldBe(McpClientRemoteFailure.TooLarge);
    }

    [Test]
    public async Task A_body_that_stalls_after_the_headers_ends_at_the_deadline()
    {
        await using var stall = new RawLoopbackServer("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\n", holdOpen: true);
        var watch = Stopwatch.StartNew();

        var result = await Client.TestAsync(stall.Url(), Token, 2, CancellationToken.None);

        result.Failure.ShouldBe(McpClientRemoteFailure.Timeout);
        watch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1.9));
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(6));
    }

    [Test]
    public async Task Without_a_free_slot_within_the_deadline_the_call_is_busy()
    {
        await using var stall = new RawLoopbackServer("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\n", holdOpen: true);
        var holding = Client.TestAsync(stall.Url(), Token, 4, CancellationToken.None);
        await Task.Delay(500);

        (await Client.TestAsync(_peer.BaseUrl, Token, 1, CancellationToken.None)).Failure.ShouldBe(McpClientRemoteFailure.Busy);
        (await holding).Failure.ShouldBe(McpClientRemoteFailure.Timeout);
    }

    [Test]
    public async Task A_server_that_never_answers_the_session_end_does_not_hold_the_call()
    {
        await using var stateful = await McpPeerHost.StartAsync(Token, stateless: false);
        stateful.StallDeletes = true;
        var watch = Stopwatch.StartNew();

        var call = Client.TestAsync(stateful.BaseUrl, Token, 2, CancellationToken.None);
        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(20)));

        finished.ShouldBe(call);
        (await call).Failure.ShouldBeNull();
        stateful.Methods.ShouldContain(HttpMethods.Delete);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
    }

    [Test]
    public async Task One_connection_gets_one_call_at_a_time()
    {
        _peer.StallCalls = true;
        await using var wide = McpClientServices.Build(TimeProvider.System, options => options.MaxConcurrentCalls = 2);
        var client = wide.GetRequiredService<RemoteMcpServerClient>();

        var first = client.CallAsync(_peer.BaseUrl, Token, McpPeerHost.ReadToolName, null, McpPeerHost.ServerName, null, 2, CancellationToken.None);
        await Task.Delay(300);
        var second = client.TestAsync(_peer.BaseUrl, Token, 3, CancellationToken.None);
        await Task.WhenAll(first, second);

        _peer.MaxActiveRequests.ShouldBe(1);
    }

    [Test]
    public async Task A_cancellation_by_the_caller_is_passed_on()
    {
        await using var stall = new RawLoopbackServer("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\n", holdOpen: true);
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        await Should.ThrowAsync<OperationCanceledException>(() => Client.TestAsync(stall.Url(), Token, 30, caller.Token));
    }

    private RemoteMcpServerClient Client => _services.GetRequiredService<RemoteMcpServerClient>();
}
