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
using CogiArt.Common.Api.Llm.Masking;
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

/// <summary>
/// The values for replacing reach only the masking of an app the house lists for them, live and in memory only; the last ones go on
/// counting while the house is away, and a house from before the section gives none.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HouseMaskValuesTests
{
    private const string OwnApp = "planner-app";
    private const string OtherApp = "other-app";
    private const string StreetName = "Zqxweg 7";
    private const string PostalCode = "8999";
    private const string Phone = "+00 123 45 67";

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
                options.AboutMe.Recipients =
                [
                    new KcAboutMeRecipient(OwnApp, AppLinkLinkedHost.AppName, AboutMeKind.CallName)
                    {
                        MaskKinds = [AboutMeKind.Street, AboutMeKind.PostalCode, AboutMeKind.Phone],
                    },
                    new KcAboutMeRecipient(OtherApp, "Some Other Program", AboutMeKind.CallName),
                ];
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
            services: services => services.AddCogiArtCommonAboutMeReader(AboutMeKind.CallName, AboutMeKind.Street).AddCogiArtCommonHouseMaskValues());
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

    [TestCase(OtherApp)]
    [TestCase(null)]
    public async Task An_app_that_is_not_listed_for_it_cannot_be_allowed_and_gets_nothing(string? appKind)
    {
        await ConnectAsync(appKind);
        await SaveAllAsync();
        (await MaskingAsync(HttpMethod.Post)).ShouldBe(HttpStatusCode.NotFound);

        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
        _asked.ShouldContain(path => path.EndsWith("/sections/me-mask", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_connection_with_every_other_right_gets_nothing_before_the_owner_allows_it()
    {
        await ConnectAsync(OwnApp);
        await SaveAllAsync();

        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
        var client = (await ClientAsync());
        client.GetProperty("maskKinds").EnumerateArray().Select(kind => kind.GetString()).ShouldBe(["street", "postalCode", "phone"]);
        client.TryGetProperty("masks", out _).ShouldBeFalse();
        (await MaskRecipientKeysAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Taking_it_away_ends_it_with_the_next_answer_and_leaves_the_other_rights()
    {
        await AllowedAsync();
        (await ReadAsync()).ShouldNotBeNull().Count.ShouldBe(3);

        (await MaskingAsync(HttpMethod.Delete)).ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(TimeSpan.FromSeconds(61));

        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
        (await ClientAsync()).GetProperty("sharedSections").EnumerateArray().Select(section => section.GetString()).ShouldContain("profile");
    }

    [Test]
    public async Task A_new_connection_of_the_same_app_has_to_be_allowed_again()
    {
        await AllowedAsync();
        using var left = await _linked.DeleteAsync(AppLinkRoutes.Source);
        left.EnsureSuccessStatusCode();
        await ConnectAsync(OwnApp);

        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
    }

    [Test]
    public async Task No_code_grants_the_section_by_its_name()
    {
        using var refused = await _owner.PostAsJsonAsync(
            AppLinkRoutes.Codes, new { sections = new[] { AppLinkProtocol.AiProvidersSection, AboutMeMaskSection.Name }, appKind = OwnApp });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_allowed_app_gets_the_values_for_replacing_and_still_not_the_kind_itself()
    {
        await AllowedAsync();

        (await ReadAsync()).ShouldNotBeNull().Select(value => (value.Kind, value.Value))
            .ShouldBe([(LlmMaskKind.Address, StreetName), (LlmMaskKind.Address, PostalCode), (LlmMaskKind.Phone, Phone)]);
        using var scope = _app.Services.CreateScope();
        var details = await scope.ServiceProvider.GetRequiredService<IAboutMeReader>().ReadAsync(fresh: true, CancellationToken.None);
        details.Of(AboutMeKind.CallName).ShouldBe("Sam");
        details.Of(AboutMeKind.Street).ShouldBeNull();
    }

    [Test]
    public async Task The_page_of_the_owner_tells_what_goes_out_only_for_replacing()
    {
        await AllowedAsync();

        var kinds = (await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe)).GetProperty("kinds").EnumerateArray().ToList();

        kinds.Where(kind => kind.GetProperty("maskRecipients").GetArrayLength() > 0).Select(kind => kind.GetProperty("key").GetString())
            .ShouldBe(["street", "postalCode", "phone"]);
        kinds.Single(kind => kind.GetProperty("key").GetString() == "street").GetProperty("recipients").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_house_from_before_the_section_gives_none()
    {
        await ConnectAsync(OwnApp);
        _way.Instead = request => request.RequestUri!.AbsolutePath.EndsWith("/me-mask", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : null;

        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
    }

    [Test]
    public async Task An_address_that_knows_no_section_at_all_is_no_house_and_leaves_the_values_unknown()
    {
        await ConnectAsync(OwnApp);
        _way.Instead = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        (await ReadAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_house_that_was_never_read_leaves_the_values_unknown_and_is_asked_again_after_a_few_seconds()
    {
        await AllowedAsync();
        _asked.Clear();
        _way.Instead = _ => throw new HttpRequestException("down");

        (await ReadAsync()).ShouldBeNull();
        (await ReadAsync()).ShouldBeNull();
        _asked.Count.ShouldBe(1);

        _way.Instead = null;
        _time.Advance(AboutMeMemory.FirstFailureLifetime);
        (await ReadAsync()).ShouldNotBeNull().Count.ShouldBe(3);
    }

    [Test]
    public async Task The_last_values_go_on_counting_while_the_house_is_away_and_a_removed_one_ends_with_the_next_answer()
    {
        await AllowedAsync();
        await ReadAsync();
        _way.Instead = _ => throw new HttpRequestException("down");
        _time.Advance(TimeSpan.FromHours(5));
        (await ReadAsync()).ShouldNotBeNull().Count.ShouldBe(3);

        _way.Instead = null;
        await SaveAsync(AboutMeKind.Street, string.Empty);
        _time.Advance(TimeSpan.FromSeconds(61));

        (await ReadAsync()).ShouldNotBeNull().Select(value => value.Value).ShouldBe([PostalCode, Phone]);
    }

    [Test]
    public async Task An_app_without_a_house_has_none()
    {
        (await ReadAsync()).ShouldNotBeNull().ShouldBeEmpty();
        _asked.ShouldBeEmpty();
    }

    [Test]
    public async Task No_log_of_either_side_holds_a_value()
    {
        await AllowedAsync();
        await ReadAsync();
        _way.Instead = _ => throw new HttpRequestException(StreetName);
        _time.Advance(TimeSpan.FromSeconds(61));
        await ReadAsync();

        var logged = string.Join('\n', _logs.AllText);
        logged.ShouldNotBeEmpty();
        logged.ShouldNotContain(StreetName);
        logged.ShouldNotContain(Phone);
    }

    [Test]
    public void Only_a_kind_that_tells_who_or_where_the_owner_is_can_be_given_for_replacing() =>
        Should.Throw<ArgumentException>(() => new KcAboutMeRecipient(OwnApp, "x") { MaskKinds = [AboutMeKind.Hobby] });

    [Test]
    public void A_kind_of_a_newer_house_counts_as_a_number_or_identifier() =>
        AboutMeMaskSection.Parse("""[{"Kind":"Vehicle","Value":"ZH 12"}]"""u8.ToArray()).ShouldBe([new LlmMaskValue(LlmMaskKind.Reference, "ZH 12")]);

    private static HttpClient Signed(WebApplication app)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        return client;
    }

    private async Task<IReadOnlyList<LlmMaskValue>?> ReadAsync() =>
        await _app.Services.GetRequiredService<IHouseMaskValues>().ReadAsync(CancellationToken.None);

    private async Task AllowedAsync()
    {
        await ConnectAsync(OwnApp);
        await SaveAllAsync();
        (await MaskingAsync(HttpMethod.Post)).ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<JsonElement> ClientAsync() =>
        (await _owner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients)).GetProperty("clients").EnumerateArray()
            .Last(client => client.GetProperty("state").GetString() != "Revoked");

    private async Task<HttpStatusCode> MaskingAsync(HttpMethod method)
    {
        var id = (await ClientAsync()).GetProperty("id").GetString();
        using var request = new HttpRequestMessage(method, AppLinkRoutes.ClientMasking.Replace("{clientId:guid}", id, StringComparison.Ordinal));
        using var response = await _owner.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<List<string?>> MaskRecipientKeysAsync() =>
        (await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe)).GetProperty("kinds").EnumerateArray()
            .Where(kind => kind.GetProperty("maskRecipients").GetArrayLength() > 0).Select(kind => kind.GetProperty("key").GetString()).ToList();

    private async Task SaveAllAsync()
    {
        await SaveAsync(AboutMeKind.CallName, "Sam");
        await SaveAsync(AboutMeKind.Street, StreetName);
        await SaveAsync(AboutMeKind.PostalCode, PostalCode);
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "phone", value = Phone, label = "mobile" });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task SaveAsync(AboutMeKind kind, string value)
    {
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = AboutMeKinds.Key(kind), value });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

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
