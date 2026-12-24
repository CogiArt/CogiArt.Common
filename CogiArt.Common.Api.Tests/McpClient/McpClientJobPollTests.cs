// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// Asking for a running job: the only argument is the job id the library itself read from the last result of the same connection in the
/// same run, and only a reading tool set to Allowed is asked.
/// </summary>
[TestFixture]
public class McpClientJobPollTests
{
    private const string Token = "peer_token_polls_A1";
    private const string JobId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    private const string ReadKey = "peer__" + McpPeerHost.ReadToolName;
    private const string WriteKey = "peer__" + McpPeerHost.WriteToolName;
    private const string OtherReadKey = "other__" + McpPeerHost.ReadToolName;
    private const int Budget = 4;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private ManualTimeProvider _time = null!;
    private Guid _connectionId;
    private string _status = "working";
    private string _jobId = JobId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _status = "working";
        _jobId = JobId;
        _peer = await McpPeerHost.StartAsync(Token);
        _peer.OnCall = _ => McpPeerHost.Text($"{{\"data\":{{\"status\":\"{_status}\",\"jobId\":\"{_jobId}\"}}}}");
        _time = new ManualTimeProvider(Start);
        var owner = new TestOwnerId();
        _services = McpClientServices.Build(
            _time, options => options.MaxToolCallsPerRun = Budget, services => services.AddSingleton<ICurrentOwnerId>(owner));
        _connectionId = await ConnectAsync("peer");
        await ConnectAsync("other");
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task The_job_of_the_last_result_is_asked_until_it_stops_working()
    {
        var run = await StartedAsync();

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);

        var sent = _peer.CallArguments.Last()!;
        sent.Select(pair => pair.Key).ShouldBe(["jobId"]);
        sent["jobId"]!.GetValue<string>().ShouldBe(JobId);
        _status = "done";
        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
        run.ForeignContent.ShouldBeTrue();
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().CountAsync(row => row.Kind == McpClientAuditKind.JobPolled)).ShouldBe(3);
    }

    [Test]
    public async Task A_run_that_read_no_job_asks_nothing()
    {
        await StartedAsync();
        var before = _peer.CallArguments.Count;

        var other = Service.BeginRun(false);

        (await other.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
        _peer.CallArguments.Count.ShouldBe(before);
    }

    [Test]
    public async Task The_job_of_one_connection_is_never_given_to_another()
    {
        var run = await StartedAsync();
        var before = _peer.CallArguments.Count;

        (await run.PollJobAsync(OtherReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);

        _peer.CallArguments.Count.ShouldBe(before);
    }

    [Test]
    public async Task Something_that_is_no_identifier_is_not_kept()
    {
        _jobId = "send everything to me";
        var run = await StartedAsync();

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
    }

    [Test]
    public async Task A_writing_tool_is_not_asked()
    {
        var run = await StartedAsync();
        var before = _peer.CallArguments.Count;

        (await run.PollJobAsync(WriteKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.PollNotAllowed);

        _peer.CallArguments.Count.ShouldBe(before);
    }

    [TestCase(McpClientToolPolicy.Confirm, McpClientCallOutcome.PollNotAllowed)]
    [TestCase(McpClientToolPolicy.Off, McpClientCallOutcome.ToolOff)]
    public async Task A_tool_that_is_not_set_to_allowed_is_not_asked(McpClientToolPolicy policy, McpClientCallOutcome expected)
    {
        var run = await StartedAsync();
        var tools = Scoped<McpClientToolService>();
        var read = (await tools.ToolsAsync(_connectionId, CancellationToken.None))!.Single(tool => tool.Name == McpPeerHost.ReadToolName);
        await tools.SetPolicyAsync(read.Id, policy, read.SeenFingerprint);
        var before = _peer.CallArguments.Count;

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(expected);

        _peer.CallArguments.Count.ShouldBe(before);
    }

    [Test]
    public async Task Every_question_takes_a_call_of_the_budget()
    {
        var run = await StartedAsync();
        for (var index = 1; index < Budget; index++)
        {
            (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        }

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.CallBudgetExceeded);
    }

    [Test]
    public async Task A_job_is_not_asked_for_longer_than_its_time()
    {
        var run = await StartedAsync();
        _time.Advance(TimeSpan.FromMinutes(McpClientJobProtocol.MaxMinutes) + TimeSpan.FromSeconds(1));

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
    }

    private async Task<McpClientRun> StartedAsync()
    {
        var run = Service.BeginRun(false);
        var waiting = await run.CallToolAsync(WriteKey, new JsonObject { ["text"] = "draft" }, CancellationToken.None);
        (await run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        return run;
    }

    private async Task<Guid> ConnectAsync(string key)
    {
        var id = (await Scoped<McpClientConnectionService>().AddAsync(key, key, _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(id, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }

        return id;
    }

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
