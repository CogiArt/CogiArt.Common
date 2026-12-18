// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Common.Api.McpClient;
using Klacks.Common.Api.McpClient.Remote;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Service;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Common.Api.McpClient.Tools;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Common.Api.Tests.McpClient;

/// <summary>
/// A run's tool call against a stateful SDK server that really goes away in the middle of the operation: the host is stopped and a new
/// one started on the same port after initialize and before tools/call leaves the client (the request is held at
/// <see cref="McpRequestPause"/>), or the host is stopped while tools/call is in progress (the tool already ran, or the answer's headers
/// were already sent). Each time the call ends in a fixed outcome well within its deadline, the tool runs at most once and never on the
/// new instance, the new instance answers the old session id with 404 and sees no second initialize, the audit row names the outcome,
/// the slot is free and the next operation runs against the new instance in a new session.
/// </summary>
[TestFixture]
public class McpClientStatefulRestartTests
{
    private const string Token = "peer_token_restart";
    private const string ConnectionKey = "peer";
    private const string ConnectionName = "Peer app";
    private const string KeySeparator = "__";
    private const string InitializeMethod = "initialize";
    private const string ToolsCallMethod = "tools/call";
    private const string ToolRanText = "tool ran";
    private const int CallDeadlineSeconds = 10;
    private const int RebindAttempts = 50;
    private static readonly TimeSpan RebindDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ToolHoldLimit = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private McpRequestPause _pause = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token, stateless: false);
        _pause = new McpRequestPause(ToolsCallMethod);
        _services = McpClientServices.Build(
            TimeProvider.System,
            options =>
            {
                options.MaxConcurrentCalls = 1;
                options.CallDeadlineSeconds = CallDeadlineSeconds;
            },
            collection =>
            {
                collection.AddSingleton<Klacks.Common.Api.Core.ICurrentOwnerId>(new TestOwnerId());
                collection.AddHttpClient(McpClientHttpClientNames.Remote).AddHttpMessageHandler(() => new McpRequestPauseHandler(_pause));
            });
        var connectionId = (await Scoped<McpClientConnectionService>().AddAsync(ConnectionKey, ConnectionName, _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(connectionId, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }
    }

    [TearDown]
    public async Task TearDown()
    {
        _pause.Release();
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task A_restart_between_initialize_and_tools_call_ends_in_a_fixed_outcome_without_running_the_tool()
    {
        _pause.Armed = true;
        var old = _peer;
        var watch = Stopwatch.StartNew();

        var call = Run().CallToolAsync(ReadKey, null, CancellationToken.None);
        await _pause.Reached.WaitAsync(HangGuard);
        var oldSession = old.IssuedSessions.Last();
        await RestartAsync();
        _pause.Release();
        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(CallDeadlineSeconds));
        old.CallArguments.ShouldBeEmpty();
        old.Methods.ShouldNotContain(ToolsCallMethod);
        _peer.CallArguments.ShouldBeEmpty();
        _peer.SessionRequests.ShouldNotContain(request => request.Key == InitializeMethod);
        _peer.SessionRequests.Single(request => request.Key == ToolsCallMethod).Value.ShouldBe(oldSession);
        _peer.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status404NotFound);
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.ProtocolError);
        await TheNextCallRunsOnTheNewInstanceAsync(oldSession);
    }

    [Test]
    public async Task A_stop_while_the_tool_runs_ends_in_a_fixed_outcome_and_the_tool_ran_once()
    {
        var old = _peer;
        var ran = 0;
        using var toolRunning = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        old.OnCall = _ =>
        {
            Interlocked.Increment(ref ran);
            toolRunning.Set();
            letGo.Wait(ToolHoldLimit);
            return McpPeerHost.Text(ToolRanText);
        };
        var watch = Stopwatch.StartNew();

        var call = Run().CallToolAsync(ReadKey, null, CancellationToken.None);
        await WaitUntilAsync(() => toolRunning.IsSet);
        var oldSession = old.IssuedSessions.Last();
        try
        {
            await RestartAsync();
        }
        finally
        {
            letGo.Set();
        }

        var result = await call.WaitAsync(HangGuard);

        old.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status200OK);
        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(CallDeadlineSeconds));
        ran.ShouldBe(1);
        _peer.Methods.ShouldNotContain(ToolsCallMethod);
        _peer.SessionRequests.ShouldNotContain(request => request.Key == InitializeMethod);
        _peer.CallArguments.ShouldBeEmpty();
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.ProtocolError);
        await TheNextCallRunsOnTheNewInstanceAsync(oldSession);
    }

    [Test]
    public async Task A_stop_after_the_answer_started_ends_in_a_fixed_outcome()
    {
        var old = _peer;
        old.StallCalls = true;
        var watch = Stopwatch.StartNew();

        var call = Run().CallToolAsync(ReadKey, null, CancellationToken.None);
        await WaitUntilAsync(() => old.Answers.Any(answer => answer.Key == ToolsCallMethod));
        var oldSession = old.IssuedSessions.Last();
        await RestartAsync();
        var result = await call.WaitAsync(HangGuard);

        old.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status200OK);
        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(CallDeadlineSeconds));
        old.CallArguments.ShouldBeEmpty();
        _peer.Methods.ShouldNotContain(ToolsCallMethod);
        _peer.SessionRequests.ShouldNotContain(request => request.Key == InitializeMethod);
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.ProtocolError);
        await TheNextCallRunsOnTheNewInstanceAsync(oldSession);
    }

    private async Task TheNextCallRunsOnTheNewInstanceAsync(string oldSession)
    {
        var next = await Run().CallToolAsync(ReadKey, null, CancellationToken.None).WaitAsync(HangGuard);

        next.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        _peer.CallArguments.ShouldHaveSingleItem();
        _peer.IssuedSessions.Distinct().ShouldHaveSingleItem().ShouldNotBe(oldSession);
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.Ok);
    }

    private async Task RestartAsync()
    {
        var port = _peer.Port;
        await _peer.DisposeAsync();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                _peer = await McpPeerHost.StartAsync(Token, stateless: false, port: port);
                return;
            }
            catch (IOException) when (attempt < RebindAttempts)
            {
                await Task.Delay(RebindDelay);
            }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            watch.Elapsed.ShouldBeLessThan(HangGuard);
            await Task.Delay(PollInterval);
        }
    }

    private McpClientRun Run() => Scoped<IKcMcpClientService>().BeginRun();

    private static string ReadKey => ConnectionKey + KeySeparator + McpPeerHost.ReadToolName;

    private static async Task<McpClientCall> LastAuditAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().AsNoTracking().OrderByDescending(row => row.Id).FirstAsync();
    }

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
