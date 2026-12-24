// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The edges of a run against a peer server: a tool call whose answer sends its headers and then stalls ends at
/// <c>CallDeadlineSeconds</c> (plan addition C); the frame is cut at <c>MaxResultChars</c> without splitting a character, marks a tool error
/// and cleans structured content; a token the key ring can no longer open is reported, not thrown; the audit of one owner, including
/// rows of deleted connections, is not visible to another owner.
/// </summary>
[TestFixture]
public class McpClientRunEdgeTests
{
    private const string Token = "peer_token_edge_Z9";
    private const int DeadlineSeconds = 2;
    private const int MaxResultChars = 1000;
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private TestOwnerId _owner = null!;
    private Guid _connectionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        _owner = new TestOwnerId();
        _services = McpClientServices.Build(TimeProvider.System, options =>
        {
            options.CallDeadlineSeconds = DeadlineSeconds;
            options.MaxResultChars = MaxResultChars;
        }, services => services.AddSingleton<ICurrentOwnerId>(_owner));
        _connectionId = (await Scoped<McpClientConnectionService>().AddAsync("peer", "Peer app", _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(_connectionId, CancellationToken.None))!.Tools!)
        {
            await tools.SetPolicyAsync(tool.Id, McpClientToolPolicy.Confirm, tool.SeenFingerprint);
        }

        var read = (await tools.ToolsAsync(_connectionId, CancellationToken.None))!.Single(tool => tool.Name == McpPeerHost.ReadToolName);
        await tools.SetPolicyAsync(read.Id, McpClientToolPolicy.Allowed, read.SeenFingerprint);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task A_tool_call_whose_body_stalls_after_the_headers_ends_at_the_call_deadline()
    {
        _peer.StallCalls = true;
        var watch = Stopwatch.StartNew();

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, null, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.Timeout);
        watch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(DeadlineSeconds - 0.1));
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(DeadlineSeconds + 4));
        _peer.Methods.ShouldContain("tools/call");
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().SingleAsync(row => row.Kind == McpClientAuditKind.Call)).Outcome.ShouldBe((short)McpClientCallOutcome.Timeout);
    }

    [Test]
    public async Task The_frame_is_cut_at_the_limit_without_splitting_a_character()
    {
        _peer.OnCall = _ => McpPeerHost.Text(new string('a', MaxResultChars - 1) + "\U0001F600" + "tail");

        var frame = (await Service.BeginRun(false).CallToolAsync(ReadKey, null, CancellationToken.None)).Content!;

        frame["truncated"]!.GetValue<bool>().ShouldBeTrue();
        var text = frame["data"]![0]!.GetValue<string>();
        text.ShouldBe(new string('a', MaxResultChars - 1));
    }

    [Test]
    public async Task A_tool_error_is_marked_and_structured_content_is_cleaned()
    {
        _peer.OnCall = _ => new CallToolResult
        {
            IsError = true,
            Content = [new TextContentBlock { Text = "failed" }],
            StructuredContent = JsonSerializer.SerializeToElement(new { note = "bad\u0007\u202Etext" }),
        };

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, null, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.ToolError);
        result.Content!["isError"]!.GetValue<bool>().ShouldBeTrue();
        result.Content["data"]![1]!["structuredContent"]!["note"]!.GetValue<string>().ShouldBe("badtext");
    }

    [Test]
    public async Task A_token_the_key_ring_cannot_open_is_reported_not_thrown()
    {
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Set<McpClientConnection>().ExecuteUpdateAsync(setters => setters.SetProperty(row => row.TokenProtected, "CfDJ8broken"));
        }

        (await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject { ["filter"] = "x" }, CancellationToken.None)).Outcome
            .ShouldBe(McpClientCallOutcome.TokenUnreadable);
        (await Scoped<McpClientToolService>().TestAsync(_connectionId, CancellationToken.None))!.Status.ShouldBe(McpClientConnectionStatus.TokenUnreadable);
        var catalog = await Service.GetCatalogAsync(McpClientCatalogMode.Refresh, CancellationToken.None);
        catalog.Connections.Single().Status.ShouldBe(McpClientConnectionStatus.TokenUnreadable);
        _peer.Requests.ShouldBe(_peer.Methods.Count);
        _peer.Methods.ShouldNotContain("tools/call");
    }

    [Test]
    public async Task Another_owner_sees_none_of_the_audit_also_after_a_delete()
    {
        await Service.BeginRun(false).CallToolAsync("peer__nothing", null, CancellationToken.None);
        await Scoped<McpClientConnectionService>().DeleteAsync(_connectionId);
        var repository = Scoped<IMcpClientRepository>();
        (await repository.CountAuditAsync(1, null, CancellationToken.None)).ShouldBeGreaterThan(0);

        (await repository.CountAuditAsync(2, null, CancellationToken.None)).ShouldBe(0);
        (await repository.AuditAsync(2, null, 1, 100, CancellationToken.None)).ShouldBeEmpty();
    }

    private static string ReadKey => "peer__" + McpPeerHost.ReadToolName;

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
