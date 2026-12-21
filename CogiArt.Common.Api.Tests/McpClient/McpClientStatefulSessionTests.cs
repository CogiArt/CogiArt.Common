// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Remote;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The area's remote client against a stateful SDK server (ModelContextProtocol.AspNetCore 2.4.0, <c>Stateless = false</c>, so it
/// issues <c>Mcp-Session-Id</c>): the issued id is carried on every following request of the same operation and on nothing else; each
/// operation opens its own session; disposal ends the session with a DELETE that names it, bounded also when the server never answers
/// it (the slot is free again at once); a session the server no longer knows (evicted or restarted, simulated by handing the SDK server
/// an id it never issued) ends the operation with a fixed outcome, without a second initialize and without the tool being run; the
/// server name is checked before tools/call; the standalone GET stream stays off.
/// </summary>
[TestFixture]
public class McpClientStatefulSessionTests
{
    private const string Token = "peer_token_stateful";
    private const string OtherServerName = "other-server";
    private const string InitializeMethod = "initialize";
    private const string InitializedNotification = "notifications/initialized";
    private const string ToolsListMethod = "tools/list";
    private const string ToolsCallMethod = "tools/call";
    private const int DeadlineSeconds = 10;
    private const string OtherVersion = "9.9.9";
    private const string TextArgument = "text";
    private const string ArgumentValue = "hi";
    private const string BearerPrefix = "Bearer ";
    private const int EndBoundSlackSeconds = 3;
    private const int MaxTools = 64;
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan StalledEndBound = TimeSpan.FromSeconds(McpClientSessionEndHandler.SessionEndSeconds + EndBoundSlackSeconds);
    private static readonly TimeSpan TimerSlack = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        _peer = await McpPeerHost.StartAsync(Token, stateless: false);
        _services = McpClientServices.Build(TimeProvider.System, options => options.MaxConcurrentCalls = 1);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task The_issued_session_id_is_carried_on_every_following_request_of_the_operation()
    {
        var called = await CallAsync(McpPeerHost.ServerName);

        called.Failure.ShouldBeNull();
        var session = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();
        session.ShouldNotBeNullOrWhiteSpace();
        var requests = _peer.SessionRequests.ToList();
        UpToInitialize(requests).ShouldAllBe(request => request.Value == null);
        AfterInitialize(requests).ShouldAllBe(request => request.Value == session);
        AfterInitialize(requests).Select(request => request.Key).ShouldBe([InitializedNotification, ToolsCallMethod, HttpMethods.Delete]);
    }

    [Test]
    public async Task Each_operation_opens_its_own_session_and_never_sends_an_earlier_one()
    {
        (await Client.TestAsync(_peer.BaseUrl, Token, DeadlineSeconds, CancellationToken.None)).Failure.ShouldBeNull();
        var first = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();
        var firstCount = _peer.SessionRequests.Count;

        (await CallAsync(McpPeerHost.ServerName)).Failure.ShouldBeNull();

        var second = _peer.IssuedSessions.Distinct().Where(id => id != first).ShouldHaveSingleItem();
        var secondRequests = _peer.SessionRequests.Skip(firstCount).ToList();
        UpToInitialize(secondRequests).ShouldAllBe(request => request.Value == null);
        AfterInitialize(secondRequests).ShouldAllBe(request => request.Value == second);
    }

    [Test]
    public async Task Disposal_ends_the_session_with_a_delete_that_names_it()
    {
        (await CallAsync(McpPeerHost.ServerName)).Failure.ShouldBeNull();

        var session = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();
        var delete = _peer.SessionRequests.Where(request => request.Key == HttpMethods.Delete).ShouldHaveSingleItem();
        delete.Value.ShouldBe(session);
        _peer.SessionRequests.Last().Key.ShouldBe(HttpMethods.Delete);
    }

