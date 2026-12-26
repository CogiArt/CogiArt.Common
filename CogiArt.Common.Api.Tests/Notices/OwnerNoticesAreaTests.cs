// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>The optional area that keeps the owner's security notices until they were seen.</summary>
[TestFixture]
[NonParallelizable]
public class OwnerNoticesAreaTests
{
    private const string Route = "/api/session/notices";
    private const string SeenRoute = Route + "/seen";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _app = Build<OwnerNoticesTestDbContext>(enabled: true);
        _app.MapCogiArtCommonOwnerNotices((_, _) => { });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public void Every_writing_route_states_its_kind() =>
        KcWriteKinds.Unclassified(_app.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();

    [Test]
    public async Task A_notice_the_library_tells_is_shown_until_it_was_seen()
    {
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
                .TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AiAddressChanged, "Example AI")).ShouldBeTrue();
        }

        var notice = (await ReadAsync()).GetProperty("notices").EnumerateArray().ShouldHaveSingleItem();
        notice.GetProperty("kind").GetString().ShouldBe(nameof(OwnerSecurityNoticeKind.AiAddressChanged));
        notice.GetProperty("name").GetString().ShouldBe("Example AI");
        notice.GetProperty("occurredUtc").GetDateTime().Kind.ShouldBe(DateTimeKind.Utc);

        await SeenAsync(notice.GetProperty("id").GetGuid());

        (await NamesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task With_frame_origins_a_notice_is_read_everywhere_and_marked_as_seen_on_the_own_page()
    {
        const string frame = "http://localhost:5600";
        await using var app = Build<OwnerNoticesTestDbContext>(
            enabled: true, services => services.Configure<CogiArtCommonOptions>(options => options.Hosting.FrameOrigins = [frame]));
        app.MapCogiArtCommonOwnerNotices((_, _) => { });
        await app.StartAsync();
        using var framed = app.GetTestClient();
        framed.DefaultRequestHeaders.Add(HeaderNames.Origin, frame);
        using var own = app.GetTestClient();
        own.DefaultRequestHeaders.Add(HeaderNames.Origin, "http://localhost");
        var id = Guid.NewGuid();
        await TellAsync(id, "Example");

        using var elsewhere = await framed.PostAsJsonAsync(SeenRoute, new { ids = new[] { id } });
        elsewhere.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        elsewhere.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        Names(await framed.GetFromJsonAsync<JsonElement>(Route)).ShouldBe(["Example"]);

        (await own.PostAsJsonAsync(SeenRoute, new { ids = new[] { id } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NamesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_same_id_is_told_once_also_after_it_was_seen()
    {
        var id = Guid.NewGuid();
        await TellAsync(id, "One");
        await TellAsync(id, "Two");

        (await NamesAsync()).ShouldBe(["One"]);
        await SeenAsync(id);
        await TellAsync(id, "One");

        (await NamesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Many_notices_are_shown_as_the_newest_five_and_the_number_of_the_others()
    {
        var start = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        for (var number = 1; number <= 7; number++)
        {
            await TellAsync(Guid.NewGuid(), $"App {number}", start.AddHours(number));
        }

        var first = await ReadAsync();
        Names(first).ShouldBe(["App 7", "App 6", "App 5", "App 4", "App 3"]);
        first.GetProperty("further").GetInt32().ShouldBe(2);
        first.GetProperty("oldestUtc").GetDateTime().ShouldBe(start.AddHours(1));

        await SeenAsync([.. first.GetProperty("notices").EnumerateArray().Select(notice => notice.GetProperty("id").GetGuid())]);

        var second = await ReadAsync();
        Names(second).ShouldBe(["App 2", "App 1"]);
        second.GetProperty("further").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task A_repeated_notice_renews_the_open_one_and_marking_the_older_does_not_close_it()
    {
        var start = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        var older = Guid.NewGuid();
        await TellAsync(older, "Example AI", start);
        await TellAsync(Guid.NewGuid(), "Example AI", start.AddHours(1));
        (await NamesAsync()).ShouldBe(["Example AI"]);

        await SeenAsync(older);

        var open = (await ReadAsync()).GetProperty("notices").EnumerateArray().ShouldHaveSingleItem();
        open.GetProperty("occurredUtc").GetDateTime().ShouldBe(start.AddHours(1));
        await SeenAsync(open.GetProperty("id").GetGuid());
        await TellAsync(older, "Example AI", start);
        (await NamesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_same_name_of_another_kind_and_one_told_after_it_was_seen_are_notices_of_their_own()
    {
        await TellAsync(Guid.NewGuid(), "Example");
        await TellAsync(Guid.NewGuid(), "Example", kind: OwnerSecurityNoticeKind.AiAddressChanged);
        (await NamesAsync()).Count.ShouldBe(2);

        await SeenAsync([.. (await ReadAsync()).GetProperty("notices").EnumerateArray().Select(notice => notice.GetProperty("id").GetGuid())]);
        await TellAsync(Guid.NewGuid(), "Example");

        (await NamesAsync()).ShouldBe(["Example"]);
    }

    [Test]
    public async Task Ever_new_names_renew_the_newest_open_one_of_the_kind_once_ten_are_open()
    {
        var start = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        await TellAsync(Guid.NewGuid(), "Other", start, OwnerSecurityNoticeKind.HouseLinkEnded);
        for (var number = 1; number <= 250; number++)
        {
            await TellAsync(Guid.NewGuid(), $"Name {number}", start.AddMinutes(number));
        }

        await using var scope = _app.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<OwnerNoticesTestDbContext>().Set<OwnerNotice>().ToListAsync();
        rows.Where(notice => notice.SeenUtc is null).OrderBy(notice => notice.OccurredUtc).Select(notice => notice.Name)
            .ShouldBe(["Other", .. Enumerable.Range(1, 9).Select(number => $"Name {number}"), "Name 250"]);
        rows.Count.ShouldBe(200);
    }

    [Test]
    public async Task Above_the_limit_the_oldest_seen_ones_go_and_an_unseen_one_never()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OwnerNoticesTestDbContext>();
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO owner_notice (id, kind, name, occurred_utc, seen_utc)
            SELECT gen_random_uuid(), 0, 'seen ' || n, now() - interval '1 day' + n * interval '1 minute', now() FROM generate_series(1, 250) n
            UNION ALL
            SELECT gen_random_uuid(), 0, 'open ' || n, now() - interval '9 days' + n * interval '1 minute', NULL FROM generate_series(1, 5) n;
            """);

        await TellAsync(Guid.NewGuid(), "New");

        var names = await context.Set<OwnerNotice>().Select(notice => notice.Name).ToListAsync();
        names.Count.ShouldBe(200);
        names.Count(name => name.StartsWith("open", StringComparison.Ordinal)).ShouldBe(5);
        names.ShouldContain("New");
        names.ShouldNotContain("seen 56");
        names.ShouldContain("seen 57");
    }

    [Test]
    public async Task A_name_the_database_cannot_hold_or_that_turns_the_text_round_does_not_lose_the_notice()
    {
        await TellAsync(Guid.NewGuid(), "A\0B\u202eC\ud800" + new string('x', 500));

        var name = (await NamesAsync()).ShouldHaveSingleItem().ShouldNotBeNull();
        name.ShouldStartWith("ABC\ufffdxxx");
        name.Length.ShouldBe(OwnerNotice.NameLength);
    }

    [Test]
    public async Task A_list_that_is_missing_or_longer_than_a_page_shows_is_refused()
    {
        (await _client.PostAsJsonAsync(SeenRoute, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync(SeenRoute, new { ids = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()) }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public void A_restricted_session_reads_and_marks_nothing()
    {
        var routes = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(OwnerNoticeRoutes.Notices, StringComparison.Ordinal)).ToList();

        routes.Count.ShouldBe(2);
        routes.ShouldAllBe(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryGateMetadata>() != null);
        routes.Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is not null)
            .ShouldHaveSingleItem().RoutePattern.RawText.ShouldBe(OwnerNoticeRoutes.Notices);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task An_app_with_its_own_way_of_telling_does_not_start_with_both(bool registeredBefore)
    {
        await using var app = Build<OwnerNoticesTestDbContext>(
            enabled: true, services => services.AddSingleton<IOwnerSecurityNotices>(new FakeSecurityNotices()), registeredBefore);

        (await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync()))
            .Failures.ShouldContain(KcOwnerNoticesOptions.OwnImplementationMessage);
    }

    [Test]
    public async Task Off_by_default_an_app_keeps_its_own_way_of_telling_or_none()
    {
        var own = new FakeSecurityNotices();
        await using var withOwn = Build<PreferencesOnlyTestDbContext>(enabled: false, services => services.AddSingleton<IOwnerSecurityNotices>(own));
        await withOwn.StartAsync();
        await using var without = Build<PreferencesOnlyTestDbContext>(enabled: false);
        await without.StartAsync();

        withOwn.Services.GetService<IOwnerSecurityNotices>().ShouldBeSameAs(own);
        without.Services.GetService<IOwnerSecurityNotices>().ShouldBeNull();
        Should.Throw<InvalidOperationException>(() => without.MapCogiArtCommonOwnerNotices((_, _) => { }))
            .Message.ShouldBe(KcOwnerNoticesOptions.NotEnabledMessage);
    }

    [Test]
    public async Task The_switch_and_the_table_have_to_agree()
    {
        await using var withoutTable = Build<PreferencesOnlyTestDbContext>(enabled: true);
        (await Should.ThrowAsync<InvalidOperationException>(() => withoutTable.StartAsync()))
            .Message.ShouldBe(CogiArtCommonModelCheck.OwnerNoticesWithoutTablesMessage);

        await using var withoutSwitch = Build<OwnerNoticesTestDbContext>(enabled: false);
        (await Should.ThrowAsync<InvalidOperationException>(() => withoutSwitch.StartAsync()))
            .Message.ShouldBe(CogiArtCommonModelCheck.OwnerNoticesTablesWithoutAreaMessage);
    }

    private static WebApplication Build<TContext>(
        bool enabled, Action<IServiceCollection>? services = null, bool registeredBefore = true)
        where TContext : DbContext
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<TContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        if (registeredBefore)
        {
            services?.Invoke(builder.Services);
        }

        builder.Services.AddCogiArtCommon<TContext>(options =>
        {
            options.Speech.Enabled = false;
            options.OwnerNotices.Enabled = enabled;
        });
        if (!registeredBefore)
        {
            services?.Invoke(builder.Services);
        }

        return builder.Build();
    }

    private static List<string?> Names(JsonElement answer) =>
        [.. answer.GetProperty("notices").EnumerateArray().Select(notice => notice.GetProperty("name").GetString())];

    private Task<JsonElement> ReadAsync() => _client.GetFromJsonAsync<JsonElement>(Route);

    private async Task<List<string?>> NamesAsync() => Names(await ReadAsync());

    private async Task SeenAsync(params Guid[] ids) =>
        (await _client.PostAsJsonAsync(SeenRoute, new { ids })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task TellAsync(Guid id, string name, DateTime? occurredUtc = null, OwnerSecurityNoticeKind kind = OwnerSecurityNoticeKind.AppConnected)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOwnerSecurityNotices>()
            .NoticeAsync(id, kind, name, occurredUtc ?? DateTime.UtcNow);
    }
}
