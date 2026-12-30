// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>The owner's routes of the house and the house's own value.</summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionHouseTests
{
    private readonly FakeSharedProviders _providers = new();
    private ManualTimeProvider _time = null!;
    private WebApplication _source = null!;
    private HttpClient _owner = null!;
    private FailingCommitInterceptor _commit = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        await StartAsync(KcSessionRestriction.None);
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        await _source.DisposeAsync();
    }

    private async Task StartAsync(KcSessionRestriction restriction)
    {
        _commit = new FailingCommitInterceptor();
        _source = await AppLinkSourceHost.StartAsync<ConversationRetentionSourceTestDbContext>(
            _providers,
            time: _time,
            services: services =>
            {
                services.AddSingleton<IAppSessionRestriction>(new FixedAppSessionRestriction(restriction));
                services.ConfigureDbContext<ConversationRetentionSourceTestDbContext>(options => options.AddInterceptors(_commit));
            },
            configure: options => options.ConversationRetention.Enabled = true,
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonConversationRetention(
                    (route, _) => route.RequireScheme(TestOwnerAuthenticationHandler.SchemeName));
            });
        _owner = _source.GetTestClient();
        _owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    [Test]
    public async Task Without_a_choice_it_is_92_days()
    {
        using var response = await _owner.GetAsync(ConversationRetentionRoutes.Retention);

        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var view = await response.Content.ReadFromJsonAsync<JsonElement>();
        view.GetProperty("days").GetInt32().ShouldBe(92);
        view.GetProperty("choices").EnumerateArray().Select(choice => choice.GetInt32()).ShouldBe([5, 30, 92, 180, 365]);
        view.GetProperty("pendingDays").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Longer_counts_at_once_and_shorter_waits_with_its_time()
    {
        await SetAsync(365);
        (await ReadAsync()).Days.ShouldBe(365);
        Retention.Days.ShouldBe(365);

        await SetAsync(5);

        var view = await ReadAsync();
        view.Days.ShouldBe(365);
        view.PendingDays.ShouldBe(5);
        view.PendingFromUtc.ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(24));
        Retention.Days.ShouldBe(365);
        _time.Advance(TimeSpan.FromHours(24));
        Retention.Days.ShouldBe(5);
        var later = await ReadAsync();
        later.Days.ShouldBe(5);
        later.PendingDays.ShouldBeNull();
    }

    [Test]
    public async Task A_waiting_value_can_be_taken_back()
    {
        await SetAsync(30);

        using var response = await _owner.DeleteAsync(ConversationRetentionRoutes.Pending);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromDays(2));
        var view = await ReadAsync();
        view.Days.ShouldBe(92);
        view.PendingDays.ShouldBeNull();
    }

    [Test]
    public async Task Taking_back_when_nothing_ever_waited_is_refused_and_writes_nothing()
    {
        using var response = await _owner.DeleteAsync(ConversationRetentionRoutes.Pending);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Taking_back_what_is_due_already_is_refused_and_changes_nothing()
    {
        await SetAsync(30);
        _time.Advance(TimeSpan.FromHours(24));

        using var response = await _owner.DeleteAsync(ConversationRetentionRoutes.Pending);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync()).Days.ShouldBe(30);
        Retention.Days.ShouldBe(30);
    }

    [Test]
    public async Task What_the_app_holds_follows_a_take_back()
    {
        await SetAsync(30);

        using var response = await _owner.DeleteAsync(ConversationRetentionRoutes.Pending);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromDays(2));
        Retention.Days.ShouldBe(92);
    }

    [Test]
    public async Task What_the_app_holds_follows_a_save_that_failed_after_the_commit()
    {
        Retention.Days.ShouldBe(92);
        _commit.Fails = true;

        using var response = await PutAsync("{\"days\":365}");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        Retention.Days.ShouldBe(365);
    }

    [Test]
    public async Task The_owner_routes_refuse_an_anonymous_request_and_a_link_token()
    {
        using var created = await _owner.PostAsync(AppLinkRoutes.Codes, null);
        using var anonymous = _source.GetTestClient();
        var link = await LinkedAppProbe.ConnectAsync(
            anonymous, (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!);
        using var linked = _source.GetTestClient();
        linked.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", link.Token);

        foreach (var client in new[] { anonymous, linked })
        {
            using var read = await client.GetAsync(ConversationRetentionRoutes.Retention);
            using var set = await client.PutAsJsonAsync(ConversationRetentionRoutes.Retention, new { days = 365 });
            using var takeBack = await client.DeleteAsync(ConversationRetentionRoutes.Pending);

            new[] { read.StatusCode, set.StatusCode, takeBack.StatusCode }.ShouldAllBe(status => status == HttpStatusCode.Unauthorized);
        }

        (await CountRowsAsync()).ShouldBe(0);
    }

    [Test]
    public void The_owner_routes_are_marked_as_the_owners_and_state_who_may_write()
    {
        var routes = _source.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => KcRecoveryRestriction.RouteKey(endpoint).Contains(" " + ConversationRetentionRoutes.Retention, StringComparison.Ordinal)
                || KcRecoveryRestriction.RouteKey(endpoint).Contains("/" + ConversationRetentionRoutes.Retention, StringComparison.Ordinal))
            .ToList();

        routes.Count.ShouldBe(3);
        routes.ShouldAllBe(endpoint => endpoint.Metadata.GetMetadata<KcOwnerEndpointMetadata>() != null);
        KcWriteKinds.Unclassified(routes).ShouldBeEmpty();
    }

    // The card sends without a question what its stale page takes for longer; the server decides by what it holds.
    [Test]
    public async Task A_value_that_is_shorter_by_now_waits_although_the_page_did_not_ask()
    {
        await SetAsync(365);

        await SetAsync(92);

        (await ReadAsync()).Days.ShouldBe(365);
        (await ReadAsync()).PendingDays.ShouldBe(92);
    }

    [TestCase("{\"days\":0}")]
    [TestCase("{\"days\":7}")]
    [TestCase("{\"days\":93}")]
    [TestCase("{\"days\":-5}")]
    [TestCase("{\"days\":100000}")]
    [TestCase("{\"days\":null}")]
    [TestCase("{\"days\":\"never\"}")]
    [TestCase("{}")]
    [TestCase("[]")]
    [TestCase("nothing")]
    public async Task Anything_else_is_refused_with_a_problem(string body)
    {
        using var response = await PutAsync(body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_body_over_the_limit_is_refused()
    {
        using var response = await PutAsync("{\"days\":365,\"x\":\"" + new string('a', ConversationRetentionRoutes.MaxBodyBytes) + "\"}");

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_recovery_session_reads_and_changes_nothing()
    {
        _owner.Dispose();
        await _source.DisposeAsync();
        await StartAsync(KcSessionRestriction.Recovery);

        (await ReadAsync()).Days.ShouldBe(92);
        using var set = await PutAsync("{\"days\":365}");
        using var takeBack = await _owner.DeleteAsync(ConversationRetentionRoutes.Pending);

        set.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        takeBack.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CountRowsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Parallel_first_writes_leave_one_row()
    {
        int[] choices = [5, 30, 180, 365];

        await Task.WhenAll(Enumerable.Range(0, 12).Select(async index =>
        {
            using var scope = _source.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IOwnerConversationRetentionStore>()
                .SetAsync(choices[index % choices.Length], proven: true, CancellationToken.None);
        }));

        (await CountRowsAsync()).ShouldBe(1);
        // Every order contains a longer 365, and nothing shorter counts before its 24 hours: a lost update would show here.
        (await ReadAsync()).Days.ShouldBe(365);
    }

    [Test]
    public void The_model_and_the_switch_have_to_agree()
    {
        using var scope = _source.Services.CreateScope();
        var with = scope.ServiceProvider.GetRequiredService<ConversationRetentionSourceTestDbContext>().Model;
        using var without = TestDatabase.CreateAppLinkSourceContext();

        CogiArtCommonModelCheck.Mismatches(with, false, false, appLinkSourceEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.ConversationRetentionTablesWithoutAreaMessage]);
        CogiArtCommonModelCheck.Mismatches(without.Model, false, false, appLinkSourceEnabled: true, conversationRetentionEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.ConversationRetentionWithoutTablesMessage]);
    }

    private IConversationRetention Retention => _source.Services.GetRequiredService<IConversationRetention>();

    private Task<HttpResponseMessage> PutAsync(string body) =>
        _owner.PutAsync(ConversationRetentionRoutes.Retention, new StringContent(body, Encoding.UTF8, "application/json"));

    private async Task SetAsync(int days)
    {
        using var response = await PutAsync($"{{\"days\":{days}}}");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<ConversationRetentionView> ReadAsync() =>
        (await _owner.GetFromJsonAsync<ConversationRetentionView>(ConversationRetentionRoutes.Retention))!;

    private async Task<int> CountRowsAsync()
    {
        using var scope = _source.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ConversationRetentionSourceTestDbContext>()
            .Set<OwnerConversationRetention>().CountAsync();
    }
}
