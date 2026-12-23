// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Shared.Consent;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Speech settings and name list from the source through the link into a linked app with the speech area, and back.</summary>
[TestFixture]
[NonParallelizable]
public class AppLinkSpeechTests
{
    private readonly FakeSharedProviders _providers = new();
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
        _providers.Providers.Clear();
        _providers.Locked = false;
        _source = await AppLinkSourceHost.StartAsync<AppLinkSpeechSourceTestDbContext>(
            _providers, _logs, _time, configure: options => options.Speech.Enabled = true,
            services: services =>
            {
                services.AddSingleton<ICloudSpeechProviderSource>(new FakeCloudSpeechProviderSource(CloudSpeechModels.All[0].ProviderId) { Handler = new HttpClientHandler() });
                services.AddSingleton<ISharedProfileReader>(new FakeSharedProfile { Picture = TestPictures.Jpeg() });
            });
        _app = await AppLinkLinkedHost.StartAsync<AppLinkSpeechLinkedTestDbContext>(
            () => new SwitchableSourceHandler(_source.GetTestServer().CreateHandler()), _logs, _time,
            configure: options =>
            {
                options.Speech.Enabled = true;
                options.Profile.Enabled = true;
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkLinked(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonSpeech((_, _) => { });
            },
            services: services => services.AddSingleton<ICloudSpeechProviderSource>(
                new FakeCloudSpeechProviderSource(CloudSpeechModels.All[0].ProviderId) { Handler = new HttpClientHandler() }));
        _linked = _app.GetTestClient();
        _linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        _sourceOwner = _source.GetTestClient();
        _sourceOwner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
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
    public async Task The_speech_settings_and_names_follow_the_source_until_disconnected()
    {
        // Both test apps use one database, so the source saves first and the linked app's own row is written after it was read.
        await UseAsync(_source, async (SpeechSettingsService settings) =>
            await settings.UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, PauseMs = 900 }, CancellationToken.None));
        await ConnectAndApplyAsync();
        await UseAsync(_app, async (ISpeechSettingsRepository repository) =>
        {
            var found = await repository.FindAsync(CancellationToken.None);
            found!.SpeechPauseMs.ShouldBe(900);
            return true;
        });

