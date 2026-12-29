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
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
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
        await ConnectAsync();
        await SetAtHouseAsync(365);
        (await FreshDaysAsync()).ShouldBe(365);

        await SetAtHouseAsync(30);

        (await FreshDaysAsync()).ShouldBe(365);
        (await KeptAsync()).ShouldBe("{\"days\":365,\"chosen\":true}");
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(30);
    }

    [Test]
    public async Task The_fresh_answer_wins_over_a_stored_shorter_value()
    {
        await ConnectAsync();
        await SetAtHouseAsync(5);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(5);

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
        (await KeptAsync()).ShouldBe("{\"days\":180,\"chosen\":true}");
    }

    [TestCase(365, 365)]
    [TestCase(5, 92)]
    public async Task Before_the_settings_are_taken_over_the_house_can_only_keep_longer(int atHouse, int expected)
    {
        await ConnectAsync(active: false);
        await SetAtHouseAsync(atHouse);
        _time.Advance(TimeSpan.FromHours(24));

        (await FreshDaysAsync()).ShouldBe(expected);
    }

    private static IEnumerable<TestCaseData> BadAnswers()
    {
        static TestCaseData Plain(string name, HttpStatusCode status, string body = "") =>
            new TestCaseData(new Func<Guid, byte[], byte[], HttpResponseMessage>(
                (_, _, _) => new HttpResponseMessage(status) { Content = new StringContent(body) })).SetArgDisplayNames(name);
        static TestCaseData Sealed(string name, string state, string? content = null, string? section = null) =>
            new TestCaseData(new Func<Guid, byte[], byte[], HttpResponseMessage>((linkId, linkKey, number) => Seal(
                linkId, linkKey, number, section ?? AppLinkProtocol.ConversationRetentionSection,
                new AppLinkSharedAnswer
                {
                    State = state,
                    Content = content is null ? null : Encoding.UTF8.GetBytes(content),
                }))).SetArgDisplayNames(name);

        yield return Plain("not found", HttpStatusCode.NotFound);
        yield return Plain("bare refusal", HttpStatusCode.Unauthorized);
        yield return Plain("server failure", HttpStatusCode.InternalServerError);
        yield return Plain("damaged", HttpStatusCode.OK, "no json");
        yield return Plain("empty object", HttpStatusCode.OK, "{}");
        yield return Sealed("not offered", AppLinkAnswerStates.NotOffered);
        yield return Sealed("not granted", AppLinkAnswerStates.NotGranted);
        yield return Sealed("revoked", AppLinkAnswerStates.Revoked);
        yield return Sealed("unchanged", AppLinkAnswerStates.Unchanged);
        yield return Sealed("no content", AppLinkAnswerStates.Content);
        yield return Sealed("content no json", AppLinkAnswerStates.Content, "five");
        yield return Sealed("content null", AppLinkAnswerStates.Content, "null");
        yield return Sealed("content empty", AppLinkAnswerStates.Content, "{}");
        yield return Sealed("not in the list", AppLinkAnswerStates.Content, "{\"days\":7}");
        yield return Sealed("zero", AppLinkAnswerStates.Content, "{\"days\":0}");
        yield return Sealed("no number", AppLinkAnswerStates.Content, "{\"days\":[5]}");
        yield return Sealed("unknown state", "something", "{\"days\":5,\"chosen\":true}");
        yield return Sealed("shorter without the mark", AppLinkAnswerStates.Content, "{\"days\":5}");
        yield return Sealed("shorter and not chosen", AppLinkAnswerStates.Content, "{\"days\":5,\"chosen\":false}");
        yield return Sealed("mark that is no truth value", AppLinkAnswerStates.Content, "{\"days\":5,\"chosen\":\"yes\"}");
        yield return Sealed("sealed for another section", AppLinkAnswerStates.Content, "{\"days\":5,\"chosen\":true}", AppLinkProtocol.ProfileSection);
    }

    [TestCaseSource(nameof(BadAnswers))]
    public async Task A_bad_answer_keeps_the_last_value(Func<Guid, byte[], byte[], HttpResponseMessage> answer)
    {
        await KeptAt365Async();
        var (linkId, linkKey) = await LinkAsync();
        _wire.Instead = (request, _) => Task.FromResult(answer(
            linkId, linkKey,
            Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single())));

        (await FreshDaysAsync()).ShouldBe(365);
        (await KeptAsync()).ShouldBe("{\"days\":365,\"chosen\":true}");
    }

    [Test]
    public async Task An_unreachable_house_keeps_the_last_value()
    {
        await KeptAt365Async();
        _wire.Instead = (_, _) => throw new HttpRequestException("unreachable");

        (await FreshDaysAsync()).ShouldBe(365);
        (await KeptAsync()).ShouldBe("{\"days\":365,\"chosen\":true}");
    }

    [Test]
    public async Task A_house_that_does_not_answer_is_given_up_after_3_seconds()
    {
        await KeptAt365Async();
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
    }

    [Test]
    public async Task The_value_survives_a_disconnect_and_a_restart()
    {
        await KeptAt365Async();

        using (var scope = _app.Services.CreateScope())
        {
            (await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().DisconnectAsync(CancellationToken.None))
                .ShouldNotBeNull();
        }

        (await FreshDaysAsync()).ShouldBe(365);
        await _app.DisposeAsync();
        _app = await StartLinkedAsync();
        await LoadedAsync();
        Retention.Days.ShouldBe(365);
    }

    [Test]
    public async Task While_the_kept_value_cannot_be_read_nothing_is_expired()
    {
        await _app.DisposeAsync();
        var database = new TableRefusingInterceptor(AppLinkTables.SharedSection);
        _app = await StartLinkedAsync(database);

        await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None);

        Retention.Days.ShouldBeNull();
        Retention.ExpiredAtOrBefore(Now).ShouldBeNull();
        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_kept_row_outside_the_list_expires_nothing_until_the_house_answers()
    {
        await _app.DisposeAsync();
        await SqlAsync($"INSERT INTO app_link_shared_section (section, state, content) VALUES ('{KeptRow}', 'Held', 'seven')");
        _app = await StartLinkedAsync();

        (await Retention.ExpiredAtOrBeforeFreshAsync(Now, CancellationToken.None)).ShouldBeNull();

        await ConnectAsync();
        (await FreshDaysAsync()).ShouldBeNull();
        await SetAtHouseAsync(92);
        (await FreshDaysAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_house_that_lost_its_row_does_not_shorten()
    {
        await KeptAt365Async();

        await LoseTheHouseRowAsync();

        (await FreshDaysAsync()).ShouldBe(365);
        (await KeptAsync()).ShouldBe("{\"days\":365,\"chosen\":true}");
    }

    [Test]
    public async Task A_house_without_a_choice_may_keep_longer()
    {
        await ConnectAsync();
        await SetAtHouseAsync(30);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(30);

        await LoseTheHouseRowAsync();

        (await FreshDaysAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_chosen_92_shortens_a_kept_365()
    {
        await KeptAt365Async();
        await LoseTheHouseRowAsync();

        await SetAtHouseAsync(92);

        (await FreshDaysAsync()).ShouldBe(92);
    }

    [Test]
    public async Task A_shorter_value_waiting_in_a_house_without_a_choice_does_not_shorten_before_it_counts()
    {
        await KeptAt365Async();
        await LoseTheHouseRowAsync();
        await SetAtHouseAsync(30);

        (await FreshDaysAsync()).ShouldBe(365);
        using (var takeBack = await _sourceOwner.DeleteAsync(ConversationRetentionRoutes.Pending))
        {
            takeBack.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await FreshDaysAsync()).ShouldBe(365);
        await SetAtHouseAsync(30);
        _time.Advance(TimeSpan.FromHours(24));
        (await FreshDaysAsync()).ShouldBe(30);
    }

    private Task LoseTheHouseRowAsync() => SqlAsync("DELETE FROM owner_conversation_retention");

    [Test]
    public void A_linked_app_cannot_switch_the_area_on() =>
        Should.Throw<OptionsValidationException>(() => AppLinkLinkedHost.StartAsync(
                source: null, _logs, _time, options => options.ConversationRetention.Enabled = true).GetAwaiter().GetResult())
            .Message.ShouldContain(KcConversationRetentionOptions.LinkedMessage);

    private IConversationRetention Retention => _app.Services.GetRequiredService<IConversationRetention>();

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private Task<WebApplication> StartLinkedAsync(TableRefusingInterceptor? database = null) =>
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

    private async Task KeptAt365Async()
    {
        await ConnectAsync();
        await SetAtHouseAsync(365);
        (await FreshDaysAsync()).ShouldBe(365);
    }

    private async Task ConnectAsync(bool active = true)
    {
        using var created = await _sourceOwner.PostAsync(AppLinkRoutes.Codes, null);
        var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        using var linked = _app.GetTestClient();
        linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var response = await linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        // Stands for the owner's "use these", which is not under test here.
        if (active)
        {
            await SqlAsync("UPDATE app_link_source SET state = 'Active'");
        }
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

    private async Task<string?> KeptAsync()
    {
        using var scope = _app.Services.CreateScope();
        var content = await scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>()
            .ReadLocalAsync(KeptRow, CancellationToken.None);
        return content is null ? null : Encoding.UTF8.GetString(content);
    }

    private async Task SqlAsync(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
