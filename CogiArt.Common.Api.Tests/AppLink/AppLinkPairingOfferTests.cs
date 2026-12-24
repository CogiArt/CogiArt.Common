// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The house's side of the pairing by root: the offer and the second lock of a link paired that way.</summary>
[TestFixture]
[Category("Integration")]
[NonParallelizable]
public class AppLinkPairingOfferTests
{
    private const string App = "Linked App";
    private const string Origin = "https://linked.example.test";
    private const string Elsewhere = "X-Test-Elsewhere";

    private WebApplication _source = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _source = await AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), services: services => services.AddSingleton<IStartupFilter, ElsewhereFilter>());
        _client = _source.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _source.DisposeAsync();
    }

    [TestCase("", Origin, AppLinkPairingOfferOutcome.InvalidName)]
    [TestCase(App, "http://linked.example.test", AppLinkPairingOfferOutcome.InvalidReturnOrigin)]
    [TestCase(App, "https://source.example.com", AppLinkPairingOfferOutcome.InvalidReturnOrigin)]
    public async Task An_offer_needs_a_name_and_an_origin_that_is_not_the_house(
        string name, string origin, AppLinkPairingOfferOutcome outcome) => (await OfferAsync(name, origin)).Outcome.ShouldBe(outcome);

    [Test]
    public async Task The_code_of_an_offer_connects_only_the_named_app_from_this_server()
    {
        var code = await CodeAsync();

        (await ExchangeAsync(code, elsewhere: true)).Status.ShouldBe(HttpStatusCode.NotFound);
        (await ExchangeAsync(code, appName: "Another App")).Status.ShouldBe(HttpStatusCode.NotFound);
        (await ExchangeAsync(code)).Status.ShouldBe(HttpStatusCode.OK);

        var link = (await LinksAsync()).ShouldHaveSingleItem();
        link.PairedByRoot.ShouldBeTrue();
        link.ReturnOrigin.ShouldBe(Origin);
        link.State.ShouldBe(AppLinkClientState.Active);
    }

    [Test]
    public async Task The_token_of_a_paired_link_is_worth_nothing_from_elsewhere()
    {
        var (_, token) = await ExchangeAsync(await CodeAsync());

        (await FetchAsync(token!, elsewhere: true)).ShouldBe(HttpStatusCode.Unauthorized);
        (await FetchAsync(token!, elsewhere: false)).ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Pairing_again_ends_the_earlier_link_and_no_other_app_takes_its_origin()
    {
        var (_, first) = await ExchangeAsync(await CodeAsync());

        (await OfferAsync("Another App", Origin)).Outcome.ShouldBe(AppLinkPairingOfferOutcome.ReturnOriginTaken);
        var (_, second) = await ExchangeAsync(await CodeAsync());

        (await LinksAsync()).Select(link => link.State).Order()
            .ShouldBe([AppLinkClientState.Active, AppLinkClientState.Revoked]);
        first.ShouldNotBe(second);
    }

    [Test]
    public async Task Disconnecting_all_apps_ends_every_link()
    {
        await ExchangeAsync(await CodeAsync());
        await OfferAsync("Another App", "https://another.example.test");

        await using var scope = _source.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>().RevokeAllAsync(CancellationToken.None)).ShouldBe(2);
        (await LinksAsync()).ShouldAllBe(link => link.State == AppLinkClientState.Revoked);
    }

    private async Task<(AppLinkPairingOfferOutcome Outcome, AppLinkCodeCreated? Created)> OfferAsync(string name, string origin)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>().OfferPairingAsync(name, origin, CancellationToken.None);
    }

    private async Task<AppLinkCode> CodeAsync() => AppLinkCode.Parse((await OfferAsync(App, Origin)).Created!.Code)!;

    private async Task<(HttpStatusCode Status, string? Token)> ExchangeAsync(
        AppLinkCode code, string appName = App, bool elsewhere = false)
    {
        var (input, keyPair) = LinkedAppProbe.Request(code, appName: appName);
        using (keyPair)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, AppLinkRoutes.Exchange) { Content = JsonContent.Create(input) };
            if (elsewhere)
            {
                request.Headers.Add(Elsewhere, "1");
            }

            using var response = await _client.SendAsync(request);
            return (response.StatusCode, response.IsSuccessStatusCode
                ? LinkedAppProbe.Open(code, keyPair, input, await response.Content.ReadAsStringAsync()).Token
                : null);
        }
    }

    private async Task<HttpStatusCode> FetchAsync(string token, bool elsewhere)
    {
        using var request = LinkedAppProbe.FetchRequest(token, LinkedAppProbe.NewRequestNumber());
        if (elsewhere)
        {
            request.Headers.Add(Elsewhere, "1");
        }

        using var response = await _client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<List<AppLinkClient>> LinksAsync()
    {
        await using var scope = _source.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>().Set<AppLinkClient>().AsNoTracking().ToListAsync();
    }

    private sealed class ElsewhereFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.ContainsKey(Elsewhere)
                    ? IPAddress.Parse("192.0.2.7")
                    : IPAddress.Loopback;
                return following(context);
            });
            next(app);
        };
    }
}
