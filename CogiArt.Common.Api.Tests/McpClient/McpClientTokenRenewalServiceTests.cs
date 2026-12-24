// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The receiving side of a renewal against a peer server: the renewed secret stands beside the old one until the peer took it, a refused
/// one gives way to the old one, an unreachable peer leaves both for the next run; only the secret, its end and the renewal date change;
/// a connection the owner made or changed by hand, switched off, or that belongs to another token is left alone.
/// </summary>
[TestFixture]
public class McpClientTokenRenewalServiceTests
{
    private const string Old = "peer_token_old_AAAA";
    private const string New = "peer_token_new_BBBB";
    private const string Newer = "peer_token_newer_CCCC";
    private static readonly Guid TokenId = Guid.NewGuid();
    private ManualTimeProvider _time = null!;
    private McpPeerHost _peer = null!;
    private ServiceProvider _services = null!;
    private Guid _connectionId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _peer = await McpPeerHost.StartAsync(Old);
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
        _services = McpClientServices.Build(_time);
        _connectionId = (await Connections.AddAsync("peer", "Peer", _peer.BaseUrl, Old, reachesOutside: false, Now.AddDays(20))).Connection!.Id;
        await ChangeRowAsync(row => row.RemoteTokenId = TokenId);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _peer.DisposeAsync();
    }

    [Test]
    public async Task A_taken_secret_replaces_the_old_one_and_changes_nothing_else()
    {
        var before = await RowAsync();
        _time.Advance(TimeSpan.FromDays(1));
        _peer.Token = New;

        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.Renewed);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(New);
        row.DisplaySuffix.ShouldBe("BBBB");
        row.TokenExpiresUtc.ShouldBe(Now.AddDays(90));
        row.TokenRenewedUtc.ShouldBe(Now);
        ShouldHaveNoPrevious(row);
        row.ShouldSatisfyAllConditions(
            stored => stored.TokenSetUtc.ShouldBe(before.TokenSetUtc),
            stored => stored.BaseUrl.ShouldBe(before.BaseUrl),
            stored => stored.Name.ShouldBe(before.Name),
            stored => stored.ReachesOutside.ShouldBe(false),
            stored => stored.RemoteTokenId.ShouldBe(TokenId),
            stored => stored.EndpointVersion.ShouldBeGreaterThan(before.EndpointVersion));
        (await AuditKindsAsync()).ShouldContain(McpClientAuditKind.TokenRenewed);
    }

    [Test]
    public async Task A_refused_secret_gives_way_to_the_old_one()
    {
        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.FellBack);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(Old);
        row.DisplaySuffix.ShouldBe("AAAA");
        row.TokenExpiresUtc.ShouldBe(Now.AddDays(20));
        row.TokenRenewedUtc.ShouldBeNull();
        ShouldHaveNoPrevious(row);
    }

    [Test]
    public async Task An_unreachable_peer_leaves_both_and_the_next_run_decides_for_the_new_one()
    {
        await _peer.DisposeAsync();

        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.Unconfirmed);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(New);
        Plain(row.PreviousTokenProtected!).ShouldBe(Old);
        await using var back = await McpPeerHost.StartAsync(New, port: _peer.Port);
        await Renewals.SettleAsync(_connectionId, CancellationToken.None);
        row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(New);
        row.TokenRenewedUtc.ShouldBe(Now);
        ShouldHaveNoPrevious(row);
    }

    [Test]
    public async Task An_undecided_renewal_falls_back_when_the_peer_kept_the_old_secret()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);
        await using var back = await McpPeerHost.StartAsync(Old, port: _peer.Port);

        await Renewals.SettleAsync(_connectionId, CancellationToken.None);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(Old);
        row.TokenExpiresUtc.ShouldBe(Now.AddDays(20));
        ShouldHaveNoPrevious(row);
    }

    [Test]
    public async Task An_app_that_refuses_both_secrets_closes_the_renewal_as_failed_and_takes_the_next_one()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);
        await using var back = await McpPeerHost.StartAsync("peer_token_unknown_to_us", port: _peer.Port);

        (await Renewals.SettleAsync(_connectionId, CancellationToken.None)).ShouldBe(McpClientTokenRenewalOutcome.BothRefused);

        var row = await RowAsync();
        ShouldHaveNoPrevious(row);
        row.TokenRenewalFailedUtc.ShouldBe(Now);
        row.LastStatus.ShouldBe(McpClientConnectionStatus.Unauthorized);
        row.TokenExpiresUtc.ShouldBe(Now.AddDays(20));
        back.Token = Newer;
        (await RenewAsync(Newer)).ShouldBe(McpClientTokenRenewalOutcome.Renewed);
        (await RowAsync()).TokenRenewalFailedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Two_secrets_nobody_can_open_close_the_renewal_as_failed()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);
        await ChangeRowAsync(row => (row.TokenProtected, row.PreviousTokenProtected) = ("not a secret", "not one either"));

        (await Renewals.SettleAsync(_connectionId, CancellationToken.None)).ShouldBe(McpClientTokenRenewalOutcome.BothRefused);

        var row = await RowAsync();
        ShouldHaveNoPrevious(row);
        row.LastStatus.ShouldBe(McpClientConnectionStatus.TokenUnreadable);
        row.TokenRenewalFailedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task While_a_renewal_is_open_the_list_shows_the_earlier_end()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);

        (await Connections.ListAsync(CancellationToken.None)).Single().TokenExpiresUtc.ShouldBe(Now.AddDays(20));
    }

    [Test]
    public async Task While_an_earlier_renewal_cannot_be_decided_another_one_stores_nothing()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);

        (await RenewAsync(Newer)).ShouldBe(McpClientTokenRenewalOutcome.EarlierUndecided);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe(New);
        Plain(row.PreviousTokenProtected!).ShouldBe(Old);
    }

    [Test]
    public async Task Another_renewal_after_an_undecided_one_never_loses_the_secret_that_works()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);
        await using var back = await McpPeerHost.StartAsync(Old, port: _peer.Port);

        (await RenewAsync(Newer)).ShouldBe(McpClientTokenRenewalOutcome.FellBack);

        Plain((await RowAsync()).TokenProtected).ShouldBe(Old);
    }

    [Test]
    public async Task A_connection_of_another_token_or_made_by_hand_is_left_alone()
    {
        (await RenewAsync(New, Guid.NewGuid())).ShouldBe(McpClientTokenRenewalOutcome.OtherToken);
        (await RowAsync()).TokenRenewalFailedUtc.ShouldBe(Now);
        await ChangeRowAsync(row => (row.RemoteTokenId, row.TokenRenewalFailedUtc) = (null, null));
        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.OwnersOwn);

        (await RowAsync()).TokenRenewalFailedUtc.ShouldBeNull();
        Plain((await RowAsync()).TokenProtected).ShouldBe(Old);
        _peer.Requests.ShouldBe(0);
    }

    [Test]
    public async Task A_connection_that_is_off_or_unknown_is_left_alone()
    {
        await ChangeRowAsync(row => row.Enabled = false);

        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.SwitchedOff);
        (await Renewals.RenewAsync(Guid.NewGuid(), Secret(New), CancellationToken.None)).ShouldBe(McpClientTokenRenewalOutcome.NotFound);

        Plain((await RowAsync()).TokenProtected).ShouldBe(Old);
        _peer.Requests.ShouldBe(0);
    }

    [Test]
    public async Task A_malformed_or_expired_secret_is_refused()
    {
        (await RenewAsync("short")).ShouldBe(McpClientTokenRenewalOutcome.InvalidSecret);
        (await Renewals.RenewAsync(_connectionId, new McpTokenRenewal(TokenId, "BBBB", Now, New), CancellationToken.None))
            .ShouldBe(McpClientTokenRenewalOutcome.InvalidSecret);

        (await RowAsync()).TokenRenewalFailedUtc.ShouldBe(Now);
        Plain((await RowAsync()).TokenProtected).ShouldBe(Old);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_token_or_address_set_by_hand_ends_the_tie_to_the_setup(bool address)
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);

        var changed = address
            ? await Connections.ChangeEndpointAsync(_connectionId, "http://127.0.0.1:5081/mcp", "by_hand_token_DDDD")
            : await Connections.ReplaceTokenAsync(_connectionId, "by_hand_token_DDDD");

        changed.Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
        var row = await RowAsync();
        row.RemoteTokenId.ShouldBeNull();
        row.TokenRenewedUtc.ShouldBeNull();
        ShouldHaveNoPrevious(row);
    }

    [Test]
    public async Task A_token_replaced_by_the_owner_while_the_peer_is_asked_stands()
    {
        _peer.Token = New;
        _peer.BeforeAnswer = async () =>
        {
            _peer.BeforeAnswer = null;
            await Connections.ReplaceTokenAsync(_connectionId, "by_hand_token_DDDD");
        };

        (await RenewAsync(New)).ShouldBe(McpClientTokenRenewalOutcome.ChangedMeanwhile);

        var row = await RowAsync();
        Plain(row.TokenProtected).ShouldBe("by_hand_token_DDDD");
        row.RemoteTokenId.ShouldBeNull();
    }

    [Test]
    public async Task The_waiting_old_secret_is_among_the_tokens_that_are_kept_out_of_texts()
    {
        await _peer.DisposeAsync();
        await RenewAsync(New);

        var tokens = await Scoped<IMcpClientRepository>().ProtectedTokensAsync(1, CancellationToken.None);

        tokens.Select(Plain).ShouldBe([New, Old], ignoreOrder: true);
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private McpClientConnectionService Connections => Scoped<McpClientConnectionService>();

    private McpClientTokenRenewalService Renewals => Scoped<McpClientTokenRenewalService>();

    private T Scoped<T>()
        where T : notnull => _services.CreateScope().ServiceProvider.GetRequiredService<T>();

    private Task<McpClientTokenRenewalOutcome> RenewAsync(string token, Guid? id = null) =>
        Renewals.RenewAsync(_connectionId, Secret(token, id), CancellationToken.None);

    private McpTokenRenewal Secret(string token, Guid? id = null) => new(id ?? TokenId, token[^4..], Now.AddDays(90), token);

    private string Plain(string stored) => _services.GetRequiredService<McpClientTokenProtector>().Unprotect(stored);

    private static void ShouldHaveNoPrevious(McpClientConnection row)
    {
        row.PreviousTokenProtected.ShouldBeNull();
        row.PreviousDisplaySuffix.ShouldBeNull();
        row.PreviousTokenExpiresUtc.ShouldBeNull();
    }

    private static async Task<McpClientConnection> RowAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientConnection>().AsNoTracking().SingleAsync();
    }

    private static async Task ChangeRowAsync(Action<McpClientConnection> change)
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        change(await context.Set<McpClientConnection>().SingleAsync());
        await context.SaveChangesAsync();
    }

    private static async Task<List<McpClientAuditKind>> AuditKindsAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientCall>().Select(call => call.Kind).ToListAsync();
    }
}
