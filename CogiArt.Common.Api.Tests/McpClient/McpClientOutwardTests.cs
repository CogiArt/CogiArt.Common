// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
/// A connection that reaches outside: once the run carries foreign content, every call of it waits for the owner, also a read-only
/// Allowed one. The one exception is an Allowed tool that only reads, takes no input at all and is called without any: such a call
/// carries nothing away.
/// </summary>
[TestFixture]
public class McpClientOutwardTests
{
    private const string Token = "peer_token_outward_A1";
    private const string ReadKey = "peer__" + McpPeerHost.ReadToolName;
    private const string WriteKey = "peer__" + McpPeerHost.WriteToolName;
    private const string PlainToolName = "peer_plain";
    private const string PlainKey = "peer__" + PlainToolName;
    private const string TakesNothing = """{"type":"object","properties":{},"additionalProperties":false}""";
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
        var run = Service.BeginRun(false);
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
        var run = Service.BeginRun(false);
        run.MarkForeignContent();

        var result = await run.CallToolAsync(ReadKey, null, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        _peer.CallArguments.ShouldBeEmpty();
        Service.FindRun(run.Id)!.ForeignContent.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("{}")]
    public async Task A_reading_tool_without_any_input_runs_after_foreign_text_and_keeps_the_mark(string? arguments)
    {
        await AddPlainAsync(TakesNothing);
        var run = Service.BeginRun(false);
        run.MarkForeignContent();

        var first = await run.CallToolAsync(PlainKey, Parsed(arguments), CancellationToken.None);
        var again = await run.CallToolAsync(PlainKey, Parsed(arguments), CancellationToken.None);
        var other = await run.CallToolAsync(ReadKey, Filter("a"), CancellationToken.None);

        first.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        again.Outcome.ShouldBe(McpClientCallOutcome.Ok);
        run.ForeignContent.ShouldBeTrue();
        other.Pending!.Reason.ShouldBe(McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public async Task A_tool_without_input_marks_a_run_that_was_unmarked()
    {
        await AddPlainAsync(TakesNothing);
        var run = Service.BeginRun(false);

        await run.CallToolAsync(PlainKey, null, CancellationToken.None);

        run.ForeignContent.ShouldBeTrue();
    }

    [TestCase("""{"a":""}""")]
    [TestCase("""{"":null}""")]
    public async Task Any_input_to_a_tool_that_takes_none_waits(string arguments)
    {
        await AddPlainAsync(TakesNothing);

        await ShouldWaitAsync(PlainKey, Parsed(arguments), McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public async Task A_tool_that_could_take_input_waits_also_when_called_without() =>
        await ShouldWaitAsync(ReadKey, [], McpClientConfirmReason.ForeignContentOutward);

    [Test]
    public async Task A_writing_tool_without_input_waits()
    {
        await AddPlainAsync(TakesNothing, readOnly: false);

        await ShouldWaitAsync(PlainKey, null, McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public async Task A_tool_without_input_that_the_owner_set_to_ask_waits()
    {
        await AddPlainAsync(TakesNothing, policy: McpClientToolPolicy.Confirm);

        await ShouldWaitAsync(PlainKey, null, McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public async Task A_second_call_does_not_slip_through_beside_one_that_is_still_under_way()
    {
        var run = Service.BeginRun(false);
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
        var run = Service.BeginRun(false);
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

        var run = Service.BeginRun(false);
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
    public async Task A_tool_set_to_ask_says_so()
    {
        var waiting = await Service.BeginRun(false).CallToolAsync(WriteKey, Text("x"), CancellationToken.None);

        waiting.Pending!.Reason.ShouldBe(McpClientConfirmReason.ToolPolicy);
    }

    [Test]
    public async Task A_confirmed_call_marks_a_run_that_was_unmarked()
    {
        var run = Service.BeginRun(false);
        var waiting = await run.CallToolAsync(WriteKey, Text("x"), CancellationToken.None);
        run.ForeignContent.ShouldBeFalse();

        (await run.ConfirmAsync(waiting.Pending!.Id, CancellationToken.None)).Outcome.ShouldBe(McpClientCallOutcome.Ok);

        run.ForeignContent.ShouldBeTrue();
    }

    [Test]
    public async Task A_waiting_call_names_the_new_reason_once_the_run_is_marked()
    {
        var run = Service.BeginRun(false);
        var first = await run.CallToolAsync(WriteKey, Text("x"), CancellationToken.None);
        run.MarkForeignContent();

        var again = await run.CallToolAsync(WriteKey, Text("x"), CancellationToken.None);

        again.Pending!.Id.ShouldBe(first.Pending!.Id);
        again.Pending.Reason.ShouldBe(McpClientConfirmReason.ForeignContentOutward);
    }

    [Test]
    public void The_page_has_a_sentence_for_every_reason_but_the_tool_setting()
    {
        var source = File.ReadAllText(Path.Combine(
            RepoRoot(), "CogiArt.Common.Ui", "src", "mcp-client", "shared", "mcp-client-confirm-reason.constants.ts"));
        var known = Regex.Matches(source, @"^\s+(\w+): 'mcp-client\.confirm\.", RegexOptions.Multiline).Select(match => match.Groups[1].Value);

        known.ShouldBe(Enum.GetNames<McpClientConfirmReason>().Except([nameof(McpClientConfirmReason.ToolPolicy)]), ignoreOrder: true);
    }

    [Test]
    public async Task Another_server_under_the_address_counts_as_reaching_outside_again()
    {
        await Scoped<McpClientConnectionService>().UpdateAsync(_connectionId, "Peer app", true, reachesOutside: false);
        await using (var context = TestDatabase.CreateMcpClientContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE mcp_client_connection SET accepted_server_name = 'another-server'");
        }

        await Scoped<McpClientToolService>().RefreshAsync(_connectionId, CancellationToken.None);

        (await Scoped<McpClientConnectionService>().ListAsync(CancellationToken.None)).Single().ReachesOutside.ShouldBeTrue();
    }

    private async Task ShouldWaitAsync(string toolKey, JsonObject? arguments, McpClientConfirmReason reason)
    {
        var run = Service.BeginRun(false);
        run.MarkForeignContent();

        var result = await run.CallToolAsync(toolKey, arguments, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientCallOutcome.RequiresConfirmation);
        result.Pending!.Reason.ShouldBe(reason);
        _peer.CallArguments.ShouldBeEmpty();
    }

    private async Task AddPlainAsync(string schema, bool readOnly = true, McpClientToolPolicy? policy = null)
    {
        _peer.Tools =
        [
            .. _peer.Tools,
            new Tool
            {
                Name = PlainToolName,
                Description = "Tells the state.",
                InputSchema = JsonDocument.Parse(schema).RootElement,
                Annotations = new ToolAnnotations { ReadOnlyHint = readOnly, DestructiveHint = false },
            },
        ];
        var tools = Scoped<McpClientToolService>();
        var plain = (await tools.RefreshAsync(_connectionId, CancellationToken.None))!.Tools!.Single(tool => tool.Name == PlainToolName);
        (await tools.SetPolicyAsync(plain.Id, policy ?? plain.SuggestedPolicy, plain.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
    }

    private static JsonObject? Parsed(string? arguments) => arguments is null ? null : JsonNode.Parse(arguments)!.AsObject();

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CHANGELOG.md")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    private static JsonObject Text(string value) => new() { ["text"] = value };

    private static JsonObject Filter(string value) => new() { ["filter"] = value };

    private IKcMcpClientService Service => Scoped<IKcMcpClientService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
