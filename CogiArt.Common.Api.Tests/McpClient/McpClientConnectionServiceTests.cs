// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using System.Text.Json;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The owner's management of connections over the test database: the token is stored only protected and shown only by its last four
/// characters; key, label, address and token are checked; the owner's limit and the unique key hold also under parallel adds; another
/// owner's connection is unknown; a new address needs a new token and forgets every accepted tool and the accepted server; a new token
/// alone keeps them; deleting takes the tools along and keeps the audit; the owner reset deletes every connection and keeps the audit.
/// </summary>
[TestFixture]
public class McpClientConnectionServiceTests
{
    private const string Token = "peer_mcp_secret_token_9xYz";
    private const string Url = "http://127.0.0.1:5080/mcp";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _services = McpClientServices.Build(new ManualTimeProvider(Start), options => options.MaxConnections = 2);
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public async Task A_token_is_stored_protected_and_shown_by_its_last_four_characters_only()
    {
        var result = await Service().AddAsync("peer", "Peer app", Url, Token);

        result.Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        result.Connection!.DisplaySuffix.ShouldBe("9xYz");
        JsonSerializer.Serialize(result.Connection).ShouldNotContain(Token);
        await using var context = TestDatabase.CreateMcpClientContext();
        var row = await context.Set<McpClientConnection>().AsNoTracking().SingleAsync();
        row.TokenProtected.ShouldNotContain(Token);
        row.ToString().ShouldBe(nameof(McpClientConnection));
        _services.GetRequiredService<McpClientTokenProtector>().Unprotect(row.TokenProtected).ShouldBe(Token);
        (await context.Set<McpClientCall>().AsNoTracking().SingleAsync()).Kind.ShouldBe(McpClientAuditKind.ConnectionAdded);
    }

    [TestCase("Peer", "Peer", Url, Token, McpClientConnectionOutcome.InvalidKey)]
    [TestCase("1peer", "Peer", Url, Token, McpClientConnectionOutcome.InvalidKey)]
    [TestCase("peer", "", Url, Token, McpClientConnectionOutcome.InvalidName)]
    [TestCase("peer", "Pe\u202Eer", Url, Token, McpClientConnectionOutcome.InvalidName)]
    [TestCase("peer", "Peer", "http://192.168.1.5/mcp", Token, McpClientConnectionOutcome.BaseUrlNotLoopback)]
    [TestCase("peer", "Peer", "https://apps.lan/mcp", Token, McpClientConnectionOutcome.HostNotAllowed)]
    [TestCase("peer", "Peer", "http://u:p@127.0.0.1/mcp", Token, McpClientConnectionOutcome.InvalidBaseUrl)]
    [TestCase("peer", "Peer", Url, "short", McpClientConnectionOutcome.InvalidToken)]
    [TestCase("peer", "Peer", Url, "fifteen_chars_1", McpClientConnectionOutcome.InvalidToken)]
    [TestCase("peer", "Peer", Url, "has space inside", McpClientConnectionOutcome.InvalidToken)]
    public async Task A_field_that_breaks_its_rule_is_refused(string key, string name, string url, string token, McpClientConnectionOutcome expected) =>
        (await Service().AddAsync(key, name, url, token)).Outcome.ShouldBe(expected);

