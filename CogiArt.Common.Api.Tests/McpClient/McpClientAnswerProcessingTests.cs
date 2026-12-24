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

/// <summary>Once a call is sent, nothing in the processing of its answer gets past the log.</summary>
[TestFixture]
public class McpClientAnswerProcessingTests
{
    private const string Token = "peer_token_answers_A1";
    private const string ReadKey = "peer__" + McpPeerHost.ReadToolName;
    private const string WriteKey = "peer__" + McpPeerHost.WriteToolName;
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private Exception? _failure;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _failure = null;
        _peer = await McpPeerHost.StartAsync(Token);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task An_answer_without_content_is_an_answer()
    {
        _peer.OnCall = _ => new CallToolResult { Content = null! };
        await StartAsync();

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject(), CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        (await CallsAsync()).ShouldBe([(short)McpClientCallOutcome.Ok]);
    }

    [Test]
    public async Task An_empty_entry_in_the_content_is_skipped()
    {
        _peer.OnCall = _ => new CallToolResult { Content = [null!, new TextContentBlock { Text = "kept" }] };
        await StartAsync();

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject(), CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        (await CallsAsync()).ShouldBe([(short)McpClientCallOutcome.Ok]);
    }

    [Test]
    public void The_frame_takes_missing_content_as_cut_off()
    {
        var none = McpClientResultFrame.Build(new CallToolResult { Content = null! }, "peer", "tool", "notice", 1000);
        var holed = McpClientResultFrame.Build(
            new CallToolResult { Content = [null!, new TextContentBlock { Text = "kept" }] }, "peer", "tool", "notice", 1000);

        none[McpClientResultFrame.TruncatedKey]!.GetValue<bool>().ShouldBeTrue();
        holed[McpClientResultFrame.TruncatedKey]!.GetValue<bool>().ShouldBeTrue();
        holed.ToJsonString().ShouldContain("kept");
    }

    [Test]
    public async Task A_read_whose_answer_cannot_be_processed_is_logged_as_failed()
    {
        _failure = new InvalidCastException("unforeseen");
        await StartAsync();

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject(), CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);
        result.Content.ShouldBeNull();
        (await CallsAsync()).ShouldBe([(short)McpClientCallOutcome.ProtocolError]);
    }

    [Test]
    public async Task A_write_whose_answer_cannot_be_processed_has_an_unknown_outcome()
    {
        _failure = new InvalidCastException("unforeseen");
        await StartAsync();
        var run = Service.BeginRun(false);
        var waiting = await run.CallToolAsync(WriteKey, new JsonObject { ["text"] = "draft" }, CancellationToken.None);

        var result = await run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.OutcomeUnknown);
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().CountAsync(row =>
            row.Kind == McpClientAuditKind.ConfirmationGiven && row.Outcome == (short)McpClientCallOutcome.OutcomeUnknown)).ShouldBe(1);
    }

    private async Task<List<short?>> CallsAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().Where(row => row.Kind == McpClientAuditKind.Call)
            .Select(row => (short?)row.Outcome).ToListAsync();
    }

    private async Task StartAsync()
    {
        var owner = new TestOwnerId();
        _services = McpClientServices.Build(new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero)), configure: null, services =>
        {
            services.AddSingleton<ICurrentOwnerId>(owner);
            if (_failure is { } failure)
            {
                services.AddSingleton<IMcpClientResultFramer>(new ThrowingResultFramer(() => failure));
            }
        });
        var id = (await Scoped<McpClientConnectionService>().AddAsync("peer", "peer", _peer.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();
        foreach (var tool in (await tools.RefreshAsync(id, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }
    }

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
