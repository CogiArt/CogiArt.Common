// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

/// <summary>
/// The one key of <c>_meta</c> that reaches the app: beside the frame, never in it, never serialized and never in the call log.
/// </summary>
[TestFixture]
public class McpClientReadableNamesTests
{
    private const string Token = "peer_token_names_A1";
    private const string ReadKey = "peer__" + McpPeerHost.ReadToolName;
    private const string Placeholder = "NAME-0412";
    private const string Name = "Vera Testname";
    private const string OtherKey = "example.org/other";

    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Token);
        await StartAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task The_names_reach_the_app_beside_the_answer_and_nothing_else_of_meta_does()
    {
        _peer.OnCall = _ => Answer(new JsonObject { [Placeholder] = Name, ["NAME-0413"] = 7 }, extra: "kept out");

        var result = await CallAsync();

        result.ReadableNames.ShouldNotBeNull().Values.Select(pair => (pair.Key, pair.Value)).ShouldBe([(Placeholder, Name)]);
        result.Content!.ToJsonString().ShouldContain(Placeholder);
        result.Content!.ToJsonString().ShouldNotContain(Name);
        result.Content!.ToJsonString().ShouldNotContain("kept out");
        JsonSerializer.Serialize(result).ShouldNotContain(Name);
        result.ToString().ShouldNotContain(Name);
        await using var context = TestDatabase.CreateMcpClientContext();
        var rows = await context.Set<McpClientCall>().ToListAsync();
        JsonSerializer.Serialize(rows).ShouldNotContain(Name);
    }

    [Test]
    public async Task An_answer_without_the_key_or_with_no_object_there_gives_none()
    {
        _peer.OnCall = _ => McpPeerHost.Text(Placeholder);
        (await CallAsync()).ReadableNames.ShouldBeNull();

        _peer.OnCall = _ => new CallToolResult
        {
            Content = [new TextContentBlock { Text = Placeholder }],
            Meta = new JsonObject { [McpClientReadableNames.MetaKey] = new JsonArray(Name) },
        };
        (await CallAsync()).ReadableNames.ShouldBeNull();
    }

    [Test]
    public async Task Names_that_carry_the_token_of_a_connection_are_dropped()
    {
        _peer.OnCall = _ => Answer(new JsonObject { [Placeholder] = $"{Name} {Token}" });

        (await CallAsync()).ReadableNames.ShouldBeNull();
    }

    private static CallToolResult Answer(JsonObject names, string? extra = null)
    {
        var meta = new JsonObject { [McpClientReadableNames.MetaKey] = names };
        if (extra is not null)
        {
            meta[OtherKey] = extra;
        }

        return new CallToolResult { Content = [new TextContentBlock { Text = $"{Placeholder} wrote." }], Meta = meta };
    }

    private Task<McpClientCallResult> CallAsync() =>
        Service.BeginRun(false).CallToolAsync(ReadKey, new JsonObject(), CancellationToken.None);

    private async Task StartAsync()
    {
        var owner = new TestOwnerId();
        _services = McpClientServices.Build(
            new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero)), configure: null,
            services => services.AddSingleton<ICurrentOwnerId>(owner));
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
