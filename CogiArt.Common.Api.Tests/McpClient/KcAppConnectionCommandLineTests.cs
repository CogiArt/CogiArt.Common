// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The commands that connect this app to another one: the secret comes only from the input and is in no message; only the tools of the
/// fixed list go to "ask"; pairing again keeps what the owner decided; a connection of the owner's own is left alone; an app that does
/// not run yet gets its tools later.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KcAppConnectionCommandLineTests
{
    private const string App = "peer";
    private const string First = "peer_token_first_AAAA";
    private const string Second = "peer_token_second_BBBB";
    private static readonly Guid TokenId = Guid.NewGuid();
    private ManualTimeProvider _time = null!;
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private string _output = string.Empty;
    private string _error = string.Empty;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(First);
        _peer.Tools = [McpPeerHost.ReadTool("Lists."), McpPeerHost.WriteTool()];
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
        _services = McpClientServices.Build(
            _time, options => options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])]);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [TestCase("--app-connection")]
    [TestCase("--app-connection pair peer")]
    [TestCase("--app-connection pair peer http://127.0.0.1:1/mcp secret")]
    [TestCase("--app-connection tools peer more")]
    [TestCase("--app-connection pair peer http://127.0.0.1:1/mcp --again more")]
    [TestCase("--app-connection separate-all peer")]
    [TestCase("--app-connection pair stranger http://127.0.0.1:1/mcp")]
    [TestCase("--app-connection tools stranger")]
    [TestCase("--app-connection due stranger")]
    [TestCase("--app-connection renew stranger")]
    [TestCase("--app-connection status stranger")]
    [TestCase("--app-connection renew peer more")]
    [TestCase("--app-connection accept peer peer_list_items")]
    [TestCase("--app-connection changes stranger")]
    public async Task An_unknown_word_or_app_changes_nothing(string line)
    {
        (await RunAsync(Line(First), line.Split(' '))).ShouldBe(KcAppConnectionCommandLine.UsageExitCode);

        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Pairing_stores_the_connection_and_sets_only_the_listed_tool_to_ask()
    {
        (await PairAsync(First)).ShouldBe(0, _error);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.ShouldSatisfyAllConditions(
            stored => stored.Key.ShouldBe(App),
            stored => stored.Name.ShouldBe("Peer app"),
            stored => stored.RemoteTokenId.ShouldBe(TokenId),
            stored => stored.DisplaySuffix.ShouldBe("AAAA"),
            stored => stored.TokenExpiresUtc.ShouldBe(Now.AddDays(90)),
            stored => stored.ReachesOutside.ShouldBe(true),
            stored => stored.Enabled.ShouldBeTrue());
        var tools = await ToolsAsync();
        tools[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Confirm);
        tools[McpPeerHost.WriteToolName].Policy.ShouldBe(McpClientToolPolicy.Off);
        tools[McpPeerHost.WriteToolName].AcceptedFingerprint.ShouldBeNull();
        _error.ShouldNotContain(First);
    }

    [TestCase("")]
    [TestCase("info: only a log line\n")]
    public async Task Without_one_secret_nothing_is_stored(string input)
    {
        (await RunAsync(input, "--app-connection", "pair", App, _peer.BaseUrl)).ShouldBe(KcAppConnectionCommandLine.NoSecretExitCode);

        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_terminal_is_not_read()
    {
        (await RunAsync(Line(First), ["--app-connection", "pair", App, _peer.BaseUrl], redirected: false))
            .ShouldBe(KcAppConnectionCommandLine.NoSecretExitCode);

        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_address_outside_the_rule_and_an_expired_secret_are_refused()
    {
        (await RunAsync(Line(First), "--app-connection", "pair", App, "http://192.0.2.1:5000/mcp")).ShouldBe(KcAppConnectionCommandLine.FailedExitCode);
        (await RunAsync(McpAppTokenLine.Write(TokenId, First, Now), "--app-connection", "pair", App, _peer.BaseUrl))
            .ShouldBe(KcAppConnectionCommandLine.FailedExitCode);

        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_that_does_not_run_yet_gets_its_tools_later()
    {
        await _peer.DisposeAsync();
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        _error.ShouldContain(nameof(McpClientConnectionStatus.Unreachable));
        (await RowsAsync()).ShouldHaveSingleItem().RemoteTokenId.ShouldBe(TokenId);
        await using var started = await McpPeerHost.StartAsync(First, port: _peer.Port);
        started.Tools = [McpPeerHost.ReadTool("Lists."), McpPeerHost.WriteTool()];

        (await RunAsync("", "--app-connection", "tools", App)).ShouldBe(0, _error);

        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Confirm);
        (await ToolsAsync())[McpPeerHost.WriteToolName].Policy.ShouldBe(McpClientToolPolicy.Off);
    }

    [Test]
    public async Task Pairing_again_takes_the_new_secret_and_keeps_what_the_owner_decided()
    {
        await PairAsync(First);
        var before = (await RowsAsync()).Single();
        await ToolService.SetPolicyAsync((await ToolsAsync())[McpPeerHost.ReadToolName].Id, McpClientToolPolicy.Off, null);
        await Connections.UpdateAsync(before.Id, "My name", true, reachesOutside: false);
        _peer.Token = Second;
        var newToken = Guid.NewGuid();

        (await RunAsync(McpAppTokenLine.Write(newToken, Second, Now.AddDays(90)), "--app-connection", "pair", App, _peer.BaseUrl)).ShouldBe(0, _error);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.ShouldSatisfyAllConditions(
            stored => stored.Id.ShouldBe(before.Id),
            stored => stored.Name.ShouldBe("My name"),
            stored => stored.ReachesOutside.ShouldBe(false),
            stored => stored.RemoteTokenId.ShouldBe(newToken),
            stored => stored.DisplaySuffix.ShouldBe("BBBB"),
            stored => stored.LastStatus.ShouldBe(McpClientConnectionStatus.Ok));
        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Off);
    }

    [Test]
    public async Task A_connection_the_owner_switched_off_stays_off_and_the_app_is_not_asked()
    {
        await PairAsync(First);
        await Connections.UpdateAsync((await RowsAsync()).Single().Id, "Peer app", false);
        var asked = _peer.Requests;

        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        (await RowsAsync()).Single().Enabled.ShouldBeFalse();
        _peer.Requests.ShouldBe(asked);
    }

    [Test]
    public async Task A_connection_of_the_owners_own_is_left_alone()
    {
        await Connections.AddAsync(App, "Mine", _peer.BaseUrl, First);
        var before = (await RowsAsync()).Single();

        (await PairAsync(Second)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
        (await RunAsync("", "--app-connection", "tools", App)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.TokenProtected.ShouldBe(before.TokenProtected);
        row.RemoteTokenId.ShouldBeNull();
        (await ToolsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_token_the_owner_replaced_ends_the_tie_to_the_setup()
    {
        await PairAsync(First);
        await Connections.ReplaceTokenAsync((await RowsAsync()).Single().Id, First);

        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
    }

    [Test]
    public async Task A_new_address_starts_over_and_reaches_outside_again()
    {
        await PairAsync(First);
        await Connections.UpdateAsync((await RowsAsync()).Single().Id, "Peer app", true, reachesOutside: false);
        await using var moved = await McpPeerHost.StartAsync(First);
        moved.Tools = [McpPeerHost.ReadTool("Lists.")];

        (await RunAsync(Line(First), "--app-connection", "pair", App, moved.BaseUrl)).ShouldBe(0, _error);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.RemoteTokenId.ShouldBe(TokenId);
        row.ReachesOutside.ShouldBe(true);
        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Confirm);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_connection_the_owner_deleted_or_reset_comes_back_only_after_a_new_yes(bool byReset)
    {
        await PairAsync(First);
        if (byReset)
        {
            await using var context = TestDatabase.CreateMcpClientContext();
            await McpClientLifecycle.DeleteAllAsync(context, Now);
        }
        else
        {
            await Connections.DeleteAsync((await RowsAsync()).Single().Id);
        }

        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
        (await RowsAsync()).ShouldBeEmpty();
        await RunAsync("", "--app-connection", "status", App);
        _output.Trim().ShouldBe("state=refused");

        (await RunAsync(Line(First), "--app-connection", "pair", App, _peer.BaseUrl, "--again")).ShouldBe(0, _error);
        (await PairAsync(First)).ShouldBe(0, _error);
    }

    [Test]
    public async Task A_connection_the_owner_adds_by_hand_ends_the_no_and_deleting_it_is_a_no_again()
    {
        await PairAsync(First);
        await Connections.DeleteAsync((await RowsAsync()).Single().Id);
        (await Connections.AddAsync(App, "Mine", _peer.BaseUrl, First)).Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);

        await Connections.DeleteAsync((await RowsAsync()).Single().Id);

        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
    }

    [Test]
    public async Task At_a_new_address_a_tool_the_owner_switched_off_stays_off_and_allowed_asks_again()
    {
        await PairAsync(First);
        var tools = await ToolsAsync();
        await ToolService.SetPolicyAsync(tools[McpPeerHost.ReadToolName].Id, McpClientToolPolicy.Off, null);
        (await RunAsync(Line(First), "--app-connection", "pair", App, _peer.BaseUrl.Replace("127.0.0.1", "localhost"))).ShouldBe(0, _error);
        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Off);

        await ToolService.SetPolicyAsync(tools[McpPeerHost.ReadToolName].Id, McpClientToolPolicy.Allowed, tools[McpPeerHost.ReadToolName].SeenFingerprint);
        (await PairAsync(First)).ShouldBe(0, _error);
        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task At_a_new_address_a_changed_tool_stays_off()
    {
        await PairAsync(First);
        await using var moved = await McpPeerHost.StartAsync(First);
        moved.Tools = [McpPeerHost.ReadTool("Does something else now.")];

        (await RunAsync(Line(First), "--app-connection", "pair", App, moved.BaseUrl)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.ReadToolName]).ShouldBe(McpClientToolState.Changed);
    }

    [Test]
    public async Task A_server_with_another_name_than_the_partners_gets_no_tool_accepted()
    {
        await using var other = await McpPeerHost.StartAsync(First, "someone-else");

        (await RunAsync(Line(First), "--app-connection", "pair", App, other.BaseUrl)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        (await ToolsAsync()).Values.ShouldAllBe(tool => tool.Policy == McpClientToolPolicy.Off && tool.AcceptedFingerprint == null);
    }

    [Test]
    public async Task A_token_an_older_version_replaced_without_knowing_the_setup_columns_is_the_owners_own()
    {
        await PairAsync(First);
        await _peer.DisposeAsync();
        await RunAsync(Line(Second), "--app-connection", "renew", App);
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Set<McpClientConnection>().ExecuteUpdateAsync(row => row.SetProperty(stored => stored.TokenSetUtc, Now.AddMinutes(1)));
        }

        (await RowsAsync()).Single().KeptTokenProtected.ShouldBeNull();
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
        (await RunAsync(Line(First), "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
    }

    [Test]
    public async Task After_a_restore_no_connection_of_a_setup_works_until_a_new_yes_and_the_tool_decisions_stay()
    {
        await PairAsync(First);
        await ToolService.SetPolicyAsync((await ToolsAsync())[McpPeerHost.ReadToolName].Id, McpClientToolPolicy.Off, null);
        await Connections.AddAsync("own", "Mine", _peer.BaseUrl, Second);
        var asked = _peer.Requests;

        (await RunAsync("", "--app-connection", "separate-all")).ShouldBe(0, _error);
        (await RunAsync("", "--app-connection", "separate-all")).ShouldBe(0, _error);

        var rows = await RowsAsync();
        rows.Single(row => row.Key == App).TokenProtected.ShouldBeEmpty();
        rows.Single(row => row.Key == "own").TokenProtected.ShouldNotBeEmpty();
        (await ToolService.TestAsync(rows.Single(row => row.Key == App).Id, CancellationToken.None))!.Status.ShouldBe(McpClientConnectionStatus.TokenUnreadable);
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        (await RunAsync(Line(First), "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
        _peer.Requests.ShouldBe(asked);

        (await RunAsync(Line(First), "--app-connection", "pair", App, _peer.BaseUrl, "--again")).ShouldBe(0, _error);
        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Off);
    }

    [Test]
    public async Task Separating_one_app_leaves_the_others_and_the_owners_own_connection_alone()
    {
        await using var services = McpClientServices.Build(_time, options => options.AppPartners =
        [
            new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName]),
            new KcMcpClientAppPartner("second", "Second app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName]),
        ]);
        await PairAsync(services, First);
        await Connections.AddAsync("second", "Mine", _peer.BaseUrl, Second);

        (await RunAsync(services, "separate", App)).ShouldBe(0, _error);
        (await RunAsync(services, "separate", "second")).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
        _error.ShouldNotContain("new yes");
        (await RunAsync(services, "separate", "stranger")).ShouldBe(KcAppConnectionCommandLine.UsageExitCode);

        var rows = await RowsAsync();
        rows.Single(row => row.Key == App).TokenProtected.ShouldBeEmpty();
        rows.Single(row => row.Key == "second").TokenProtected.ShouldNotBeEmpty();
        (await RunAsync(services, "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        (await PairAsync(services, First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
    }

    [Test]
    public async Task With_the_area_off_a_restore_still_takes_the_secrets_and_nothing_else_runs()
    {
        await PairAsync(First);
        await using var off = McpClientServices.Build(_time, options =>
        {
            options.Enabled = false;
            options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])];
        });

        (await RunAsync(off, "status", App)).ShouldBe(KcAppConnectionCommandLine.FailedExitCode);
        (await RunAsync(off, "separate-all")).ShouldBe(0, _error);

        (await RowsAsync()).Single().TokenProtected.ShouldBeEmpty();
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
    }

    private async Task<int> RunAsync(IServiceProvider services, params string[] verb)
    {
        using var error = new StringWriter();
        var exit = await KcAppConnectionCommandLine.RunAsync(
            services, ["--app-connection", .. verb], TextReader.Null, TextWriter.Null, error, inputIsRedirected: true);
        _error = error.ToString();
        return exit;
    }

    [Test]
    public async Task After_a_restore_a_partner_that_was_never_connected_needs_a_yes_too()
    {
        await RunAsync("", "--app-connection", "separate-all");

        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
    }

    [Test]
    public async Task A_restored_database_from_before_the_connections_asks_for_the_command_again_after_the_start()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE mcp_client_connection RENAME COLUMN remote_token_id TO remote_token_id_hidden");
        try
        {
            (await RunAsync("", "--app-connection", "separate-all")).ShouldBe(KcAppConnectionCommandLine.RepeatAfterStartExitCode);
            _error.ShouldContain("start");
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("ALTER TABLE mcp_client_connection RENAME COLUMN remote_token_id_hidden TO remote_token_id");
        }
    }

    [TestCase("token_renewed_utc")]
    [TestCase("setup_token_set_utc")]
    public async Task A_restored_database_with_connections_that_lacks_another_column_is_a_failure(string column)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        await RenameAsync(context, column, column + "_hidden");
        try
        {
            (await RunAsync("", "--app-connection", "separate-all")).ShouldBe(KcAppConnectionCommandLine.FailedExitCode);
            (await RunAsync("", "--app-connection", "separate", App)).ShouldBe(KcAppConnectionCommandLine.FailedExitCode);
        }
        finally
        {
            await RenameAsync(context, column + "_hidden", column);
        }
    }

    private static Task RenameAsync(DbContext context, string from, string to) =>
        context.Database.ExecuteSqlRawAsync("ALTER TABLE mcp_client_connection RENAME COLUMN " + from + " TO " + to);

    [Test]
    public async Task With_the_area_off_one_app_can_still_be_separated()
    {
        await PairAsync(First);
        await using var off = McpClientServices.Build(_time, options =>
        {
            options.Enabled = false;
            options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])];
        });

        (await RunAsync(off, "separate", App)).ShouldBe(0, _error);

        (await RowsAsync()).Single().TokenProtected.ShouldBeEmpty();
        (await PairAsync(First)).ShouldBe(KcAppConnectionCommandLine.ConsentNeededExitCode);
    }

    [Test]
    public async Task A_change_is_accepted_only_after_the_name_of_the_tool_was_typed()
    {
        await PairAsync(First);
        _peer.Tools = [Changed("Lists more.")];
        await RunAsync("", "--app-connection", "changes", App);
        var fingerprint = (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint;

        foreach (var typed in new[] { "", "\n", "yes\n", McpPeerHost.ReadToolName + "x\n" })
        {
            (await RunAsync(typed, ["--app-connection", "accept", App, McpPeerHost.ReadToolName, fingerprint], redirected: false))
                .ShouldBe(KcAppConnectionCommandLine.UsageExitCode);
            McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.ReadToolName]).ShouldBe(McpClientToolState.Changed);
        }

        (await AcceptAsync(McpPeerHost.ReadToolName, fingerprint)).ShouldBe(0, _error);
    }

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void In_the_server_mode_partners_need_hosts_on_this_machine(bool onThisMachine, bool valid)
    {
        using var services = McpClientServices.Build(
            _time,
            options => (options.AppPartners, options.HttpsHostsOnThisMachine) =
                ([new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])], onThisMachine),
            collection => collection.Configure<CogiArtCommonOptions>(options => options.Hosting.Mode = KcHostingMode.Server));

        var failure = Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value);

        failure.Failures.Contains(KcMcpClientOptions.AppPartnersElsewhereMessage).ShouldBe(!valid);
    }

    [Test]
    public async Task A_changed_tool_stays_off_and_is_named()
    {
        await PairAsync(First);
        _peer.Tools = [McpPeerHost.ReadTool("Does something else now."), McpPeerHost.WriteTool()];

        (await RunAsync("", "--app-connection", "tools", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        _error.ShouldContain(McpPeerHost.ReadToolName);
        _error.ShouldNotContain("something else");
        var tool = (await ToolsAsync())[McpPeerHost.ReadToolName];
        McpClientToolStates.Of(tool).ShouldBe(McpClientToolState.Changed);
    }

    [Test]
    public async Task A_renewal_is_due_from_30_days_before_the_end()
    {
        await PairAsync(First);
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotDueExitCode);
        _time.Advance(TimeSpan.FromDays(59));
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotDueExitCode);
        _time.Advance(TimeSpan.FromDays(1));

        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(0);
    }

    [Test]
    public async Task A_renewal_is_due_at_once_when_the_other_app_refuses_the_secret_but_not_when_it_does_not_run()
    {
        await PairAsync(First);
        _peer.Token = Second;
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(0);

        await _peer.DisposeAsync();
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotDueExitCode);
    }

    [Test]
    public async Task A_renewal_waits_until_the_other_app_runs()
    {
        await PairAsync(First);
        _time.Advance(TimeSpan.FromDays(70));
        await _peer.DisposeAsync();

        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
    }

    [Test]
    public async Task The_owners_list_says_who_made_the_connection_and_how_its_renewal_goes()
    {
        await PairAsync(First);
        await RunAsync("", "--app-connection", "renew", App);
        var failed = (await Connections.ListAsync(CancellationToken.None)).Single();
        failed.MadeBySetup.ShouldBeTrue();
        failed.TokenRenewalFailedUtc.ShouldBe(Now);
        failed.TokenRenewedUtc.ShouldBeNull();

        _peer.Token = Second;
        await RunAsync(Line(Second), "--app-connection", "renew", App);
        var renewed = (await Connections.ListAsync(CancellationToken.None)).Single();
        renewed.TokenRenewedUtc.ShouldBe(Now);
        renewed.TokenRenewalFailedUtc.ShouldBeNull();

        await Connections.ReplaceTokenAsync(renewed.Id, Second);
        (await Connections.ListAsync(CancellationToken.None)).Single().MadeBySetup.ShouldBeFalse();
    }

    [Test]
    public async Task Renewing_takes_the_secret_from_the_pipe_and_keeps_the_connection()
    {
        await PairAsync(First);
        var before = (await RowsAsync()).Single();
        _time.Advance(TimeSpan.FromDays(60));
        _peer.Token = Second;

        (await RunAsync(Line(Second), "--app-connection", "renew", App)).ShouldBe(0, _error);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.Id.ShouldBe(before.Id);
        row.DisplaySuffix.ShouldBe("BBBB");
        row.TokenExpiresUtc.ShouldBe(Now.AddDays(90));
        row.TokenRenewalFailedUtc.ShouldBeNull();
        _error.ShouldNotContain(Second);
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotDueExitCode);
    }

    [Test]
    public async Task A_renewal_that_brings_no_secret_is_remembered_from_its_first_failure_until_one_succeeds()
    {
        await PairAsync(First);
        var failed = Now;
        (await RunAsync("", "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.NoSecretExitCode);
        _time.Advance(TimeSpan.FromDays(1));
        (await RunAsync(Line(Second), "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.FailedExitCode);

        var row = (await RowsAsync()).Single();
        row.DisplaySuffix.ShouldBe("AAAA");
        row.TokenRenewalFailedUtc.ShouldBe(failed);

        _peer.Token = Second;
        (await RunAsync(Line(Second), "--app-connection", "renew", App)).ShouldBe(0, _error);
        (await RowsAsync()).Single().TokenRenewalFailedUtc.ShouldBeNull();
    }

    [Test]
    public async Task An_undecided_renewal_is_decided_before_another_one_is_due()
    {
        await PairAsync(First);
        _time.Advance(TimeSpan.FromDays(60));
        await _peer.DisposeAsync();
        (await RunAsync(Line(Second), "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        await using var back = await McpPeerHost.StartAsync(Second, port: _peer.Port);

        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotDueExitCode);

        var row = (await RowsAsync()).Single();
        row.DisplaySuffix.ShouldBe("BBBB");
        row.PreviousTokenProtected.ShouldBeNull();
        row.TokenRenewalFailedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_revocation_during_an_open_renewal_is_due_told_to_the_owner_and_ends_with_the_other_apps_refusal()
    {
        await PairAsync(First);
        _time.Advance(TimeSpan.FromDays(60));
        await _peer.DisposeAsync();
        await RunAsync(Line(Second), "--app-connection", "renew", App);
        await using var revoked = await McpPeerHost.StartAsync("peer_token_unknown_to_us", port: _peer.Port);

        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(0);
        (await RowsAsync()).Single().TokenRenewalFailedUtc.ShouldBe(Now);
        (await RunAsync("", "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.NoSecretExitCode);

        await RunAsync("", "--app-connection", "status", App);
        _output.ShouldContain("undecided=no checked=Unauthorized");
    }

    [Test]
    public async Task A_secret_of_another_token_is_a_failure_and_not_the_owners_own_connection()
    {
        await PairAsync(First);

        (await RunAsync(McpAppTokenLine.Write(Guid.NewGuid(), Second, Now.AddDays(90)), "--app-connection", "renew", App))
            .ShouldBe(KcAppConnectionCommandLine.FailedExitCode);

        (await RowsAsync()).Single().TokenRenewalFailedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Options_that_are_not_valid_end_the_command_with_a_message()
    {
        await using var broken = McpClientServices.Build(_time, options => options.CallDeadlineSeconds = 0);
        using var error = new StringWriter();

        (await KcAppConnectionCommandLine.RunAsync(
            broken, ["--app-connection", "due", App], TextReader.Null, TextWriter.Null, error, inputIsRedirected: true))
            .ShouldBe(KcAppConnectionCommandLine.FailedExitCode);

        error.ToString().ShouldContain("OptionsValidationException");
    }

    [Test]
    public async Task A_connection_that_is_off_missing_or_the_owners_own_is_never_due_and_not_asked()
    {
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        await PairAsync(First);
        var id = (await RowsAsync()).Single().Id;
        await Connections.UpdateAsync(id, "Peer app", false);
        _time.Advance(TimeSpan.FromDays(80));
        var asked = _peer.Requests;

        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        await Connections.UpdateAsync(id, "Peer app", true);
        await Connections.ReplaceTokenAsync(id, First);
        (await RunAsync("", "--app-connection", "due", App)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);
        (await RunAsync("", "--app-connection", "renew", App)).ShouldBe(KcAppConnectionCommandLine.OwnersOwnExitCode);

        _peer.Requests.ShouldBe(asked);
        (await RowsAsync()).Single().TokenRenewalFailedUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_status_is_one_line_without_a_secret()
    {
        (await RunAsync("", "--app-connection", "status", App)).ShouldBe(0);
        _output.Trim().ShouldBe("state=none");
        await PairAsync(First);

        (await RunAsync("", "--app-connection", "status", App)).ShouldBe(0);

        _output.Trim().ShouldBe($"state=paired id={TokenId} suffix=AAAA expires=2027-03-18T09:00:00Z renewed=- failed=- undecided=no checked=Ok");
        await Connections.ReplaceTokenAsync((await RowsAsync()).Single().Id, First);
        await RunAsync("", "--app-connection", "status", App);
        _output.ShouldStartWith("state=own id=- ");
    }

    [TestCase(true, null, false)]
    [TestCase(true, true, false)]
    [TestCase(true, false, false)]
    [TestCase(false, null, true)]
    [TestCase(false, false, true)]
    public async Task Only_the_option_switches_passing_on_off_whatever_the_tool_says(bool staysInside, bool? openWorldHint, bool reachesOutside)
    {
        await using var services = StaysInsideServices(staysInside);
        var tool = McpPeerHost.ReadTool("Lists.");
        tool.Annotations = new ModelContextProtocol.Protocol.ToolAnnotations { ReadOnlyHint = true, OpenWorldHint = openWorldHint };
        _peer.Tools = [tool];

        (await PairAsync(services, First)).ShouldBe(0, _error);

        (await RowsAsync()).Single().ReachesOutside.ShouldBe(reachesOutside);
        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientCall>().CountAsync(row => row.Kind == McpClientAuditKind.OutwardSwitchedOff)).ShouldBe(reachesOutside ? 0 : 1);
    }

    [Test]
    public async Task Pairing_again_leaves_the_switch_for_passing_on_as_the_owner_set_it()
    {
        await using var services = StaysInsideServices(true);
        await PairAsync(services, First);
        await Connections.UpdateAsync((await RowsAsync()).Single().Id, "Peer app", true, reachesOutside: true);

        (await PairAsync(services, First)).ShouldBe(0, _error);

        (await RowsAsync()).Single().ReachesOutside.ShouldBe(true);
    }

    private ServiceProvider StaysInsideServices(bool staysInside) => McpClientServices.Build(
        _time,
        options => options.AppPartners =
            [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName], staysInside)]);

    private async Task<int> PairAsync(IServiceProvider services, string secret)
    {
        using var error = new StringWriter();
        var exit = await KcAppConnectionCommandLine.RunAsync(
            services, ["--app-connection", "pair", App, _peer.BaseUrl], new StringReader(Line(secret)), TextWriter.Null, error, inputIsRedirected: true);
        _error = error.ToString();
        return exit;
    }

    [Test]
    public async Task A_changed_tool_is_shown_and_accepted_only_with_the_fingerprint_shown_and_asks()
    {
        await PairAsync(First);
        (await RunAsync("", "--app-connection", "changes", App)).ShouldBe(0, _error);
        _output.ShouldBeEmpty();
        _peer.Tools = [Changed("Lists\r- +forged\u202E line."), McpPeerHost.WriteTool()];

        (await RunAsync("", "--app-connection", "changes", App)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        var fingerprint = (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint;
        var lines = _output.ReplaceLineEndings("\n").TrimEnd().Split('\n');
        lines.ShouldContain("tool " + McpPeerHost.ReadToolName);
        lines.ShouldContain("fingerprint " + fingerprint);
        lines.ShouldContain("- Lists.");
        lines.ShouldContain("+ Lists");
        lines.ShouldContain("+ - +forged line.");
        lines.ShouldContain(line => line.StartsWith('+') && line.Contains("\"limit\""));
        lines.ShouldNotContain(line => line.Contains("\"filter\""));
        (await AcceptAsync(McpPeerHost.ReadToolName, new string('0', 64)))
            .ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);
        McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.ReadToolName]).ShouldBe(McpClientToolState.Changed);

        (await AcceptAsync(McpPeerHost.ReadToolName, fingerprint)).ShouldBe(0, _error);

        var tool = (await ToolsAsync())[McpPeerHost.ReadToolName];
        McpClientToolStates.Of(tool).ShouldBe(McpClientToolState.Accepted);
        tool.Policy.ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task A_tool_that_was_allowed_asks_again_after_its_change_was_accepted()
    {
        await PairAsync(First);
        var before = (await ToolsAsync())[McpPeerHost.ReadToolName];
        await ToolService.SetPolicyAsync(before.Id, McpClientToolPolicy.Allowed, before.SeenFingerprint);
        _peer.Tools = [Changed("Lists more.")];
        await RunAsync("", "--app-connection", "changes", App);

        (await AcceptAsync(McpPeerHost.ReadToolName, (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint))
            .ShouldBe(0, _error);

        (await ToolsAsync())[McpPeerHost.ReadToolName].Policy.ShouldBe(McpClientToolPolicy.Confirm);
    }

    [Test]
    public async Task A_tool_changed_again_after_it_was_shown_is_not_accepted_with_the_old_fingerprint()
    {
        await PairAsync(First);
        _peer.Tools = [Changed("Second text.")];
        await RunAsync("", "--app-connection", "changes", App);
        var shown = (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint;
        _peer.Tools = [Changed("Third text.")];
        await RunAsync("", "--app-connection", "tools", App);

        (await AcceptAsync(McpPeerHost.ReadToolName, shown)).ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.ReadToolName]).ShouldBe(McpClientToolState.Changed);
    }

    [Test]
    public async Task A_tool_outside_the_list_is_neither_shown_nor_accepted()
    {
        await PairAsync(First);
        var write = (await ToolsAsync())[McpPeerHost.WriteToolName];
        await ToolService.SetPolicyAsync(write.Id, McpClientToolPolicy.Confirm, write.SeenFingerprint);
        var changed = McpPeerHost.WriteTool();
        changed.Description = "Creates more.";
        _peer.Tools = [McpPeerHost.ReadTool("Lists."), changed];

        (await RunAsync("", "--app-connection", "changes", App)).ShouldBe(0);
        _output.ShouldBeEmpty();
        (await AcceptAsync(McpPeerHost.WriteToolName, (await ToolsAsync())[McpPeerHost.WriteToolName].SeenFingerprint))
            .ShouldBe(KcAppConnectionCommandLine.UsageExitCode);

        McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.WriteToolName]).ShouldBe(McpClientToolState.Changed);
    }

    [Test]
    public async Task A_change_nobody_can_see_is_named()
    {
        await PairAsync(First);
        _peer.Tools = [McpPeerHost.ReadTool("Lists\u200B."), McpPeerHost.WriteTool()];

        await RunAsync("", "--app-connection", "changes", App);

        _output.ShouldContain("no visible difference");
        _output.ShouldContain("hidden characters were removed");
        _output.ShouldContain("not compared:");
    }

    [Test]
    public async Task What_cannot_be_compared_and_removed_characters_are_named_beside_a_visible_change()
    {
        await PairAsync(First);
        _peer.Tools = [Changed("Lists more.")];
        await RunAsync("", "--app-connection", "changes", App);
        _output.ShouldContain("not compared:");
        _output.ShouldNotContain("hidden characters were removed");

        _peer.Tools = [Changed("Lists\u202E more.")];
        await RunAsync("", "--app-connection", "changes", App);
        _output.ShouldContain("not compared:");
        _output.ShouldContain("hidden characters were removed");
    }

    [Test]
    public async Task A_changed_tool_the_owner_switched_off_stays_off_after_its_change_was_accepted()
    {
        await PairAsync(First);
        await ToolService.SetPolicyAsync((await ToolsAsync())[McpPeerHost.ReadToolName].Id, McpClientToolPolicy.Off, null);
        _peer.Tools = [Changed("Lists more.")];
        await RunAsync("", "--app-connection", "changes", App);
        _output.ShouldContain("switched off");

        (await AcceptAsync(McpPeerHost.ReadToolName, (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint)).ShouldBe(0, _error);

        _error.ShouldContain("stays off");
        var tool = (await ToolsAsync())[McpPeerHost.ReadToolName];
        McpClientToolStates.Of(tool).ShouldBe(McpClientToolState.Accepted);
        tool.Policy.ShouldBe(McpClientToolPolicy.Off);
    }

    [Test]
    public async Task A_change_is_accepted_only_at_a_terminal()
    {
        await PairAsync(First);
        _peer.Tools = [Changed("Lists more.")];
        await RunAsync("", "--app-connection", "changes", App);

        (await RunAsync("", "--app-connection", "accept", App, McpPeerHost.ReadToolName, (await ToolsAsync())[McpPeerHost.ReadToolName].SeenFingerprint))
            .ShouldBe(KcAppConnectionCommandLine.UsageExitCode);

        _error.ShouldContain("terminal");
        McpClientToolStates.Of((await ToolsAsync())[McpPeerHost.ReadToolName]).ShouldBe(McpClientToolState.Changed);
    }

    [Test]
    public async Task Passing_on_is_switched_off_only_for_a_server_with_the_partners_name()
    {
        await using var services = StaysInsideServices(true);
        await using var other = await McpPeerHost.StartAsync(First, "someone-else");
        other.Tools = [McpPeerHost.ReadTool("Lists.")];
        using var error = new StringWriter();

        (await KcAppConnectionCommandLine.RunAsync(
            services, ["--app-connection", "pair", App, other.BaseUrl], new StringReader(Line(First)), TextWriter.Null, error, inputIsRedirected: true))
            .ShouldBe(KcAppConnectionCommandLine.NotReadyExitCode);

        (await RowsAsync()).Single().ReachesOutside.ShouldBe(true);
    }

    [Test]
    public async Task Outside_the_server_mode_an_address_beyond_this_computer_is_refused_also_when_the_host_is_listed()
    {
        await using var services = McpClientServices.Build(_time, options =>
        {
            options.AllowedHttpsHosts = ["other.example.org"];
            options.AppPartners = [new KcMcpClientAppPartner(App, "Peer app", McpPeerHost.ServerName, [McpPeerHost.ReadToolName])];
        });
        using var error = new StringWriter();

        (await KcAppConnectionCommandLine.RunAsync(
            services, ["--app-connection", "pair", App, "https://other.example.org/mcp"], new StringReader(Line(First)), TextWriter.Null, error, inputIsRedirected: true))
            .ShouldBe(KcAppConnectionCommandLine.FailedExitCode);

        error.ToString().ShouldContain(nameof(McpClientConnectionOutcome.BaseUrlNotLoopback));
        (await RowsAsync()).ShouldBeEmpty();
    }

    private static ModelContextProtocol.Protocol.Tool Changed(string description)
    {
        var tool = McpPeerHost.ReadTool(description);
        tool.InputSchema = System.Text.Json.JsonDocument.Parse(
            "{\"type\":\"object\",\"properties\":{\"filter\":{\"type\":\"string\"},\"limit\":{\"type\":\"integer\"}}}").RootElement;
        return tool;
    }

    [Test]
    public void The_partners_need_distinct_keys_a_name_and_named_tools()
    {
        Valid(new KcMcpClientAppPartner(App, "Peer", "peer", ["a_tool"])).ShouldBeTrue();
        Valid(new KcMcpClientAppPartner("Peer", "Peer", "peer", ["a_tool"])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, " ", "peer", ["a_tool"])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, "Peer", "peer", [])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, "Peer", "", ["a_tool"])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, "Peer", "peer", ["a_tool", "a_tool"])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, "Peer", "peer", [""])).ShouldBeFalse();
        Valid(new KcMcpClientAppPartner(App, "Peer", "peer", ["a_tool"]), new KcMcpClientAppPartner(App, "Other", "peer", ["a_tool"])).ShouldBeFalse();
    }

    private static bool Valid(params KcMcpClientAppPartner[] partners) => new KcMcpClientOptions { AppPartners = partners }.AreAppPartnersValid();

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private McpClientConnectionService Connections => _services.CreateScope().ServiceProvider.GetRequiredService<McpClientConnectionService>();

    private McpClientToolService ToolService => _services.CreateScope().ServiceProvider.GetRequiredService<McpClientToolService>();

    private string Line(string token) => McpAppTokenLine.Write(TokenId, token, Now.AddDays(90));

    private Task<int> PairAsync(string token) => RunAsync(Line(token), "--app-connection", "pair", App, _peer.BaseUrl);

    private Task<int> RunAsync(string input, params string[] args) => RunAsync(input, args, redirected: true);

    private async Task<int> RunAsync(string input, string[] args, bool redirected)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await KcAppConnectionCommandLine.RunAsync(_services, args, new StringReader(input), output, error, redirected);
        (_output, _error) = (output.ToString(), error.ToString());
        return exit;
    }

    private Task<int> AcceptAsync(string tool, string fingerprint) =>
        RunAsync(tool + "\n", ["--app-connection", "accept", App, tool, fingerprint], redirected: false);

    private static async Task<List<McpClientConnection>> RowsAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientConnection>().AsNoTracking().ToListAsync();
    }

    private static async Task<Dictionary<string, McpClientTool>> ToolsAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientTool>().AsNoTracking().ToDictionaryAsync(tool => tool.Name);
    }
}