    [Test]
    public async Task The_limit_and_the_unique_key_hold()
    {
        (await Service().AddAsync("one", "One", Url, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        (await Service().AddAsync("one", "Again", Url, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.KeyTaken);
        (await Service().AddAsync("two", "Two", Url, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        (await Service().AddAsync("three", "Three", Url, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.TooManyConnections);
    }

    [Test]
    public async Task Parallel_adds_cannot_pass_the_limit()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(index => Task.Run(() => Service().AddAsync("k" + index, "Name", Url, Token))));

        results.Count(result => result.Outcome == McpClientConnectionOutcome.Saved).ShouldBe(2);
    }

    [Test]
    public async Task Another_owners_connection_is_unknown()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        var foreign = Connection(ownerId: 2);
        context.Add(foreign);
        await context.SaveChangesAsync();

        (await Service().UpdateAsync(foreign.Id, "Mine", true)).Outcome.ShouldBe(McpClientConnectionOutcome.NotFound);
        (await Service().ReplaceTokenAsync(foreign.Id, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.NotFound);
        (await Service().DeleteAsync(foreign.Id)).ShouldBeFalse();
        (await Service().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_address_needs_a_new_token_and_forgets_every_acceptance()
    {
        var id = (await Service().AddAsync("peer", "Peer", Url, Token)).Connection!.Id;
        await AcceptOneToolAsync(id);

        (await Service().ChangeEndpointAsync(id, "http://127.0.0.1:5081/mcp", null)).Outcome.ShouldBe(McpClientConnectionOutcome.InvalidToken);
        var changed = await Service().ChangeEndpointAsync(id, "http://127.0.0.1:5081/mcp", "another_token_ABCD");

        changed.Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        changed.Connection!.BaseUrl.ShouldBe("http://127.0.0.1:5081/mcp");
        changed.Connection.DisplaySuffix.ShouldBe("ABCD");
        changed.Connection.AcceptedServerName.ShouldBeNull();
        changed.Connection.ToolCounts.New.ShouldBe(1);
        await using var context = TestDatabase.CreateMcpClientContext();
        var tool = await context.Set<McpClientTool>().AsNoTracking().SingleAsync();
        tool.Policy.ShouldBe(McpClientToolPolicy.Off);
        tool.AcceptedFingerprint.ShouldBeNull();
    }

    [Test]
    public async Task A_new_token_alone_keeps_the_acceptance()
    {
        var id = (await Service().AddAsync("peer", "Peer", Url, Token)).Connection!.Id;
        await AcceptOneToolAsync(id);

        var replaced = await Service().ReplaceTokenAsync(id, "replaced_token_WXYZ");

        replaced.Connection!.DisplaySuffix.ShouldBe("WXYZ");
        replaced.Connection.ToolCounts.Accepted.ShouldBe(1);
    }

    [Test]
    public async Task The_expiry_of_a_token_is_kept_and_listed()
    {
        var expires = Start.UtcDateTime.AddDays(90);

        var added = await Service().AddAsync("peer", "Peer", Url, Token, tokenExpiresUtc: expires);

        added.Connection!.TokenExpiresUtc.ShouldBe(expires);
        (await Service().ListAsync(CancellationToken.None)).Single().TokenExpiresUtc.ShouldBe(expires);
    }

    [Test]
    public async Task A_new_token_brings_its_own_expiry_or_none()
    {
        var first = Start.UtcDateTime.AddDays(10);
        var second = Start.UtcDateTime.AddDays(90);
        var id = (await Service().AddAsync("peer", "Peer", Url, Token, tokenExpiresUtc: first)).Connection!.Id;

        (await Service().ReplaceTokenAsync(id, "replaced_token_WXYZ", second)).Connection!.TokenExpiresUtc.ShouldBe(second);
        (await Service().ReplaceTokenAsync(id, "replaced_token_ABCD")).Connection!.TokenExpiresUtc.ShouldBeNull();
        (await Service().ChangeEndpointAsync(id, "http://127.0.0.1:5081/mcp", "another_token_ABCD", second)).Connection!.TokenExpiresUtc.ShouldBe(second);
        (await Service().ChangeEndpointAsync(id, Url, "another_token_EFGH")).Connection!.TokenExpiresUtc.ShouldBeNull();
    }

    [Test]
    public async Task Renaming_keeps_the_expiry()
    {
        var expires = Start.UtcDateTime.AddDays(90);
        var id = (await Service().AddAsync("peer", "Peer", Url, Token, tokenExpiresUtc: expires)).Connection!.Id;

        (await Service().UpdateAsync(id, "Renamed", enabled: false)).Connection!.TokenExpiresUtc.ShouldBe(expires);
    }

    [TestCase(0, DateTimeKind.Utc)]
    [TestCase(-1, DateTimeKind.Utc)]
    [TestCase(90, DateTimeKind.Unspecified)]
    [TestCase(90, DateTimeKind.Local)]
    public async Task An_expiry_that_is_past_or_not_utc_is_refused_and_changes_nothing(int days, DateTimeKind kind)
    {
        var expires = DateTime.SpecifyKind(Start.UtcDateTime.AddDays(days), kind);
        var id = (await Service().AddAsync("peer", "Peer", Url, Token)).Connection!.Id;

        (await Service().AddAsync("other", "Other", Url, Token, tokenExpiresUtc: expires)).Outcome.ShouldBe(McpClientConnectionOutcome.InvalidTokenExpiry);
        (await Service().ReplaceTokenAsync(id, "replaced_token_WXYZ", expires)).Outcome.ShouldBe(McpClientConnectionOutcome.InvalidTokenExpiry);
        (await Service().ChangeEndpointAsync(id, "http://127.0.0.1:5081/mcp", "another_token_ABCD", expires))
            .Outcome.ShouldBe(McpClientConnectionOutcome.InvalidTokenExpiry);

        var kept = (await Service().ListAsync(CancellationToken.None)).Single();
        kept.DisplaySuffix.ShouldBe("9xYz");
        kept.BaseUrl.ShouldBe(Url);
        kept.TokenExpiresUtc.ShouldBeNull();
    }

    [Test]
    public async Task Deleting_takes_the_tools_and_keeps_the_audit()
    {
        var id = (await Service().AddAsync("peer", "Peer", Url, Token)).Connection!.Id;
        await AcceptOneToolAsync(id);

        (await Service().DeleteAsync(id)).ShouldBeTrue();

        await using var context = TestDatabase.CreateMcpClientContext();
        (await context.Set<McpClientTool>().CountAsync()).ShouldBe(0);
        (await context.Set<McpClientCall>().AsNoTracking().Select(row => row.Kind).ToListAsync())
            .ShouldBe([McpClientAuditKind.ConnectionAdded, McpClientAuditKind.ConnectionDeleted], ignoreOrder: true);
    }

    [Test]
    public async Task The_owner_reset_deletes_every_connection_and_keeps_the_audit()
    {
        await Service().AddAsync("peer", "Peer", Url, Token);
        await using var context = TestDatabase.CreateMcpClientContext();

        await new OwnerReset<McpClientTestDbContext>(context).ResetAsync(Start.UtcDateTime);

        (await context.Set<McpClientConnection>().CountAsync()).ShouldBe(0);
        (await context.Set<McpClientCall>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task In_server_mode_a_connection_cannot_be_moved_to_http()
    {
        var id = (await Service().AddAsync("peer", "Peer", Url, Token)).Connection!.Id;
        _services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.Mode = KcHostingMode.Server;

        var changed = await Service().ChangeEndpointAsync(id, "http://127.0.0.1:5081/mcp", "another_token_ABCD");

        changed.Outcome.ShouldBe(McpClientConnectionOutcome.HttpNotOnServer);
    }

    [Test]
    public async Task In_server_mode_a_loopback_http_address_is_not_saved()
    {
        _services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.Mode = KcHostingMode.Server;

        (await Service().AddAsync("peer", "Peer", Url, Token)).Outcome.ShouldBe(McpClientConnectionOutcome.HttpNotOnServer);
    }

    private McpClientConnectionService Service() =>
        _services.CreateScope().ServiceProvider.GetRequiredService<McpClientConnectionService>();

    private static McpClientConnection Connection(int ownerId) => new()
    {
        Id = Guid.NewGuid(), OwnerId = ownerId, Key = "foreign", Name = "Foreign", BaseUrl = Url, TokenProtected = "x", DisplaySuffix = "abcd",
        CreatedUtc = Start.UtcDateTime, UpdatedUtc = Start.UtcDateTime, TokenSetUtc = Start.UtcDateTime,
    };

    private static async Task AcceptOneToolAsync(Guid connectionId)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        var fingerprint = new string('a', 64);
        context.Add(new McpClientTool
        {
            Id = Guid.NewGuid(), ConnectionId = connectionId, Name = "t", InputSchema = "{}", SeenFingerprint = fingerprint,
            AcceptedFingerprint = fingerprint, AcceptedInputSchema = "{}", AcceptedDescription = string.Empty, Policy = McpClientToolPolicy.Confirm,
            FirstSeenUtc = Start.UtcDateTime, LastSeenUtc = Start.UtcDateTime, AcceptedUtc = Start.UtcDateTime,
        });
        await context.Set<McpClientConnection>().Where(row => row.Id == connectionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ServerName, "peer").SetProperty(row => row.AcceptedServerName, "peer"));
        await context.SaveChangesAsync();
    }
}
