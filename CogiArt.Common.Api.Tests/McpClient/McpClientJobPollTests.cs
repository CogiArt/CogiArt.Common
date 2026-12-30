// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tools;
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
    private const int Polls = 5;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private ManualTimeProvider _time = null!;
    private Guid _connectionId;
    private string _status = "working";
    private string _jobId = JobId;
    private bool _error;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _status = "working";
        _jobId = JobId;
        _peer = await McpPeerHost.StartAsync(Token);
        _error = false;
        _peer.OnCall = _ => Answer($"{{\"data\":{{\"status\":\"{_status}\",\"jobId\":\"{_jobId}\"}}}}");
        await BuildAsync(Polls);
    }

    private async Task BuildAsync(int polls)
    {
        _time = new ManualTimeProvider(Start);
        var owner = new TestOwnerId();
        _services = McpClientServices.Build(
            _time,
            options =>
            {
                options.MaxToolCallsPerRun = Budget;
                options.MaxJobPollsPerRun = polls;
            },
            services => services.AddSingleton<ICurrentOwnerId>(owner));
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

    [TestCase(false, McpClientCallOutcome.ToolOff)]
    [TestCase(true, McpClientCallOutcome.ConnectionDisabled)]
    public async Task A_question_about_a_job_is_not_sent_when_switched_off_before_it_goes_out(bool wholeConnection, McpClientCallOutcome expected)
    {
        var run = await StartedAsync();
        var before = _peer.CallArguments.Count;
        _peer.BeforeAnswer = async () =>
        {
            _peer.BeforeAnswer = null;
            await using var scope = _services.CreateAsyncScope();
            if (wholeConnection)
            {
                await scope.ServiceProvider.GetRequiredService<McpClientConnectionService>().UpdateAsync(_connectionId, "peer", enabled: false);
                return;
            }

            var tools = scope.ServiceProvider.GetRequiredService<McpClientToolService>();
            var tool = (await tools.ToolsAsync(_connectionId, CancellationToken.None))!.Single(listed => listed.Name == McpPeerHost.ReadToolName);
            await tools.SetPolicyAsync(tool.Id, McpClientToolPolicy.Off, null);
        };

        var result = await run.PollJobAsync(ReadKey, CancellationToken.None);

        result.Outcome.ShouldBe(expected);
        _peer.CallArguments.Count.ShouldBe(before);
        await using var context = TestDatabase.CreateMcpClientContext();
        var audit = await context.Set<McpClientCall>().SingleAsync(row => row.Kind == McpClientAuditKind.JobPolled);
        audit.Outcome.ShouldBe((short)expected);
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
    public async Task Questions_have_their_own_budget_and_calls_theirs()
    {
        var run = await StartedAsync();
        var callsLeft = run.CallsLeft;
        for (var index = 0; index < Polls; index++)
        {
            (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        }

        var refused = await run.PollJobAsync(ReadKey, CancellationToken.None);
        refused.Outcome.ShouldBe(McpClientCallOutcome.CallBudgetExceeded);
        refused.Text.ShouldBe(McpClientCallTexts.JobPollBudgetExceeded);
        run.CallsLeft.ShouldBe(callsLeft);
    }

    [Test]
    public async Task A_run_whose_calls_are_used_up_still_asks_about_its_job()
    {
        var run = await StartedAsync();
        for (var index = 0; index < Budget; index++)
        {
            await run.CallToolAsync(WriteKey, new JsonObject { ["text"] = "more" + index }, CancellationToken.None);
        }

        run.CallsLeft.ShouldBe(0);
        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
    }

    [Test]
    public async Task All_jobs_of_a_run_share_one_count_and_a_failed_question_counts()
    {
        var run = await StartedAsync();
        var second = await run.CallToolAsync("other__" + McpPeerHost.WriteToolName, new JsonObject { ["text"] = "b" }, CancellationToken.None);
        await run.ConfirmAsync(second.Pending!.Id, CancellationToken.None);
        var answer = _peer.OnCall;
        _peer.OnCall = _ => throw new InvalidOperationException("broken");
        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldNotBe(McpClientCallOutcome.Ok);
        _peer.OnCall = answer;
        for (var index = 1; index < Polls; index++)
        {
            (await run.PollJobAsync(OtherReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        }

        (await run.PollJobAsync(OtherReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.CallBudgetExceeded);
    }

    [Test]
    public async Task An_answer_that_names_another_job_ends_the_job()
    {
        var run = await StartedAsync();
        _jobId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
    }

    [TestCase("{\"a\":1,\"a\":2}")]
    [TestCase("{\"status\":\"\\ud800\",\"jobId\":\"3f2504e0-4f89-41d3-9a0c-0305e82c3301\"}")]
    public async Task An_answer_that_cannot_be_read_names_no_job_and_is_still_recorded(string answer)
    {
        _peer.OnCall = _ => McpPeerHost.Text(answer);
        var run = await StartedAsync();

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().CountAsync(row => row.Kind == McpClientAuditKind.ConfirmationGiven)).ShouldBe(1);
    }

    // Built directly: the test server cannot send half a surrogate pair, another server can.
    [TestCase("{\"a\":1,\"a\":2}")]
    [TestCase("{\"status\":\"\\ud800\"}")]
    public void Structured_content_that_cannot_be_read_is_left_out(string structured)
    {
        var result = new CallToolResult
        {
            Content = [new TextContentBlock { Text = "done" }], StructuredContent = JsonDocument.Parse(structured).RootElement,
        };

        var frame = McpClientResultFrame.Build(result, "peer", "tool", "notice", 1000);

        frame[McpClientResultFrame.TruncatedKey]!.GetValue<bool>().ShouldBeTrue();
        frame[McpUntrustedFrame.DataKey]!.AsArray().Count.ShouldBe(1);
    }

    [Test]
    public async Task A_job_named_in_structured_content_is_found()
    {
        _peer.OnCall = _ => new CallToolResult
        {
            Content = [], StructuredContent = JsonDocument.Parse($"{{\"status\":\"working\",\"jobId\":\"{JobId}\"}}").RootElement,
        };
        var run = await StartedAsync();

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
    }

    [TestCase("base_url = 'http://127.0.0.1:9/mcp'")]
    [TestCase("token_set_utc = token_set_utc + interval '1 minute'")]
    [TestCase("accepted_server_name = 'another', server_name = 'another'")]
    public async Task A_job_is_not_asked_about_over_a_changed_connection(string change)
    {
        var run = await StartedAsync();
        var before = _peer.CallArguments.Count;
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Database.ExecuteSqlRawAsync($"UPDATE mcp_client_connection SET {change} WHERE key = 'peer'");
        }

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);

        _peer.CallArguments.Count.ShouldBe(before);
    }

    [Test]
    public async Task An_error_answer_to_a_question_ends_the_job()
    {
        var run = await StartedAsync();
        _error = true;

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.ToolError);
        _error = false;

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
    }

    [Test]
    public async Task One_job_is_asked_about_at_most_sixty_times()
    {
        await _services.DisposeAsync();
        await TestDatabase.ResetAsync();
        await BuildAsync(KcMcpClientOptions.DefaultMaxJobPollsPerRun);
        var run = await StartedAsync();
        for (var index = 0; index < McpClientJobProtocol.MaxPolls; index++)
        {
            (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        }

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
        McpClientJobProtocol.MaxPolls.ShouldBe(60);
    }

    [Test]
    public async Task A_question_to_an_unknown_tool_is_logged_with_the_hash_of_its_name()
    {
        var run = await StartedAsync();

        (await run.PollJobAsync("peer__send_it_all", CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.ToolUnknown);

        await using var context = TestDatabase.CreateMcpClientContext();
        var row = await context.Set<McpClientCall>().SingleAsync(entry => entry.Kind == McpClientAuditKind.JobPolled);
        row.ToolName.ShouldNotBeNull().ShouldStartWith(McpClientRun.HashedToolKeyPrefix);
        row.ToolName.ShouldNotContain("send_it_all");
    }

    [Test]
    public async Task A_job_is_not_asked_for_longer_than_its_time()
    {
        var run = await StartedAsync();
        _time.Advance(TimeSpan.FromMinutes(McpClientJobProtocol.MaxMinutes) + TimeSpan.FromSeconds(1));

        (await run.PollJobAsync(ReadKey, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.NoRunningJob);
    }

    private CallToolResult Answer(string text)
    {
        var result = McpPeerHost.Text(text);
        result.IsError = _error;
        return result;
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
