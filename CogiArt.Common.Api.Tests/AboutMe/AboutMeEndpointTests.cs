// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AboutMe;

/// <summary>The owner's own pages: every detail optional, changeable and deletable, and all at once.</summary>
[TestFixture]
[NonParallelizable]
public class AboutMeEndpointTests
{
    private readonly FakeSharedProviders _providers = new();
    private WebApplication _source = null!;
    private HttpClient _owner = null!;

    private ManualTimeProvider _time = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        await StartAsync(KcSessionRestriction.None);
    }

    private async Task StartAsync(KcSessionRestriction restriction)
    {
        _source = await AppLinkSourceHost.StartAsync<AboutMeSourceTestDbContext>(
            _providers,
            time: _time,
            services: services => services.AddSingleton<IAppSessionRestriction>(new FixedAppSessionRestriction(restriction)),
            configure: options => options.AboutMe.Enabled = true,
            map: app => app.MapCogiArtCommonAboutMe((route, _) => route.RequireScheme(TestOwnerAuthenticationHandler.SchemeName)));
        _owner = _source.GetTestClient();
        _owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    [TearDown]
    public async Task TearDown()
    {
        _owner.Dispose();
        await _source.DisposeAsync();
    }

    [Test]
    public async Task The_list_names_every_field_with_its_limit_and_value()
    {
        await SaveAsync("callName", "Sam");

        var fields = await FieldsAsync();

        fields.Count.ShouldBe(Enum.GetValues<AboutMeField>().Length);
        var name = fields.Single(field => field.GetProperty("key").GetString() == "callName");
        name.GetProperty("value").GetString().ShouldBe("Sam");
        name.GetProperty("maxLength").GetInt32().ShouldBe(40);
        fields.Single(field => field.GetProperty("key").GetString() == "notes").GetProperty("value").GetString().ShouldBeEmpty();
    }

    [Test]
    public async Task An_empty_value_deletes_one_field_and_the_rest_stays()
    {
        await SaveAsync("callName", "Sam");
        await SaveAsync("occupation", "Baker");

        await SaveAsync("callName", "  ");

        (await ValueAsync("callName")).ShouldBeEmpty();
        (await ValueAsync("occupation")).ShouldBe("Baker");
    }

    [Test]
    public async Task Delete_all_leaves_nothing()
    {
        await SaveAsync("callName", "Sam");
        await SaveAsync("occupation", "Baker");

        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FieldsAsync()).ShouldAllBe(field => field.GetProperty("value").GetString() == string.Empty);
    }

    [TestCase("gender", "x")]
    [TestCase("homeTown", "Example 1")]
    [TestCase("addressForm", "du")]
    public async Task What_is_not_allowed_is_refused_and_nothing_is_stored(string key, string value)
    {
        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key, value });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldsAsync()).ShouldAllBe(field => field.GetProperty("value").GetString() == string.Empty);
    }

    [TestCase("Sam")]
    [TestCase("")]
    public async Task A_recovery_restricted_session_can_neither_change_nor_empty_nor_delete(string value)
    {
        await SaveAsync("callName", "Sam");
        await RestartAsync(KcSessionRestriction.Recovery);

        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "callName", value });
        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        saved.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        deleted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        saved.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldHaveSingleItem();
        (await ValueAsync("callName")).ShouldBe("Sam");
    }

    [Test]
    public async Task Control_and_hidden_characters_are_stripped()
    {
        await SaveAsync("callName", "Sa\u0007m\u202E\u200B");
        await SaveAsync("notes", "one\u0000\u001B\ntwo\u2066");

        (await ValueAsync("callName")).ShouldBe("Sam");
        (await ValueAsync("notes")).ShouldBe("one\ntwo");
    }

    [Test]
    public async Task The_last_change_is_dated_and_deleting_counts_as_a_change()
    {
        (await ChangedAsync()).ShouldBeNull();

        await SaveAsync("callName", "Sam");
        var written = (await ChangedAsync()).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromHours(1));
        await SaveAsync("callName", "");
        var emptied = (await ChangedAsync()).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromHours(1));
        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        emptied.ShouldBe(written.AddHours(1));
        (await ChangedAsync()).ShouldBe(written.AddHours(2));
    }

    private async Task<DateTime?> ChangedAsync()
    {
        var view = await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe);
        return view.TryGetProperty("changedUtc", out var changed) && changed.ValueKind != JsonValueKind.Null
            ? changed.GetDateTime()
            : null;
    }

    private async Task RestartAsync(KcSessionRestriction restriction)
    {
        _owner.Dispose();
        await _source.DisposeAsync();
        await StartAsync(restriction);
    }

    private async Task<List<JsonElement>> FieldsAsync() =>
        (await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe)).GetProperty("fields").EnumerateArray().ToList();

    private async Task<string?> ValueAsync(string key) =>
        (await FieldsAsync()).Single(field => field.GetProperty("key").GetString() == key).GetProperty("value").GetString();

    private async Task SaveAsync(string key, string value)
    {
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key, value });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
