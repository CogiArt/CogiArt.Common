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
/// A connection that reaches outside: once the run carries foreign content, every call of it waits for the owner, also a read-only
/// Allowed one.
/// </summary>
[TestFixture]
public class McpClientOutwardTests
{
    private const string Token = "peer_token_outward_A1";
    private const string ReadKey = "peer__" + McpPeerHost.ReadToolName;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private Guid _connectionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        var owner = new TestOwnerId();
        _services = McpClientServices.Build(
            new ManualTimeProvider(Start), services: services => services.AddSingleton<ICurrentOwnerId>(owner));
        _connectionId = (await Scoped<McpClientConnectionService>().AddAsync("peer", "Peer app", _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(_connectionId, CancellationToken.None))!.Tools!)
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
    public async Task A_new_connection_reaches_outside()
    {
        var connection = (await Scoped<McpClientConnectionService>().ListAsync(CancellationToken.None)).Single();

        connection.ReachesOutside.ShouldBeTrue();
    }

    [Test]
    public async Task The_first_result_marks_the_run_and_the_next_call_waits_with_the_reason()
    {
        var run = Service.BeginRun();
        run.ForeignContent.ShouldBeFalse();

        (await run.CallToolAsync(ReadKey, Filter("a"), CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        var second = await run.CallToolAsync(ReadKey, Filter("b"), CancellationToken.None);

        run.ForeignContent.ShouldBeTrue();
        second.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        second.Pending!.Reason.ShouldBe(McpClientConfirmReason.ForeignContentOutward);
        _peer.CallArguments.Count.ShouldBe(1);
        (await run.ConfirmAsync(second.Pending.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
    }

    [Test]
    public async Task A_run_the_app_marks_waits_from_the_first_call()
    {
        var run = Service.BeginRun();
        run.MarkForeignContent();

        var result = await run.CallToolAsync(ReadKey, null, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        _peer.CallArguments.ShouldBeEmpty();
        Service.FindRun(run.Id)!.ForeignContent.ShouldBeTrue();
    }

    [Test]
    public async Task A_second_call_does_not_slip_through_beside_one_that_is_still_under_way()
    {
        var run = Service.BeginRun();
        using var arrived = new SemaphoreSlim(0);
        using var release = new ManualResetEventSlim();
        var answer = _peer.OnCall;
        _peer.OnCall = request =>
        {
            arrived.Release();
            release.Wait(TimeSpan.FromSeconds(10));
            return answer(request);
        };
        var first = run.CallToolAsync(ReadKey, Filter("a"), CancellationToken.None);
        (await arrived.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue();

        var second = await Service.FindRun(run.Id)!.CallToolAsync(ReadKey, Filter("b"), CancellationToken.None);

        second.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        release.Set();
        (await first).Outcome.ShouldBe(McpClientCallOutcome.Ok);
    }

    [Test]
    public async Task A_connection_the_owner_says_stays_inside_runs_as_before()
    {
        await Scoped<McpClientConnectionService>().UpdateAsync(_connectionId, "Peer app", true, reachesOutside: false);
        var run = Service.BeginRun();
        run.MarkForeignContent();

        (await run.CallToolAsync(ReadKey, null, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
    }

    [Test]
    public async Task An_unknown_switch_counts_as_reaching_outside()
    {
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE mcp_client_connection SET reaches_outside = NULL");
        }

        var run = Service.BeginRun();
        run.MarkForeignContent();

        (await run.CallToolAsync(ReadKey, null, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
    }

    [Test]
    public async Task A_new_address_counts_as_reaching_outside_again()
    {
        var connections = Scoped<McpClientConnectionService>();
        await connections.UpdateAsync(_connectionId, "Peer app", true, reachesOutside: false);
        await Scoped<McpClientConnectionService>().UpdateAsync(_connectionId, "Peer app", true);
        (await Scoped<McpClientConnectionService>().ListAsync(CancellationToken.None)).Single().ReachesOutside.ShouldBeFalse();

        await Scoped<McpClientConnectionService>().ChangeEndpointAsync(_connectionId, "http://127.0.0.1:9/mcp", Token);

        (await Scoped<McpClientConnectionService>().ListAsync(CancellationToken.None)).Single().ReachesOutside.ShouldBeTrue();
    }

    [Test]
    public void The_reasons_the_pages_know_are_these()
    {
        Enum.GetNames<McpClientConfirmReason>().ShouldBe(["ToolPolicy", "ForeignContentOutward"]);
    }

    private static JsonObject Filter(string value) => new() { ["filter"] = value };

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
