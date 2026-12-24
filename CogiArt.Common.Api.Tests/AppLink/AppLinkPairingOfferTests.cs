// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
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
    private const string App = LinkedAppProbe.AppName;
    private const string Origin = "https://linked.example.test";
    private const string Elsewhere = "X-Test-Elsewhere";

    private WebApplication _source = null!;
    private HttpClient _client = null!;
    private FakeSharedProviders _providers = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        var providers = _providers = new FakeSharedProviders();
        providers.Providers.Add(FakeSharedProviders.Provider("ollama", null, "http://127.0.0.1:11434/v1/", requiresApiKey: false,
            models: FakeSharedProviders.Model("llama")));
        _source = await AppLinkSourceHost.StartAsync(
            providers, services: services => services.AddSingleton<IStartupFilter, ElsewhereFilter>());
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

    [TestCase("https://elsewhere.example.test")]
    [TestCase(null)]
    public async Task An_app_with_another_return_origin_gets_a_refusal_of_its_own_and_the_earlier_link_stays(string? origin)
    {
        await ExchangeAsync(await CodeAsync());
        var code = await CodeAsync();

        (await ExchangeAsync(code, returnOrigin: origin)).Status.ShouldBe(HttpStatusCode.Conflict);

        (await LinksAsync()).Count(link => link.State == AppLinkClientState.Active).ShouldBe(1);
        (await ExchangeAsync(code)).Status.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_locked_house_offers_nothing_and_the_command_says_not_now()
    {
        _providers.Locked = true;
        var messages = new StringWriter();

        (await KcPairingCommandLine.RunAsync(
            _source.Services, [KcPairingCommandLine.OfferSwitch, App, KcPairingCommandLine.ReturnOriginSwitch, Origin],
            TextReader.Null, TextWriter.Null, messages, inputIsRedirected: false, outputIsPipe: true))
            .ShouldBe(KcPairingCommandLine.NotReadyExitCode, messages.ToString());

        (await OfferAsync(App, Origin)).Outcome.ShouldBe(AppLinkPairingOfferOutcome.Unavailable);
        (await LinksAsync()).ShouldBeEmpty();
    }

    [TestCase("http://localhost:5090", false, "http://localhost:5090")]
    [TestCase("http://localhost:5090", true, null)]
    [TestCase("https://localhost:5090", true, "https://localhost:5090")]
    public void In_the_server_mode_a_return_origin_is_https(string origin, bool httpsOnly, string? normalized) =>
        AppLinkReturnOrigin.Normalize(origin, httpsOnly).ShouldBe(normalized);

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
    public async Task Taking_an_offer_back_ends_what_came_of_it_and_nothing_else()
    {
        await ExchangeAsync(await CodeAsync());
        var used = (await LinksAsync()).ShouldHaveSingleItem().Id;
        var code = await CodeAsync();
        var waiting = (await LinksAsync()).Single(link => link.Id != used).Id;

        (await WithdrawAsync(waiting.ToString())).ShouldBe(KcPairingCommandLine.SucceededExitCode);
        (await ExchangeAsync(code)).Status.ShouldBe(HttpStatusCode.NotFound);
        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Active);

        (await WithdrawAsync(used.ToString())).ShouldBe(KcPairingCommandLine.SucceededExitCode);
        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Revoked);
        (await WithdrawAsync(waiting.ToString())).ShouldBe(KcPairingCommandLine.SucceededExitCode);
        (await WithdrawAsync("everything")).ShouldBe(KcPairingCommandLine.UsageExitCode);
    }

    [Test]
    public async Task Taking_an_offer_back_leaves_a_connection_of_the_web_page_alone()
    {
        using var owner = _source.GetTestClient();
        owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var created = await owner.PostAsync(AppLinkRoutes.Codes, null);
        var web = await LinkedAppProbe.ConnectAsync(
            _client, (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!);

        await WithdrawAsync(web.LinkId.ToString());

        (await LinksAsync()).ShouldHaveSingleItem().State.ShouldBe(AppLinkClientState.Active);
    }

    private Task<int> WithdrawAsync(string id) => KcPairingCommandLine.RunAsync(
        _source.Services, [KcPairingCommandLine.WithdrawSwitch, id], TextReader.Null, TextWriter.Null, TextWriter.Null,
        inputIsRedirected: false, outputIsPipe: false);

    [Test]
    public async Task A_service_of_this_machine_travels_to_a_paired_link_only()
    {
        using var owner = _source.GetTestClient();
        owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var created = await owner.PostAsync(AppLinkRoutes.Codes, null);
        var web = await LinkedAppProbe.ConnectAsync(
            _client, (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!);
        (await web.FetchAsync(_client)).Answer.Content!.Providers.ShouldBeEmpty();

        var paired = await PairAsync(await CodeAsync());

        (await paired.FetchAsync(_client)).Answer.Content!.Providers.ShouldHaveSingleItem();
        // The link the web page made for the same app ended with the pairing.
        (await LinksAsync()).Single(link => link.Id == web.LinkId).State.ShouldBe(AppLinkClientState.Revoked);
    }

    [Test]
    public async Task Another_name_of_this_computer_is_no_other_origin()
    {
        await ExchangeAsync((AppLinkCode.Parse((await OfferAsync(App, "http://localhost:5090")).Created!.Code))!, returnOrigin: "http://localhost:5090");

        (await OfferAsync("Another App", "http://127.0.0.1:5090")).Outcome.ShouldBe(AppLinkPairingOfferOutcome.ReturnOriginTaken);
    }

    [Test]
    public async Task Disconnecting_all_apps_also_works_on_rows_from_before_the_pairing()
    {
        await ExchangeAsync(await CodeAsync());
        await RenameColumnAsync("paired_by_root", "set_aside");
        try
        {
            var messages = new StringWriter();
            (await KcPairingCommandLine.RunAsync(
                _source.Services, [KcPairingCommandLine.DisconnectAllSwitch], TextReader.Null, TextWriter.Null, messages,
                inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());
            messages.ToString().ShouldStartWith("1 ");
        }
        finally
        {
            await RenameColumnAsync("set_aside", "paired_by_root");
        }
    }

    [Test]
    public async Task Disconnecting_all_apps_on_a_database_without_links_has_nothing_to_do()
    {
        await using var scope = _source.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client RENAME TO app_link_client_aside");
        try
        {
            var messages = new StringWriter();
            (await KcPairingCommandLine.RunAsync(
                _source.Services, [KcPairingCommandLine.DisconnectAllSwitch], TextReader.Null, TextWriter.Null, messages,
                inputIsRedirected: false, outputIsPipe: false)).ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client_aside RENAME TO app_link_client");
        }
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

    private async Task<LinkedAppProbe> PairAsync(AppLinkCode code)
    {
        var (input, keyPair) = LinkedAppProbe.Request(code, returnOrigin: Origin);
        using (keyPair)
        {
            using var response = await _client.PostAsJsonAsync(AppLinkRoutes.Exchange, input);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return LinkedAppProbe.Open(code, keyPair, input, await response.Content.ReadAsStringAsync());
        }
    }

    private async Task RenameColumnAsync(string from, string to)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client RENAME COLUMN " + from + " TO " + to);
    }

    private async Task<(AppLinkPairingOfferOutcome Outcome, AppLinkCodeCreated? Created)> OfferAsync(string name, string origin)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>().OfferPairingAsync(name, origin, CancellationToken.None);
    }

    private async Task<AppLinkCode> CodeAsync() => AppLinkCode.Parse((await OfferAsync(App, Origin)).Created!.Code)!;

    private async Task<(HttpStatusCode Status, string? Token)> ExchangeAsync(
        AppLinkCode code, string appName = App, bool elsewhere = false, string? returnOrigin = Origin)
    {
        var (input, keyPair) = LinkedAppProbe.Request(code, appName: appName, returnOrigin: returnOrigin);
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
