// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Source;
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
    private HttpClient _linked = null!;
    private HttpClient _sourceOwner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _profile.Picture = TestPictures.Jpeg();
        _profile.Name = "Alex Example";
        _profile.Broken = false;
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
    public async Task A_code_without_a_choice_stores_every_offered_section()
    {
        await CreateCodeAsync(body: null);

        (await StoredSectionsAsync()).ShouldBe("ai-providers,profile");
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
    public async Task A_link_without_the_right_keeps_its_providers_and_says_to_connect_again()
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
    public async Task A_source_that_shares_no_picture_is_not_a_reason_to_connect_again()
    {
        await TearDown();
        await TestDatabase.ResetAsync();
        await StartAsync(withProfile: false);

        await ConnectAndApplyAsync();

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
        _app = await AppLinkLinkedHost.StartAsync(() => new SwitchableSourceHandler(_source.GetTestServer().CreateHandler()), _logs, _time);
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

    private async Task ConnectAndApplyAsync()
    {
        var code = await CreateCodeAsync(body: null);
        using var connected = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        connected.EnsureSuccessStatusCode();
        var preview = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.SourcePreview);
        using var applied = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceApply, new { contentTag = preview.GetProperty("contentTag").GetString() });
        applied.EnsureSuccessStatusCode();
    }

    private async Task<string> StoredSectionsAsync()
    {
        var sections = string.Empty;
        await InSourceAsync(async context => sections = (await context.Set<AppLinkClient>().SingleAsync()).AllowedSections);
        return sections;
    }

    private async Task InSourceAsync(Func<DbContext, Task> action)
    {
        await using var scope = _source.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppLinkSourceTestDbContext>());
    }
}
