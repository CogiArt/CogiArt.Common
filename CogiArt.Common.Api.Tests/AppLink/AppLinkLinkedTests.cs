// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.AppLink.Sections;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The linked app against a real source app; the two hosts share the test database but no table.</summary>
[TestFixture]
[NonParallelizable]
public class AppLinkLinkedTests
{
    private const string ApiKey = "sk-test-shared-0123456789";
    private const string LocalKey = "sk-test-local-9876543210";
    private const string LocalAddress = "https://own.example.com/v1/";

    private readonly FakeSharedProviders _providers = new();
    private ISignInEventRepository _signInLog = null!;
    private const string OwnModel = "home-model";
    private const string OfferedProvider = "openai name";
    private const string OfferedHost = "openai.example.com";

    private readonly LogCapture _logs = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly List<string> _answers = [];
    private readonly RunSqlBeforeSaveInterceptor _ownerInput = new();
    private readonly SourceSaveInterceptor _linkSave = new();
    private WebApplication _source = null!;
    private WebApplication _app = null!;
    private SwitchableSourceHandler _wire = null!;
    private HttpClient _linked = null!;
    private HttpClient _sourceOwner = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _answers.Clear();
        _logs.Clear();
        _providers.Providers.Clear();
        _providers.Locked = false;
        Share("openai", ApiKey, "gpt", "gpt-mini");
        _providers.DefaultModelId = "gpt";
        _source = await AppLinkSourceHost.StartAsync(_providers, _logs, _time);
        _ownerInput.Sql = null;
        _signInLog = Substitute.For<ISignInEventRepository>();
        _app = await AppLinkLinkedHost.StartAsync(
            () => _wire = new SwitchableSourceHandler(_source.GetTestServer().CreateHandler()), _logs, _time,
            services: services =>
            {
                services.ConfigureDbContext<AppLinkLinkedTestDbContext>(options => options.AddInterceptors(_ownerInput, _linkSave));
                services.AddSingleton(new SignInEventRecorder(_signInLog, _time, NullLogger<SignInEventRecorder>.Instance));
            });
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
    public async Task The_preview_stores_no_provider_and_use_these_takes_them_over()
    {
        await ConnectAsync();

        var preview = await PreviewAsync();

        (await ProvidersAsync()).ShouldBeEmpty();
        preview.Notes.Providers.ShouldHaveSingleItem().Kind.ShouldBe(AppLinkEntryKind.Shared);
        await ApplyAsync(preview.ContentTag);

        var provider = (await ProvidersAsync()).ShouldHaveSingleItem();
        provider.IsShared.ShouldBeTrue();
        provider.IsEnabled.ShouldBeTrue();
        provider.ProtectedApiKey.ShouldNotBeNull().ShouldNotContain(ApiKey);
        Unprotect(provider).ShouldBe(ApiKey);
        var models = await ModelsAsync();
        models.Select(model => model.ModelId).ShouldBe(["gpt", "gpt-mini"], ignoreOrder: true);
        models.Single(model => model.IsDefault).ModelId.ShouldBe("gpt");
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
    }

    [Test]
    public async Task A_task_choice_survives_an_update_and_a_dropped_model_is_switched_off()
    {
        await ConnectAndApplyAsync();
        var chosen = (await ModelsAsync()).Single(model => model.ModelId == "gpt-mini").Id;
        await InScopeAsync(async context =>
        {
            context.Add(new LlmTaskModel { TaskKey = "writing", ModelSettingId = chosen, UpdatedUtc = _time.GetUtcNow().UtcDateTime });
            await context.SaveChangesAsync();
        });
        Share("openai", "sk-test-rotated", "gpt-mini", "gpt-new");

        await RefreshAsync();

        var models = await ModelsAsync();
        models.Single(model => model.ModelId == "gpt-mini").Id.ShouldBe(chosen);
        models.Single(model => model.ModelId == "gpt").IsEnabled.ShouldBeFalse();
        models.Single(model => model.ModelId == "gpt-new").IsEnabled.ShouldBeTrue();
        Unprotect((await ProvidersAsync()).Single()).ShouldBe("sk-test-rotated");
        await InScopeAsync(async context => (await context.Set<LlmTaskModel>().SingleAsync()).ModelSettingId.ShouldBe(chosen));
    }

    [Test]
    public async Task An_own_entry_in_another_letter_case_is_replaced_and_keeps_its_row()
    {
        var ownId = await AddOwnAsync("OpenAI", "gpt");
        await ConnectAsync();

        var preview = await PreviewAsync();
        preview.Notes.Providers.ShouldHaveSingleItem().Kind.ShouldBe(AppLinkEntryKind.Replaces);
        await ApplyAsync(preview.ContentTag);

        var provider = (await ProvidersAsync()).ShouldHaveSingleItem();
        provider.Id.ShouldBe(ownId);
        provider.ProviderId.ShouldBe("OpenAI");
        Unprotect(provider).ShouldBe(ApiKey);
        (await ModelsAsync()).ShouldAllBe(model => model.ProviderId == "OpenAI");
    }

    [Test]
    public async Task An_own_working_key_is_not_lost_to_a_refused_address_or_an_empty_entry()
    {
        await AddOwnAsync("openai", "own-model");
        await AddOwnAsync("second", "second-model");
        _providers.Providers.Clear();
        _providers.Providers.Add(FakeSharedProviders.Provider("openai", ApiKey, "http://openai.example.com/v1/"));
        _providers.Providers.Add(FakeSharedProviders.Provider("second", null));
        _providers.Providers.Add(FakeSharedProviders.Provider("third", "sk-test-third"));

        await ConnectAsync();
        var preview = await PreviewAsync();
        preview.Notes.Providers.Where(entry => entry.ProviderId is "openai" or "second")
            .ShouldAllBe(entry => entry.Kind != AppLinkEntryKind.Shared && entry.Kind != AppLinkEntryKind.Replaces);
        await ApplyAsync(preview.ContentTag);

        var providers = await ProvidersAsync();
        foreach (var own in providers.Where(provider => provider.ProviderId is "openai" or "second"))
        {
            own.IsShared.ShouldBeFalse();
            own.BaseUrl.ShouldBe(LocalAddress);
            Unprotect(own).ShouldBe(LocalKey);
        }

        providers.Single(provider => provider.ProviderId == "third").IsShared.ShouldBeTrue();
    }

