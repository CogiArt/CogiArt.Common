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
    public async Task The_list_names_every_kind_with_its_limit_and_rows()
    {
        await SaveAsync("callName", "Sam");

        var kinds = await KindsAsync();

        kinds.Count.ShouldBe(AboutMeKinds.Shown.Count);
        var name = kinds.Single(kind => kind.GetProperty("key").GetString() == "callName");
        name.GetProperty("multiple").GetBoolean().ShouldBeFalse();
        name.GetProperty("maxLength").GetInt32().ShouldBe(40);
        var row = name.GetProperty("rows").EnumerateArray().Single();
        row.GetProperty("value").GetString().ShouldBe("Sam");
        row.GetProperty("origin").GetString().ShouldBe(AboutMeOrigins.Owner);
        row.GetProperty("changedUtc").GetDateTime().ShouldBe(_time.GetUtcNow().UtcDateTime);
        (await ValuesAsync("hobby")).ShouldBeEmpty();
    }

    [Test]
    public async Task A_kind_with_one_value_holds_exactly_one()
    {
        await SaveAsync("callName", "Sam");
        await SaveAsync("callName", "Kim");
        using var named = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "callName", id = "other-id", value = "Ali" });

        named.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ValuesAsync("callName")).ShouldBe(["Ali"]);
    }

    [Test]
    public async Task A_kind_with_several_values_changes_and_deletes_one_row_on_its_own()
    {
        await SaveAsync("hobby", "chess");
        _time.Advance(TimeSpan.FromMinutes(1));
        await SaveAsync("hobby", "rowing");
        var chess = await IdAsync("hobby", "chess");

        await SaveAsync("hobby", "go", chess);
        (await ValuesAsync("hobby")).ShouldBe(["go", "rowing"], ignoreOrder: true);
        await SaveAsync("hobby", "", chess);

        (await ValuesAsync("hobby")).ShouldBe(["rowing"]);
    }

    [Test]
    public async Task Phone_numbers_keep_their_label()
    {
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "phone", value = "+00 123", label = "mobile" });
        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "hobby", value = "chess", label = "mobile" });

        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RowsAsync("phone")).Single().GetProperty("label").GetString().ShouldBe("mobile");
    }

    [Test]
    public async Task A_row_of_another_kind_or_no_row_is_refused()
    {
        await SaveAsync("callName", "Sam");
        await SaveAsync("child", "unknown");
        var child = await IdAsync("child", "unknown");

        using var foreign = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "hobby", id = child, value = "x" });
        using var missing = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "hobby", id = "callName", value = "" });

        foreign.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ValuesAsync("callName")).ShouldBe(["Sam"]);
        (await ValuesAsync("child")).ShouldBe(["unknown"]);
    }

    [Test]
    public async Task Subjects_of_an_earlier_version_stand_among_the_pastimes_once()
    {
        await SaveAsync("hobby", "chess");
        _time.Advance(TimeSpan.FromMinutes(1));
        await AddSubjectsAsync("stars", "Chess");

        (await ValuesAsync("hobby")).ShouldBe(["chess", "stars"], ignoreOrder: true);
        (await KindsAsync()).ShouldAllBe(kind => kind.GetProperty("key").GetString() != "interest");
        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "interest", value = "maps" });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var scope = _source.Services.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IOwnerAboutMeReader>();
        (await reader.ReadAsync(AboutMeKind.Hobby, CancellationToken.None)).ShouldBe(["chess", "stars"], ignoreOrder: true);
        (await reader.ReadAsync(AboutMeKind.Interest, CancellationToken.None)).ShouldBeEmpty();
    }

    [TestCase("")]
    [TestCase("maps")]
    public async Task A_subject_of_an_earlier_version_does_not_come_back_once_changed_or_deleted(string value)
    {
        await AddSubjectsAsync("stars");

        await SaveAsync("hobby", value, await IdAsync("hobby", "stars"));

        (await ValuesAsync("hobby")).ShouldBe(value.Length == 0 ? [] : [value]);
    }

    [TestCase("")]
    [TestCase("go")]
    public async Task What_stood_in_both_earlier_fields_goes_with_the_one_shown(string value)
    {
        await SaveAsync("hobby", "chess");
        _time.Advance(TimeSpan.FromMinutes(1));
        await AddSubjectsAsync("Chess");

        await SaveAsync("hobby", value, await IdAsync("hobby", "chess"));

        (await ValuesAsync("hobby")).ShouldBe(value.Length == 0 ? [] : [value]);
    }

    [Test]
    public async Task Delete_all_takes_the_subjects_of_an_earlier_version_too()
    {
        await AddSubjectsAsync("stars");

        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ValuesAsync("hobby")).ShouldBeEmpty();
    }

    [Test]
    public async Task The_common_field_has_room_for_the_rows_of_both()
    {
        await AddSubjectsAsync([.. Enumerable.Range(0, AboutMeKinds.MaxRowsPerKind).Select(row => $"subject {row}")]);
        for (var row = 0; row < AboutMeKinds.MaxRowsPerKind; row++)
        {
            await SaveAsync("hobby", $"pastime {row}");
        }

        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "hobby", value = "one more" });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ValuesAsync("hobby")).Count.ShouldBe(AboutMeKinds.MaxHobbyRows);
    }

    [Test]
    public async Task A_pastime_that_stands_there_already_is_not_stored_again()
    {
        await SaveAsync("hobby", "chess");

        await SaveAsync("hobby", "Chess");

        (await ValuesAsync("hobby")).ShouldBe(["chess"]);
        using var scope = _source.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>().Set<OwnerAboutMe>().Count(row => row.Kind == "hobby").ShouldBe(1);
    }

    [Test]
    public async Task A_row_that_is_not_shown_takes_no_room()
    {
        await SaveAsync("hobby", "same");
        await AddSubjectsAsync(["Same", .. Enumerable.Range(2, AboutMeKinds.MaxHobbyRows - 2).Select(row => $"subject {row}")]);

        await SaveAsync("hobby", "the last one");

        (await ValuesAsync("hobby")).Count.ShouldBe(AboutMeKinds.MaxHobbyRows);
        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "hobby", value = "one more" });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_kind_takes_no_more_than_its_limit_of_rows()
    {
        for (var row = 0; row < AboutMeKinds.MaxRowsPerKind; row++)
        {
            await SaveAsync("child", "unknown");
        }

        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key = "child", value = "unknown" });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ValuesAsync("child")).Count.ShouldBe(AboutMeKinds.MaxRowsPerKind);
    }

    [Test]
    public async Task A_row_of_a_kind_a_newer_version_wrote_is_left_alone_and_not_shown()
    {
        using (var scope = _source.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>();
            context.Add(new OwnerAboutMe
            {
                Id = "later", Kind = "later", Value = "x", Origin = AboutMeOrigins.Owner, ChangedUtc = _time.GetUtcNow().UtcDateTime,
            });
            await context.SaveChangesAsync();
        }

        var kinds = await KindsAsync();

        kinds.Count.ShouldBe(AboutMeKinds.Shown.Count);
        kinds.ShouldAllBe(kind => kind.GetProperty("rows").GetArrayLength() == 0);
    }

    [Test]
    public async Task Delete_all_leaves_nothing()
    {
        await SaveAsync("callName", "Sam");
        await SaveAsync("hobby", "chess");

        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await KindsAsync()).ShouldAllBe(kind => kind.GetProperty("rows").GetArrayLength() == 0);
    }

    [TestCase("salutation", "x")]
    [TestCase("homeTown", "Example 1")]
    [TestCase("addressForm", "du")]
    [TestCase("birthYear", "2027")]
    public async Task What_is_not_allowed_is_refused_and_nothing_is_stored(string key, string value)
    {
        using var refused = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key, value });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await KindsAsync()).ShouldAllBe(kind => kind.GetProperty("rows").GetArrayLength() == 0);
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
        (await ValuesAsync("callName")).ShouldBe(["Sam"]);
    }

    [Test]
    public async Task Control_and_hidden_characters_are_stripped()
    {
        await SaveAsync("callName", "Sa\u0007m\u202E\u200B");
        await SaveAsync("other", "one\u0000\u001B\ntwo\u2066");

        (await ValuesAsync("callName")).ShouldBe(["Sam"]);
        (await ValuesAsync("other")).ShouldBe(["one two"]);
    }

    [Test]
    public async Task The_last_change_is_dated_and_deleting_counts_as_a_change()
    {
        (await ChangedAsync()).ShouldBeNull();

        await SaveAsync("hobby", "chess");
        var written = (await ChangedAsync()).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromHours(1));
        await SaveAsync("callName", "Sam");
        _time.Advance(TimeSpan.FromHours(1));
        await SaveAsync("callName", "");
        var newestRowGone = (await ChangedAsync()).ShouldNotBeNull();
        _time.Advance(TimeSpan.FromHours(1));
        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        newestRowGone.ShouldBe(written.AddHours(2));
        (await ChangedAsync()).ShouldBe(written.AddHours(3));
    }

    [Test]
    public async Task Deleting_what_is_not_there_is_no_change()
    {
        await SaveAsync("callName", "");
        using var deleted = await _owner.DeleteAsync(AboutMeRoutes.AboutMe);

        (await ChangedAsync()).ShouldBeNull();
    }

    // Straight into the table, as an earlier version wrote them.
    private async Task AddSubjectsAsync(params string[] values)
    {
        using var scope = _source.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AboutMeSourceTestDbContext>();
        context.AddRange(values.Select(value => new OwnerAboutMe
        {
            Id = Guid.NewGuid().ToString("N"), Kind = "interest", Value = value, Origin = AboutMeOrigins.Owner,
            ChangedUtc = _time.GetUtcNow().UtcDateTime,
        }));
        await context.SaveChangesAsync();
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

    private async Task<List<JsonElement>> KindsAsync() =>
        (await _owner.GetFromJsonAsync<JsonElement>(AboutMeRoutes.AboutMe)).GetProperty("kinds").EnumerateArray().ToList();

    private async Task<List<JsonElement>> RowsAsync(string key) =>
        (await KindsAsync()).Single(kind => kind.GetProperty("key").GetString() == key).GetProperty("rows").EnumerateArray().ToList();

    private async Task<List<string?>> ValuesAsync(string key) =>
        (await RowsAsync(key)).Select(row => row.GetProperty("value").GetString()).ToList();

    private async Task<string> IdAsync(string key, string value) =>
        (await RowsAsync(key)).Single(row => row.GetProperty("value").GetString() == value).GetProperty("id").GetString()!;

    private async Task SaveAsync(string key, string value, string? id = null)
    {
        using var saved = await _owner.PutAsJsonAsync(AboutMeRoutes.AboutMe, new { key, id, value });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