    [Test]
    public async Task A_stalled_delete_is_cut_at_the_bound_and_frees_the_slot()
    {
        _peer.StallDeletes = true;
        var watch = Stopwatch.StartNew();

        var call = CallAsync(McpPeerHost.ServerName);
        (await Task.WhenAny(call, Task.Delay(HangGuard))).ShouldBe(call);
        var elapsed = watch.Elapsed;

        (await call).Failure.ShouldBeNull();
        elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(McpClientSessionEndHandler.SessionEndSeconds) - TimerSlack);
        elapsed.ShouldBeLessThan(StalledEndBound);
        var session = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();
        _peer.SessionRequests.Single(request => request.Key == HttpMethods.Delete).Value.ShouldBe(session);
        _peer.StallDeletes = false;
        (await Client.TestAsync(_peer.BaseUrl, Token, DeadlineSeconds, CancellationToken.None)).Failure.ShouldBeNull();
    }

    [TestCase(InitializedNotification)]
    [TestCase(ToolsCallMethod)]
    public async Task A_session_the_server_no_longer_knows_ends_the_call_with_a_fixed_outcome(string forgottenOn)
    {
        _peer.ForgetSessionOn = forgottenOn;
        var watch = Stopwatch.StartNew();

        var call = CallAsync(McpPeerHost.ServerName);
        (await Task.WhenAny(call, Task.Delay(HangGuard))).ShouldBe(call);

        var result = await call;
        _peer.Answers.First(answer => answer.Key == forgottenOn).Value.ShouldBe(StatusCodes.Status404NotFound);
        result.Failure.ShouldBe(McpClientRemoteFailure.ProtocolError);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(DeadlineSeconds));
        _peer.CallArguments.ShouldBeEmpty();
        _peer.SessionRequests.Count(request => request.Key == InitializeMethod).ShouldBe(1);
        var failedSession = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();

        _peer.ForgetSessionOn = null;
        (await CallAsync(McpPeerHost.ServerName)).Failure.ShouldBeNull();

        _peer.IssuedSessions.Distinct().Where(id => id != failedSession).ShouldHaveSingleItem();
        _peer.CallArguments.ShouldHaveSingleItem();
    }

    [TestCase(StatusCodes.Status404NotFound)]
    [TestCase(StatusCodes.Status500InternalServerError)]
    public async Task A_refused_session_end_does_not_turn_a_done_call_into_a_failure(int deleteStatus)
    {
        _peer.DeleteStatus = deleteStatus;

        var called = await CallAsync(McpPeerHost.ServerName);

        _peer.Answers.Single(answer => answer.Key == HttpMethods.Delete).Value.ShouldBe(deleteStatus);
        called.Failure.ShouldBeNull();
        _peer.CallArguments.ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_session_the_server_no_longer_knows_ends_a_listing_with_a_fixed_outcome()
    {
        _peer.ForgetSessionOn = ToolsListMethod;

        var listed = await Client.ListAsync(_peer.BaseUrl, Token, MaxTools, DeadlineSeconds, CancellationToken.None);

        _peer.Answers.First(answer => answer.Key == ToolsListMethod).Value.ShouldBe(StatusCodes.Status404NotFound);
        listed.Failure.ShouldBe(McpClientRemoteFailure.ProtocolError);
        listed.Value.ShouldBeNull();
        _peer.SessionRequests.Count(request => request.Key == InitializeMethod).ShouldBe(1);
        var failedSession = _peer.IssuedSessions.Distinct().ShouldHaveSingleItem();

        _peer.ForgetSessionOn = null;
        (await CallAsync(McpPeerHost.ServerName)).Failure.ShouldBeNull();

        _peer.IssuedSessions.Distinct().Where(id => id != failedSession).ShouldHaveSingleItem();
        _peer.CallArguments.ShouldHaveSingleItem();
    }

    [Test]
    public async Task Another_server_name_ends_the_call_before_tools_call_and_still_ends_the_session()
    {
        await using var other = await McpPeerHost.StartAsync(Token, OtherServerName, stateless: false);

        var called = await Client.CallAsync(
            other.BaseUrl, Token, McpPeerHost.WriteToolName, new JsonObject { [TextArgument] = ArgumentValue }, McpPeerHost.ServerName, null, DeadlineSeconds,
            CancellationToken.None);

        called.Failure.ShouldBe(McpClientRemoteFailure.ServerChanged);
        other.Methods.ShouldNotContain(ToolsCallMethod);
        other.CallArguments.ShouldBeEmpty();
        var session = other.IssuedSessions.Distinct().ShouldHaveSingleItem();
        other.SessionRequests.Single(request => request.Key == HttpMethods.Delete).Value.ShouldBe(session);
    }

    [Test]
    public async Task Another_server_version_ends_the_call_before_tools_call()
    {
        var called = await Client.CallAsync(
            _peer.BaseUrl, Token, McpPeerHost.ReadToolName, null, McpPeerHost.ServerName, OtherVersion, DeadlineSeconds, CancellationToken.None);

        called.Failure.ShouldBe(McpClientRemoteFailure.VersionChanged);
        _peer.Methods.ShouldNotContain(ToolsCallMethod);
    }

    [Test]
    public async Task The_client_never_opens_the_standalone_get_stream()
    {
        (await Client.TestAsync(_peer.BaseUrl, Token, DeadlineSeconds, CancellationToken.None)).Failure.ShouldBeNull();
        (await Client.ListAsync(_peer.BaseUrl, Token, MaxTools, DeadlineSeconds, CancellationToken.None)).Failure.ShouldBeNull();
        (await CallAsync(McpPeerHost.ServerName)).Failure.ShouldBeNull();

        _peer.Methods.ShouldNotContain(HttpMethods.Get);
    }

    [Test]
    public async Task The_server_would_see_a_get_if_a_client_opened_the_stream()
    {
        using var http = SdkClientStack.Client();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(_peer.BaseUrl),
                TransportMode = HttpTransportMode.StreamableHttp,
                EnableStandaloneGetStream = true,
                AdditionalHeaders = new Dictionary<string, string> { [nameof(HttpRequestHeaders.Authorization)] = BearerPrefix + Token },
            },
            http,
            loggerFactory: null,
            ownsHttpClient: false);

        await using (await ModelContextProtocol.Client.McpClient.CreateAsync(transport, new McpClientOptions(), null, CancellationToken.None))
        {
            var watch = Stopwatch.StartNew();
            while (!_peer.Methods.Contains(HttpMethods.Get) && watch.Elapsed < HangGuard)
            {
                await Task.Delay(PollInterval);
            }
        }

        _peer.Methods.ShouldContain(HttpMethods.Get);
    }

    private static List<KeyValuePair<string, string?>> UpToInitialize(List<KeyValuePair<string, string?>> requests) =>
        requests.Take(requests.FindIndex(request => request.Key == InitializeMethod) + 1).ToList();

    private static List<KeyValuePair<string, string?>> AfterInitialize(List<KeyValuePair<string, string?>> requests) =>
        requests.Skip(requests.FindIndex(request => request.Key == InitializeMethod) + 1).ToList();

    private Task<McpClientRemoteResult<ModelContextProtocol.Protocol.CallToolResult>> CallAsync(string expectedName) =>
        Client.CallAsync(
            _peer.BaseUrl, Token, McpPeerHost.WriteToolName, new JsonObject { [TextArgument] = ArgumentValue }, expectedName, null, DeadlineSeconds,
            CancellationToken.None);

    private RemoteMcpServerClient Client => _services.GetRequiredService<RemoteMcpServerClient>();
}