    [Test]
    public async Task An_unchanged_answer_to_a_preview_applies_nothing()
    {
        await ConnectAsync();
        var preview = await PreviewAsync();
        var stored = await InLinkedSourceAsync();
        _wire.Instead = request => SealedAnswer(request, stored, new AppLinkSectionAnswer
        {
            State = AppLinkAnswerStates.Unchanged, ContentTag = preview.ContentTag,
        });

        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag = preview.ContentTag });

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await ProvidersAsync()).ShouldBeEmpty();
    }

    [Test]
    public void The_start_needs_the_llm_area_an_app_name_and_an_interval()
    {
        StartFailure(options => options.Llm.Enabled = false).ShouldContain(KcAppLinkOptions.LinkedWithoutLlmMessage);
        StartFailure(options => options.AppLink.AppName = " ").ShouldContain(KcAppLinkOptions.MissingAppNameMessage);
        StartFailure(options => options.AppLink.CheckInterval = TimeSpan.Zero).ShouldContain(KcAppLinkOptions.InvalidIntervalMessage);
    }

    [Test]
    public async Task A_model_of_another_provider_is_skipped_and_named()
    {
        await AddOwnAsync("local", "gpt");
        await ConnectAsync();

        var preview = await PreviewAsync();

        preview.Notes.SkippedModels.ShouldBe(["gpt"]);
        preview.Notes.Providers.ShouldContain(entry => entry.ProviderId == "local" && entry.Kind == AppLinkEntryKind.OnlyHere);
    }

    [Test]
    public async Task A_provider_the_source_no_longer_shares_is_switched_off_and_loses_its_key()
    {
        await ConnectAndApplyAsync();
        _providers.Providers.Clear();
        Share("other", "sk-test-other", "m1");

        await RefreshAsync();

        var removed = (await ProvidersAsync()).Single(provider => provider.ProviderId == "openai");
        removed.IsEnabled.ShouldBeFalse();
        removed.ProtectedApiKey.ShouldBeNull();
        (await ModelsAsync()).Where(model => model.ProviderId == "openai").ShouldAllBe(model => !model.IsEnabled);
    }

    [Test]
    public async Task An_empty_new_source_leaves_the_earlier_copies_working()
    {
        var before = await RelinkToEmptySourceAsync();
        var preview = await PreviewAsync();
        preview.Notes.Providers.ShouldBeEmpty();
        preview.Notes.SwitchedOffModels.ShouldBeEmpty();

        await ApplyAsync(preview.ContentTag);
        await ShouldStillWorkAsync(before);
        _answers[^1].ShouldContain("\"keptUntilShared\":[\"openai name\"]");

        await RefreshAsync();
        await ShouldStillWorkAsync(before);
        _answers[^1].ShouldContain("\"keptUntilShared\":[\"openai name\"]");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_source_that_only_has_providers_it_cannot_share_counts_as_empty(bool local)
    {
        var before = await RelinkToEmptySourceAsync();
        _providers.Providers.Add(local
            ? FakeSharedProviders.Provider("home", null, "http://localhost:11434/v1/", requiresApiKey: false)
            : FakeSharedProviders.Provider("openai", ApiKey, isEnabled: false, models: FakeSharedProviders.Model("gpt-mini")));
        _providers.DefaultModelId = "gpt-mini";

        await ApplyAsync((await PreviewAsync()).ContentTag);

        await ShouldStillWorkAsync(before);
        (await StatusAsync()).Notes!.DefaultNotUsable.ShouldBeNull();
    }

    [Test]
    public async Task The_first_provider_of_the_new_source_ends_the_earlier_copies_and_from_then_on_it_is_followed_to_the_last()
    {
        await RelinkToEmptySourceAsync();
        await ApplyAsync((await PreviewAsync()).ContentTag);
        Share("mistral", "sk-test-mistral", "mistral-model");

        await RefreshAsync();

        var providers = await ProvidersAsync();
        ShouldBeOff(providers.Single(provider => provider.ProviderId == "openai"));
        Unprotect(providers.Single(provider => provider.ProviderId == "mistral")).ShouldBe("sk-test-mistral");
        _answers[^1].ShouldContain("\"keptUntilShared\":[]");

        _providers.Providers.Clear();
        for (var check = 0; check < 2; check++)
        {
            await RefreshAsync();
            (await ProvidersAsync()).ForEach(ShouldBeOff);
            (await ModelsAsync()).ShouldAllBe(model => !model.IsEnabled);
            _answers[^1].ShouldContain("\"keptUntilShared\":[]");
            // Makes the next check a change of content once more.
            _providers.DefaultModelId = "gone";
        }
    }

    [Test]
    public async Task A_link_from_before_this_rule_is_followed_when_its_source_deletes_everything()
    {
        await ConnectAndApplyAsync();
        await SqlAsync("UPDATE app_link_source SET notes = (notes::jsonb - 'keptUntilShared')::text");
        _providers.Providers.Clear();

        await RefreshAsync();

        ShouldBeOff((await ProvidersAsync()).ShouldHaveSingleItem());
    }

    [Test]
    public async Task Disconnecting_from_an_empty_source_and_connecting_again_deletes_nothing()
    {
        await RelinkToEmptySourceAsync();
        await ApplyAsync((await PreviewAsync()).ContentTag);

        using (var response = await _linked.DeleteAsync(AppLinkRoutes.Source))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await ConnectAndApplyAsync();
        var own = (await ProvidersAsync()).ShouldHaveSingleItem();
        own.IsShared.ShouldBeFalse();
        own.IsEnabled.ShouldBeTrue();
        Unprotect(own).ShouldBe(ApiKey);

        Share("mistral", "sk-test-mistral", "mistral-model");
        await RefreshAsync();
        _providers.Providers.Clear();
        await RefreshAsync();

        var providers = await ProvidersAsync();
        ShouldBeOff(providers.Single(provider => provider.ProviderId == "mistral"));
        Unprotect(providers.Single(provider => provider.ProviderId == "openai")).ShouldBe(ApiKey);
    }

    [Test]
    public async Task Another_connection_starts_anew_and_keeps_what_the_last_one_shared()
    {
        await RelinkToEmptySourceAsync();
        Share("mistral", "sk-test-mistral", "mistral-model");
        await ApplyAsync((await PreviewAsync()).ContentTag);
        _providers.Providers.Clear();

        await RelinkAsync();
        await ApplyAsync((await PreviewAsync()).ContentTag);

        var providers = await ProvidersAsync();
        Unprotect(providers.Single(provider => provider.ProviderId == "mistral")).ShouldBe("sk-test-mistral");
        providers.Single(provider => provider.ProviderId == "mistral").IsEnabled.ShouldBeTrue();
        ShouldBeOff(providers.Single(provider => provider.ProviderId == "openai"));
        _answers[^1].ShouldContain("\"keptUntilShared\":[\"mistral name\"]");
    }

    [Test]
    public async Task A_kept_provider_that_rests_still_rests_after_an_empty_source_was_applied()
    {
        await ConnectAndApplyAsync();
        _providers.Providers[0] = FakeSharedProviders.Provider(
            "openai", ApiKey, "https://moved.example.com/v1/", models: FakeSharedProviders.Model("gpt"));
        (await RefreshAsync()).Resting.ShouldNotBeNull();
        _providers.Providers.Clear();
        await RelinkAsync();

        await ApplyAsync((await PreviewAsync()).ContentTag);

        (await StatusAsync()).Resting.ShouldNotBeNull().ShouldHaveSingleItem().ProviderId.ShouldBe("openai");
    }

    [Test]
    public async Task The_earlier_copies_stay_until_the_owner_lets_the_source_replace_an_own_provider()
    {
        await RelinkToEmptySourceAsync();
        await ApplyAsync((await PreviewAsync()).ContentTag);
        await AddOwnAsync("mistral", "own-model");
        Share("mistral", "sk-test-mistral", "mistral-model");

        var status = await RefreshAsync();

        status.Notes!.Providers.ShouldContain(entry =>
            entry.ProviderId == "mistral" && entry.Kind == AppLinkEntryKind.AwaitsConfirmation);
        var waiting = await ProvidersAsync();
        Unprotect(waiting.Single(provider => provider.ProviderId == "mistral")).ShouldBe(LocalKey);
        var earlier = waiting.Single(provider => provider.ProviderId == "openai");
        earlier.IsEnabled.ShouldBeTrue("the earlier copy was switched off before the owner agreed");
        Unprotect(earlier).ShouldBe(ApiKey);

        await ApplyAsync((await PreviewAsync()).ContentTag);

        var agreed = await ProvidersAsync();
        Unprotect(agreed.Single(provider => provider.ProviderId == "mistral")).ShouldBe("sk-test-mistral");
        ShouldBeOff(agreed.Single(provider => provider.ProviderId == "openai"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_disconnection_at_a_source_that_never_shared_a_provider_leaves_the_earlier_copies(bool applied)
    {
        var before = await RelinkToEmptySourceAsync();
        if (applied)
        {
            await ApplyAsync((await PreviewAsync()).ContentTag);
        }

        await RevokeEveryLinkAtSourceAsync();

        (await RefreshAsync()).State.ShouldBe(AppLinkLinkState.Revoked);
        await ShouldStillWorkAsync(before);
        (await StatusAsync()).Notes.ShouldNotBeNull().KeptUntilShared.ShouldBe(["openai name"]);
    }

    [Test]
    public async Task A_disconnection_at_a_source_that_shared_once_and_was_emptied_deletes_as_before()
    {
        await RelinkToEmptySourceAsync();
        Share("mistral", "sk-test-mistral", "mistral-model");
        await ApplyAsync((await PreviewAsync()).ContentTag);
        await RevokeEveryLinkAtSourceAsync();

        var status = await RefreshAsync();

        status.State.ShouldBe(AppLinkLinkState.Revoked);
        status.Notes.ShouldBeNull();
        (await ProvidersAsync()).ForEach(ShouldBeOff);
    }

    private async Task RevokeEveryLinkAtSourceAsync()
    {
        var list = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        foreach (var client in list.GetProperty("clients").EnumerateArray())
        {
            using var revoked = await _sourceOwner.DeleteAsync($"api/app-link/clients/{client.GetProperty("id").GetGuid()}");
            revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
    }

    private async Task<LlmProviderSetting> RelinkToEmptySourceAsync()
    {
        await ConnectAndApplyAsync();
        var before = (await ProvidersAsync()).ShouldHaveSingleItem();
        _providers.Providers.Clear();
        await RelinkAsync();
        return before;
    }

    private async Task RelinkAsync()
    {
        await SqlAsync("UPDATE app_link_source SET protected_token = 'broken', protected_link_key = 'broken'");
        await ConnectAsync();
    }

    private async Task ShouldStillWorkAsync(LlmProviderSetting before)
    {
        var kept = (await ProvidersAsync()).ShouldHaveSingleItem();
        kept.Id.ShouldBe(before.Id);
        kept.IsEnabled.ShouldBeTrue();
        kept.BaseUrl.ShouldBe(before.BaseUrl);
        kept.ProtectedApiKey.ShouldBe(before.ProtectedApiKey);
        Unprotect(kept).ShouldBe(ApiKey);
        (await ModelsAsync()).ShouldAllBe(model => model.IsEnabled);
        (await DefaultModelIdAsync()).ShouldBe("gpt");
        (await StatusAsync()).Resting.ShouldBeNull();
    }

    private static void ShouldBeOff(LlmProviderSetting provider)
    {
        provider.IsEnabled.ShouldBeFalse();
        provider.ProtectedApiKey.ShouldBeNull();
    }

    [TestCase(HttpStatusCode.Unauthorized, AppLinkProblem.Refused)]
    [TestCase(HttpStatusCode.NotFound, AppLinkProblem.Refused)]
    [TestCase(HttpStatusCode.OK, AppLinkProblem.Unreadable)]
    [TestCase(HttpStatusCode.Found, AppLinkProblem.Refused)]
    public async Task An_unauthenticated_answer_never_deletes_a_key(HttpStatusCode status, AppLinkProblem problem)
    {
        await ConnectAndApplyAsync();
        _wire.Instead = _ => new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"version":1,"nonce":"AAAAAAAAAAAAAAAA","cipher":"AAAA","tag":"AAAAAAAAAAAAAAAAAAAAAA"}"""),
        };

        var after = await RefreshAsync();

        after.Problem.ShouldBe(problem);
        after.State.ShouldBe(AppLinkLinkState.Active);
        var provider = (await ProvidersAsync()).Single();
        provider.IsEnabled.ShouldBeTrue();
        Unprotect(provider).ShouldBe(ApiKey);
    }

    [Test]
    public async Task An_unreachable_source_keeps_the_copy()
    {
        await ConnectAndApplyAsync();
        _wire.Instead = _ => throw new HttpRequestException("no route");

        (await RefreshAsync()).Problem.ShouldBe(AppLinkProblem.Unreachable);

        Unprotect((await ProvidersAsync()).Single()).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_redirect_is_not_followed()
    {
        using var server = new LoopbackHttpServer();
        using var target = new LoopbackHttpServer();
        var followed = target.ServeAsync("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        var served = server.ServeAsync(
            $"HTTP/1.1 307 Temporary Redirect\r\nLocation: {target.BaseUrl}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        await using var real = await AppLinkLinkedHost.StartAsync(source: null, _logs, _time);
        using var client = real.GetTestClient();
        client.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        var code = AppLinkCode.Create(server.BaseUrl).Format();

        using var response = await client.PostAsJsonAsync(AppLinkRoutes.Source, new { code });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await served;
        followed.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task Only_the_sealed_revocation_deletes_the_shared_keys()
    {
        await AddOwnAsync("local", "local-model");
        await ConnectAndApplyAsync();
        await RevokeAtSourceAsync();

        var after = await RefreshAsync();

        after.State.ShouldBe(AppLinkLinkState.Revoked);
        var providers = await ProvidersAsync();
        var shared = providers.Single(provider => provider.ProviderId == "openai");
        shared.ProtectedApiKey.ShouldBeNull();
        shared.IsEnabled.ShouldBeFalse();
        shared.IsShared.ShouldBeFalse();
        Unprotect(providers.Single(provider => provider.ProviderId == "local")).ShouldBe(LocalKey);
    }

    [Test]
    public async Task A_copy_the_database_refuses_changes_nothing()
    {
        await ConnectAsync();
        var preview = await PreviewAsync();
        await SqlAsync(
            "CREATE OR REPLACE FUNCTION app_link_test_refuse() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$ LANGUAGE plpgsql;" +
            "CREATE TRIGGER app_link_test_refuse BEFORE INSERT ON llm_model_setting FOR EACH ROW EXECUTE FUNCTION app_link_test_refuse();");
        try
        {
            using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag = preview.ContentTag });

            response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
            (await ProvidersAsync()).ShouldBeEmpty();
            var status = await StatusAsync();
            status.State.ShouldBe(AppLinkLinkState.Preview);
            status.Problem.ShouldBe(AppLinkProblem.ApplyFailed);
        }
        finally
        {
            await SqlAsync("DROP TRIGGER app_link_test_refuse ON llm_model_setting; DROP FUNCTION app_link_test_refuse();");
        }
    }

    [Test]
    public async Task A_source_that_changed_since_the_preview_is_not_applied()
    {
        await ConnectAsync();
        var preview = await PreviewAsync();
        Share("openai", "sk-test-rotated", "gpt");

        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag = preview.ContentTag });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.PreviewOutdatedTitle);
        (await ProvidersAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Shared_entries_and_the_default_are_read_only_here()
    {
        await ConnectAndApplyAsync();

        using var scope = _app.Services.CreateScope();
        var providers = scope.ServiceProvider.GetRequiredService<LlmProviderService>();
        var models = scope.ServiceProvider.GetRequiredService<LlmModelService>();
        var token = CancellationToken.None;
        (await providers.DeleteAsync("openai", token)).ShouldBe(DeleteLlmProviderResult.ManagedElsewhere);
        (await models.SetEnabledAsync("gpt-mini", false, token)).ShouldBe(SetLlmModelEnabledResult.ManagedElsewhere);
        (await models.DeleteAsync("gpt-mini", token)).ShouldBe(DeleteLlmModelResult.ManagedElsewhere);
        (await models.SetDefaultAsync("gpt-mini", token)).ShouldBe(SetDefaultLlmModelResult.ManagedElsewhere);
        (await providers.ListAsync(token)).ShouldHaveSingleItem().IsShared.ShouldBeTrue();
        using var added = await _linked.PostAsJsonAsync(LlmRoutes.Providers, new
        {
            providerId = "fresh", providerName = "Fresh", apiKey = LocalKey, baseUrl = LocalAddress, apiVersion = "v1", requiresApiKey = true,
            isEnabled = true, priority = 1,
        });
        added.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await added.Content.ReadAsStringAsync()).ShouldContain(LlmErrorTexts.ManagedElsewhereTitle);
    }

    [Test]
    public async Task The_default_model_follows_the_source_also_after_connecting()
    {
        await ConnectAndApplyAsync();
        _providers.DefaultModelId = "gpt-mini";
        await RefreshAsync();

        (await DefaultModelIdAsync()).ShouldBe("gpt-mini");
    }

    [Test]
    public async Task A_default_the_app_cannot_use_leaves_its_own_and_says_so()
    {
        await ConnectAndApplyAsync();
        var before = await DefaultModelIdAsync();
        _providers.DefaultModelId = "model-only-at-source";
        await RefreshAsync();

        (await DefaultModelIdAsync()).ShouldBe(before);
        (await StatusAsync()).Notes!.DefaultNotUsable.ShouldBe("model-only-at-source");
    }

    [Test]
    public async Task A_local_default_is_not_replaced_by_a_cloud_model_without_asking()
    {
        await ConnectWithLocalDefaultAsync();

        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
        var question = (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull();
        question.ModelId.ShouldBe("gpt");
        question.OwnName.ShouldBe(OwnModel);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_check_asks_before_the_default_leaves_an_own_cloud_provider_and_follows_once_it_is_the_source_s(bool declineFirst)
    {
        await ConnectWithOwnCloudDefaultAsync();
        _providers.DefaultModelId = "gpt";

        await RefreshAsync();

        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
        var question = (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull();
        (question.ModelId, question.OwnName, question.OwnOff, question.Provider, question.Host)
            .ShouldBe(("gpt", OwnModel, false, OfferedProvider, OfferedHost));

        var offered = "gpt";
        if (declineFirst)
        {
            await AnswerDefaultAsync(offered, adopt: false);
            Share("openai", "sk-test-rotated", "gpt", "gpt-mini");
            await RefreshAsync();
            (await StatusAsync()).Notes!.DefaultQuestion.ShouldBeNull();
            (await DefaultModelIdAsync()).ShouldBe(OwnModel);

            offered = _providers.DefaultModelId = "gpt-mini";
            await RefreshAsync();
            (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().ModelId.ShouldBe(offered);
        }

        await AnswerDefaultAsync(offered, adopt: true);
        (await DefaultModelIdAsync()).ShouldBe(offered);

        // From now on the default is the source's.
        _providers.DefaultModelId = offered == "gpt" ? "gpt-mini" : "gpt";
        await RefreshAsync();
        (await DefaultModelIdAsync()).ShouldBe(_providers.DefaultModelId);
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldBeNull();
    }

    [TestCase("is_enabled = false", true)]
    [TestCase("protected_api_key = NULL", true)]
    [TestCase("is_enabled = false, protected_api_key = NULL", true)]
    [TestCase("is_enabled = false", false)]
    public async Task An_open_question_stays_open_when_the_own_provider_is_switched_off_or_loses_its_key(string change, bool requiresApiKey)
    {
        await AddOwnAsync("home", OwnModel, requiresApiKey);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        _providers.DefaultModelId = null;
        await ConnectAndApplyAsync();
        _providers.DefaultModelId = "gpt";
        await RefreshAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeFalse();

        // The source offers the same provider and model too: its key must not bring the own default back to life.
        await SqlAsync($"UPDATE llm_provider_setting SET {change} WHERE provider_id = 'home'");
        Share("home", ApiKey, OwnModel);
        for (var check = 0; check < 2; check++)
        {
            // A copy without a usable default in between does not close it either.
            _providers.DefaultModelId = "model-only-at-source";
            await RefreshAsync();
            (await DefaultModelIdAsync()).ShouldBe(OwnModel);
            (await DefaultResolvesAsync()).ShouldBeFalse();
            _providers.DefaultModelId = "gpt";
            await RefreshAsync();

            var question = (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull();
            (question.ModelId, question.OwnName, question.OwnOff).ShouldBe(("gpt", OwnModel, true));
            (await DefaultModelIdAsync()).ShouldBe(OwnModel);
            (await ProvidersAsync()).Single(provider => provider.ProviderId == "home").IsShared.ShouldBeFalse();
            (await DefaultResolvesAsync()).ShouldBeFalse();
            Share("openai", "sk-test-rotated", "gpt", "gpt-mini");
        }

        await AnswerDefaultAsync("gpt", adopt: true);
        (await DefaultModelIdAsync()).ShouldBe("gpt");
        (await DefaultResolvesAsync()).ShouldBeTrue();
        _providers.DefaultModelId = "gpt-mini";
        await RefreshAsync();
        (await DefaultModelIdAsync()).ShouldBe("gpt-mini");
    }

    [Test]
    public async Task No_other_model_answers_after_the_owner_kept_a_default_that_is_switched_off()
    {
        await ConnectWithOwnCloudDefaultAsync();
        await SqlAsync("UPDATE llm_provider_setting SET is_enabled = false WHERE provider_id = 'home'");
        _providers.DefaultModelId = "gpt";
        await RefreshAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeTrue();
        (await DefaultResolvesAsync()).ShouldBeFalse();

        await AnswerDefaultAsync("gpt", adopt: false);
        Share("openai", "sk-test-rotated", "gpt", "gpt-mini");
        await RefreshAsync();

        (await StatusAsync()).Notes!.DefaultQuestion.ShouldBeNull();
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
        (await DefaultResolvesAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Use_these_shows_the_new_default_in_its_preview_and_takes_it()
    {
        await AddOwnAsync("home", OwnModel);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        await ConnectAsync();

        var preview = await PreviewAsync();
        preview.Notes.DefaultNow.ShouldBe("gpt name");
        preview.Notes.DefaultQuestion.ShouldBeNull();
        await ApplyAsync(preview.ContentTag);

        (await DefaultModelIdAsync()).ShouldBe("gpt");
    }

    private async Task ConnectWithOwnCloudDefaultAsync()
    {
        await AddOwnAsync("home", OwnModel);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        _providers.DefaultModelId = null;
        await ConnectAndApplyAsync();
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
    }

    private async Task AnswerDefaultAsync(string modelId, bool adopt)
    {
        using var answered = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceDefault, new { modelId, provider = OfferedProvider, host = OfferedHost, adopt });
        answered.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_answer_naming_another_provider_than_the_offered_one_is_refused()
    {
        await ConnectWithLocalDefaultAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().Provider.ShouldBe(OfferedProvider);

        using var answered = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceDefault, new { modelId = "gpt", provider = "Another", host = OfferedHost, adopt = true });

        answered.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
    }

    [Test]
    public async Task An_answer_naming_another_host_than_the_offered_one_is_refused()
    {
        await ConnectWithLocalDefaultAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().Host.ShouldBe(OfferedHost);

        using var answered = await _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceDefault, new { modelId = "gpt", provider = OfferedProvider, host = "other.example.com", adopt = true });

        answered.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
    }

    [Test]
    public async Task The_owner_can_take_the_source_default_instead_of_the_local_one()
    {
        await ConnectWithLocalDefaultAsync();

        using var answered = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceDefault, new { modelId = "gpt", provider = OfferedProvider, host = OfferedHost, adopt = true });

        answered.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DefaultModelIdAsync()).ShouldBe("gpt");
        var notes = (await StatusAsync()).Notes!;
        notes.DefaultQuestion.ShouldBeNull();
        notes.DefaultNow.ShouldBe("gpt name");
    }

    [Test]
    public async Task A_kept_local_default_is_asked_about_once_per_offered_model()
    {
        await ConnectWithLocalDefaultAsync();
        using var answered = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceDefault, new { modelId = "gpt", provider = OfferedProvider, host = OfferedHost, adopt = false });
        answered.StatusCode.ShouldBe(HttpStatusCode.OK);

        Share("openai", "sk-test-rotated", "gpt", "gpt-mini");
        await RefreshAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldBeNull();
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);

        _providers.DefaultModelId = "gpt-mini";
        await RefreshAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().ModelId.ShouldBe("gpt-mini");
    }

    [Test]
    public async Task The_question_stays_open_after_the_own_local_provider_was_replaced()
    {
        await AddOwnAsync("openai", OwnModel, requiresApiKey: false);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        await SqlAsync("UPDATE llm_provider_setting SET base_url = 'http://localhost:11434/v1/' WHERE provider_id = 'openai'");
        await ConnectAndApplyAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull();

        Share("openai", "sk-test-rotated", "gpt", "gpt-mini");
        await RefreshAsync();
        _providers.DefaultModelId = "model-only-at-source";
        await RefreshAsync();
        _providers.DefaultModelId = "gpt-mini";
        await RefreshAsync();

        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
        var question = (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull();
        question.ModelId.ShouldBe("gpt-mini");
        question.OwnName.ShouldBe(OwnModel);
    }

    [Test]
    public async Task After_keeping_a_switched_off_default_the_owner_can_choose_another_one()
    {
        await AddOwnAsync("openai", OwnModel, requiresApiKey: false);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        await SqlAsync("UPDATE llm_provider_setting SET base_url = 'http://localhost:11434/v1/' WHERE provider_id = 'openai'");
        await ConnectAndApplyAsync();
        (await StatusAsync()).Notes!.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeTrue();
        using var answered = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceDefault, new { modelId = "gpt", provider = OfferedProvider, host = OfferedHost, adopt = false });
        answered.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = _app.Services.CreateScope();
        var models = scope.ServiceProvider.GetRequiredService<LlmModelService>();

        (await models.SetDefaultAsync("gpt-mini", CancellationToken.None)).ShouldBe(SetDefaultLlmModelResult.Done);
        (await DefaultModelIdAsync()).ShouldBe("gpt-mini");
    }

    [Test]
    public async Task A_shared_default_whose_provider_is_switched_off_leaves_the_choice_to_the_owner()
    {
        await ConnectAndApplyAsync();
        await AddOwnAsync("home", OwnModel, requiresApiKey: false);
        await SqlAsync("UPDATE llm_provider_setting SET is_enabled = false WHERE provider_id = 'openai'");

        using var scope = _app.Services.CreateScope();
        var models = scope.ServiceProvider.GetRequiredService<LlmModelService>();

        (await models.SetDefaultAsync(OwnModel, CancellationToken.None)).ShouldBe(SetDefaultLlmModelResult.Done);
        (await DefaultModelIdAsync()).ShouldBe(OwnModel);
    }

    [Test]
    public async Task An_answer_to_a_question_that_is_not_open_changes_nothing()
    {
        await ConnectAndApplyAsync();

        using var answered = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceDefault, new { modelId = "gpt-mini", provider = OfferedProvider, host = OfferedHost, adopt = true });

        answered.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DefaultModelIdAsync()).ShouldBe("gpt");
    }

    [Test]
    public async Task The_status_says_which_default_applies_from_the_source()
    {
        await ConnectAndApplyAsync();

        (await StatusAsync()).Notes!.DefaultNow.ShouldBe("gpt name");
    }

    private async Task ConnectWithLocalDefaultAsync()
    {
        await AddOwnAsync("home", OwnModel, requiresApiKey: false);
        await SqlAsync($"UPDATE llm_model_setting SET is_default = true WHERE model_id = '{OwnModel}'");
        await SqlAsync("UPDATE llm_provider_setting SET base_url = 'http://localhost:11434/v1/' WHERE provider_id = 'home'");
        await ConnectAndApplyAsync();
    }

    [Test]
    public async Task Adopting_keeps_the_chosen_copies_drops_the_others_and_removes_the_link()
    {
        Share("other", ApiKey, "other-model");
        await ConnectAndApplyAsync();
        var chosen = (await ProvidersAsync()).Single(provider => provider.ProviderId == "openai");

        using var response = await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.None);
        var provider = (await ProvidersAsync()).ShouldHaveSingleItem();
        provider.IsShared.ShouldBeFalse();
        provider.IsEnabled.ShouldBeTrue();
        Unprotect(provider).ShouldBe(ApiKey);
        (await ModelsAsync()).Select(model => model.ModelId).ShouldBe(["gpt", "gpt-mini"], ignoreOrder: true);
        (await SourceClientStatesAsync()).ShouldNotContain("Active");
    }

    [Test]
    public async Task An_adopted_key_is_still_readable_after_a_restart_with_the_same_key_ring()
    {
        var keyRing = Directory.CreateTempSubdirectory("kc-adopt-keys-");
        try
        {
            await RestartAsync(keyRing);
            await ConnectAndApplyAsync();
            using var adopted = await AdoptAsync(("openai", (await ProvidersAsync()).Single().BaseUrl!));
            adopted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await adopted.Content.ReadAsStringAsync());

            await RestartAsync(keyRing);

            (await StatusAsync()).State.ShouldBe(AppLinkLinkState.None);
            Unprotect((await ProvidersAsync()).Single()).ShouldBe(ApiKey);

            // Proof that the restarts really use the key ring: with another one the stored key cannot be read.
            var otherRing = keyRing.CreateSubdirectory("other");
            await RestartAsync(otherRing);
            var stored = (await ProvidersAsync()).Single();
            Should.Throw<CryptographicException>(() => Unprotect(stored));
        }
        finally
        {
            keyRing.Delete(recursive: true);
        }
    }

    private async Task RestartAsync(DirectoryInfo keyRing)
    {
        _linked.Dispose();
        await _app.DisposeAsync();
        _app = await AppLinkLinkedHost.StartAsync(
            () => _wire = new SwitchableSourceHandler(_source.GetTestServer().CreateHandler()), _logs, _time,
            services: services => services.AddSingleton<IDataProtectionProvider>(DataProtectionProvider.Create(keyRing)));
        _linked = _app.GetTestClient();
        _linked.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
    }

    [Test]
    public async Task Dropping_the_copy_with_the_default_model_moves_the_default_to_a_kept_one_and_drops_its_task_choice()
    {
        Share("other", ApiKey, "other-model");
        await ConnectAndApplyAsync();
        await SqlAsync("UPDATE llm_model_setting SET is_default = false");
        await SqlAsync("UPDATE llm_model_setting SET is_default = true WHERE model_id = 'other-model'");
        await SqlAsync(
            "INSERT INTO llm_task_model (task_key, model_setting_id, updated_utc) "
            + "SELECT 'speech-correction', id, now() FROM llm_model_setting WHERE model_id = 'other-model'");
        var chosen = (await ProvidersAsync()).Single(provider => provider.ProviderId == "openai");

        using var response = await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var models = await ModelsAsync();
        models.Select(model => model.ModelId).ShouldNotContain("other-model");
        models.Count(model => model.IsDefault).ShouldBe(1);
    }

    [Test]
    public async Task Adopting_an_address_the_owner_was_not_shown_changes_nothing()
    {
        await ConnectAndApplyAsync();

        using var response = await AdoptAsync(("openai", "https://not-shown.example.com/v1/"));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.PreviewOutdatedTitle);
        (await ProvidersAsync()).Single().IsShared.ShouldBeTrue();
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
    }

    [Test]
    public async Task Only_an_app_without_providers_of_its_own_adopts()
    {
        await ConnectAndApplyAsync();
        await SqlAsync(
            "INSERT INTO llm_provider_setting (id, provider_id, provider_name, base_url, requires_api_key, is_enabled, is_shared, priority) "
            + "VALUES (gen_random_uuid(), 'mine', 'Mine', 'http://localhost:11434/v1/', false, true, false, 1)");

        using var response = await AdoptAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.OwnProvidersTitle);
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
    }

    [Test]
    public async Task Adopting_without_a_link_is_refused()
    {
        using var response = await AdoptAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Adopting_while_the_source_cannot_be_told_says_that_it_still_lists_this_app()
    {
        await ConnectAndApplyAsync();
        var chosen = (await ProvidersAsync()).Single();
        _wire.Instead = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        using var response = await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("stillListedAtSource").GetBoolean().ShouldBeTrue();
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.None);
    }

    [TestCase("{}")]
    [TestCase("{\"providers\":null}")]
    [TestCase("{\"providers\":[null]}")]
    [TestCase("{\"providers\":[]}")]
    public async Task Adopting_without_a_clear_choice_changes_nothing(string body)
    {
        await ConnectAndApplyAsync();

        using var response = await _linked.PostAsync(
            AppLinkRoutes.SourceAdopt, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await ProvidersAsync()).Single().IsShared.ShouldBeTrue();
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
    }

    [Test]
    public async Task The_default_does_not_move_to_a_model_whose_provider_cannot_be_used()
    {
        Share("other", ApiKey, "other-model");
        await ConnectAndApplyAsync();
        await SqlAsync("UPDATE llm_model_setting SET is_default = false");
        await SqlAsync("UPDATE llm_model_setting SET is_default = true WHERE model_id = 'other-model'");
        await SqlAsync("UPDATE llm_provider_setting SET protected_api_key = NULL WHERE provider_id = 'openai'");
        var chosen = (await ProvidersAsync()).Single(provider => provider.ProviderId == "openai");

        using var response = await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!));

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await ModelsAsync()).ShouldAllBe(model => !model.IsDefault);
    }

    [Test]
    public async Task A_failure_while_the_link_is_removed_leaves_the_copies_as_they_were()
    {
        Share("other", ApiKey, "other-model");
        await ConnectAndApplyAsync();
        var chosen = (await ProvidersAsync()).Single(provider => provider.ProviderId == "openai");
        await SqlAsync(
            "CREATE OR REPLACE FUNCTION app_link_test_refuse() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$ LANGUAGE plpgsql");
        await SqlAsync("CREATE TRIGGER app_link_test_refuse BEFORE DELETE ON app_link_source FOR EACH ROW EXECUTE FUNCTION app_link_test_refuse()");
        try
        {
            try
            {
                using var response = await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!));
                response.IsSuccessStatusCode.ShouldBeFalse();
            }
            catch (Exception exception) when (exception is not ShouldAssertException)
            {
                // The test server hands an unhandled failure to the caller.
            }

            var providers = await ProvidersAsync();
            providers.Count.ShouldBe(2);
            providers.ShouldAllBe(provider => provider.IsShared);
            (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
        }
        finally
        {
            await SqlAsync("DROP TRIGGER app_link_test_refuse ON app_link_source; DROP FUNCTION app_link_test_refuse();");
        }
    }

    private Task<HttpResponseMessage> AdoptAsync(params (string ProviderId, string Address)[] providers) =>
        _linked.PostAsJsonAsync(
            AppLinkRoutes.SourceAdopt,
            new { providers = providers.Select(entry => new { providerId = entry.ProviderId, address = entry.Address }).ToArray() });

    [Test]
    public async Task Disconnecting_keeps_the_entries_as_own_ones()
    {
        await ConnectAndApplyAsync();

        using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.None);
        var provider = (await ProvidersAsync()).Single();
        provider.IsShared.ShouldBeFalse();
        Unprotect(provider).ShouldBe(ApiKey);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_cloud_consents_of_this_device_survive_a_real_disconnect_and_an_adoption(bool adopt)
    {
        await ConnectAndApplyAsync();
        var chosen = (await ProvidersAsync()).Single();
        await WriteConsentAsync();

        using var response = adopt ? await AdoptAsync((chosen.ProviderId, chosen.BaseUrl!)) : await _linked.DeleteAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadConsentAsync()).ShouldNotBeNull();
    }

    [Test]
    public async Task Disconnecting_signs_off_at_the_source()
    {
        await ConnectAndApplyAsync();

        using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SourceClientStatesAsync()).ShouldBe(["Revoked"]);
    }

    [TestCase(null)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.Redirect)]
    public async Task A_source_that_cannot_be_told_still_lists_the_app_and_the_link_is_removed_here(HttpStatusCode? status)
    {
        await ConnectAndApplyAsync();
        _wire.Instead = _ => status is { } code ? new HttpResponseMessage(code) : throw new HttpRequestException("unreachable");

        using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("stillListedAtSource").GetBoolean().ShouldBeTrue();
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.None);
        (await ProvidersAsync()).Single().IsShared.ShouldBeFalse();
        (await SourceClientStatesAsync()).ShouldBe(["Active"]);
    }

    private async Task<List<string>> SourceClientStatesAsync() =>
        (await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients)).GetProperty("clients").EnumerateArray()
            .Select(client => client.GetProperty("state").GetString()!)
            .ToList();

    [Test]
    public async Task A_refused_code_and_a_second_connect_are_told_apart()
    {
        using var bad = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code = "nonsense" });
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var code = await CreateCodeAsync();
        await ConnectWithAsync(code);
        await ApplyAsync((await PreviewAsync()).ContentTag);

        using var again = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });

        (await again.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.AlreadyConnectedTitle);
    }

    [Test]
    public async Task No_key_code_secret_or_token_shows_in_an_answer_or_a_log()
    {
        var code = await CreateCodeAsync();
        await ConnectWithAsync(code);
        await ApplyAsync((await PreviewAsync()).ContentTag);
        await RefreshAsync();
        _answers.Add(await _linked.GetStringAsync(LlmRoutes.Providers));
        string token = null!;
        string linkKey = null!;
        await InScopeAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            var protector = _app.Services.GetRequiredService<AppLinkSecretProtector>();
            token = Encoding.UTF8.GetString(protector.Unprotect(source.ProtectedToken)!);
            linkKey = Base64Url.EncodeToString(protector.Unprotect(source.ProtectedLinkKey)!);
            _answers.Add(source.Notes!);
        });

        SecretLeakScan.FindLeak(
            [("api key", ApiKey), ("code secret", Base64Url.EncodeToString(AppLinkCode.Parse(code)!.Secret)),
                ("token", token), ("link key", linkKey)],
            [("code", code)],
            _answers,
            _logs.Entries).ShouldBeNull();
    }

    [Test]
    public async Task A_scheduled_or_manual_check_never_replaces_an_own_entry_and_the_confirmed_preview_does()
    {
        await ConnectAndApplyAsync();
        var keyed = await AddOwnAsync("second", "second-model");
        await AddOwnAsync("local", "local-model", requiresApiKey: false);
        Share("second", "sk-test-second", "s1");
        Share("local", "sk-test-local-source", "l1");

        var after = await RefreshAsync();

        after.Notes!.Providers.Where(entry => entry.Kind == AppLinkEntryKind.AwaitsConfirmation).Select(entry => entry.ProviderId)
            .ShouldBe(["second", "local"], ignoreOrder: true);
        var own = (await ProvidersAsync()).Single(provider => provider.ProviderId == "second");
        own.IsShared.ShouldBeFalse();
        own.BaseUrl.ShouldBe(LocalAddress);
        Unprotect(own).ShouldBe(LocalKey);
        (await ProvidersAsync()).Single(provider => provider.ProviderId == "local").IsShared.ShouldBeFalse();
        (await ModelsAsync()).Where(model => model.ProviderId == "second").ShouldHaveSingleItem().ModelId.ShouldBe("second-model");

        var preview = await PreviewAsync();
        preview.Notes.Providers.Where(entry => entry.ProviderId is "second" or "local")
            .ShouldAllBe(entry => entry.Kind == AppLinkEntryKind.Replaces);
        await ApplyAsync(preview.ContentTag);

        var replaced = (await ProvidersAsync()).Single(provider => provider.ProviderId == "second");
        replaced.Id.ShouldBe(keyed);
        replaced.IsShared.ShouldBeTrue();
        Unprotect(replaced).ShouldBe("sk-test-second");
    }

    [Test]
    public async Task The_preview_names_the_address_of_the_source()
    {
        await ConnectAsync();

        (await PreviewAsync()).SourceAddress.ShouldBe(AppLinkSourceHost.SourceAddress);
    }

    [Test]
    public async Task The_last_success_is_the_last_check_after_which_the_copy_was_current()
    {
        await ConnectAsync();
        (await StatusAsync()).LastSuccessUtc.ShouldBeNull();
        var preview = await PreviewAsync();
        (await StatusAsync()).LastSuccessUtc.ShouldBeNull();
        await ApplyAsync(preview.ContentTag);
        var applied = (await StatusAsync()).LastSuccessUtc.ShouldNotBeNull();

        _time.Advance(TimeSpan.FromHours(1));
        var after = await RefreshAsync();

        after.LastSuccessUtc.ShouldBe(after.LastCheckUtc);
        after.LastSuccessUtc.ShouldNotBe(applied);

        Share("openai", "sk-test-rotated", "gpt");
        _time.Advance(TimeSpan.FromHours(1));
        using var sync = _app.Services.GetRequiredService<ILlmModelSyncGate>().TryEnter();
        var busy = await RefreshAsync();

        busy.LastSuccessUtc.ShouldBe(after.LastSuccessUtc);
        busy.LastCheckUtc.ShouldNotBe(after.LastCheckUtc);
    }

    [Test]
    public async Task An_unchanged_answer_with_another_tag_is_not_believed()
    {
        await ConnectAndApplyAsync();
        var stored = await InLinkedSourceAsync();
        _wire.Instead = request => SealedAnswer(request, stored, new AppLinkSectionAnswer
        {
            State = AppLinkAnswerStates.Unchanged, ContentTag = "another-tag",
        });

        (await RefreshAsync()).Problem.ShouldBe(AppLinkProblem.Unreadable);
    }

    [Test]
    public async Task A_connect_through_the_web_drops_the_same_server_mark()
    {
        await ConnectAndApplyAsync();
        await SqlAsync("UPDATE app_link_source SET same_server_link_id = link_id, protected_token = 'broken', protected_link_key = 'broken'");

        await ConnectAsync();

        await InScopeAsync(async context =>
            (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).SameServerLinkId.ShouldBeNull());
    }

    [Test]
    public async Task Lost_link_secrets_allow_a_new_connect_that_keeps_the_shared_entries()
    {
        await ConnectAndApplyAsync();
        var id = (await ProvidersAsync()).Single().Id;
        await SqlAsync("UPDATE app_link_source SET protected_token = 'broken', protected_link_key = 'broken'");
        await SqlAsync("UPDATE llm_provider_setting SET protected_api_key = 'broken'");
        (await RefreshAsync()).Problem.ShouldBe(AppLinkProblem.ReconnectNeeded);

        await ConnectAsync();

        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Preview);
        var kept = (await ProvidersAsync()).Single();
        kept.IsShared.ShouldBeTrue();
        kept.ProtectedApiKey.ShouldBe("broken");
        await ApplyAsync((await PreviewAsync()).ContentTag);
        var restored = (await ProvidersAsync()).Single();
        restored.Id.ShouldBe(id);
        Unprotect(restored).ShouldBe(ApiKey);
        (await StatusAsync()).State.ShouldBe(AppLinkLinkState.Active);
    }

    [Test]
    public async Task Connect_and_apply_need_a_fresh_sign_in_and_nothing_is_anonymous()
    {
        await ConnectAsync();
        var tag = (await PreviewAsync()).ContentTag;
        _linked.DefaultRequestHeaders.Add(AppLinkTestSignIn.StaleHeader, "1");

        using var connect = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code = await CreateCodeAsync() });
        using var apply = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag = tag });
        using var status = await _linked.GetAsync(AppLinkRoutes.Source);
        using var anonymous = _app.GetTestClient();
        using var read = await anonymous.GetAsync(AppLinkRoutes.Source);
        using var remove = await anonymous.DeleteAsync(AppLinkRoutes.Source);

        connect.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        apply.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        status.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        remove.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProvidersAsync()).ShouldBeEmpty();
    }

    [Test]
    public void The_linked_routes_are_not_mapped_without_an_owner_scheme_and_a_fresh_sign_in()
    {
        var fresh = KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy);
        MapFailure(app => app.MapCogiArtCommonAppLinkLinked("", fresh, (_, _) => { }));
        MapFailure(app => app.MapCogiArtCommonAppLinkLinked("unknown-scheme", fresh, (_, _) => { }));
        MapFailure(app => app.MapCogiArtCommonAppLinkLinked(TestOwnerAuthenticationHandler.SchemeName, null!, (_, _) => { }));
        MapFailure(app => app.MapCogiArtCommonAppLinkLinked(
            TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy("unknown-policy"), (_, _) => { }));
        MapFailure(app => app.MapCogiArtCommonAppLinkLinked(
            TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { }));
    }

    [Test]
    public async Task A_callback_cannot_open_a_link_route_to_anyone()
    {
        await using var open = await AppLinkLinkedHost.StartAsync(
            source: null, _logs, _time,
            map: app => app.MapCogiArtCommonAppLinkLinked(
                TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy),
                (endpoint, _) => endpoint.AllowAnonymous()));
        using var client = open.GetTestClient();

        using var response = await client.GetAsync(AppLinkRoutes.Source);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public void An_app_cannot_be_source_and_linked_at_once()
    {
        StartFailure(options =>
        {
            options.AppLink.SourceEnabled = true;
            AppLinkSourceHost.Valid(options.AppLink);
        }).ShouldContain(KcAppLinkOptions.BothRolesMessage);
    }

    [Test]
    public async Task A_linked_app_cannot_keep_the_table_of_connected_apps_in_its_model()
    {
        await using var context = new FullTestDbContext(
            new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        CogiArtCommonModelCheck.Mismatches(context.Model, speechEnabled: true, llmEnabled: true, appLinkLinkedEnabled: true)
            .ShouldContain(CogiArtCommonModelCheck.AppLinkSourceTablesWithoutAreaMessage);
    }

    private void MapFailure(Action<WebApplication> map) =>
        Should.Throw<Exception>(() => AppLinkLinkedHost.StartAsync(source: null, _logs, _time, map: map).GetAwaiter().GetResult())
            .ShouldSatisfyAllConditions(error => (error is InvalidOperationException or ArgumentException).ShouldBeTrue(error.ToString()));

    [Test]
    public async Task A_key_the_owner_enters_while_a_check_stores_is_not_overwritten()
    {
        await ConnectAndApplyAsync();
        await AddOwnAsync("second", "second-model", requiresApiKey: false);
        await SqlAsync("UPDATE llm_provider_setting SET is_enabled = false WHERE provider_id = 'second'");
        Share("second", "sk-test-second", "s1");
        _ownerInput.Sql = "UPDATE llm_provider_setting SET requires_api_key = true, protected_api_key = 'own-input' " +
            "WHERE provider_id = 'second'";

        var conflicted = await RefreshAsync();

        conflicted.Problem.ShouldBe(AppLinkProblem.None);
        var own = (await ProvidersAsync()).Single(provider => provider.ProviderId == "second");
        own.ProtectedApiKey.ShouldBe("own-input");
        own.IsShared.ShouldBeFalse();

        var next = await RefreshAsync();

        next.Notes!.Providers.ShouldContain(entry => entry.ProviderId == "second" && entry.Kind == AppLinkEntryKind.AwaitsConfirmation);
        (await ProvidersAsync()).Single(provider => provider.ProviderId == "second").ProtectedApiKey.ShouldBe("own-input");
    }

    [Test]
    public async Task Use_these_is_outdated_when_the_owner_changes_an_entry_while_it_stores()
    {
        await AddOwnAsync("openai", "own-model");
        await ConnectAsync();
        var preview = await PreviewAsync();
        _ownerInput.Sql = "UPDATE llm_provider_setting SET provider_name = 'Changed' WHERE provider_id = 'openai'";

        await ShouldBeOutdatedAsync(preview.ContentTag);

        var own = (await ProvidersAsync()).Single();
        own.ProviderName.ShouldBe("Changed");
        Unprotect(own).ShouldBe(LocalKey);
    }

    [TestCase("UPDATE llm_provider_setting SET provider_name = 'Changed' WHERE provider_id = 'openai'")]
    [TestCase("UPDATE llm_model_setting SET is_enabled = false WHERE model_id = 'own-model'")]
    public async Task Use_these_is_outdated_when_an_own_entry_changed_since_the_preview(string ownerChange)
    {
        await AddOwnAsync("openai", "own-model");
        await ConnectAsync();
        var preview = await PreviewAsync();
        await SqlAsync(ownerChange);

        await ShouldBeOutdatedAsync(preview.ContentTag);

        Unprotect((await ProvidersAsync()).Single()).ShouldBe(LocalKey);
        await ApplyAsync((await PreviewAsync()).ContentTag);
        Unprotect((await ProvidersAsync()).Single()).ShouldBe(ApiKey);
    }

    [Test]
    public async Task An_own_entry_added_after_the_preview_outdates_it()
    {
        await ConnectAsync();
        var preview = await PreviewAsync();
        await AddOwnAsync("openai", "own-model");

        await ShouldBeOutdatedAsync(preview.ContentTag);
    }

    [Test]
    public async Task An_owner_update_that_meets_another_write_is_refused_and_overwrites_nothing()
    {
        await AddOwnAsync("local", "local-model");
        _ownerInput.Sql = "UPDATE llm_provider_setting SET provider_name = 'Other write' WHERE provider_id = 'local'";

        using var response = await _linked.PutAsJsonAsync(
            LlmRoutes.Provider.Replace("{providerId}", "local"), new { providerName = "Mine", isEnabled = true });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProvidersAsync()).Single().ProviderName.ShouldBe("Other write");
    }

    private async Task ShouldBeOutdatedAsync(string contentTag)
    {
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain(AppLinkErrorTexts.PreviewOutdatedTitle);
    }

    private string StartFailure(Action<CogiArtCommonOptions> configure) =>
        Should.Throw<OptionsValidationException>(() => AppLinkLinkedHost.StartAsync(source: null, _logs, _time, configure)
            .GetAwaiter().GetResult()).Message;

    private async Task<(Guid LinkId, byte[] LinkKey)> InLinkedSourceAsync()
    {
        (Guid, byte[]) stored = default;
        await InScopeAsync(async context =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            stored = (source.LinkId, _app.Services.GetRequiredService<AppLinkSecretProtector>().Unprotect(source.ProtectedLinkKey)!);
        });
        return stored;
    }

    private static HttpResponseMessage SealedAnswer(
        HttpRequestMessage request, (Guid LinkId, byte[] LinkKey) stored, AppLinkSectionAnswer answer)
    {
        var number = Base64Url.DecodeFromChars(request.Headers.GetValues(AppLinkRoutes.RequestNumberHeader).Single());
        var sealedAnswer = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(stored.LinkKey, number), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.SectionData(stored.LinkId, AppLinkProtocol.AiProvidersSection, number));
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(AppLinkSealedResponse.From(sealedAnswer), options: AppLinkJson.Options),
        };
    }

    private void Share(string providerId, string key, params string[] models)
    {
        _providers.Providers.RemoveAll(provider => provider.ProviderId == providerId);
        _providers.Providers.Add(FakeSharedProviders.Provider(
            providerId, key, models: models.Select(model => FakeSharedProviders.Model(model)).ToArray()));
    }

    [Test]
    public async Task A_provider_a_check_moved_rests_until_the_owner_confirms_the_shown_address()
    {
        await ConnectAndApplyAsync();
        (await DefaultResolvesAsync()).ShouldBeTrue();
        _providers.Providers.Clear();
        _providers.Providers.Add(FakeSharedProviders.Provider(
            "openai", ApiKey, "https://moved.example.com/v1/", models: [FakeSharedProviders.Model("gpt"), FakeSharedProviders.Model("gpt-mini")]));

        var resting = (await RefreshAsync()).Resting!.ShouldHaveSingleItem();

        resting.Host.ShouldBe("https://moved.example.com");
        (await DefaultResolvesAsync()).ShouldBeFalse();
        using var wrong = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceConfirmHost, new { providerId = "openai", host = "https://openai.example.com" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using var right = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceConfirmHost, new { providerId = "openai", host = resting.Host });
        right.StatusCode.ShouldBe(HttpStatusCode.OK, await right.Content.ReadAsStringAsync());
        (await DefaultResolvesAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task A_provider_that_rests_still_rests_after_a_disconnect()
    {
        await ConnectAndApplyAsync();
        Share("other", ApiKey, "other-model");
        await RefreshAsync();

        using var response = await _linked.DeleteAsync(AppLinkRoutes.Source);

        (await StatusAsync()).Resting!.Select(entry => entry.ProviderId).ShouldBe(["other"]);
    }

    [Test]
    public async Task A_move_while_the_provider_is_off_still_rests_when_a_later_check_switches_it_on()
    {
        await ConnectAndApplyAsync();
        ShareMoved(enabled: false);
        (await RefreshAsync()).Resting.ShouldBeNull();
        ShareMoved(enabled: true);

        (await RefreshAsync()).Resting!.ShouldHaveSingleItem().Host.ShouldBe("https://moved.example.com");
    }

    [Test]
    public async Task A_confirmation_that_cannot_be_stored_leaves_both_providers_resting()
    {
        await ConnectAndApplyAsync();
        Share("other", ApiKey, "other-model");
        Share("third", ApiKey, "third-model");
        var resting = (await RefreshAsync()).Resting!;
        resting.Count.ShouldBe(2);
        await SqlAsync(
            "CREATE OR REPLACE FUNCTION app_link_test_refuse() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$ LANGUAGE plpgsql");
        await SqlAsync("CREATE TRIGGER app_link_test_refuse BEFORE INSERT ON app_link_shared_section FOR EACH ROW EXECUTE FUNCTION app_link_test_refuse()");
        try
        {
            try
            {
                using var response = await ConfirmAsync(resting[0]);
                response.IsSuccessStatusCode.ShouldBeFalse();
            }
            catch (Exception exception) when (exception is not ShouldAssertException)
            {
                // The test server hands an unhandled failure to the caller.
            }
        }
        finally
        {
            await SqlAsync("DROP TRIGGER app_link_test_refuse ON app_link_shared_section; DROP FUNCTION app_link_test_refuse();");
        }

        (await StatusAsync()).Resting!.Count.ShouldBe(2);
    }

    [Test]
    public async Task Taking_the_settings_over_ends_the_rest_of_the_chosen_providers()
    {
        await ConnectAndApplyAsync();
        Share("other", ApiKey, "other-model");
        await RefreshAsync();
        var chosen = (await ProvidersAsync()).Select(provider => (provider.ProviderId, provider.BaseUrl!)).ToArray();

        using var response = await AdoptAsync(chosen);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await StatusAsync()).Resting.ShouldBeNull();
    }

    [Test]
    public async Task A_resting_provider_the_source_no_longer_shares_is_not_named()
    {
        await ConnectAndApplyAsync();
        Share("other", ApiKey, "other-model");
        (await RefreshAsync()).Resting.ShouldNotBeNull();
        _providers.Providers.RemoveAll(provider => provider.ProviderId == "other");

        (await RefreshAsync()).Resting.ShouldBeNull();
    }

    [Test]
    public async Task Confirming_a_moved_address_is_one_row_of_the_sign_in_log()
    {
        _app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.Enabled = true;
        await ConnectAndApplyAsync();
        ShareMoved(enabled: true);
        var resting = (await RefreshAsync()).Resting!.ShouldHaveSingleItem();

        using var response = await ConfirmAsync(resting);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await _signInLog.Received(1).AddAsync(Arg.Is<SignInEvent>(entry => entry.Kind == SignInEventKind.CloudConsentGiven));
    }

    [Test]
    public async Task Ending_the_rest_of_two_providers_at_once_ends_both()
    {
        LlmProviderSetting[] providers =
        [
            new() { ProviderId = "first", ProviderName = "First", BaseUrl = "https://first.example.com/v1/" },
            new() { ProviderId = "second", ProviderName = "Second", BaseUrl = "https://second.example.com/v1/" },
        ];
        await using var earlier = _app.Services.CreateAsyncScope();
        await using var later = _app.Services.CreateAsyncScope();
        var earlierRest = new LlmProviderRest(earlier.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>());
        var laterRest = new LlmProviderRest(later.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>());
        await earlierRest.RecordAsync(new Dictionary<string, string?>(), providers, CancellationToken.None);
        await using var transaction = await earlier.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>()
            .Database.BeginTransactionAsync();
        await earlierRest.ForgetAsync(["first"], CancellationToken.None);

        var other = laterRest.ForgetAsync(["second"], CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        other.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();
        await other;

        (await laterRest.ListAsync(providers, CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_withdrawn_cloud_consent_does_not_come_back_through_a_change_made_at_the_same_time()
    {
        await OnConsentsAsync(consents => consents.AddAsync("first", CancellationToken.None));
        await using var earlier = _app.Services.CreateAsyncScope();
        await using var later = _app.Services.CreateAsyncScope();
        SpeechCloudConsents Consents(AsyncServiceScope scope) => new(
            scope.ServiceProvider.GetRequiredService<IAppLinkSharedContent>(),
            scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>());
        await using var transaction = await earlier.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>()
            .Database.BeginTransactionAsync();
        await Consents(earlier).RemoveAsync("first", CancellationToken.None);

        var other = Consents(later).AddAsync("second", CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        other.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();
        await other;

        (await Consents(later).ReadAsync(CancellationToken.None)).ShouldBe(["second"]);
    }

    [Test]
    public async Task A_speech_consent_that_cannot_be_stored_keeps_the_earlier_ones()
    {
        await ConnectAndApplyAsync();
        await OnConsentsAsync(consents => consents.AddAsync("first", CancellationToken.None));
        await SqlAsync(
            "CREATE OR REPLACE FUNCTION app_link_test_refuse() RETURNS trigger AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$ LANGUAGE plpgsql");
        await SqlAsync("CREATE TRIGGER app_link_test_refuse BEFORE INSERT ON app_link_shared_section FOR EACH ROW EXECUTE FUNCTION app_link_test_refuse()");
        try
        {
            await Should.ThrowAsync<Exception>(() => OnConsentsAsync(consents => consents.AddAsync("second", CancellationToken.None)));
            await Should.ThrowAsync<Exception>(() => OnConsentsAsync(consents => consents.RemoveAsync("first", CancellationToken.None)));
        }
        finally
        {
            await SqlAsync("DROP TRIGGER app_link_test_refuse ON app_link_shared_section; DROP FUNCTION app_link_test_refuse();");
        }

        await OnConsentsAsync(async consents => (await consents.ReadAsync(CancellationToken.None)).ShouldBe(["first"]));
    }

    private async Task OnConsentsAsync(Func<SpeechCloudConsents, Task> use)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await use(new SpeechCloudConsents(
            scope.ServiceProvider.GetRequiredService<IAppLinkSharedContent>(),
            scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>()));
    }

    private Task<HttpResponseMessage> ConfirmAsync(AppLinkRestingProvider resting) =>
        _linked.PostAsJsonAsync(AppLinkRoutes.SourceConfirmHost, new { providerId = resting.ProviderId, host = resting.Host });

    private void ShareMoved(bool enabled)
    {
        _providers.Providers.Clear();
        _providers.Providers.Add(FakeSharedProviders.Provider(
            "openai", ApiKey, "https://moved.example.com/v1/", isEnabled: enabled,
            models: [FakeSharedProviders.Model("gpt"), FakeSharedProviders.Model("gpt-mini")]));
    }

    private async Task<bool> DefaultResolvesAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>().ResolveDefaultAsync(CancellationToken.None) is not null;
    }

    [Test]
    public async Task A_cloud_consent_of_this_device_is_read_without_a_source_and_kept_over_a_disconnect()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>();
        await store.SaveAsync(
            new AppLinkSharedSection { Section = AppLinkLocalSections.SpeechCloudConsent, State = AppLinkSharedSectionState.Held, Content = [1, 2] },
            CancellationToken.None);

        await store.ClearAsync(CancellationToken.None);

        (await store.ReadLocalAsync(AppLinkLocalSections.SpeechCloudConsent, CancellationToken.None)).ShouldBe(new byte[] { 1, 2 });
    }

    private async Task WriteConsentAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>().SaveAsync(
            new AppLinkSharedSection { Section = AppLinkLocalSections.SpeechCloudConsent, State = AppLinkSharedSectionState.Held, Content = [1, 2] },
            CancellationToken.None);
    }

    private async Task<byte[]?> ReadConsentAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAppLinkSharedSectionStore>()
            .ReadLocalAsync(AppLinkLocalSections.SpeechCloudConsent, CancellationToken.None);
    }

    [Test]
    public async Task A_first_connect_beside_another_first_connect_says_busy()
    {
        var code = await CreateCodeAsync();
        var other = Guid.NewGuid();
        _linkSave.Before(() => InScopeAsync(async context =>
        {
            context.Add(new AppLinkSource { Id = AppLinkSource.SingleId, LinkId = other, SourceAddress = AppLinkSourceHost.SourceAddress });
            await context.SaveChangesAsync();
        }));

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<AppLinkLinkedService>().ConnectAsync(code, CancellationToken.None))
                .ShouldBe(AppLinkOutcome.Busy);
        }

        await InScopeAsync(async context => (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).LinkId.ShouldBe(other));
    }

    private async Task<string> CreateCodeAsync()
    {
        using var response = await _sourceOwner.PostAsync(AppLinkRoutes.Codes, null);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private async Task ConnectAsync() => await ConnectWithAsync(await CreateCodeAsync());

    private async Task ConnectWithAsync(string code)
    {
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.Source, new { code });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync() + string.Join("\n", _logs.Entries.Select(entry => entry.Message + entry.ExceptionText).TakeLast(30)));
        _answers.Add(await response.Content.ReadAsStringAsync());
    }

    private async Task<AppLinkPreview> PreviewAsync()
    {
        var body = await _linked.GetStringAsync(AppLinkRoutes.SourcePreview);
        _answers.Add(body);
        return JsonSerializer.Deserialize<AppLinkPreview>(body, Json)!;
    }

    private async Task ApplyAsync(string contentTag)
    {
        using var response = await _linked.PostAsJsonAsync(AppLinkRoutes.SourceApply, new { contentTag });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _answers.Add(await response.Content.ReadAsStringAsync());
    }

    private async Task ConnectAndApplyAsync()
    {
        await ConnectAsync();
        await ApplyAsync((await PreviewAsync()).ContentTag);
    }

    private async Task<AppLinkStatus> RefreshAsync()
    {
        _time.Advance(TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds));
        using var response = await _linked.PostAsync(AppLinkRoutes.SourceRefresh, null);
        var body = await response.Content.ReadAsStringAsync();
        _answers.Add(body);
        return JsonSerializer.Deserialize<AppLinkStatus>(body, Json)!;
    }

    private async Task<AppLinkStatus> StatusAsync() =>
        JsonSerializer.Deserialize<AppLinkStatus>(await _linked.GetStringAsync(AppLinkRoutes.Source), Json)!;

    private async Task RevokeAtSourceAsync()
    {
        var list = await _sourceOwner.GetFromJsonAsync<JsonElement>(AppLinkRoutes.Clients);
        var id = list.GetProperty("clients").EnumerateArray().Single().GetProperty("id").GetGuid();
        using var revoked = await _sourceOwner.DeleteAsync($"api/app-link/clients/{id}");
        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private async Task InScopeAsync(Func<AppLinkLinkedTestDbContext, Task> work)
    {
        using var scope = _app.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<AppLinkLinkedTestDbContext>());
    }

    private Task SqlAsync(string sql) => InScopeAsync(context => context.Database.ExecuteSqlRawAsync(sql));

    private async Task<List<LlmProviderSetting>> ProvidersAsync()
    {
        List<LlmProviderSetting> rows = [];
        await InScopeAsync(async context => rows = await context.Set<LlmProviderSetting>().AsNoTracking().ToListAsync());
        return rows;
    }

    private async Task<string?> DefaultModelIdAsync() => (await ModelsAsync()).SingleOrDefault(model => model.IsDefault)?.ModelId;

    private async Task<List<LlmModelSetting>> ModelsAsync()
    {
        List<LlmModelSetting> rows = [];
        await InScopeAsync(async context => rows = await context.Set<LlmModelSetting>().AsNoTracking().ToListAsync());
        return rows;
    }

    private string Unprotect(LlmProviderSetting provider) =>
        _app.Services.GetRequiredService<ISecretProtector>().Unprotect(provider.ProtectedApiKey!);

    private async Task<Guid> AddOwnAsync(string providerId, string modelId, bool requiresApiKey = true)
    {
        var provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = LocalAddress,
            RequiresApiKey = requiresApiKey, IsEnabled = true,
            ProtectedApiKey = requiresApiKey ? _app.Services.GetRequiredService<ISecretProtector>().Protect(LocalKey) : null,
        };
        await InScopeAsync(async context =>
        {
            context.Add(provider);
            context.Add(new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = modelId, ProviderId = providerId, IsEnabled = true,
            });
            await context.SaveChangesAsync();
        });
        return provider.Id;
    }
}