        (await UseAsync(_app, (SpeechSettingsService settings) => settings.GetAsync(CancellationToken.None))).Managed.ShouldBeTrue();
        (await UseAsync(_app, (SpeechSettingsService settings) =>
                settings.UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None }, CancellationToken.None)))
            .ShouldBe(UpdateSpeechSettingsResult.ManagedElsewhere);

        using var disconnected = await _linked.DeleteAsync(AppLinkRoutes.Source);
        disconnected.EnsureSuccessStatusCode();

        (await UseAsync(_app, (SpeechSettingsService settings) => settings.GetAsync(CancellationToken.None))).Managed.ShouldBeFalse();
    }

    [Test]
    public async Task Reading_aloud_is_switched_here_while_the_voice_stays_the_sources()
    {
        await ConnectAndApplyAsync();
        using var before = await _linked.GetAsync(SpeechRoutes.Voice);
        var shared = await before.Content.ReadFromJsonAsync<JsonElement>();

        using var switched = await _linked.PutAsJsonAsync(SpeechRoutes.SpokenReplies, new { spokenReplies = false });

        switched.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var voice = await _linked.GetFromJsonAsync<JsonElement>(SpeechRoutes.Voice);
        voice.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        voice.GetProperty("replyVoice").GetString().ShouldBe(shared.GetProperty("replyVoice").GetString());
        using var refused = await _linked.PutAsJsonAsync(SpeechRoutes.Settings, new { engine = "None" });
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_cloud_service_of_the_source_waits_until_the_owner_agrees_in_this_app()
    {
        var cloud = CloudSpeechModels.All[0];
        await UseAsync(_source, async (SpeechSettingsService settings) =>
            await settings.UpdateAsync(
                new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = cloud.Id }, CancellationToken.None));
        await ConnectAndApplyAsync();
        // Both test apps use one database: without this the linked app's own row would already name the service.
        await UseAsync(_app, async (AppLinkSpeechLinkedTestDbContext context) =>
            await context.Database.ExecuteSqlRawAsync("TRUNCATE speech_setting"));

        var before = await _linked.GetFromJsonAsync<JsonElement>(SpeechRoutes.Settings);
        before.GetProperty("recognitionModel").GetString().ShouldBe(SpeechModelIds.Recognition);
        var question = before.GetProperty("cloudQuestions")[0];
        question.GetProperty("service").GetString().ShouldBe(cloud.ServiceName);
        question.GetProperty("host").GetString().ShouldBe("cloud.test");
        (await _linked.GetFromJsonAsync<JsonElement>(SpeechRoutes.Status)).GetProperty("cloudConsentNeeded").GetBoolean()
            .ShouldBeTrue();

        using var other = await _linked.PostAsJsonAsync(
            SpeechRoutes.CloudConsent, new { kind = SpeechCloudKinds.Recognition, service = "Other" });
        other.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using var agreed = await _linked.PostAsJsonAsync(SpeechRoutes.CloudConsent, question);
        agreed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await agreed.Content.ReadAsStringAsync());

        var after = await _linked.GetFromJsonAsync<JsonElement>(SpeechRoutes.Settings);
        after.GetProperty("recognitionModel").GetString().ShouldBe(cloud.Id);
        after.TryGetProperty("cloudQuestions", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Adopting_writes_the_shared_values_into_the_own_stores()
    {
        await UseAsync(_source, async (SpeechSettingsService settings) =>
            await settings.UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, PauseMs = 900 }, CancellationToken.None));
        await UseAsync(_source, async (SpeechGlossaryService glossary) =>
            await glossary.AddAsync(new SpeechGlossaryEntryInput { Term = "Ledger", Mishearings = ["led ger"] }, CancellationToken.None));
        await ConnectAndApplyAsync();
        // Both test apps use one database: the source's rows are removed, so only the held copy can bring the values back.
        await UseAsync(_app, async (AppLinkSpeechLinkedTestDbContext context) =>
            await context.Database.ExecuteSqlRawAsync("TRUNCATE speech_setting, speech_glossary_entry"));

        using var adopted = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceAdopt, new { providers = Array.Empty<object>() });

        adopted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await adopted.Content.ReadAsStringAsync());
        var speech = await UseAsync(_app, (SpeechSettingsService settings) => settings.GetAsync(CancellationToken.None));
        speech.Managed.ShouldBeFalse();
        speech.PauseMs.ShouldBe(900);
        var names = await UseAsync(_app, (ISpeechGlossaryRepository glossary) => glossary.ListAsync(CancellationToken.None));
        names.ShouldHaveSingleItem().Term.ShouldBe("Ledger");
        var profile = await UseAsync(_app, (IOwnerProfileStore store) => store.FindAsync(CancellationToken.None));
        profile!.Name.ShouldBe("Alex Example");
        profile.Picture.ShouldBe(TestPictures.Jpeg());
    }

    [Test]
    public async Task A_failure_after_the_copy_leaves_settings_names_profile_and_link_unchanged()
    {
        await UseAsync(_source, async (SpeechSettingsService settings) =>
            await settings.UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, PauseMs = 900 }, CancellationToken.None));
        await UseAsync(_source, async (SpeechGlossaryService glossary) =>
            await glossary.AddAsync(new SpeechGlossaryEntryInput { Term = "Ledger", Mishearings = ["led ger"] }, CancellationToken.None));
        await ConnectAndApplyAsync();
        await SqlAsync("TRUNCATE speech_setting, speech_glossary_entry");
        await SqlAsync(
            "CREATE OR REPLACE FUNCTION app_link_test_refuse() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$ LANGUAGE plpgsql");
        await SqlAsync("CREATE TRIGGER app_link_test_refuse BEFORE DELETE ON app_link_source FOR EACH ROW EXECUTE FUNCTION app_link_test_refuse()");
        try
        {
            try
            {
                using var adopted = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceAdopt, new { providers = Array.Empty<object>() });
                adopted.IsSuccessStatusCode.ShouldBeFalse();
            }
            catch (Exception exception) when (exception is not ShouldAssertException)
            {
                // The test server hands an unhandled failure to the caller.
            }

            (await CountAsync("speech_setting")).ShouldBe(0);
            (await CountAsync("speech_glossary_entry")).ShouldBe(0);
            (await CountAsync("owner_profile_setting")).ShouldBe(0);
            (await CountAsync("app_link_source")).ShouldBe(1);
            (await CountAsync("app_link_shared_section")).ShouldBeGreaterThan(0);
        }
        finally
        {
            await SqlAsync("DROP TRIGGER app_link_test_refuse ON app_link_source; DROP FUNCTION app_link_test_refuse();");
        }
    }

    [Test]
    public async Task Adopting_keeps_the_devices_own_switch_for_reading_aloud()
    {
        await UseAsync(_source, async (SpeechSettingsService settings) =>
            await settings.UpdateAsync(
                new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, SpokenReplies = true }, CancellationToken.None));
        await ConnectAndApplyAsync();
        await SqlAsync("TRUNCATE speech_setting");
        using var switched = await _linked.PutAsJsonAsync(SpeechRoutes.SpokenReplies, new { spokenReplies = false });
        switched.EnsureSuccessStatusCode();

        using var adopted = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceAdopt, new { providers = Array.Empty<object>() });

        adopted.IsSuccessStatusCode.ShouldBeTrue(await adopted.Content.ReadAsStringAsync());
        (await UseAsync(_app, (SpeechSettingsService settings) => settings.GetAsync(CancellationToken.None))).SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task A_code_offers_the_speech_sections()
    {
        await ConnectAndApplyAsync();

        var status = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Source);

        status.GetProperty("missingSections").GetArrayLength().ShouldBe(0);
        (await UseAsync(_app, (SpeechGlossaryService glossary) => glossary.GetAsync(CancellationToken.None))).Shared.ShouldNotBeNull();
    }

    private Task SqlAsync(string sql) =>
        UseAsync(_app, async (AppLinkSpeechLinkedTestDbContext context) => await context.Database.ExecuteSqlRawAsync(sql));

    private Task<int> CountAsync(string table) =>
        UseAsync(_app, (AppLinkSpeechLinkedTestDbContext context) =>
            context.Database.SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM {table}").SingleAsync());

    private static async Task<TResult> UseAsync<TService, TResult>(WebApplication app, Func<TService, Task<TResult>> use)
        where TService : notnull
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await use(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private async Task ConnectAndApplyAsync()
    {
        var list = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var offered = list.GetProperty("offeredSharedSections").EnumerateArray().Select(item => item.GetString()!);
        using var created = await _sourceOwner.PostAsJsonAsync(
            AppLinkRoutes.Codes, new { sections = new[] { AppLinkProtocol.AiProvidersSection }.Concat(offered).ToArray() });
        created.EnsureSuccessStatusCode();
        var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        using var connected = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        connected.StatusCode.ShouldBe(HttpStatusCode.OK);
        var preview = await _linked.GetFromJsonAsync<JsonElement>(AppLinkRoutes.SourcePreview);
        using var applied = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceApply, new { contentTag = preview.GetProperty("contentTag").GetString() });
        applied.EnsureSuccessStatusCode();
    }
}
