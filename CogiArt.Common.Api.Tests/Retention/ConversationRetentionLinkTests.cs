// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>A linked app takes the house's value and never shortens by itself.</summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionLinkTests
{
    private const string KeptRow = AppLinkLocalSections.ConversationRetention;

    private readonly FakeSharedProviders _providers = new();
    private readonly LogCapture _logs = new();
    private ManualTimeProvider _time = null!;
    private WebApplication _source = null!;
    private WebApplication _app = null!;
    private ConversationRetentionWire _wire = null!;
    private HttpClient _sourceOwner = null!;

    [SetUp]
    public async Task SetUp()
    {
        _providers.Providers.Clear();
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", "sk-test", models: [FakeSharedProviders.Model("gpt")]));
        await TestDatabase.ResetAsync();
        _logs.Clear();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        _source = await AppLinkSourceHost.StartAsync<ConversationRetentionSourceTestDbContext>(
            _providers, _logs, _time,
            configure: options => options.ConversationRetention.Enabled = true,
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonConversationRetention(
                    (route, _) => route.RequireScheme(TestOwnerAuthenticationHandler.SchemeName));
            });
        _sourceOwner = _source.GetTestClient();
        _sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        _app = await StartLinkedAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _sourceOwner.Dispose();
        await _app.DisposeAsync();
        await _source.DisposeAsync();
    }

    [Test]
    public async Task An_app_never_linked_keeps_92_days()
    {
        await LoadedAsync();

        (await FreshDaysAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_link_with_the_providers_only_takes_the_value_in_force_and_never_the_waiting_one()
    {
        await KeptAsync(365);

        await SetAtHouseAsync(30);

        (await FreshDaysAsync()).ShouldBe(365);
        (await StoredAsync()).ShouldBe(365);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(30);
        (await StoredAsync()).ShouldBe(30);
        await SetAtHouseAsync(365);
        (await FreshDaysAsync()).ShouldBe(365);
    }

    [Test]
    public async Task The_normal_check_brings_the_value()
    {
        await ConnectAsync();
        await SetAtHouseAsync(180);
        _time.Advance(TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds));

        using (var scope = _app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().RefreshAsync(CancellationToken.None);
        }

        Retention.Days.ShouldBe(180);
        (await StoredAsync()).ShouldBe(180);
    }

    [TestCase(365, 365)]
    [TestCase(5, 92)]
    public async Task Before_the_settings_are_taken_over_the_house_can_only_keep_longer(int atHouse, int expected)
    {
        await ConnectAsync(active: false);
        await SetAtHouseAsync(atHouse);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(expected);

        _time.Advance(TimeSpan.FromDays(2));

        (await FreshDaysAsync()).ShouldBe(expected);
    }

    [Test]
    public async Task A_new_link_shortens_only_once_it_answered_for_24_hours()
    {
        await SetAtHouseAsync(5);
        _time.Advance(TimeSpan.FromHours(24));
        await ConnectAsync();

        (await FreshDaysAsync()).ShouldBe(92);
        _time.Advance(TimeSpan.FromHours(23));
        (await FreshDaysAsync()).ShouldBe(92);
        _time.Advance(TimeSpan.FromHours(1));
        (await FreshDaysAsync()).ShouldBe(5);
        (await StoredAsync()).ShouldBe(5);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_new_link_to_a_house_about_to_shorten_does_not_shorten_within_a_day(bool keptAlready)
    {
        if (keptAlready)
        {
            await KeptAsync(365);
            await DisconnectAsync();
        }

        await SetAtHouseAsync(365);
        await SetAtHouseAsync(5);
        _time.Advance(TimeSpan.FromHours(23));
        await ConnectAsync();
        (await FreshDaysAsync()).ShouldBe(365);

        _time.Advance(TimeSpan.FromHours(1));

        (await FreshDaysAsync()).ShouldBe(365);
        _time.Advance(TimeSpan.FromHours(23));
        (await FreshDaysAsync()).ShouldBe(5);
    }

    [Test]
    public async Task After_the_owner_lengthened_a_silent_house_deletes_nothing_younger_than_365_days()
    {
        await KeptAsync(30);
        _wire.Instead = (_, _) => throw new HttpRequestException("unreachable");
        await SetAtHouseAsync(180);

        (await FreshDaysAsync()).ShouldBe(365);

        Retention.Days.ShouldBe(30);
        (await StoredAsync()).ShouldBe(30);
        _time.Advance(TimeSpan.FromDays(30));
        (await FreshDaysAsync()).ShouldBe(365);
    }

    private static IEnumerable<TestCaseData> BadAnswers()
    {
        static TestCaseData Plain(string name, HttpStatusCode status, int forRun, string body = "") =>
            new TestCaseData(new Func<Guid, byte[], byte[], HttpResponseMessage>(
                (_, _, _) => new HttpResponseMessage(status) { Content = new StringContent(body) }), forRun).SetArgDisplayNames(name);
        static TestCaseData Sealed(string name, string state, int forRun, string? content = null, string? section = null) =>
            new TestCaseData(new Func<Guid, byte[], byte[], HttpResponseMessage>((linkId, linkKey, number) => Seal(
                linkId, linkKey, number, section ?? AppLinkProtocol.ConversationRetentionSection,
                new AppLinkSharedAnswer
                {
                    State = state,
                    Content = content is null ? null : Encoding.UTF8.GetBytes(content),
                })), forRun).SetArgDisplayNames(name);

        yield return Plain("not found", HttpStatusCode.NotFound, 92);
        yield return Plain("bare refusal", HttpStatusCode.Unauthorized, 365);
        yield return Plain("server failure", HttpStatusCode.InternalServerError, 365);
        yield return Plain("damaged", HttpStatusCode.OK, 365, "no json");
        yield return Plain("empty object", HttpStatusCode.OK, 365, "{}");
        yield return Sealed("not offered", AppLinkAnswerStates.NotOffered, 92);
        yield return Sealed("not granted", AppLinkAnswerStates.NotGranted, 92);
        yield return Sealed("revoked", AppLinkAnswerStates.Revoked, 92);
        yield return Sealed("unchanged", AppLinkAnswerStates.Unchanged, 365);
        yield return Sealed("no content", AppLinkAnswerStates.Content, 365);
        yield return Sealed("content no json", AppLinkAnswerStates.Content, 365, "five");
        yield return Sealed("content null", AppLinkAnswerStates.Content, 365, "null");
        yield return Sealed("content empty", AppLinkAnswerStates.Content, 365, "{}");
        yield return Sealed("not in the list", AppLinkAnswerStates.Content, 365, "{\"days\":7}");
        yield return Sealed("zero", AppLinkAnswerStates.Content, 365, "{\"days\":0}");
        yield return Sealed("no number", AppLinkAnswerStates.Content, 365, "{\"days\":[5]}");
        yield return Sealed("unknown state", "something", 365, "{\"days\":5,\"chosen\":true}");
        yield return Sealed("shorter without the mark", AppLinkAnswerStates.Content, 30, "{\"days\":5}");
        yield return Sealed("shorter and not chosen", AppLinkAnswerStates.Content, 30, "{\"days\":5,\"chosen\":false}");
        yield return Sealed("mark that is no truth value", AppLinkAnswerStates.Content, 365, "{\"days\":5,\"chosen\":\"yes\"}");
        yield return Sealed("sealed for another section", AppLinkAnswerStates.Content, 365, "{\"days\":5,\"chosen\":true}", AppLinkProtocol.ProfileSection);
    }

    [TestCaseSource(nameof(BadAnswers))]
    public async Task A_bad_answer_changes_nothing_that_is_kept(Func<Guid, byte[], byte[], HttpResponseMessage> answer, int forRun)
    {
        await KeptAsync(30);
        var (linkId, linkKey) = await LinkAsync();
        _wire.Instead = (request, _) => Task.FromResult(answer(
            linkId, linkKey,
            Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single())));

        (await FreshDaysAsync()).ShouldBe(forRun);
        (await StoredAsync()).ShouldBe(30);
    }

    [Test]
    public async Task A_house_that_does_not_answer_is_given_up_after_3_seconds()
    {
        await KeptAsync(30);
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _wire.Instead = async (_, cancellationToken) =>
        {
            asked.SetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        };

        var fresh = FreshDaysAsync();
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(30));
        fresh.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(3));

        (await fresh.WaitAsync(TimeSpan.FromSeconds(30))).ShouldBe(365);
        Retention.Days.ShouldBe(30);
    }

    [Test]
    public async Task The_value_survives_a_disconnect_and_a_restart()
    {
        await KeptAsync(365);

        await DisconnectAsync();

        (await FreshDaysAsync()).ShouldBe(365);
        await _app.DisposeAsync();
        _app = await StartLinkedAsync();
        await LoadedAsync();
        Retention.Days.ShouldBe(365);
    }

    [TestCase(30, 92)]
    [TestCase(180, 180)]
    public async Task Without_a_link_the_kept_value_counts_and_at_least_92(int kept, int expected)
    {
        await KeptAsync(kept);

        await DisconnectAsync();

        (await FreshDaysAsync()).ShouldBe(expected);
        Retention.Days.ShouldBe(expected);
        (await StoredAsync()).ShouldBe(kept);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task An_owner_reset_and_a_way_back_keep_the_kept_value(bool wayBack)
    {
        await KeptAsync(365);
        await SqlAsync(
            $"INSERT INTO app_link_shared_section (section, state, content) VALUES ('{AppLinkLocalSections.SpeechCloudConsent}', 'Held', 'x')");

        await using (var context = new FullTestDbContext(
            new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options))
        {
            var reset = new OwnerReset<FullTestDbContext>(context);
            await (wayBack ? reset.ReturnFromHouseAsync(Now) : reset.ResetAsync(Now));
        }

        await _app.DisposeAsync();
        _app = await StartLinkedAsync();
        (await FreshDaysAsync()).ShouldBe(365);
        (await StoredAsync()).ShouldBe(365);
        using var scope = _app.Services.CreateScope();
        var sections = scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>();
        (await sections.ReadLocalAsync(AppLinkLocalSections.SpeechCloudConsent, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_time_of_a_link_in_preview_does_not_count_towards_the_24_hours()
    {
        await SetAtHouseAsync(30);
        _time.Advance(TimeSpan.FromHours(24));
        await ConnectAsync(active: false);
        (await FreshDaysAsync()).ShouldBe(92);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(92);

        await UseTheSettingsAsync();

        (await FreshDaysAsync()).ShouldBe(92);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(30);
    }

    [TestCase(92, true, 365)]
    [TestCase(365, false, 365)]
    [TestCase(180, false, null)]
    public async Task A_row_that_cannot_be_read_deletes_at_most_by_365(int atHouse, bool silent, int? expected)
    {
        await _app.DisposeAsync();
        var database = new TableRefusingInterceptor(AppLinkTables.SharedSection) { Repaired = true };
        _app = await StartLinkedAsync(database);
        await ConnectAsync();
        await SetAtHouseAsync(atHouse);
        if (silent)
        {
            _wire.Instead = (_, _) => throw new HttpRequestException("unreachable");
        }

        database.Repaired = false;
        using var holder = ActivatorUtilities.CreateInstance<ConversationRetention>(_app.Services);
        var cutoff = await holder.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None);

        cutoff.ShouldBe(expected is { } days ? Now.AddDays(-days) : null);
        holder.Days.ShouldBe(silent ? null : expected);
    }

    [Test]
    public async Task While_the_kept_value_cannot_be_read_nothing_is_expired()
    {
        await _app.DisposeAsync();
        var database = new TableRefusingInterceptor(AppLinkTables.SharedSection);
        _app = await StartLinkedAsync(database);

        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBeNull();

        Retention.Days.ShouldBeNull();
        Retention.ExpiredAtOrBefore(Now).ShouldBeNull();
    }

    [Test]
    public async Task The_kept_value_is_read_again_every_30_seconds_until_it_succeeds()
    {
        await _app.DisposeAsync();
        var database = new TableRefusingInterceptor(AppLinkTables.SharedSection);
        _app = await StartLinkedAsync(database);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Retention.Days.ShouldBeNull();

        database.Repaired = true;
        for (var attempt = 0; attempt < 100 && Retention.Days is null; attempt++)
        {
            _time.Advance(TimeSpan.FromSeconds(30));
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        Retention.Days.ShouldBe(92);
    }

    [Test]
    public async Task A_damaged_kept_row_heals_and_a_confirmed_shorter_value_counts_24_hours_later()
    {
        await _app.DisposeAsync();
        await SqlAsync($"INSERT INTO app_link_shared_section (section, state, content) VALUES ('{KeptRow}', 'Held', 'seven')");
        _app = await StartLinkedAsync();
        await SetAtHouseAsync(92);
        await ConnectAsync();

        (await FreshDaysAsync()).ShouldBe(365);
        (await StoredAsync()).ShouldBe(365);

        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(92);
        (await StoredAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_house_that_lost_its_row_does_not_shorten()
    {
        await KeptAsync(365);

        await LoseTheHouseRowAsync();

        _time.Advance(TimeSpan.FromDays(2));
        (await FreshDaysAsync()).ShouldBe(365);
        (await StoredAsync()).ShouldBe(365);
    }

    [Test]
    public async Task A_house_without_a_choice_may_keep_longer()
    {
        await KeptAsync(30);

        await LoseTheHouseRowAsync();

        (await FreshDaysAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_link_replaced_during_the_question_counts_as_silence()
    {
        await KeptAsync(30);
        _wire.Before = () => SqlAsync($"UPDATE app_link_source SET link_id = '{Guid.NewGuid()}'");

        (await FreshDaysAsync()).ShouldBe(365);

        (await StoredAsync()).ShouldBe(30);
    }

    [Test]
    public async Task A_longer_value_counts_although_it_cannot_be_stored()
    {
        var database = await RestartWithFailingWritesAsync();
        await ConnectAsync();
        (await FreshDaysAsync()).ShouldBe(92);
        await SetAtHouseAsync(365);
        database.Fragment = SectionLock;

        (await FreshDaysAsync()).ShouldBe(365);

        database.Failed.ShouldBeGreaterThan(0);
        Retention.Days.ShouldBe(365);
        (await StoredAsync()).ShouldBe(92);
        // What is held counts, not the shorter row: a value nobody chose does not take it away.
        database.Fragment = null;
        await LoseTheHouseRowAsync();
        (await FreshDaysAsync()).ShouldBe(365);
        (await StoredAsync()).ShouldBe(365);
    }

    [Test]
    public async Task A_shorter_value_counts_only_once_it_is_stored()
    {
        var database = await RestartWithFailingWritesAsync();
        await KeptAsync(365);
        await SetAtHouseAsync(30);
        database.Fragment = SectionLock;
        _time.Advance(TimeSpan.FromHours(24));

        (await FreshDaysAsync()).ShouldBe(365);

        database.Failed.ShouldBeGreaterThan(0);
        (await StoredAsync()).ShouldBe(365);
        database.Fragment = null;
        (await FreshDaysAsync()).ShouldBe(30);
    }

    [Test]
    public async Task A_second_holder_of_the_same_row_takes_up_what_the_first_stored()
    {
        await ConnectAsync();
        using var second = ActivatorUtilities.CreateInstance<ConversationRetention>(_app.Services);
        await second.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None);
        second.Days.ShouldBe(92);
        await SetAtHouseAsync(365);
        (await FreshDaysAsync()).ShouldBe(365);
        _wire.Instead = (_, _) => throw new HttpRequestException("unreachable");

        await second.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None);

        second.Days.ShouldBe(365);
    }

    private const string SectionLock = "app_link_shared_section:";

    private async Task<FailingCommandInterceptor> RestartWithFailingWritesAsync()
    {
        await _app.DisposeAsync();
        var database = new FailingCommandInterceptor();
        _app = await StartLinkedAsync(database);
        return database;
    }

    private async Task DisconnectAsync()
    {
        using var scope = _app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().DisconnectAsync(CancellationToken.None);
    }

    private Task LoseTheHouseRowAsync() => SqlAsync("DELETE FROM owner_conversation_retention");

    [Test]
    public void A_linked_app_cannot_switch_the_area_on() =>
        Should.Throw<OptionsValidationException>(() => AppLinkLinkedHost.StartAsync(
                source: null, _logs, _time, options => options.ConversationRetention.Enabled = true).GetAwaiter().GetResult())
            .Message.ShouldContain(KcConversationRetentionOptions.LinkedMessage);

    private IConversationRetention Retention => _app.Services.GetRequiredService<IConversationRetention>();

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private Task<WebApplication> StartLinkedAsync(IInterceptor? database = null) =>
        AppLinkLinkedHost.StartAsync(
            () => _wire = new ConversationRetentionWire(_source.GetTestServer().CreateHandler()), _logs, _time,
            services: services =>
            {
                if (database is not null)
                {
                    services.ConfigureDbContext<AppLinkLinkedTestDbContext>(options => options.AddInterceptors(database));
                }
            });

    private async Task<int?> FreshDaysAsync()
    {
        var cutoff = await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None);
        return cutoff is null ? null : (int)Math.Round((Now - cutoff.Value).TotalDays);
    }

    private async Task LoadedAsync()
    {
        for (var attempt = 0; attempt < 200 && Retention.Days is null; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    // The link answers from the start, so a value set now is older than a day once it counts.
    private async Task KeptAsync(int days)
    {
        await ConnectAsync();
        (await FreshDaysAsync()).ShouldBe(92);
        await SetAtHouseAsync(days);
        if (days < 92)
        {
            _time.Advance(TimeSpan.FromHours(24));
        }

        (await FreshDaysAsync()).ShouldBe(days);
    }

    private async Task ConnectAsync(bool active = true)
    {
        using var created = await _sourceOwner.PostAsync(AppLinkRoutes.Codes, null);
        var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        using var linked = _app.GetTestClient();
        linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var response = await linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        if (!active)
        {
            return;
        }

        await UseTheSettingsAsync();
    }

    // The owner's "use these".
    private async Task UseTheSettingsAsync()
    {
        using var linked = _app.GetTestClient();
        linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        var preview = await linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.SourcePreview);
        using var applied = await linked.PostAsJsonAsync(
            AppLinkRoutes.SourceApply, new { contentTag = preview.GetProperty("contentTag").GetString() });
        applied.StatusCode.ShouldBe(HttpStatusCode.OK, await applied.Content.ReadAsStringAsync());
    }

    private async Task SetAtHouseAsync(int days)
    {
        using var response = await _sourceOwner.PutAsJsonAsync(ConversationRetentionRoutes.Retention, new { days });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<(Guid LinkId, byte[] LinkKey)> LinkAsync()
    {
        using var scope = _app.Services.CreateScope();
        var source = await scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>().Set<AppLinkSource>()
            .AsNoTracking().SingleAsync();
        return (source.LinkId,
            _app.Services.GetRequiredService<AppLinkSecretProtector>().Unprotect(source.ProtectedLinkKey)!);
    }

    private static HttpResponseMessage Seal(Guid linkId, byte[] linkKey, byte[] number, string section, AppLinkSharedAnswer answer)
    {
        var sealedAnswer = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(linkKey, number), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.SectionData(linkId, section, number));
        return new HttpResponseMessage { Content = JsonContent.Create(AppLinkSealedResponse.From(sealedAnswer), options: AppLinkJson.Options) };
    }

    private async Task<int> StoredAsync()
    {
        using var scope = _app.Services.CreateScope();
        var content = await scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>()
            .ReadLocalAsync(KeptRow, CancellationToken.None);
        return ConversationRetentionKeptContent.Read(content.ShouldNotBeNull()).ShouldNotBeNull().Days;
    }

    private async Task SqlAsync(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
