// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// With every log category of the app captured from Debug up (the SDK category stays as the area sets it), a whole round against a
/// stateful SDK server (add, test, refresh, accept, a run's read call, a direct call, a stalled session end and a session the server no
/// longer knows) writes neither the connection's token nor any session id the server issued into any log line or logged exception.
/// </summary>
[TestFixture]
public class McpClientStatefulLogTests
{
    private const string Token = "peer_token_stateful_log_7Q";
    private const string ConnectionKey = "peer";
    private const string ToolsCallMethod = "tools/call";
    private const string KeySeparator = "__";
    private const string ConnectionName = "Peer app";
    private const string FilterArgument = "filter";
    private const string FilterValue = "a";
    private const string SdkCategoryPrefix = "ModelContextProtocol";
    private const string HttpClientCategoryPrefix = "System.Net.Http.HttpClient.";
    private const int DeadlineSeconds = 10;

    [Test]
    public async Task Neither_the_token_nor_a_session_id_reaches_a_log()
    {
        await TestDatabase.ResetAsync();
        await using var peer = await McpPeerHost.StartAsync(Token, stateless: false);
        var capture = new LogCapture();
        await using var services = McpClientServices.Build(TimeProvider.System, services: collection =>
        {
            collection.AddSingleton<ICurrentOwnerId>(new TestOwnerId());
            collection.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(capture)).SetMinimumLevel(LogLevel.Debug));
        });

        var connectionId = (await Scoped<McpClientConnectionService>(services).AddAsync(ConnectionKey, ConnectionName, peer.BaseUrl, Token, reachesOutside: false)).Connection!.Id;
        var tools = Scoped<McpClientToolService>(services);
        foreach (var tool in (await tools.RefreshAsync(connectionId, CancellationToken.None))!.Tools!)
        {
            (await tools.SetPolicyAsync(tool.Id, tool.SuggestedPolicy, tool.SeenFingerprint)).ShouldBe(McpClientPolicyOutcome.Saved);
        }

        var run = Scoped<IKcMcpClientService>(services).BeginRun(false);
        (await run.CallToolAsync(ConnectionKey + KeySeparator + McpPeerHost.ReadToolName, new JsonObject { [FilterArgument] = FilterValue }, CancellationToken.None))
            .Outcome.ShouldBe(McpClientCallOutcome.Ok);
        var client = services.GetRequiredService<RemoteMcpServerClient>();
        peer.StallDeletes = true;
        (await client.TestAsync(peer.BaseUrl, Token, DeadlineSeconds, CancellationToken.None)).Failure.ShouldBeNull();
        peer.StallDeletes = false;
        peer.ForgetSessionOn = ToolsCallMethod;
        (await client.CallAsync(peer.BaseUrl, Token, McpPeerHost.ReadToolName, null, McpPeerHost.ServerName, null, DeadlineSeconds, CancellationToken.None))
            .Failure.ShouldBe(McpClientRemoteFailure.ProtocolError);
        (await run.CallToolAsync(ConnectionKey + KeySeparator + McpPeerHost.ReadToolName, null, CancellationToken.None))
            .Outcome.ShouldBe(McpClientCallOutcome.ProtocolError);

        var sessions = peer.IssuedSessions.Distinct().ToList();
        sessions.Count.ShouldBeGreaterThan(1);
        capture.Entries.ShouldNotBeEmpty();
        var text = capture.AllText.ToList();
        text.ShouldAllBe(line => !line.Contains(Token, StringComparison.OrdinalIgnoreCase));
        foreach (var session in sessions)
        {
            text.ShouldAllBe(line => !line.Contains(session, StringComparison.OrdinalIgnoreCase));
        }

        capture.Entries.ShouldAllBe(entry => !entry.Category.StartsWith(SdkCategoryPrefix, StringComparison.Ordinal));
        capture.Entries.ShouldAllBe(entry => !entry.Category.StartsWith(HttpClientCategoryPrefix + McpClientHttpClientNames.Remote, StringComparison.Ordinal));

    }

    private static T Scoped<T>(ServiceProvider services)
        where T : notnull => services.CreateScope().ServiceProvider.GetRequiredService<T>();
}
