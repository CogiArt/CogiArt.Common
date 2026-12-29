// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>The house tells its owner when a shorter time starts to wait.</summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionNoticeTests
{
    private readonly FakeSharedProviders _providers = new();
    private FakeSecurityNotices _notices = null!;
    private ManualTimeProvider _time = null!;
    private WebApplication _source = null!;
    private HttpClient _owner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _notices = new FakeSecurityNotices();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        await StartAsync(_notices);
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        await _source.DisposeAsync();
    }

    private async Task StartAsync(IOwnerSecurityNotices? notices)
    {
        _source = await AppLinkSourceHost.StartAsync<ConversationRetentionSourceTestDbContext>(
            _providers,
            time: _time,
            services: services =>
            {
                if (notices is not null)
                {
                    services.AddSingleton(notices);
                }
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
    public async Task A_shorter_value_is_told_once_with_its_days()
    {
        await SetAsync(30);

        var told = _notices.Told.ShouldHaveSingleItem();
        told.Kind.ShouldBe(OwnerSecurityNoticeKind.ConversationRetentionShortened);
        told.Name.ShouldBe("30");
        told.OccurredUtc.ShouldBe(_time.GetUtcNow().UtcDateTime);
    }

    [Test]
    public async Task Only_another_shorter_value_is_told_again()
    {
        await SetAsync(30);
        _time.Advance(TimeSpan.FromHours(1));
        await SetAsync(30);

        _notices.Told.Count.ShouldBe(1);

        await SetAsync(5);

        _notices.Told.Select(told => told.Name).ShouldBe(["30", "5"]);
    }

    [TestCase(92)]
    [TestCase(365)]
    public async Task An_equal_or_longer_value_is_not_told(int days)
    {
        await SetAsync(days);

        _notices.Told.ShouldBeEmpty();
    }

    [Test]
    public async Task A_value_that_is_no_choice_is_not_told()
    {
        using var response = await PutAsync(7);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _notices.Told.ShouldBeEmpty();
    }

    [Test]
    public async Task A_notice_store_that_fails_does_not_fail_the_save()
    {
        _notices.Failure = new InvalidOperationException("no store");

        await SetAsync(30);

        _notices.Told.Count.ShouldBe(1);
        (await PendingDaysAsync()).ShouldBe(30);
    }

    [Test]
    public async Task Without_notices_the_value_waits_all_the_same()
    {
        await TearDown();
        await StartAsync(notices: null);

        await SetAsync(30);

        (await PendingDaysAsync()).ShouldBe(30);
    }

    private Task<HttpResponseMessage> PutAsync(int days) => _owner.PutAsync(
        ConversationRetentionRoutes.Retention, new StringContent($"{{\"days\":{days}}}", Encoding.UTF8, "application/json"));

    private async Task SetAsync(int days)
    {
        using var response = await PutAsync(days);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<int?> PendingDaysAsync() =>
        (await _owner.GetFromJsonAsync<ConversationRetentionView>(ConversationRetentionRoutes.Retention))!.PendingDays;
}
