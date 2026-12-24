// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// <see cref="McpClientCallOutcome.OutcomeUnknown"/> against a stateful SDK server: a writing tool's call that left the client and then
/// broke off without a refusal (the host stopped while the tool ran, the host stopped after the answer started, the deadline after the
/// request was sent) ends in OutcomeUnknown with the fixed notice naming the connection, while a reading tool keeps ProtocolError or
/// Timeout; a call held before it left the client (host restarted meanwhile, the new one answers 404), a 404 for a session the server
/// no longer knows and an unreachable server keep their outcome for a writing tool too. OutcomeUnknown burns the confirmation (a second
/// confirmation finds nothing), the same write in the run is refused as repeated, the tool ran once, and the audit row says
/// OutcomeUnknown.
/// </summary>
[TestFixture]
public class McpClientOutcomeUnknownTests
{
    private const string Token = "peer_token_unknown";
    private const string ConnectionKey = "peer";
    private const string ConnectionName = "Peer app";
    private const string KeySeparator = "__";
    private const string ToolsCallMethod = "tools/call";
    private const string TextArgument = "text";
    private const string DraftText = "draft";
    private const string ToolRanText = "tool ran";
    private const int CallDeadlineSeconds = 10;
    private const int DeadlineSlackSeconds = 4;
    private const int ResponseCapBytes = 16 * 1024;
    private const int OverCapChars = 40 * 1024;
    private const string RemoteRefusal = "refused by the tool server";
    private const int ServerDefinedErrorCode = -32099;
    private const int AppErrorCode = 42;
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ToolHoldLimit = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private McpRequestPause _pause = null!;
    private McpClientRun _run = null!;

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
                options.MaxResponseBytes = ResponseCapBytes;
            },
            collection =>
            {
                collection.AddSingleton<ICurrentOwnerId>(new TestOwnerId());
                collection.AddHttpClient(McpClientHttpClientNames.Remote).AddHttpMessageHandler(() => new McpRequestPauseHandler(_pause));
            });
        var connectionId = (await Scoped<McpClientConnectionService>().AddAsync(ConnectionKey, ConnectionName, _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(connectionId, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }

        _run = Scoped<IKcMcpClientService>().BeginRun(false);
    }

    [TearDown]
    public async Task TearDown()
    {
        _pause.Release();
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [TestCase(true, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpClientCallOutcome.ProtocolError)]
    public async Task A_stop_while_the_tool_runs(bool writes, McpClientCallOutcome expected)
    {
        var ran = 0;
        using var toolRunning = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        _peer.OnCall = _ =>
        {
            Interlocked.Increment(ref ran);
            toolRunning.Set();
            letGo.Wait(ToolHoldLimit);
            return McpPeerHost.Text(ToolRanText);
        };

        var call = CallAsync(writes);
        await WaitUntilAsync(() => toolRunning.IsSet);
        try
        {
            _peer = await _peer.RestartAsync();
        }
        finally
        {
            letGo.Set();
        }

        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(expected);
        ran.ShouldBe(1);
        (await LastAuditAsync()).Outcome.ShouldBe((short)expected);
    }

    [TestCase(true, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpClientCallOutcome.ProtocolError)]
    public async Task A_stop_after_the_answer_started(bool writes, McpClientCallOutcome expected)
    {
        var old = _peer;
        old.StallCalls = true;

        var call = CallAsync(writes);
        await WaitUntilAsync(() => old.Answers.Any(answer => answer.Key == ToolsCallMethod));
        _peer = await old.RestartAsync();
        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(expected);
        (await LastAuditAsync()).Outcome.ShouldBe((short)expected);
    }

    [TestCase(true, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpClientCallOutcome.Timeout)]
    public async Task The_deadline_after_the_call_was_sent(bool writes, McpClientCallOutcome expected)
    {
        _peer.StallCalls = true;
        var watch = Stopwatch.StartNew();

        var result = await CallAsync(writes).WaitAsync(HangGuard);

        result.Outcome.ShouldBe(expected);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(CallDeadlineSeconds + DeadlineSlackSeconds));
        _peer.Methods.ShouldContain(ToolsCallMethod);
        (await LastAuditAsync()).Outcome.ShouldBe((short)expected);
    }

    [Test]
    public async Task A_write_held_before_it_left_the_client_keeps_protocol_error()
    {
        var waiting = await WaitingWriteAsync();
        _pause.Armed = true;

        var call = _run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);
        await _pause.Reached.WaitAsync(HangGuard);
        var old = _peer;
        _peer = await old.RestartAsync();
        _pause.Release();
        var result = await call.WaitAsync(HangGuard);

        _peer.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status404NotFound);
        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        result.ConnectionName.ShouldBeNull();
        old.CallArguments.ShouldBeEmpty();
        _peer.CallArguments.ShouldBeEmpty();
    }

    [Test]
    public async Task A_write_held_before_it_left_the_client_to_a_server_that_is_gone_stays_unreachable()
    {
        var waiting = await WaitingWriteAsync();
        _pause.Armed = true;

        var call = _run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);
        await _pause.Reached.WaitAsync(HangGuard);
        await _peer.DisposeAsync();
        _pause.Release();
        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(McpClientCallOutcome.Unreachable);
        _peer.CallArguments.ShouldBeEmpty();
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.Unreachable);
    }

    [TestCase(true, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpClientCallOutcome.ServerError)]
    public async Task A_server_error_answer_to_the_call(bool writes, McpClientCallOutcome expected)
    {
        _peer.CallStatus = StatusCodes.Status500InternalServerError;

        (await CallAsync(writes)).Outcome.ShouldBe(expected);
    }

    [TestCase(true, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpClientCallOutcome.ResponseTooLarge)]
    public async Task An_answer_over_the_cap(bool writes, McpClientCallOutcome expected)
    {
        _peer.OnCall = _ => McpPeerHost.Text(new string('x', OverCapChars));

        (await CallAsync(writes)).Outcome.ShouldBe(expected);
        _peer.CallArguments.ShouldHaveSingleItem();
    }

    [TestCase(true, McpErrorCode.InvalidRequest, McpClientCallOutcome.ProtocolError)]
    [TestCase(true, McpErrorCode.MethodNotFound, McpClientCallOutcome.ProtocolError)]
    [TestCase(true, McpErrorCode.InvalidParams, McpClientCallOutcome.ProtocolError)]
    [TestCase(true, McpErrorCode.HeaderMismatch, McpClientCallOutcome.ProtocolError)]
    [TestCase(true, McpErrorCode.UnsupportedProtocolVersion, McpClientCallOutcome.ProtocolError)]
    [TestCase(true, McpErrorCode.InternalError, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(true, McpErrorCode.ParseError, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(true, McpErrorCode.MissingRequiredClientCapability, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(true, McpErrorCode.UrlElicitationRequired, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(true, (McpErrorCode)ServerDefinedErrorCode, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(true, (McpErrorCode)AppErrorCode, McpClientCallOutcome.OutcomeUnknown)]
    [TestCase(false, McpErrorCode.InvalidParams, McpClientCallOutcome.ProtocolError)]
    [TestCase(false, McpErrorCode.InternalError, McpClientCallOutcome.ProtocolError)]
    [TestCase(false, (McpErrorCode)AppErrorCode, McpClientCallOutcome.ProtocolError)]
    public async Task A_json_rpc_error_answer_to_the_call(bool writes, McpErrorCode code, McpClientCallOutcome expected)
    {
        _peer.OnCall = _ => throw new McpProtocolException(RemoteRefusal, code);

        (await CallAsync(writes)).Outcome.ShouldBe(expected);
        _peer.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status200OK);
    }

    [Test]
    public async Task A_caller_abort_after_the_write_was_sent_is_returned_and_audited_as_unknown()
    {
        _peer.StallCalls = true;
        var waiting = await WaitingWriteAsync();
        using var caller = new CancellationTokenSource();

        var call = _run.ConfirmAsync(waiting.Pending!.Id, caller.Token);
        await WaitUntilAsync(() => _peer.Answers.Any(answer => answer.Key == ToolsCallMethod));
        await caller.CancelAsync();
        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(McpClientCallOutcome.OutcomeUnknown);
        result.ConnectionName.ShouldBe(ConnectionName);
        var audit = await LastAuditAsync();
        audit.Kind.ShouldBe(McpClientAuditKind.ConfirmationGiven);
        audit.Outcome.ShouldBe((short)McpClientCallOutcome.OutcomeUnknown);
        (await _run.ConfirmAsync(waiting.Pending.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.PendingNotFound);
        (await _run.CallToolAsync(WriteKey, Draft(), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RepeatedWriteRefused);
    }

    [Test]
    public async Task A_caller_abort_while_the_written_tool_runs_is_returned_as_unknown()
    {
        using var toolRunning = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        _peer.OnCall = _ =>
        {
            toolRunning.Set();
            letGo.Wait(ToolHoldLimit);
            return McpPeerHost.Text(ToolRanText);
        };
        var waiting = await WaitingWriteAsync();
        using var caller = new CancellationTokenSource();

        var call = _run.ConfirmAsync(waiting.Pending!.Id, caller.Token);
        await WaitUntilAsync(() => toolRunning.IsSet);
        await caller.CancelAsync();
        McpClientCallResult result;
        try
        {
            result = await call.WaitAsync(HangGuard);
        }
        finally
        {
            letGo.Set();
        }

        result.Outcome.ShouldBe(McpClientCallOutcome.OutcomeUnknown);
        (await LastAuditAsync()).Outcome.ShouldBe((short)McpClientCallOutcome.OutcomeUnknown);
    }

    [Test]
    public async Task A_caller_abort_before_the_write_was_sent_still_throws_without_an_audit_row()
    {
        var waiting = await WaitingWriteAsync();
        var rowsBefore = await AuditCountAsync();
        _pause.Armed = true;
        using var caller = new CancellationTokenSource();

        var call = _run.ConfirmAsync(waiting.Pending!.Id, caller.Token);
        await _pause.Reached.WaitAsync(HangGuard);
        await caller.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => call.WaitAsync(HangGuard));
        (await AuditCountAsync()).ShouldBe(rowsBefore);
        _peer.Methods.ShouldNotContain(ToolsCallMethod);
        (await _run.ConfirmAsync(waiting.Pending.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.PendingNotFound);
    }

    [Test]
    public async Task A_caller_abort_after_a_read_was_sent_still_throws()
    {
        _peer.StallCalls = true;
        var rowsBefore = await AuditCountAsync();
        using var caller = new CancellationTokenSource();

        var call = _run.CallToolAsync(ReadKey, null, caller.Token);
        await WaitUntilAsync(() => _peer.Answers.Any(answer => answer.Key == ToolsCallMethod));
        await caller.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => call.WaitAsync(HangGuard));
        (await AuditCountAsync()).ShouldBe(rowsBefore);
    }

    [Test]
    public async Task A_write_whose_session_the_server_no_longer_knows_keeps_protocol_error()
    {
        _peer.ForgetSessionOn = ToolsCallMethod;

        var result = await CallAsync(writes: true);

        _peer.Answers.Single(answer => answer.Key == ToolsCallMethod).Value.ShouldBe(StatusCodes.Status404NotFound);
        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        _peer.CallArguments.ShouldBeEmpty();
    }

    [Test]
    public async Task A_write_to_an_unreachable_server_stays_unreachable()
    {
        var waiting = await WaitingWriteAsync();
        await _peer.DisposeAsync();

        var result = await _run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.Unreachable);
    }

    [Test]
    public async Task An_unknown_outcome_burns_the_confirmation_and_refuses_the_same_write_again()
    {
        var ran = 0;
        using var toolRunning = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        _peer.OnCall = _ =>
        {
            Interlocked.Increment(ref ran);
            toolRunning.Set();
            letGo.Wait(ToolHoldLimit);
            return McpPeerHost.Text(ToolRanText);
        };
        var waiting = await WaitingWriteAsync();

        var call = _run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);
        await WaitUntilAsync(() => toolRunning.IsSet);
        try
        {
            _peer = await _peer.RestartAsync();
        }
        finally
        {
            letGo.Set();
        }

        var result = await call.WaitAsync(HangGuard);

        result.Outcome.ShouldBe(McpClientCallOutcome.OutcomeUnknown);
        result.Content.ShouldBeNull();
        result.ConnectionName.ShouldBe(ConnectionName);
        result.Text.ShouldBe(McpClientOutcomeUnknownTexts.For(ConnectionName));
        var audit = await LastAuditAsync();
        audit.Kind.ShouldBe(McpClientAuditKind.ConfirmationGiven);
        audit.Outcome.ShouldBe((short)McpClientCallOutcome.OutcomeUnknown);
        (await _run.ConfirmAsync(waiting.Pending.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.PendingNotFound);
        (await _run.CallToolAsync(WriteKey, Draft(), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RepeatedWriteRefused);
        ran.ShouldBe(1);
        _peer.CallArguments.ShouldBeEmpty();
    }

    private async Task<McpClientCallResult> CallAsync(bool writes)
    {
        if (!writes)
        {
            return await _run.CallToolAsync(ReadKey, null, CancellationToken.None);
        }

        var waiting = await WaitingWriteAsync();
        return await _run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);
    }

    private async Task<McpClientCallResult> WaitingWriteAsync()
    {
        var waiting = await _run.CallToolAsync(WriteKey, Draft(), CancellationToken.None);
        waiting.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        return waiting;
    }

    private static JsonObject Draft() => new() { [TextArgument] = DraftText };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            watch.Elapsed.ShouldBeLessThan(HangGuard);
            await Task.Delay(PollInterval);
        }
    }

    private static string ReadKey => ConnectionKey + KeySeparator + McpPeerHost.ReadToolName;

    private static string WriteKey => ConnectionKey + KeySeparator + McpPeerHost.WriteToolName;

    private static async Task<McpClientCall> LastAuditAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().AsNoTracking().OrderByDescending(row => row.Id).FirstAsync();
    }

    private static async Task<int> AuditCountAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().CountAsync();
    }

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
