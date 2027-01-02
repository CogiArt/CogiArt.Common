// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AboutMe;

/// <summary>The details reach a linked app live, only what it asks for, and never its database or a log.</summary>
[TestFixture]
[NonParallelizable]
public class AboutMeLinkTests
{
    private const string Marker = "Marker-Zqx";
    private const string OwnApp = "planner-app";
    private const string OtherApp = "other-app";

    private readonly FakeSharedProviders _providers = new();
    private readonly LogCapture _logs = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly List<string> _asked = [];
    private WebApplication _source = null!;
    private WebApplication _app = null!;
    private HttpClient _linked = null!;
    private HttpClient _owner = null!;
    private SwitchableSourceHandler _way = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _logs.Clear();
        _asked.Clear();
        _source = await AppLinkSourceHost.StartAsync<AboutMeSourceTestDbContext>(
            _providers, _logs, _time,
            services => services.AddSingleton<ISharedProfileReader>(new FakeSharedProfile()),
            configure: options =>
            {
                options.AboutMe.Enabled = true;
                options.AboutMe.Recipients = [new KcAboutMeRecipient(OwnApp, AppLinkLinkedHost.AppName,
                    AboutMeKind.AddressForm, AboutMeKind.CallName, AboutMeKind.HomeTown, AboutMeKind.Hobby, AboutMeKind.Other, AboutMeKind.Phone)];
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonAboutMe((route, _) => route.RequireScheme(TestOwnerAuthenticationHandler.SchemeName));
            });
        _app = await AppLinkLinkedHost.StartAsync(
            () =>
            {
                _way = new SwitchableSourceHandler(_source.GetTestServer().CreateHandler())
                {
                    Before = request =>
                    {
                        lock (_asked)
                        {
                            _asked.Add(request.RequestUri!.AbsolutePath);
                        }

                        return Task.CompletedTask;
                    },
                };
                return _way;
            },
            _logs, _time,
            services: services => services.AddCogiArtCommonAboutMeReader(
                AboutMeKind.AddressForm, AboutMeKind.CallName, AboutMeKind.HomeTown, AboutMeKind.Hobby, AboutMeKind.Phone));
        _linked = Signed(_app);
        _owner = Signed(_source);
    }

    [TearDown]
    public async Task TearDown()
    {
        _linked.Dispose();
        _owner.Dispose();
        await _app.DisposeAsync();
        await _source.DisposeAsync();
    }

    [Test]
    public async Task A_linked_app_gets_only_the_kinds_it_asks_for()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.AddressForm, AboutMeRules.Formal);
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await SaveAsync(AboutMeKind.HomeTown, "Exampleton");
        await SaveAsync(AboutMeKind.Other, "private notes");
        await SaveAsync(AboutMeKind.Hobby, "chess");
        await SaveAsync(AboutMeKind.Hobby, "rowing");

        using (var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "phone", value = "+00 123", label = "mobile" }))
        {
            saved.EnsureSuccessStatusCode();
        }

        var details = await ReadAsync();

        details.Of(AboutMeKind.Phone).ShouldBe("mobile: +00 123");
        details.Of(AboutMeKind.AddressForm).ShouldBe(AboutMeRules.Formal);
        details.Of(AboutMeKind.CallName).ShouldBe("Sam");
        details.Of(AboutMeKind.HomeTown).ShouldBe("Exampleton");
        details.Of(AboutMeKind.Other).ShouldBeNull();
        details.AllOf(AboutMeKind.Hobby).ShouldBe(["chess", "rowing"], ignoreOrder: true);
        SectionsAsked().ShouldBe(["me-address-form", "me-call-name", "me-hobby", "me-home-town", "me-phone"], ignoreOrder: true);
    }

    [Test]
    public async Task A_connection_without_a_mark_gets_nothing_though_it_has_the_name()
    {
        await ConnectAsync(appKind: null, sections: []);
        await SaveAsync(AboutMeKind.AddressForm, AboutMeRules.Formal);
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await SaveAsync(AboutMeKind.HomeTown, "Exampleton");

        var details = await ReadAsync();

        details.Of(AboutMeKind.AddressForm).ShouldBeNull();
        details.Of(AboutMeKind.CallName).ShouldBeNull();
        details.Of(AboutMeKind.HomeTown).ShouldBeNull();
    }

    [Test]
    public async Task The_form_of_address_goes_only_to_an_app_that_lists_it()
    {
        Recipients(new KcAboutMeRecipient(OwnApp, AppLinkLinkedHost.AppName, AboutMeKind.CallName));
        await ConnectAsync();
        await SaveAsync(AboutMeKind.AddressForm, AboutMeRules.Formal);
        await SaveAsync(AboutMeKind.CallName, "Sam");

        var details = await ReadAsync();

        details.Of(AboutMeKind.CallName).ShouldBe("Sam");
        details.Of(AboutMeKind.AddressForm).ShouldBeNull();
    }

    [Test]
    public async Task A_mark_of_another_app_gets_that_apps_kinds_whatever_name_the_connection_states()
    {
        Recipients(
            new KcAboutMeRecipient(OwnApp, AppLinkLinkedHost.AppName, AboutMeKind.CallName),
            new KcAboutMeRecipient(OtherApp, "Some Other Program", AboutMeKind.HomeTown));
        await ConnectAsync(appKind: OtherApp);
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await SaveAsync(AboutMeKind.HomeTown, "Exampleton");

        var details = await ReadAsync();

        details.Of(AboutMeKind.CallName).ShouldBeNull();
        details.Of(AboutMeKind.HomeTown).ShouldBe("Exampleton");
    }

    [Test]
    public async Task A_new_code_without_a_choice_inherits_no_mark_of_an_earlier_one()
    {
        await ConnectAsync();
        using (var left = await _linked.DeleteAsync(AppLinkRoutes.Source))
        {
            left.EnsureSuccessStatusCode();
        }

        await ConnectAsync(appKind: null, sections: []);
        await SaveAsync(AboutMeKind.CallName, "Sam");

        (await ReadAsync(fresh: true)).Of(AboutMeKind.CallName).ShouldBeNull();
    }

    [Test]
    public async Task Redeeming_a_used_code_again_changes_no_mark()
    {
        var code = await ConnectAsync();
        using var again = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        await SaveAsync(AboutMeKind.CallName, "Sam");

        (await ReadAsync(fresh: true)).Of(AboutMeKind.CallName).ShouldBe("Sam");
        (await MarksAsync()).ShouldBe([OwnApp]);
    }

    [Test]
    public async Task A_code_for_an_app_the_house_does_not_offer_is_refused()
    {
        using var refused = await _owner.PostAsJsonAsync(
            AppLinkRoutes.Codes, new { sections = new[] { AppLinkProtocol.ProfileSection }, appKind = "made-up" });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MarksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_list_and_the_new_code_name_the_app_of_a_mark_and_disconnecting_removes_it()
    {
        using var created = await _owner.PostAsJsonAsync(
            AppLinkRoutes.Codes, new { sections = new[] { AppLinkProtocol.AiProvidersSection, AppLinkProtocol.ProfileSection }, appKind = OwnApp });
        var code = await created.Content.ReadFromJsonAsync<JsonElement>();
        code.GetProperty("aboutMeApp").GetString().ShouldBe(AppLinkLinkedHost.AppName);
        var list = await _owner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var client = list.GetProperty("clients").EnumerateArray().Single();
        client.GetProperty("aboutMeApp").GetString().ShouldBe(AppLinkLinkedHost.AppName);

        using var revoked = await _owner.DeleteAsync($"{AppLinkRoutes.Clients}/{client.GetProperty("id").GetGuid()}");

        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MarksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_pairing_mark_is_listed_and_goes_with_disconnect_all()
    {
        Recipients(new KcAboutMeRecipient(OwnApp, "Shown Name", AboutMeKind.CallName) { PairingNames = ["Planner"] });
        using var scope = _source.Services.CreateScope();
        var source = scope.ServiceProvider.GetRequiredService<AppLinkSourceService>();
        var (_, offered) = await source.OfferPairingAsync("Planner", "https://planner.example.com", CancellationToken.None);
        offered!.AboutMeApp.ShouldBe("Shown Name");
        (await source.ListAsync(CancellationToken.None)).Clients.Single().AboutMeApp.ShouldBe("Shown Name");

        await source.RevokeAllAsync(CancellationToken.None);

        (await MarksAsync()).ShouldBeEmpty();
    }

    [TestCase("planner", "planner-app")]
    [TestCase("Not Listed", null)]
    public async Task A_pairing_command_marks_the_connection_for_the_app_it_names(string command, string? expected)
    {
        Recipients(new KcAboutMeRecipient(OwnApp, "Shown Name", AboutMeKind.CallName) { PairingNames = ["Planner"] });
        using (var scope = _source.Services.CreateScope())
        {
            var (outcome, _) = await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(command, "https://planner.example.com", CancellationToken.None);
            outcome.ShouldBe(AppLinkPairingOfferOutcome.Created);
        }

        (await MarksAsync()).ShouldBe(expected is null ? [] : [expected]);
    }

    [Test]
    public async Task What_the_card_says_at_a_kind_is_what_is_handed_out()
    {
        await ConnectAsync();
        foreach (var (kind, value) in Samples)
        {
            await SaveAsync(kind, value);
        }

        var view = await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe);
        var said = view.GetProperty("kinds").EnumerateArray()
            .Where(kind => kind.GetProperty("recipients").EnumerateArray().Any(name => name.GetString() == AppLinkLinkedHost.AppName))
            .Select(kind => kind.GetProperty("key").GetString())
            .ToList();
        var details = await ReadAsync();
        var asked = new[] { AboutMeKind.AddressForm, AboutMeKind.CallName, AboutMeKind.HomeTown };

        foreach (var kind in asked)
        {
            (details.Of(kind) is not null).ShouldBe(said.Contains(AboutMeKinds.Key(kind)), kind.ToString());
        }

        said.ShouldBe(["addressForm", "callName", "homeTown", "hobby", "other", "phone"], ignoreOrder: true);
    }

    [Test]
    public void The_link_sections_of_the_details_only_read_and_take_a_link_token_only()
    {
        var routes = _source.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => KcRecoveryRestriction.RouteKey(endpoint).Contains("sections/me-", StringComparison.Ordinal))
            .ToList();

        routes.Count.ShouldBe(AboutMeKinds.All.Count + 1, "one more for the values for replacing");
        routes.ShouldAllBe(endpoint => KcRecoveryRestriction.RouteKey(endpoint).StartsWith("GET ", StringComparison.Ordinal));
        routes.ShouldAllBe(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .All(data => data.AuthenticationSchemes == KcAppLinkAuthentication.SchemeName));
    }

    [Test]
    public async Task A_link_that_was_made_with_the_profile_right_needs_no_new_code()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        (await StoredSectionsAsync()).ShouldBe("ai-providers,profile");

        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe("Sam");
    }

    [Test]
    public async Task The_owner_sees_which_apps_have_no_connection_noted_for_them()
    {
        (await UnlinkedAsync()).ShouldBe([AppLinkLinkedHost.AppName]);

        await ConnectAsync();
        (await UnlinkedAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_connection_without_a_mark_leaves_its_app_listed_as_not_noted()
    {
        await ConnectAsync(appKind: null);

        (await UnlinkedAsync()).ShouldBe([AppLinkLinkedHost.AppName]);
    }

    [Test]
    public async Task A_read_that_cannot_reach_the_house_says_so()
    {
        await ConnectAsync();
        (await ReadAsync(fresh: true)).Unreachable.ShouldBeFalse();
        _way.Instead = _ => throw new HttpRequestException("down");

        (await ReadAsync(fresh: true)).Unreachable.ShouldBeTrue();
    }

    [Test]
    public async Task An_outage_is_not_remembered_as_an_answer_without_details()
    {
        await ConnectAsync();
        _way.Instead = _ => throw new HttpRequestException("down");

        (await ReadAsync()).Unreachable.ShouldBeTrue();
        (await ReadAsync()).Unreachable.ShouldBeTrue();
    }

    [Test]
    public async Task A_first_outage_counts_for_a_few_seconds_and_a_later_one_for_a_minute()
    {
        await ConnectAsync();
        _way.Instead = _ => throw new HttpRequestException("down");
        (await ReadAsync()).Unreachable.ShouldBeTrue();

        _way.Instead = null;
        _time.Advance(AboutMeMemory.FirstFailureLifetime);
        (await ReadAsync()).Unreachable.ShouldBeFalse();

        _way.Instead = _ => throw new HttpRequestException("down");
        (await ReadAsync(fresh: true)).Unreachable.ShouldBeTrue();
        _way.Instead = null;
        _time.Advance(AboutMeMemory.FirstFailureLifetime);
        (await ReadAsync()).Unreachable.ShouldBeTrue();
        _time.Advance(AboutMeMemory.Lifetime);
        (await ReadAsync()).Unreachable.ShouldBeFalse();
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    public async Task A_house_that_refuses_the_link_has_taken_the_details_back(HttpStatusCode status)
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        (await ReadAsync(fresh: true)).Of(AboutMeKind.CallName).ShouldBe("Sam");
        _way.Instead = _ => new HttpResponseMessage(status);

        var details = await ReadAsync(fresh: true);

        details.Of(AboutMeKind.CallName).ShouldBeNull();
        details.Unreachable.ShouldBeFalse();
        (await ReadAsync()).Unreachable.ShouldBeFalse();
    }

    [Test]
    public async Task A_connection_ended_at_the_house_alone_has_taken_the_details_back()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        (await ReadAsync(fresh: true)).Of(AboutMeKind.CallName).ShouldBe("Sam");

        using (var scope = _source.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>();
            using var ended = await _owner.DeleteAsync($"{AppLinkRoutes.Clients}/{(await context.Set<AppLinkClient>().SingleAsync()).Id}");
            ended.IsSuccessStatusCode.ShouldBeTrue();
        }

        var details = await ReadAsync(fresh: true);

        details.Of(AboutMeKind.CallName).ShouldBeNull();
        details.Unreachable.ShouldBeFalse();
    }

    [Test]
    public async Task A_house_that_answers_with_an_error_counts_as_not_read()
    {
        await ConnectAsync();
        _way.Instead = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        (await ReadAsync(fresh: true)).Unreachable.ShouldBeTrue();
    }

    private async Task<List<string?>> UnlinkedAsync() =>
        (await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe)).GetProperty("unlinked").EnumerateArray()
            .Select(name => name.GetString()).ToList();

    [Test]
    public async Task A_mark_grants_no_right_the_connection_was_not_given()
    {
        await ConnectAsync(OwnApp, AppLinkProtocol.AiProvidersSection);
        await SaveAsync(AboutMeKind.CallName, "Sam");

        (await ReadAsync(fresh: true)).Of(AboutMeKind.CallName).ShouldBeNull();
        var list = await _owner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var client = list.GetProperty("clients").EnumerateArray().Single();

        (await MarksAsync()).ShouldHaveSingleItem();
        client.GetProperty("sharedSections").EnumerateArray().ShouldBeEmpty();
    }

    [Test]
    public async Task A_link_without_the_profile_right_gets_nothing()
    {
        await ConnectAsync(OwnApp, AppLinkProtocol.AiProvidersSection);
        await SaveAsync(AboutMeKind.CallName, "Sam");

        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBeNull();
    }

    [Test]
    public async Task A_house_that_is_too_old_to_know_the_sections_leaves_the_app_without_details()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        _way.Instead = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        var details = await ReadAsync();

        details.Of(AboutMeKind.CallName).ShouldBeNull();
        details.Unreachable.ShouldBeTrue("a wrong address or a proxy answers every kind like this too");
        (await ReadAsync()).Unreachable.ShouldBeTrue();
    }

    [Test]
    public async Task A_kind_the_house_does_not_know_yet_leaves_the_others()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        _way.Instead = request => request.RequestUri!.AbsolutePath.EndsWith(AboutMeKinds.Section(AboutMeKind.Phone), StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : null;

        var details = await ReadAsync();

        details.Of(AboutMeKind.CallName).ShouldBe("Sam");
        details.Unreachable.ShouldBeFalse();
    }

    [Test]
    public async Task A_kind_the_house_does_not_know_yet_leaves_those_in_memory()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await ReadAsync();
        await ForgetAsync(AboutMeKind.Phone);
        _way.Instead = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        var details = await ReadAsync();

        details.Of(AboutMeKind.CallName).ShouldBe("Sam");
        details.Unreachable.ShouldBeFalse();
    }

    [Test]
    public async Task What_comes_from_memory_is_not_remembered_anew_while_another_kind_is_asked()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await ReadAsync();
        await SaveAsync(AboutMeKind.CallName, "Mira");
        await ForgetAsync(AboutMeKind.Phone);
        _time.Advance(TimeSpan.FromSeconds(59));
        _way.Instead = _ =>
        {
            _time.Advance(TimeSpan.FromSeconds(2));
            return null;
        };
        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe("Sam");
        _way.Instead = null;

        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe("Mira");
    }

    private async Task ForgetAsync(AboutMeKind kind)
    {
        using var scope = _app.Services.CreateScope();
        var source = await scope.ServiceProvider.GetRequiredService<IAppLinkLinkedStore>().ReadAsync(CancellationToken.None);
        scope.ServiceProvider.GetRequiredService<AboutMeMemory>().Forget(source!.LinkId, kind);
    }

    [Test]
    public async Task A_house_that_cannot_be_reached_leaves_the_app_without_details()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        _way.Instead = _ => throw new HttpRequestException("down");

        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBeNull();
    }

    [Test]
    public async Task An_app_without_a_house_has_no_details()
    {
        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBeNull();
        SectionsAsked().ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_that_never_asks_works_as_before_at_a_house_with_details()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        _time.Advance(TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds));

        using var refreshed = await _linked.PostAsync(AppLinkRoutes.SourceRefresh, null);

        refreshed.EnsureSuccessStatusCode();
        SectionsAsked().ShouldBeEmpty();
        var status = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Source);
        status.GetProperty("problem").GetString().ShouldBe("None");
        status.GetProperty("missingSections").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task What_was_read_is_held_in_memory_for_sixty_seconds_only()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await ReadAsync();
        await SaveAsync(AboutMeKind.CallName, "Kim");

        _time.Advance(TimeSpan.FromSeconds(59));
        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe("Sam");

        _time.Advance(TimeSpan.FromSeconds(1));
        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe("Kim");
    }

    [Test]
    public async Task A_fresh_read_goes_past_the_memory()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.HomeTown, "Exampleton");
        await ReadAsync();
        await SaveAsync(AboutMeKind.HomeTown, "");

        (await ReadAsync(fresh: true)).Of(AboutMeKind.HomeTown).ShouldBeNull();
    }

    [Test]
    public async Task Nothing_of_the_details_is_written_into_the_linked_apps_database_or_a_log()
    {
        await ConnectAsync();
        await SaveAsync(AboutMeKind.CallName, Marker);
        await SaveAsync(AboutMeKind.HomeTown, Marker + "-town");
        (await ReadAsync()).Of(AboutMeKind.CallName).ShouldBe(Marker);
        using (var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "callName", value = Marker + new string('x', 80) }))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await refused.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        }

        _way.Instead = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        await ReadAsync(fresh: true);

        _logs.AllText.ShouldAllBe(line => !line.Contains(Marker, StringComparison.Ordinal));
        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>();
        (await context.Set<AppLinkSharedSection>().ToListAsync())
            .ShouldNotContain(row => row.Section.StartsWith("me-", StringComparison.Ordinal));
        _app.Services.CreateScope().ServiceProvider.GetServices<IAppLinkSectionConsumer>()
            .ShouldAllBe(consumer => !consumer.Section.StartsWith("me-", StringComparison.Ordinal));
    }

    private static readonly (AboutMeKind Kind, string Value)[] Samples =
    [
        (AboutMeKind.CallName, "Word"), (AboutMeKind.AddressForm, AboutMeRules.Formal), (AboutMeKind.Gender, "diverse"),
        (AboutMeKind.BirthYear, "1970"), (AboutMeKind.HomeTown, "Word"), (AboutMeKind.Occupation, "Word"),
        (AboutMeKind.MaritalStatus, "single"), (AboutMeKind.Child, "unknown"), (AboutMeKind.Hobby, "Word"),
        (AboutMeKind.Other, "Word"), (AboutMeKind.Street, "Word 1"), (AboutMeKind.PostalCode, "1000"),
        (AboutMeKind.Country, "Word"), (AboutMeKind.Phone, "+00 123"), (AboutMeKind.WorkPlace, "Word"),
        (AboutMeKind.FirstName, "Word"), (AboutMeKind.LastName, "Word"),
    ];

    private static HttpClient Signed(WebApplication app)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        return client;
    }

    private IReadOnlyList<string> SectionsAsked()
    {
        lock (_asked)
        {
            return _asked.Where(path => path.Contains("/sections/me-", StringComparison.Ordinal))
                .Select(path => path[(path.LastIndexOf('/') + 1)..])
                .ToList();
        }
    }

    private async Task<AboutMeDetails> ReadAsync(bool fresh = false)
    {
        using var scope = _app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAboutMeReader>().ReadAsync(fresh, CancellationToken.None);
    }

    private async Task SaveAsync(AboutMeKind kind, string value)
    {
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = AboutMeKinds.Key(kind), value });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<string> StoredSectionsAsync()
    {
        using var scope = _source.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>();
        return (await context.Set<AppLinkClient>().SingleAsync()).AllowedSections;
    }

    private void Recipients(params KcAboutMeRecipient[] recipients) =>
        _source.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AboutMe.Recipients = recipients;

    private async Task<List<string>> MarksAsync()
    {
        using var scope = _source.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>();
        return await context.Set<AboutMeAppMark>().Select(mark => mark.AppKind).ToListAsync();
    }

    private Task<string?> ConnectAsync(params string[] sections) => ConnectAsync(OwnApp, sections);

    private async Task<string?> ConnectAsync(string? appKind, params string[] sections)
    {
        var chosen = sections.Length == 0 ? [AppLinkProtocol.AiProvidersSection, AppLinkProtocol.ProfileSection] : sections;
        using var created = await _owner.PostAsJsonAsync(AppLinkRoutes.Codes, new { sections = chosen, appKind });
        created.EnsureSuccessStatusCode();
        var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        using var connected = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        connected.EnsureSuccessStatusCode();
        var preview = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.SourcePreview);
        using var applied = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceApply, new { contentTag = preview.GetProperty("contentTag").GetString() });
        applied.EnsureSuccessStatusCode();
        return code;
    }
}
