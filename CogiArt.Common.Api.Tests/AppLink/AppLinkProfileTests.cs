// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.AppLink.Linked;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The rights of a link and the source's name and picture in a linked app.</summary>
[TestFixture]
[NonParallelizable]
public class AppLinkProfileTests
{
    private readonly FakeSharedProviders _providers = new();
    private readonly FakeSharedProfile _profile = new();
    private readonly LogCapture _logs = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private WebApplication _source = null!;
    private WebApplication _app = null!;
    private HttpStatusCode? _refusal;
    private bool _unreachable;
    private int _requests;
    private Action<HttpRequestMessage>? _onRequest;
    private HttpClient _linked = null!;
    private HttpClient _sourceOwner = null!;
    private FailingCommandInterceptor _failing = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _profile.Picture = TestPictures.Jpeg();
        _profile.Name = "Alex Example";
        _profile.Broken = false;
        _onRequest = null;
        await StartAsync(withProfile: true);
    }

    [TearDown]
    public async Task TearDown()
    {
        _linked.Dispose();
        _sourceOwner.Dispose();
        await _app.DisposeAsync();
        await _source.DisposeAsync();
    }

    [Test]
    public async Task A_code_without_a_choice_stores_the_providers_only()
    {
        await CreateCodeAsync(body: null);

        (await StoredSectionsAsync()).ShouldBe(AppLinkProtocol.AiProvidersSection);
    }

    [Test]
    public async Task The_list_names_the_offered_shared_sections_and_what_each_link_has()
    {
        await ConnectAndApplyAsync(sections: [AppLinkProtocol.AiProvidersSection]);

        var list = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);

        list.GetProperty("offeredSharedSections").EnumerateArray().Select(item => item.GetString()).ShouldBe(["profile"]);
        list.GetProperty("clients")[0].GetProperty("sharedSections").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_tick_is_set_and_taken_back_on_an_existing_link_without_a_new_code()
    {
        await ConnectAndApplyAsync(sections: [AppLinkProtocol.AiProvidersSection]);
        await ShouldHaveNoPictureAsync();

        using (var shared = await _sourceOwner.PostAsync(await SharedSettingsRouteAsync(), null))
        {
            shared.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await StoredSectionsAsync()).ShouldBe("ai-providers,profile");
        await RefreshAsync();
        (await _linked.GetByteArrayAsync(AppLinkRoutes.SourcePicture)).ShouldBe(_profile.Picture);

        using (var taken = await _sourceOwner.DeleteAsync(await SharedSettingsRouteAsync()))
        {
            taken.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await RefreshAsync();
        await ShouldHaveNoPictureAsync();
        (await StatusAsync()).GetProperty("missingSections")[0].GetString().ShouldBe("profile");
        (await StoredSectionsAsync()).ShouldBe(AppLinkProtocol.AiProvidersSection);
    }

    [Test]
    public async Task The_tick_touches_only_the_shared_sections()
    {
        await CreateCodeAsync(body: null);
        await InSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.AllowedSections, "ai-providers,sign-in")));

        using var shared = await _sourceOwner.PostAsync(await SharedSettingsRouteAsync(), null);
        (await StoredSectionsAsync()).ShouldBe("ai-providers,sign-in,profile");
        using var taken = await _sourceOwner.DeleteAsync(await SharedSettingsRouteAsync());

        (await StoredSectionsAsync()).ShouldBe("ai-providers,sign-in");
    }

    [Test]
    public async Task Setting_the_tick_needs_a_fresh_sign_in_and_taking_it_back_does_not()
    {
        await CreateCodeAsync(body: null);
        var route = await SharedSettingsRouteAsync();
        _sourceOwner.DefaultRequestHeaders.Add(AppLinkTestSignIn.StaleHeader, "1");

        using var shared = await _sourceOwner.PostAsync(route, null);
        shared.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var taken = await _sourceOwner.DeleteAsync(route);

        taken.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredSectionsAsync()).ShouldBe(AppLinkProtocol.AiProvidersSection);
    }

    [Test]
    public async Task The_tick_is_for_the_owner_and_for_links_that_still_exist()
    {
        await ConnectAndApplyAsync();
        var route = await SharedSettingsRouteAsync();
        using var stranger = _source.GetTestClient();

        using var anonymous = await stranger.PostAsync(route, null);
        using var unknown = await _sourceOwner.PostAsync(
            AppLinkRoutes.ClientSharedSettings.Replace("{clientId:guid}", Guid.NewGuid().ToString()), null);
        using var revoked = await _sourceOwner.DeleteAsync(route.Replace("/shared-settings", string.Empty));
        revoked.EnsureSuccessStatusCode();
        using var late = await _sourceOwner.PostAsync(route, null);

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        late.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Setting_the_tick_is_refused_like_a_new_code_while_the_settings_are_locked()
    {
        await CreateCodeAsync(body: null);
        var route = await SharedSettingsRouteAsync();
        _providers.Locked = true;

        using var shared = await _sourceOwner.PostAsync(route, null);
        using var taken = await _sourceOwner.DeleteAsync(route);

        shared.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        taken.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase(AppLinkLinkState.Preview)]
    [TestCase(AppLinkLinkState.Revoked)]
    public async Task A_copy_without_an_active_link_counts_for_nothing(AppLinkLinkState state)
    {
        await ConnectAndApplyAsync();
        await InLinkedAsync(context => context.Set<AppLinkSource>()
            .ExecuteUpdateAsync(setters => setters.SetProperty(source => source.State, state)));

        await ShouldHaveNoPictureAsync();
        (await StatusAsync()).GetProperty("profileName").ValueKind.ShouldBe(JsonValueKind.Null);
        await InLinkedServicesAsync(async services => (await services.GetRequiredService<IAppLinkSharedContent>()
            .ReadAsync(AppLinkProtocol.ProfileSection, CancellationToken.None)).ShouldBeNull());
    }

    [Test]
    public async Task A_source_that_cannot_be_reached_is_asked_once_not_once_per_section()
    {
        await ConnectAndApplyAsync();
        _unreachable = true;
        _requests = 0;

        await RefreshAsync();

        _requests.ShouldBe(1);
        (await StatusAsync()).GetProperty("problem").GetString().ShouldBe("Unreachable");
    }

    [Test]
    public async Task Questions_in_quick_succession_reach_the_source_once()
    {
        await ConnectAndApplyAsync();
        await RefreshAsync();
        _requests = 0;

        using var again = await _linked.PostAsync(AppLinkRoutes.SourceRefresh, null);

        again.EnsureSuccessStatusCode();
        _requests.ShouldBe(0);
    }

    [Test]
    public async Task A_name_from_the_source_is_cleaned_like_an_own_one()
    {
        _profile.Name = "Alex\u0007\u202E Example";

        await ConnectAndApplyAsync();

        (await StatusAsync()).GetProperty("profileName").GetString().ShouldBe(TextSanitizer.CleanName(_profile.Name, AppLinkLimits.NameLength));
    }

    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task An_unsealed_refusal_keeps_the_copy(HttpStatusCode refusal)
    {
        await ConnectAndApplyAsync();

        _refusal = refusal;
        await RefreshAsync();

        (await _linked.GetByteArrayAsync(AppLinkRoutes.SourcePicture)).ShouldBe(_profile.Picture);
        (await StatusAsync()).GetProperty("missingSections").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_code_stores_the_chosen_sections_only()
    {
        await CreateCodeAsync(new { sections = new[] { AppLinkProtocol.AiProvidersSection } });

        (await StoredSectionsAsync()).ShouldBe(AppLinkProtocol.AiProvidersSection);
    }

    [TestCase("ai-providers", "sign-in")]
    [TestCase("ai-providers", "")]
    [TestCase("profile", "profile")]
    public async Task An_unknown_section_or_a_choice_without_the_providers_is_refused(string first, string second)
    {
        using var response = await _sourceOwner.PostAsJsonAsync(AppLinkRoutes.Codes, new { sections = new[] { first, second } });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var clients = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        clients.GetProperty("clients").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_picture_comes_with_use_these_and_is_served_to_the_owner()
    {
        await ConnectAndApplyAsync();

        var status = await StatusAsync();
        status.GetProperty("profileName").GetString().ShouldBe("Alex Example");
        status.GetProperty("missingSections").GetArrayLength().ShouldBe(0);
        status.GetProperty("pictureVersion").GetString().ShouldNotBeNullOrEmpty();
        using var response = await _linked.GetAsync(AppLinkRoutes.SourcePicture);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(_profile.Picture);
    }

    [Test]
    public async Task The_picture_is_the_owners_only()
    {
        await ConnectAndApplyAsync();
        using var stranger = _app.GetTestClient();

        using var response = await stranger.GetAsync(AppLinkRoutes.SourcePicture);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_new_and_a_removed_picture_follow_at_the_next_check()
    {
        await ConnectAndApplyAsync();
        var first = (await StatusAsync()).GetProperty("pictureVersion").GetString();

        _profile.Picture = TestPictures.Jpeg(64, 64);
        await RefreshAsync();
        (await StatusAsync()).GetProperty("pictureVersion").GetString().ShouldNotBe(first);
        (await _linked.GetByteArrayAsync(AppLinkRoutes.SourcePicture)).ShouldBe(_profile.Picture);

        _profile.Picture = null;
        await RefreshAsync();
        await ShouldHaveNoPictureAsync();
    }

    [Test]
    public async Task A_picture_that_is_not_a_small_jpeg_never_arrives()
    {
        _profile.Picture = TestPictures.Jpeg(padding: SharedPictureRules.MaxBytes);

        await ConnectAndApplyAsync();

        await ShouldHaveNoPictureAsync();
    }

    [Test]
    public async Task A_link_without_the_right_keeps_its_providers_and_names_what_is_missing()
    {
        await ConnectAndApplyAsync();
        await InSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.AllowedSections, AppLinkProtocol.AiProvidersSection)));

        await RefreshAsync();

        await ShouldHaveNoPictureAsync();
        var status = await StatusAsync();
        status.GetProperty("missingSections")[0].GetString().ShouldBe("profile");
        status.GetProperty("profileName").ValueKind.ShouldBe(JsonValueKind.Null);
        status.GetProperty("state").GetString().ShouldBe("Active");
        status.GetProperty("problem").GetString().ShouldBe("None");
    }

    [Test]
    public async Task A_source_that_shares_no_picture_reports_nothing_missing()
    {
        await TearDown();
        await TestDatabase.ResetAsync();
        await StartAsync(withProfile: false);

        await ConnectAndApplyAsync(sections: [AppLinkProtocol.AiProvidersSection]);

        await ShouldHaveNoPictureAsync();
        (await StoredSectionsAsync()).ShouldBe(AppLinkProtocol.AiProvidersSection);
    }

    [Test]
    public async Task A_section_the_source_cannot_read_keeps_the_copy_and_disturbs_nothing()
    {
        await ConnectAndApplyAsync();

        _profile.Broken = true;
        await RefreshAsync();

        var status = await StatusAsync();
        status.GetProperty("profileName").GetString().ShouldBe("Alex Example");
        status.GetProperty("problem").GetString().ShouldBe("None");
    }

    [Test]
    public async Task Disconnecting_here_removes_the_copy()
    {
        await ConnectAndApplyAsync();

        using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldHaveNoPictureAsync();
    }

    [Test]
    public async Task A_section_of_the_earlier_link_is_not_stored_under_a_new_one()
    {
        await ConnectAndApplyAsync(sections: [AppLinkProtocol.AiProvidersSection]);
        using (var shared = await _sourceOwner.PostAsync(await SharedSettingsRouteAsync(), null))
        {
            shared.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        _onRequest = request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("profile", StringComparison.Ordinal))
            {
                InLinkedAsync(context => context.Set<AppLinkSource>()
                    .ExecuteUpdateAsync(set => set.SetProperty(row => row.LinkId, Guid.NewGuid()))).GetAwaiter().GetResult();
            }
        };

        await RefreshAsync();

        // The note that the earlier link had no right to it stays; nothing of the content is taken.
        await InLinkedAsync(async context =>
            (await context.Set<AppLinkSharedSection>().AnyAsync(row => row.State == AppLinkSharedSectionState.Held)).ShouldBeFalse());
    }

    [Test]
    public async Task A_disconnect_that_fails_midway_leaves_the_link_and_the_copy_as_they_were()
    {
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", "sk-test-shared", "https://api.example.com/v1/", true));
        await ConnectAndApplyAsync();
        var before = await LinkedStateAsync();
        before.Copies.ShouldBeGreaterThan(0);
        before.SharedProviders.ShouldBe(1);
        _failing.Fragment = "DELETE FROM app_link_shared_section";

        var status = await TryDisconnectAsync();

        _failing.Failed.ShouldBe(1);
        status.ShouldNotBe(HttpStatusCode.NoContent);
        (await LinkedStateAsync()).ShouldBe(before);
        (await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients))
            .GetProperty("clients")[0].GetProperty("revokedUtc").ValueKind.ShouldBe(JsonValueKind.Null);

        _failing.Fragment = null;
        (await TryDisconnectAsync()).ShouldBe(HttpStatusCode.NoContent);
        (await LinkedStateAsync()).ShouldBe((0, 0, 0));
    }

    [Test]
    public async Task A_disconnect_at_the_source_removes_the_copy()
    {
        await ConnectAndApplyAsync();
        var clients = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var id = clients.GetProperty("clients")[0].GetProperty("id").GetGuid();
        using var revoked = await _sourceOwner.DeleteAsync(AppLinkRoutes.Client.Replace("{clientId:guid}", id.ToString()));
        revoked.EnsureSuccessStatusCode();

        await RefreshAsync();

        await ShouldHaveNoPictureAsync();
    }

    private async Task StartAsync(bool withProfile)
    {
        _providers.Providers.Clear();
        _providers.Locked = false;
        _source = await AppLinkSourceHost.StartAsync(_providers, _logs, _time, services =>
        {
            if (withProfile)
            {
                services.AddSingleton<ISharedProfileReader>(_profile);
            }
        });
        _refusal = null;
        _unreachable = false;
        _failing = new FailingCommandInterceptor();
        _app = await AppLinkLinkedHost.StartAsync(
            () => new BareRefusalHandler(
                Intercept, new SwitchableSourceHandler(_source.GetTestServer().CreateHandler())),
            _logs, _time,
            services: services => services.ConfigureDbContext<AppLinkLinkedTestDbContext>(options => options.AddInterceptors(_failing)));
        _linked = _app.GetTestClient();
        _linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        _sourceOwner = _source.GetTestClient();
        _sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    private async Task ShouldHaveNoPictureAsync()
    {
        var status = await StatusAsync();
        status.GetProperty("pictureVersion").ValueKind.ShouldBe(JsonValueKind.Null);
        using var response = await _linked.GetAsync(AppLinkRoutes.SourcePicture);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private Task<JsonElement> StatusAsync() => _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Source);

    private async Task RefreshAsync()
    {
        _time.Advance(TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds));
        using var response = await _linked.PostAsync(AppLinkRoutes.SourceRefresh, null);
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> CreateCodeAsync(object? body)
    {
        using var created = body is null
            ? await _sourceOwner.PostAsync(AppLinkRoutes.Codes, null)
            : await _sourceOwner.PostAsJsonAsync(AppLinkRoutes.Codes, body);
        created.EnsureSuccessStatusCode();
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private async Task<string> SharedSettingsRouteAsync()
    {
        var clients = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var id = clients.GetProperty("clients")[0].GetProperty("id").GetGuid();
        return AppLinkRoutes.ClientSharedSettings.Replace("{clientId:guid}", id.ToString());
    }

    private async Task ConnectAndApplyAsync(string[]? sections = null)
    {
        var code = await CreateCodeAsync(new { sections = sections ?? [AppLinkProtocol.AiProvidersSection, AppLinkProtocol.ProfileSection] });
        using var connected = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        connected.EnsureSuccessStatusCode();
        var preview = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.SourcePreview);
        using var applied = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceApply, new { contentTag = preview.GetProperty("contentTag").GetString() });
        applied.EnsureSuccessStatusCode();
    }

    private async Task<HttpStatusCode> TryDisconnectAsync()
    {
        try
        {
            using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);
            return response.StatusCode;
        }
        catch (InvalidOperationException)
        {
            return HttpStatusCode.InternalServerError;
        }
    }

    private async Task<(int Links, int Copies, int SharedProviders)> LinkedStateAsync()
    {
        (int, int, int) state = default;
        await InLinkedAsync(async context => state = (
            await context.Set<AppLinkSource>().CountAsync(),
            await context.Set<AppLinkSharedSection>().CountAsync(),
            await context.Set<LlmProviderSetting>().CountAsync(provider => provider.IsShared)));
        return state;
    }

    private async Task<string> StoredSectionsAsync()
    {
        var sections = string.Empty;
        await InSourceAsync(async context => sections = (await context.Set<AppLinkClient>().SingleAsync()).AllowedSections);
        return sections;
    }

    private HttpStatusCode? Intercept(HttpRequestMessage request)
    {
        _onRequest?.Invoke(request);
        _requests++;
        if (_unreachable)
        {
            throw new HttpRequestException("unreachable");
        }

        return request.RequestUri!.AbsolutePath.EndsWith(AppLinkRoutes.ProfileSection, StringComparison.Ordinal) ? _refusal : null;
    }

    private async Task InLinkedServicesAsync(Func<IServiceProvider, Task> action)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    private Task InLinkedAsync(Func<DbContext, Task> action) =>
        InLinkedServicesAsync(services => action(services.GetRequiredService<AppLinkLinkedTestDbContext>()));

    private async Task InSourceAsync(Func<DbContext, Task> action)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>());
    }
}
