// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// <see cref="KcMcpClientAppPartner.AllowedTools"/>: only the first pairing lets a listed tool that only reads run without asking; a writing
/// one asks, nothing later sets "allowed", the owner's "ask" stays, and foreign text in the run asks as before.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpClientPartnerReadingTests
{
    private const string App = "peer";
    private const string Secret = "peer_token_first_AAAA";
    private const string OtherTool = "peer_count_items";
    private const string ReadKey = App + "__" + McpPeerHost.ReadToolName;
    private static readonly Guid TokenId = Guid.NewGuid();
    private static readonly string[] Both = [McpPeerHost.ReadToolName, McpPeerHost.WriteToolName];
    private ManualTimeProvider _time = null!;
    private McpPeerHost _peer = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Secret);
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public async Task TearDown() => await _peer.DisposeAsync();

    [Test]
    public async Task The_first_pairing_allows_a_listed_tool_that_reads_and_a_writing_one_asks_though_it_is_listed()
    {
        await using var services = Services(Both, Both);

        await PairAsync(services);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Allowed);
        (await PolicyAsync(McpPeerHost.WriteToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_listed_tools_say_that_they_are_on_the_reading_list(bool listed)
    {
        await using var services = Services(Both, listed ? [McpPeerHost.ReadToolName] : null);
        await PairAsync(services);
        var connectionId = (await ToolAsync(McpPeerHost.ReadToolName)).ConnectionId;
        await using var scope = services.CreateAsyncScope();

        var tools = (await scope.ServiceProvider.GetRequiredService<McpClientToolService>().ToolsAsync(connectionId, CancellationToken.None))!;

        tools.Single(tool => tool.Name == McpPeerHost.ReadToolName).OnReadingList.ShouldBe(listed);
        tools.Single(tool => tool.Name == McpPeerHost.WriteToolName).OnReadingList.ShouldBeFalse();
    }

    /// <summary>A connection nobody paired, to a host elsewhere, that reports a known app's server name, gets no list.</summary>
    [Test]
    public async Task A_connection_that_is_neither_paired_nor_on_this_machine_is_on_no_list()
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        var connectionId = await AddByHandAsync(services);
        (await OnListAsync(services, connectionId)).ShouldBeTrue("on this machine");

        await MoveAsync("https://elsewhere.example/mcp", paired: false);

        (await OnListAsync(services, connectionId)).ShouldBeFalse();
    }

    /// <summary>Every tool of a known app says so, also one that is on no reading list; the same rule decides both.</summary>
    [TestCase("http://127.0.0.1:5999/mcp", true)]
    [TestCase("https://elsewhere.example/mcp", false)]
    public async Task Every_tool_of_a_known_app_says_so_by_the_rule_of_the_reading_list(string address, bool known)
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        var connectionId = await AddByHandAsync(services);
        await MoveAsync(address, paired: false);
        await using var scope = services.CreateAsyncScope();

        var tools = (await scope.ServiceProvider.GetRequiredService<McpClientToolService>().ToolsAsync(connectionId, CancellationToken.None))!;

        tools.ShouldAllBe(tool => tool.KnownApp == known);
        tools.Count.ShouldBeGreaterThan(1);
    }

    [TestCase("http://127.0.0.1:5999/mcp", true)]
    [TestCase("http://127.9.8.7:5999/mcp", true)]
    [TestCase("http://[::1]:5999/mcp", true)]
    [TestCase("http://localhost:5999/mcp", true)]
    [TestCase("https://127.0.0.1.elsewhere.example/mcp", false)]
    [TestCase("https://localhost.elsewhere.example/mcp", false)]
    [TestCase("https://192.168.1.20/mcp", false)]
    public async Task A_connection_by_hand_is_on_the_list_only_on_this_machine(string address, bool onList)
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        var connectionId = await AddByHandAsync(services);

        await MoveAsync(address, paired: false);

        (await OnListAsync(services, connectionId)).ShouldBe(onList);
    }

    [Test]
    public async Task A_paired_connection_is_on_the_list_wherever_the_app_is()
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        await PairAsync(services);
        var connectionId = (await ToolAsync(McpPeerHost.ReadToolName)).ConnectionId;

        await MoveAsync("https://elsewhere.example/mcp", paired: true);

        (await OnListAsync(services, connectionId)).ShouldBeTrue();
    }

    [Test]
    public async Task A_paired_connection_gets_no_other_partners_list_away_from_this_machine()
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        await PairAsync(services);
        var connectionId = (await ToolAsync(McpPeerHost.ReadToolName)).ConnectionId;
        await MoveAsync("https://elsewhere.example/mcp", paired: true);
        await using var other = McpClientServices.Build(
            _time,
            options => options.AppPartners = [new KcMcpClientAppPartner("else", "Else", McpPeerHost.ServerName, Both, AllowedTools: Both)]);

        (await OnListAsync(other, connectionId)).ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_renamed_server_is_on_no_list(bool paired)
    {
        await using var services = Services(Both, [McpPeerHost.ReadToolName]);
        Guid connectionId;
        if (paired)
        {
            await PairAsync(services);
            connectionId = (await ToolAsync(McpPeerHost.ReadToolName)).ConnectionId;
        }
        else
        {
            connectionId = await AddByHandAsync(services);
        }

        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Set<McpClientConnection>().ExecuteUpdateAsync(set => set.SetProperty(connection => connection.ServerName, "renamed-server"));
        }

        (await OnListAsync(services, connectionId)).ShouldBeFalse();
    }

    [Test]
    public async Task Without_the_list_every_tool_asks()
    {
        await using var services = Services(Both, null);

        await PairAsync(services);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task A_reading_tool_that_says_nothing_about_itself_asks()
    {
        _peer.Tools = [Silent()];
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName]);

        await PairAsync(services);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task The_owners_ask_stays_through_pairing_again_and_the_tools_command()
    {
        await using var services = Services(Both, Both);
        await PairAsync(services);
        var tool = await ToolAsync(McpPeerHost.ReadToolName);
        await using (var scope = services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<McpClientToolService>()
                .SetPolicyAsync(tool.Id, McpClientToolPolicy.Confirm, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }

        await PairAsync(services);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
        await AcceptAsync(services);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task A_listed_tool_that_says_it_reads_but_destroys_asks()
    {
        var tool = McpPeerHost.ReadTool();
        tool.Annotations!.DestructiveHint = true;
        _peer.Tools = [tool];
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName]);

        await PairAsync(services);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task A_listed_tool_that_is_missing_stays_open_and_asks_once_it_appears()
    {
        _peer.Tools = [McpPeerHost.ReadTool()];
        await using var services = Services([McpPeerHost.ReadToolName, OtherTool], [McpPeerHost.ReadToolName, OtherTool]);
        var paired = await PairAsync(services, _peer.BaseUrl);
        paired.Outcome.ShouldBe(McpClientSetupOutcome.ToolsOpen);
        paired.OpenTools.ShouldBe([OtherTool]);

        _peer.Tools = [McpPeerHost.ReadTool(), Counting()];
        await PairAsync(services, _peer.BaseUrl);
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            (await context.Set<McpClientTool>().SingleAsync(tool => tool.Name == OtherTool)).Policy.ShouldBe(McpClientToolPolicy.Off);
        }

        await AcceptAsync(services);

        (await PolicyAsync(OtherTool)).ShouldBe(McpClientToolPolicy.Confirm);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Allowed);
    }

    /// <summary>Switched off, or allowed by the owner although the program names no such tool.</summary>
    [TestCase(McpClientToolPolicy.Off, true)]
    [TestCase(McpClientToolPolicy.Allowed, false)]
    public async Task The_owners_value_stays_through_pairing_again_and_the_tools_command(McpClientToolPolicy chosen, bool listed)
    {
        await using var services = Services(Both, listed ? Both : null);
        await PairAsync(services);
        await ChooseAsync(services, McpPeerHost.ReadToolName, chosen);

        await PairAsync(services);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(chosen);
        await AcceptAsync(services);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(chosen);
    }

    [Test]
    public async Task Pairing_at_a_new_address_keeps_the_owners_off_and_allows_nothing()
    {
        _peer.Tools = [McpPeerHost.ReadTool(), Counting()];
        await using var services = Services([McpPeerHost.ReadToolName, OtherTool], [McpPeerHost.ReadToolName, OtherTool]);
        await PairAsync(services);
        await ChooseAsync(services, McpPeerHost.ReadToolName, McpClientToolPolicy.Off);
        await using var moved = await McpPeerHost.StartAsync(Secret);
        moved.Tools = _peer.Tools;

        (await PairAsync(services, moved.BaseUrl)).Outcome.ShouldBe(McpClientSetupOutcome.Ready);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Off);
        (await PolicyAsync(OtherTool)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    /// <summary>The tool turns into a writing one, or only its text changes.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task An_allowed_tool_the_partner_changed_runs_no_more_and_asks_once_accepted(bool nowWrites)
    {
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName]);
        await PairAsync(services);
        var changed = McpPeerHost.ReadTool(nowWrites ? "Lists the items." : "Lists the items and more.");
        changed.Annotations!.ReadOnlyHint = !nowWrites;
        _peer.Tools = [changed];
        await using var scope = services.CreateAsyncScope();
        var client = scope.ServiceProvider.GetRequiredService<IKcMcpClientService>();

        (await client.GetCatalogAsync(McpClientCatalogMode.Refresh, CancellationToken.None)).Tools.ShouldBeEmpty();
        (await client.BeginRun(foreignContent: false).CallToolAsync(ReadKey, null, CancellationToken.None))
            .Outcome.ShouldBe(McpClientCallOutcome.ToolChanged);
        (await PairAsync(services, _peer.BaseUrl)).Outcome.ShouldBe(McpClientSetupOutcome.ToolsOpen);
        _peer.CallArguments.ShouldBeEmpty();

        await using var accepting = services.CreateAsyncScope();
        var setup = accepting.ServiceProvider.GetRequiredService<McpClientSetupService>();
        var shown = (await setup.ChangesAsync(App, CancellationToken.None)).Tools.Single();
        (await setup.AcceptChangedAsync(App, shown.Name, shown.SeenFingerprint, CancellationToken.None))
            .Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    /// <summary>No refresh in between: the new server version makes the call itself look at the tools first.</summary>
    [Test]
    public async Task An_allowed_tool_that_turned_writing_with_a_new_server_version_is_not_called()
    {
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName]);
        await PairAsync(services);
        var port = _peer.Port;
        await _peer.DisposeAsync();
        _peer = await McpPeerHost.StartAsync(Secret, serverVersion: "2.0.0", port: port);
        var writing = McpPeerHost.ReadTool();
        writing.Annotations!.ReadOnlyHint = false;
        _peer.Tools = [writing];
        await using var scope = services.CreateAsyncScope();
        var run = scope.ServiceProvider.GetRequiredService<IKcMcpClientService>().BeginRun(foreignContent: false);

        var result = await run.CallToolAsync(ReadKey, null, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.ToolChanged);
        _peer.CallArguments.ShouldBeEmpty();
    }

    [Test]
    public async Task An_update_that_lists_more_allows_nothing_on_a_connection_that_exists()
    {
        _peer.Tools = [McpPeerHost.ReadTool(), Counting()];
        await using (var before = Services([McpPeerHost.ReadToolName], null))
        {
            await PairAsync(before);
        }

        await using var after = Services([McpPeerHost.ReadToolName, OtherTool], [McpPeerHost.ReadToolName, OtherTool]);
        await AcceptAsync(after);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
        (await PolicyAsync(OtherTool)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task Tools_accepted_after_the_pairing_ask()
    {
        await using var other = await McpPeerHost.StartAsync(Secret);
        var port = other.Port;
        await other.DisposeAsync();
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName]);
        (await PairAsync(services, other.BaseUrl)).Outcome.ShouldBe(McpClientSetupOutcome.NotAnswered);

        await using var late = await McpPeerHost.StartAsync(Secret, port: port);
        await AcceptAsync(services);

        (await PolicyAsync(McpPeerHost.ReadToolName)).ShouldBe(McpClientToolPolicy.Confirm);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task An_allowed_tool_runs_at_once_and_asks_after_foreign_text_when_the_partner_can_pass_things_on(bool staysInside)
    {
        await using var services = Services([McpPeerHost.ReadToolName], [McpPeerHost.ReadToolName], staysInside);
        await PairAsync(services);
        await using var scope = services.CreateAsyncScope();
        var run = scope.ServiceProvider.GetRequiredService<IKcMcpClientService>().BeginRun(foreignContent: false);

        (await run.CallToolAsync(ReadKey, null, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);
        var second = await run.CallToolAsync(ReadKey, null, CancellationToken.None);

        second.Outcome.ShouldBe(staysInside ? McpClientCallOutcome.Ok : McpClientCallOutcome.RequiresConfirmation);
        second.Pending?.Reason.ShouldBe(McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public void The_allowed_tools_are_a_part_of_the_tools()
    {
        Valid(null).ShouldBeTrue();
        Valid([]).ShouldBeTrue();
        Valid(["a_tool"]).ShouldBeTrue();
        Valid(["other_tool"]).ShouldBeFalse();
        Valid(["A_tool"]).ShouldBeFalse();
        Valid(["a_tool", "a_tool"]).ShouldBeFalse();
        Valid([null!]).ShouldBeFalse();
    }

    private static bool Valid(string[]? allowed) =>
        new KcMcpClientOptions { AppPartners = [new KcMcpClientAppPartner(App, "Peer", "peer", ["a_tool", "b_tool"], AllowedTools: allowed)] }
            .AreAppPartnersValid();

    private ServiceProvider Services(string[] tools, string[]? allowed, bool staysInside = false) => McpClientServices.Build(
        _time,
        options => options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, tools, staysInside, allowed)]);

    private async Task<Guid> AddByHandAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var added = await scope.ServiceProvider.GetRequiredService<McpClientConnectionService>().AddAsync(App, "By hand", _peer.BaseUrl, Secret);
        var id = added.Connection!.Id;
        await scope.ServiceProvider.GetRequiredService<McpClientToolService>().RefreshAsync(id, CancellationToken.None);
        return id;
    }

    /// <summary>Changes the stored address without any network; a paired connection keeps its tie to the pairing.</summary>
    private static async Task MoveAsync(string address, bool paired)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        var connection = await context.Set<McpClientConnection>().SingleAsync();
        connection.BaseUrl = address;
        if (paired)
        {
            connection.SetupBaseUrl = address;
        }

        await context.SaveChangesAsync();
    }

    private static async Task<bool> OnListAsync(ServiceProvider services, Guid connectionId)
    {
        await using var scope = services.CreateAsyncScope();
        var tools = (await scope.ServiceProvider.GetRequiredService<McpClientToolService>().ToolsAsync(connectionId, CancellationToken.None))!;
        return tools.Single(tool => tool.Name == McpPeerHost.ReadToolName).OnReadingList;
    }

    private async Task PairAsync(ServiceProvider services) =>
        (await PairAsync(services, _peer.BaseUrl)).Outcome.ShouldBe(McpClientSetupOutcome.Ready);

    private async Task<McpClientSetupResult> PairAsync(ServiceProvider services, string address)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<McpClientSetupService>().PairAsync(
            App, address, new McpTokenRenewal(TokenId, "AAAA", _time.GetUtcNow().UtcDateTime.AddDays(90), Secret), false, CancellationToken.None);
    }

    private static async Task AcceptAsync(ServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<McpClientSetupService>().AcceptToolsAsync(App, CancellationToken.None))
            .Outcome.ShouldBe(McpClientSetupOutcome.Ready);
    }

    private static async Task ChooseAsync(ServiceProvider services, string name, McpClientToolPolicy policy)
    {
        var tool = await ToolAsync(name);
        await using var scope = services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<McpClientToolService>().SetPolicyAsync(tool.Id, policy, tool.SeenFingerprint))
            .ShouldBe(McpClientPolicyOutcome.Saved);
    }

    private static ModelContextProtocol.Protocol.Tool Silent()
    {
        var tool = McpPeerHost.ReadTool();
        tool.Annotations = null;
        return tool;
    }

    private static ModelContextProtocol.Protocol.Tool Counting()
    {
        var tool = McpPeerHost.ReadTool("Counts the items.");
        tool.Name = OtherTool;
        return tool;
    }

    private static async Task<McpClientToolPolicy> PolicyAsync(string name) => (await ToolAsync(name)).Policy;

    private static async Task<McpClientTool> ToolAsync(string name)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientTool>().AsNoTracking().SingleAsync(tool => tool.Name == name);
    }
}
