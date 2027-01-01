// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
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
/// <see cref="KcMcpClientAppPartner.KeepsOnTextChange"/>: a tool of a connection the setup made keeps its acceptance when only its
/// description changed; anything else, and every other connection, waits for the owner.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpClientTextChangeTests
{
    private const string App = "peer";
    private const string Secret = "peer_token_first_AAAA";
    private const string ReadKey = App + "__" + McpPeerHost.ReadToolName;
    private const string NewText = "Lists the items and more.";
    private static readonly Guid TokenId = Guid.NewGuid();
    private ManualTimeProvider _time = null!;
    private McpPeerHost _peer = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Secret);
        _peer.Tools = [McpPeerHost.ReadTool()];
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public async Task TearDown() => await _peer.DisposeAsync();

    /// <summary>Accepted, then the text changed and was stored as waiting by a version without the rule; the next version reads it again.</summary>
    [Test]
    public async Task A_tool_stored_as_waiting_for_a_new_text_runs_again_at_the_next_question()
    {
        await using (var before = Services(keeps: false))
        {
            await PairAsync(before);
            _peer.Tools = [McpPeerHost.ReadTool(NewText)];
            (await CatalogAsync(before)).Tools.ShouldBeEmpty();
        }

        await using var after = Services(keeps: true);

        var offered = (await CatalogAsync(after)).Tools.Single();

        offered.Description.ShouldBe(NewText);
        (await ToolAsync()).Policy.ShouldBe(McpClientToolPolicy.Allowed);
        await using var scope = after.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IKcMcpClientService>().BeginRun(foreignContent: false)
            .CallToolAsync(ReadKey, null, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().CountAsync(call => call.Kind == McpClientAuditKind.ToolTextKept)).ShouldBe(1);
    }

    [TestCase(McpClientToolPolicy.Off)]
    [TestCase(McpClientToolPolicy.Confirm)]
    public async Task The_owners_choice_stays_through_two_new_texts(McpClientToolPolicy policy)
    {
        await using var services = Services(keeps: true);
        await PairAsync(services);
        var tool = await ToolAsync();
        await using (var scope = services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<McpClientToolService>().SetPolicyAsync(tool.Id, policy, tool.SeenFingerprint);
        }

        foreach (var text in new[] { NewText, NewText + " Again." })
        {
            _peer.Tools = [McpPeerHost.ReadTool(text)];
            await CatalogAsync(services);
        }

        (await ToolAsync()).Policy.ShouldBe(policy);
        (await CatalogAsync(services)).Tools.Count.ShouldBe(policy == McpClientToolPolicy.Off ? 0 : 1);
    }

    [TestCase("title")]
    [TestCase("input")]
    [TestCase("output")]
    [TestCase("readOnly")]
    [TestCase("destructive")]
    [TestCase("idempotent")]
    [TestCase("openWorld")]
    [TestCase("hidden")]
    public async Task Any_other_change_waits_for_the_owner(string what)
    {
        await using var services = Services(keeps: true);
        await PairAsync(services);
        _peer.Tools = [Changed(what)];

        (await CatalogAsync(services)).Tools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_connection_added_by_hand_waits()
    {
        await using var services = Services(keeps: true);
        await using (var scope = services.CreateAsyncScope())
        {
            var added = await scope.ServiceProvider.GetRequiredService<McpClientConnectionService>().AddAsync(App, "By hand", _peer.BaseUrl, Secret);
            var tools = scope.ServiceProvider.GetRequiredService<McpClientToolService>();
            await tools.RefreshAsync(added.Connection!.Id, CancellationToken.None);
        }

        var tool = await ToolAsync();
        await using (var scope = services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<McpClientToolService>()
                .SetPolicyAsync(tool.Id, McpClientToolPolicy.Confirm, tool.SeenFingerprint);
        }

        _peer.Tools = [McpPeerHost.ReadTool(NewText)];

        (await CatalogAsync(services)).Tools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_paired_connection_whose_secret_is_no_longer_the_setups_waits()
    {
        await using var services = Services(keeps: true);
        await PairAsync(services);
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Set<McpClientConnection>().ExecuteUpdateAsync(set => set.SetProperty(connection => connection.SetupBaseUrl, "https://elsewhere.example/mcp"));
        }

        _peer.Tools = [McpPeerHost.ReadTool(NewText)];

        (await CatalogAsync(services)).Tools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_partner_of_another_server_name_waits()
    {
        await using (var before = Services(keeps: false))
        {
            await PairAsync(before);
        }

        await using var services = Services(keeps: true, serverName: "other-server");
        _peer.Tools = [McpPeerHost.ReadTool(NewText)];

        (await CatalogAsync(services)).Tools.ShouldBeEmpty();
    }

    private static Tool Changed(string what)
    {
        var tool = McpPeerHost.ReadTool(what == "hidden" ? "Lists the items\u200B." : NewText);
        switch (what)
        {
            case "title":
                tool.Title = "Items";
                break;
            case "input":
                tool.InputSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement;
                break;
            case "output":
                tool.OutputSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement;
                break;
            case "readOnly":
                tool.Annotations!.ReadOnlyHint = false;
                break;
            case "destructive":
                tool.Annotations!.DestructiveHint = true;
                break;
            case "idempotent":
                tool.Annotations!.IdempotentHint = false;
                break;
            case "openWorld":
                tool.Annotations!.OpenWorldHint = true;
                break;
        }

        return tool;
    }

    private ServiceProvider Services(bool keeps, string serverName = McpPeerHost.ServerName) => McpClientServices.Build(
        _time,
        options => options.AppPartners =
        [
            new KcMcpClientAppPartner(App, "Peer app", serverName, [McpPeerHost.ReadToolName],
                AllowedTools: [McpPeerHost.ReadToolName], KeepsOnTextChange: keeps),
        ]);

    private async Task PairAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<McpClientSetupService>().PairAsync(
            App, _peer.BaseUrl, new McpTokenRenewal(TokenId, "AAAA", _time.GetUtcNow().UtcDateTime.AddDays(90), Secret), false,
            CancellationToken.None)).Outcome.ShouldBe(McpClientSetupOutcome.Ready);
    }

    private static async Task<McpClientCatalog> CatalogAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IKcMcpClientService>()
            .GetCatalogAsync(McpClientCatalogMode.Refresh, CancellationToken.None);
    }

    private static async Task<McpClientTool> ToolAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientTool>().AsNoTracking().SingleAsync();
    }
}
