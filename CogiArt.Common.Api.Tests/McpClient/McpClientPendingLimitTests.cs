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
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// Waiting calls are bounded: each counts against the run's call budget when it is stored (a confirmation does not count again), a run
/// holds at most <see cref="McpClientRun.MaxPendingPerRun"/> of them, an identical one (same tool, same arguments) is the same waiting call
/// and writes no second audit row, and expired ones are dropped when the run is found again.
/// </summary>
[TestFixture]
public class McpClientPendingLimitTests
{
    private const string Token = "peer_token_pending_A1";
    private const int Budget = 6;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        _time = new ManualTimeProvider(Start);
        _services = McpClientServices.Build(_time, options => options.MaxToolCallsPerRun = Budget, services => services.AddSingleton<ICurrentOwnerId>(new TestOwnerId()));
        var connectionId = (await Scoped<McpClientConnectionService>().AddAsync("peer", "Peer app", _peer.BaseUrl, Token, reachesOutside: false)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(connectionId, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task A_waiting_call_counts_against_the_budget_once()
    {
        var run = Service.BeginRun(false);
        var first = await run.CallToolAsync(WriteKey, Text("a"), CancellationToken.None);
        await run.CallToolAsync(WriteKey, Text("b"), CancellationToken.None);
        await run.CallToolAsync(WriteKey, Text("c"), CancellationToken.None);
        run.CallsLeft.ShouldBe(Budget - 3);

        (await run.ConfirmAsync(first.Pending!.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        run.CallsLeft.ShouldBe(Budget - 3);
        for (var index = 0; index < Budget - 3; index++)
        {
            (await run.CallToolAsync(ReadKey, null, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        }

        (await run.CallToolAsync(WriteKey, Text("d"), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.CallBudgetExceeded);
    }

    [Test]
    public async Task A_run_holds_a_bounded_number_of_waiting_calls()
    {
        var run = Service.BeginRun(false);
        for (var index = 0; index < McpClientRun.MaxPendingPerRun; index++)
        {
            (await run.CallToolAsync(WriteKey, Text("item " + index), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        }

        (await run.CallToolAsync(WriteKey, Text("one more"), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.TooManyPendingCalls);
    }

    [Test]
    public async Task An_identical_waiting_call_is_the_same_one()
    {
        var run = Service.BeginRun(false);
        var first = await run.CallToolAsync(WriteKey, Text("same"), CancellationToken.None);
        var audits = await AuditCountAsync(run.Id);

        var second = await run.CallToolAsync(WriteKey, Text("same"), CancellationToken.None);

        second.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        second.Pending!.Id.ShouldBe(first.Pending!.Id);
        run.CallsLeft.ShouldBe(Budget - 1);
        (await AuditCountAsync(run.Id)).ShouldBe(audits);
    }

    [Test]
    public async Task Expired_waiting_calls_are_dropped_when_the_run_is_found()
    {
        var run = Service.BeginRun(false);
        for (var index = 0; index < McpClientRun.MaxPendingPerRun; index++)
        {
            await run.CallToolAsync(WriteKey, Text("item " + index), CancellationToken.None);
        }

        _time.Advance(TimeSpan.FromMinutes(KcMcpClientOptions.DefaultPendingConfirmationMinutes + 1));
        var found = Service.FindRun(run.Id)!;

        (await found.CallToolAsync(WriteKey, Text("fresh"), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
    }

    [Test]
    public async Task Every_write_of_the_run_is_remembered_not_only_the_last()
    {
        var run = Service.BeginRun(false);
        var first = await run.CallToolAsync(WriteKey, Text("a"), CancellationToken.None);
        (await run.ConfirmAsync(first.Pending!.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        var second = await run.CallToolAsync(WriteKey, Text("b"), CancellationToken.None);
        (await run.ConfirmAsync(second.Pending!.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);

        (await run.CallToolAsync(WriteKey, Text("a"), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RepeatedWriteRefused);
    }

    private static JsonObject Text(string text) => new() { ["text"] = text };

    private static string ReadKey => "peer__" + McpPeerHost.ReadToolName;

    private static string WriteKey => "peer__" + McpPeerHost.WriteToolName;

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private static async Task<int> AuditCountAsync(Guid runId)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().CountAsync(row => row.RunId == runId);
    }

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
