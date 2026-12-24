// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// Renewing a token issued for another app: the row, its id, owner and scope stay; the old secret works until the renewed one is used
/// once and never again after that; an unused renewed secret lapses after ten minutes and the old one goes on; a second renewal replaces
/// only the waiting secret; a revoked, expired, missing or foreign token is not renewed; a revocation also ends a waiting secret; the
/// first use by several requests at once signs all of them in.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpTokenRenewalTests
{
    private const string Probe = "/probe";
    private const string App = "partner";
    private const string OldSecret = "test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const int Owner = 7;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTime OldExpiry = Start.UtcDateTime.AddDays(20);

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ManualTimeProvider _time = null!;
    private SwitchableGate _gate = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _gate = new SwitchableGate();
        _app = await McpTestHost.StartAsync(
            app => app.MapPost(Probe, (HttpContext context) => Results.Ok(McpCallerReader.Read(context.User)))
                .WithMetadata(new McpEndpointMetadata())
                .RequireAuthorization(KcMcpAuthentication.PolicyName),
            options =>
            {
                options.Scopes = ["work", "all"];
                options.Route = Probe;
                options.AppPartners = [new KcMcpAppPartner(App, "Partner", "work", Owner)];
            },
            services => services.AddSingleton<IMcpOwnerGate>(_gate),
            new LogCapture(),
            _time,
            withOwnerScheme: false);
        _client = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public async Task Both_secrets_are_good_until_the_renewed_one_is_used_then_only_that_one()
    {
        var id = await SeedAsync();
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();
        renewed.Id.ShouldBe(id);
        renewed.ExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(90));

        (await StatusAsync(OldSecret)).ShouldBe(HttpStatusCode.OK);
        (await RowAsync()).ExpiresUtc.ShouldBe(OldExpiry);
        using var first = await SendAsync(renewed.Token);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await first.Content.ReadFromJsonAsync<McpCaller>()).ShouldBe(new McpCaller(id, Owner, "work"));
        (await StatusAsync(OldSecret)).ShouldBe(HttpStatusCode.Unauthorized);
        (await StatusAsync(renewed.Token)).ShouldBe(HttpStatusCode.OK);
        var row = await RowAsync();
        row.TokenHash.ShouldBe(McpTokenGenerator.Hash(renewed.Token));
        row.DisplaySuffix.ShouldBe(renewed.Token[^4..]);
        row.ExpiresUtc.ShouldBe(renewed.ExpiresUtc);
        row.IssuedFor.ShouldBe(App);
        row.RenewedUtc.ShouldBe(Start.UtcDateTime);
        ShouldHaveNoRenewal(row);
    }

    [Test]
    public async Task An_unused_renewed_secret_lapses_after_ten_minutes_and_the_old_one_goes_on()
    {
        var id = await SeedAsync();
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();

        _time.Advance(TimeSpan.FromMinutes(10));

        (await StatusAsync(renewed.Token)).ShouldBe(HttpStatusCode.Unauthorized);
        (await StatusAsync(OldSecret)).ShouldBe(HttpStatusCode.OK);
        (await RowAsync()).ExpiresUtc.ShouldBe(OldExpiry);
    }

    [Test]
    public async Task Another_renewal_replaces_only_the_waiting_secret()
    {
        var id = await SeedAsync();
        var first = (await RenewAsync(id)).ShouldNotBeNull();
        var second = (await RenewAsync(id)).ShouldNotBeNull();

        (await StatusAsync(first.Token)).ShouldBe(HttpStatusCode.Unauthorized);
        (await StatusAsync(OldSecret)).ShouldBe(HttpStatusCode.OK);
        (await StatusAsync(second.Token)).ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_first_use_by_several_requests_at_once_signs_all_of_them_in()
    {
        var id = await SeedAsync();
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => StatusAsync(renewed.Token)));

        answers.ShouldAllBe(status => status == HttpStatusCode.OK);
    }

    [Test]
    public async Task A_takeover_that_lost_against_a_newer_renewal_or_a_revocation_changes_nothing()
    {
        var id = await SeedAsync();
        var now = Start.UtcDateTime;
        var first = (await RenewAsync(id)).ShouldNotBeNull();
        var second = (await RenewAsync(id)).ShouldNotBeNull();

        (await OnStoreAsync(store => store.TakeOverRenewalAsync(id, McpTokenGenerator.Hash(first.Token), now, CancellationToken.None))).ShouldBeFalse();
        await OnStoreAsync(store => store.RevokeAsync(id, _ => true, now, CancellationToken.None));
        (await OnStoreAsync(store => store.TakeOverRenewalAsync(id, McpTokenGenerator.Hash(second.Token), now, CancellationToken.None))).ShouldBeFalse();

        (await RowAsync()).TokenHash.ShouldBe(McpTokenGenerator.Hash(OldSecret));
    }

    [Test]
    public async Task A_revocation_ends_the_old_and_the_waiting_secret()
    {
        var id = await SeedAsync();
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();

        await OnStoreAsync(store => store.RevokeAsync(id, _ => true, Start.UtcDateTime, CancellationToken.None));

        (await StatusAsync(renewed.Token)).ShouldBe(HttpStatusCode.Unauthorized);
        (await StatusAsync(OldSecret)).ShouldBe(HttpStatusCode.Unauthorized);
        (await RenewAsync(id)).ShouldBeNull();
        ShouldHaveNoRenewal(await RowAsync());
    }

    [Test]
    public async Task Revoking_every_token_of_the_owner_drops_the_waiting_secret_too()
    {
        (await RenewAsync(await SeedAsync())).ShouldNotBeNull();

        await using (var context = TestDatabase.CreateMcpContext())
        {
            (await new McpTokenRepository<McpTestDbContext>(context).RevokeAllForOwnerAsync(Owner, Start.UtcDateTime, CancellationToken.None)).ShouldBe(1);
        }

        ShouldHaveNoRenewal(await RowAsync());
    }

    [TestCase("all")]
    [TestCase(null)]
    public async Task A_token_with_another_scope_than_the_approved_one_is_not_renewed(string? approved)
    {
        var id = await SeedAsync();

        (await RenewAsync(id, approved)).ShouldBeNull();

        ShouldHaveNoRenewal(await RowAsync());
    }

    [Test]
    public async Task A_second_row_for_the_same_app_is_refused_by_the_database()
    {
        await SeedAsync();
        await using var context = TestDatabase.CreateMcpContext();
        context.Add(new McpAccessToken
        {
            Id = Guid.NewGuid(), OwnerId = Owner, Label = "Second", TokenHash = McpTokenGenerator.Hash("second"), DisplaySuffix = "cond",
            IssuedFor = App, CreatedUtc = Start.UtcDateTime, ExpiresUtc = OldExpiry,
        });

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task The_cleanup_never_deletes_a_revoked_or_expired_row_issued_for_an_app()
    {
        var id = await SeedAsync(expiresUtc: Start.UtcDateTime.AddDays(1));
        await OnStoreAsync(store => store.RevokeAsync(id, _ => true, Start.UtcDateTime, CancellationToken.None));

        await using var context = TestDatabase.CreateMcpContext();
        (await new McpTokenRepository<McpTestDbContext>(context).DeleteEndedBeforeAsync(Start.UtcDateTime.AddYears(5), CancellationToken.None)).ShouldBe(0);

        (await RowAsync()).RevokedUtc.ShouldNotBeNull();
    }

    [Test]
    public async Task A_waiting_secret_does_not_bring_back_a_token_that_expired_meanwhile()
    {
        var id = await SeedAsync(expiresUtc: Start.UtcDateTime.AddMinutes(5));
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();

        _time.Advance(TimeSpan.FromMinutes(5));

        (await StatusAsync(renewed.Token)).ShouldBe(HttpStatusCode.Unauthorized);
        (await RenewAsync(id)).ShouldBeNull();
    }

    [Test]
    public async Task A_disabled_owner_signs_in_with_no_secret_and_the_renewal_stays_waiting()
    {
        var id = await SeedAsync();
        var renewed = (await RenewAsync(id)).ShouldNotBeNull();
        _gate.Active = false;

        (await StatusAsync(renewed.Token)).ShouldBe(HttpStatusCode.Unauthorized);

        (await RowAsync()).TokenHash.ShouldBe(McpTokenGenerator.Hash(OldSecret));
        (await RowAsync()).RenewalHash.ShouldBe(McpTokenGenerator.Hash(renewed.Token));
    }

    [TestCase("other")]
    [TestCase("Partner")]
    [TestCase(null)]
    public async Task A_token_issued_for_another_app_or_made_by_the_owner_is_not_renewed(string? issuedFor)
    {
        var id = await SeedAsync(issuedFor);

        (await RenewAsync(id)).ShouldBeNull();

        ShouldHaveNoRenewal(await RowAsync());
    }

    [Test]
    public async Task An_unknown_token_is_not_renewed_and_none_is_made()
    {
        await SeedAsync();

        (await RenewAsync(Guid.NewGuid())).ShouldBeNull();

        ShouldHaveNoRenewal(await RowAsync());
    }

    [Test]
    public async Task A_renewed_secret_that_is_already_the_secret_of_a_token_is_refused()
    {
        var id = await SeedAsync();

        (await OnStoreAsync(store => store.OfferRenewalAsync(
            id, App, "work", McpTokenGenerator.Hash(OldSecret), "AAAA", OldExpiry, Start.UtcDateTime, CancellationToken.None))).ShouldBeFalse();
    }

    [Test]
    public async Task The_string_form_of_a_renewal_never_shows_the_secret()
    {
        var renewed = (await RenewAsync(await SeedAsync())).ShouldNotBeNull();

        renewed.ToString().ShouldNotContain(renewed.Token);
    }

    [Test]
    public async Task One_sign_in_such_as_the_check_of_the_receiver_counts_as_a_use_and_ends_issuing_again()
    {
        var lost = (await IssueAsync()).Secret.ShouldNotBeNull();
        var checkedSecret = (await IssueAsync()).Secret.ShouldNotBeNull();
        (await StatusAsync(lost.Token)).ShouldBe(HttpStatusCode.Unauthorized);

        (await StatusAsync(checkedSecret.Token)).ShouldBe(HttpStatusCode.OK);

        (await IssueAsync()).Outcome.ShouldBe(McpAppTokenOutcome.AlreadyActive);
        (await StatusAsync(checkedSecret.Token)).ShouldBe(HttpStatusCode.OK);
    }

    private async Task<McpAppTokenResult> IssueAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<McpAppTokenService>().IssueAsync(App, again: false, CancellationToken.None);
    }

    private static void ShouldHaveNoRenewal(McpAccessToken row)
    {
        row.RenewalHash.ShouldBeNull();
        row.RenewalSuffix.ShouldBeNull();
        row.RenewalExpiresUtc.ShouldBeNull();
        row.RenewalSetUtc.ShouldBeNull();
    }

    private static async Task<Guid> SeedAsync(string? issuedFor = App, DateTime? expiresUtc = null)
    {
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = Owner,
            Label = "Partner",
            TokenHash = McpTokenGenerator.Hash(OldSecret),
            DisplaySuffix = OldSecret[^4..],
            Scope = "work",
            IssuedFor = issuedFor,
            CreatedUtc = Start.UtcDateTime.AddDays(-70),
            ExpiresUtc = expiresUtc ?? OldExpiry,
        };
        await using var context = TestDatabase.CreateMcpContext();
        context.Add(token);
        await context.SaveChangesAsync();
        return token.Id;
    }

    private static async Task<McpAccessToken> RowAsync()
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await context.Set<McpAccessToken>().AsNoTracking().SingleAsync();
    }

    private async Task<McpTokenRenewal?> RenewAsync(Guid id, string? approved = "work")
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<McpAppTokenService>().RenewAsync(id, App, approved, CancellationToken.None);
    }

    private static async Task<bool> OnStoreAsync(Func<IMcpTokenRepository, Task<bool>> action)
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await action(new McpTokenRepository<McpTestDbContext>(context));
    }

    private async Task<HttpStatusCode> StatusAsync(string secret)
    {
        using var response = await SendAsync(secret);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> SendAsync(string secret)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Probe);
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {secret}");
        return await _client.SendAsync(request);
    }

    private sealed class SwitchableGate : IMcpOwnerGate
    {
        internal bool Active { get; set; } = true;

        public Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken) => Task.FromResult(Active);
    }
}
