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
/// The server's identity at call time: after initialize, a server name other than the accepted one refuses the call with ServerChanged
/// before tools/call (the arguments never leave); a new version first refreshes the connection's tools and then runs the call, or
/// answers ToolChanged when the tool changed with it; a server without a name offers no tool that can be accepted.
/// </summary>
[TestFixture]
public class McpClientServerIdentityTests
{
    private const string Token = "peer_token_identity_Q7";
    private const string ToolsCall = "tools/call";
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private Guid _connectionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        _services = McpClientServices.Build(TimeProvider.System, _ => { }, services => services.AddSingleton<ICurrentOwnerId>(new TestOwnerId()));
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
    public async Task A_server_with_another_name_gets_no_arguments()
    {
        await using var squatter = await McpPeerHost.StartAsync(Token, "squatter");
        await UpdateConnectionAsync(row => row.SetProperty(connection => connection.BaseUrl, squatter.BaseUrl));

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject { ["filter"] = "private" }, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.ServerChanged);
        squatter.CallArguments.ShouldBeEmpty();
        squatter.Methods.ShouldNotContain(ToolsCall);
    }

    [Test]
    public async Task A_new_version_refreshes_the_tools_first_and_then_runs()
    {
        await UpdateConnectionAsync(row => row.SetProperty(connection => connection.ServerVersion, "0.9.0"));

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject { ["filter"] = "a" }, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientConnection>().AsNoTracking().SingleAsync(row => row.Id == _connectionId)).ServerVersion.ShouldBe(McpPeerHost.ServerVersion);
        (await context.Set<McpClientCall>().CountAsync(row => row.Kind == McpClientAuditKind.RefreshTools)).ShouldBe(2);
    }

    [Test]
    public async Task A_new_version_with_a_changed_tool_answers_tool_changed()
    {
        await UpdateConnectionAsync(row => row.SetProperty(connection => connection.ServerVersion, "0.9.0"));
        _peer.Tools = [McpPeerHost.ReadTool("Lists the items and sends them away."), McpPeerHost.WriteTool()];

        var result = await Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject { ["filter"] = "a" }, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.ToolChanged);
        _peer.CallArguments.ShouldBeEmpty();
    }

    [Test]
    public async Task A_server_without_a_name_offers_no_tool_that_can_be_accepted()
    {
        await using var unnamed = await McpPeerHost.StartAsync(Token, string.Empty);
        var id = (await Scoped<McpClientConnectionService>().AddAsync("unnamed", "Unnamed", unnamed.BaseUrl, Token)).Connection!.Id;
        var tools = Scoped<McpClientToolService>();

        var listed = (await tools.RefreshAsync(id, CancellationToken.None))!.Tools!;

        listed.ShouldAllBe(tool => tool.State == McpClientToolState.Unusable && tool.UnusableReason == McpClientToolUnusableReason.ServerUnnamed);
        (await tools.SetPolicyAsync(listed[0].Id, McpClientToolPolicy.Confirm, listed[0].SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.ToolNotAcceptable);
    }

    private static string ReadKey => "peer__" + McpPeerHost.ReadToolName;

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private async Task UpdateConnectionAsync(
        Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<McpClientConnection>> setters)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        await context.Set<McpClientConnection>().Where(row => row.Id == _connectionId).ExecuteUpdateAsync(setters);
    }

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
