// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The model update against the test database, with a fake provider endpoint: what is stored, enabled, disabled and logged, and how
/// every test call goes through the app's budget (asked whether the next call fits, told the tokens of each).
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmModelSyncTests
{
    private const string Groq = "groq";
    private const string Local = "local";
    private const int LargeBudget = 100000;
    private const int TokensPerTest = FakeModelEndpointClient.InputTokensPerTest + FakeModelEndpointClient.OutputTokensPerTest;

    private static readonly DateTime Now = new(2026, 11, 29, 9, 30, 0, DateTimeKind.Utc);

    private TestDbContext _context = null!;
    private FakeModelEndpointClient _endpoints = null!;
    private BudgetUsageMeter _meter = null!;
    private LlmModelSyncGate _gate = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _context.Set<LlmProviderSetting>().Add(Provider(Groq, priority: 20, requiresApiKey: true, protectedKey: "protected"));
        await _context.SaveChangesAsync();
        _endpoints = new FakeModelEndpointClient();
        _meter = new BudgetUsageMeter(LargeBudget);
        _gate = new LlmModelSyncGate();
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task New_models_are_tested_once_stored_enabled_or_failed_logged_and_their_tokens_counted()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama-3.3-70b", "broken-model");
        _endpoints.Results["broken-model"] = FakeModelEndpointClient.Failed(ModelTestErrorKind.Unauthorized);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.SyncedAt.ShouldBe(Now);
        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 1, 0, null)]);
        _endpoints.TestedModels.ShouldBe(["llama-3.3-70b", "broken-model"]);
        var models = await ModelsAsync();
        models.Single(model => model.ApiModelId == "llama-3.3-70b").ShouldSatisfyAllConditions(
            model => model.ModelId.ShouldBe("groq-llama-3-3-70b"),
            model => model.ModelName.ShouldBe("Name llama-3.3-70b"),
            model => model.ProviderId.ShouldBe(Groq),
            model => model.IsEnabled.ShouldBeTrue(),
            model => model.IsDefault.ShouldBeTrue());
        models.Single(model => model.ApiModelId == "broken-model").IsEnabled.ShouldBeFalse();
        (await UsedTokensAsync()).ShouldBe(TokensPerTest + FakeModelEndpointClient.InputTokensPerTest);
        var log = (await LogsAsync()).Single();
        (log.ProviderId, log.ProviderName, log.SyncedUtc, log.NewModelsCount, log.FailedModelsCount, log.DeactivatedModelsCount)
            .ShouldBe((Groq, "Groq", Now, 1, 1, 0));
        log.NewModelNames.ShouldBe(["Name llama-3.3-70b"]);
        log.FailedModelNames.ShouldBe(["Name broken-model"]);
        log.ModelTestResults.Select(test => (test.ApiModelId, test.Passed, test.ErrorKind))
            .ShouldBe([("llama-3.3-70b", true, (ModelTestErrorKind?)null), ("broken-model", false, ModelTestErrorKind.Unauthorized)]);
    }

    [Test]
    public async Task A_known_enabled_model_is_left_untouched_and_not_tested_also_in_another_letter_case()
    {
        await AddModelAsync("groq-llama", "Llama-3", Groq, enabled: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama-3");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, null)]);
        _endpoints.TestedModels.ShouldBeEmpty();
        (await ModelsAsync()).Single().ModelName.ShouldBe("groq-llama");
        (await LogsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_same_api_model_id_of_another_provider_counts_as_new()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 10, requiresApiKey: false, protectedKey: null));
        await _context.SaveChangesAsync();
        await AddModelAsync("local-llama", "llama", Local, enabled: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");
        _endpoints.Lists[Local] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Local, 0, 0, 0, null), new ProviderSyncSummary(Groq, 1, 0, 0, null)]);
        (await ModelsAsync()).Select(model => model.ModelId).ShouldBe(["groq-llama", "local-llama"], ignoreOrder: true);
    }

    [Test]
    public async Task A_disabled_model_advertised_again_is_enabled_when_its_test_passes_and_stays_disabled_when_it_fails()
    {
        await AddModelAsync("groq-back", "back", Groq, enabled: false, addedBySync: true);
        await AddModelAsync("groq-still-broken", "still-broken", Groq, enabled: false, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("back", "still-broken");
        _endpoints.Results["still-broken"] = FakeModelEndpointClient.Failed(ModelTestErrorKind.BadAnswer);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, null)]);
        var models = await ModelsAsync();
        models.Single(model => model.ModelId == "groq-back").IsEnabled.ShouldBeTrue();
        models.Single(model => model.ModelId == "groq-still-broken").IsEnabled.ShouldBeFalse();
        var log = (await LogsAsync()).Single();
        log.NewModelNames.ShouldBe(["groq-back"]);
        log.ModelTestResults.Select(test => test.ApiModelId).ShouldBe(["back"]);
    }

    [Test]
    public async Task An_active_model_no_longer_advertised_is_disabled_but_never_the_default_model()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true, addedBySync: true);
        await AddModelAsync("groq-default", "default-gone", Groq, enabled: true, isDefault: true, addedBySync: true);
        await AddModelAsync("groq-stays", "stays", Groq, enabled: true, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("stays");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 1, null)]);
        var models = await ModelsAsync();
        models.Single(model => model.ModelId == "groq-gone").IsEnabled.ShouldBeFalse();
        models.Single(model => model.ModelId == "groq-default").ShouldSatisfyAllConditions(
            model => model.IsEnabled.ShouldBeTrue(), model => model.IsDefault.ShouldBeTrue());
        models.Single(model => model.ModelId == "groq-stays").IsEnabled.ShouldBeTrue();
        (await LogsAsync()).Single().DeactivatedModelNames.ShouldBe(["groq-gone"]);
    }

    [Test]
    public async Task An_incomplete_list_disables_nothing_and_is_marked_but_new_models_are_still_tested()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("fresh") with { Incomplete = true };

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, null, ListIncomplete: true)]);
        (await ModelsAsync()).Single(model => model.ModelId == "groq-gone").IsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_model_added_by_hand_is_never_disabled_tested_or_enabled_by_the_update()
    {
        await AddModelAsync("groq-alias", "alias-not-listed", Groq, enabled: true);
        await AddModelAsync("groq-switched-off", "switched-off", Groq, enabled: false);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("switched-off", "fresh");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, null)]);
        _endpoints.TestedModels.ShouldBe(["fresh"]);
        var models = await ModelsAsync();
        models.Single(model => model.ModelId == "groq-alias").IsEnabled.ShouldBeTrue();
        models.Single(model => model.ModelId == "groq-switched-off").IsEnabled.ShouldBeFalse();
        models.Single(model => model.ApiModelId == "fresh").AddedBySync.ShouldBeTrue();
    }

    [TestCase(ModelListOutcome.Unreachable, ProviderSyncSkip.Unreachable)]
    [TestCase(ModelListOutcome.ProviderError, ProviderSyncSkip.ProviderError)]
    [TestCase(ModelListOutcome.NoKey, ProviderSyncSkip.NoKey)]
    public async Task A_list_that_could_not_be_read_changes_nothing(ModelListOutcome outcome, ProviderSyncSkip skip)
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true);
        _endpoints.Lists[Groq] = new ModelList(outcome, []);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, skip)]);
        (await ModelsAsync()).Single().IsEnabled.ShouldBeTrue();
        (await LogsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_empty_list_removes_nothing()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed();

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, null)]);
        (await ModelsAsync()).Single().IsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_provider_that_needs_a_key_and_has_none_is_skipped_without_any_request()
    {
        await _context.Set<LlmProviderSetting>().ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.ProtectedApiKey, (string?)null));
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, ProviderSyncSkip.NoKey)]);
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [Test]
    public async Task A_disabled_provider_is_not_synced_and_providers_go_in_priority_order()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 5, requiresApiKey: false, protectedKey: null));
        _context.Set<LlmProviderSetting>().Add(Provider("off", priority: 1, requiresApiKey: false, protectedKey: null, enabled: false));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed();
        _endpoints.Lists[Local] = FakeModelEndpointClient.Listed();

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.Select(provider => provider.ProviderId).ShouldBe([Local, Groq]);
        _endpoints.ListedProviders.ShouldBe([Local, Groq]);
    }

    [Test]
    public async Task With_a_budget_of_zero_no_test_call_is_made_no_new_model_is_stored_and_vanished_models_are_still_disabled()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync(budget: 0)).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 1, ProviderSyncSkip.BudgetExhausted)]);
        _endpoints.TestedModels.ShouldBeEmpty();
        (await ModelsAsync()).Select(model => model.ModelId).ShouldBe(["groq-gone"]);
        (await UsedTokensAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_provider_with_nothing_to_test_is_not_skipped_for_the_budget()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed();

        var result = (await SyncAsync(budget: 0)).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, null)]);
    }

    [Test]
    public async Task The_budget_is_asked_before_every_test_call_whether_the_next_call_fits_after_the_calls_before()
    {
        _meter = new BudgetUsageMeter(100 + TokensPerTest + LlmModelSyncLimits.EstimatedTestCallTokens, usedBefore: 100);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("a", "b", "c", "d");

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.TestedModels.ShouldBe(["a", "b"]);
        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 2, 0, 0, ProviderSyncSkip.BudgetExhausted)]);
        (await ModelsAsync()).Select(model => model.ApiModelId).ShouldBe(["a", "b"], ignoreOrder: true);
        (await UsedTokensAsync()).ShouldBe(100 + (2 * TokensPerTest));
    }

    [Test]
    public async Task A_budget_that_is_used_up_stops_this_and_every_later_provider()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 30, requiresApiKey: false, protectedKey: null));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("a", "b");
        _endpoints.Lists[Local] = FakeModelEndpointClient.Listed("c");
        _meter = new BudgetUsageMeter(TokensPerTest + LlmModelSyncLimits.EstimatedTestCallTokens - 1);

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.TestedModels.ShouldBe(["a"]);
        result.Providers.Select(provider => provider.Skipped).ShouldBe([ProviderSyncSkip.BudgetExhausted, ProviderSyncSkip.BudgetExhausted]);
    }

    [Test]
    public async Task With_the_unlimited_meter_no_provider_is_skipped_for_budget()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("a", "b", "c");

        var result = (await SyncAsync(meter: new UnlimitedLlmUsageMeter())).ShouldNotBeNull();

        _endpoints.TestedModels.ShouldBe(["a", "b", "c"]);
        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 3, 0, 0, null)]);
    }

    [Test]
    public async Task Every_test_call_asks_the_meter_with_the_estimate_and_reports_its_tokens()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("a", "b");

        await SyncAsync();

        _meter.Asked.ShouldBe([LlmModelSyncLimits.EstimatedTestCallTokens, LlmModelSyncLimits.EstimatedTestCallTokens]);
        _meter.Recorded.ShouldBe([
            (FakeModelEndpointClient.InputTokensPerTest, FakeModelEndpointClient.OutputTokensPerTest),
            (FakeModelEndpointClient.InputTokensPerTest, FakeModelEndpointClient.OutputTokensPerTest)]);
    }

    [Test]
    public async Task A_sync_that_disables_a_task_model_keeps_its_task_row()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true, addedBySync: true);
        await AddModelAsync("groq-stays", "stays", Groq, enabled: true, addedBySync: true);
        var gone = await _context.Set<LlmModelSetting>().AsNoTracking().SingleAsync(model => model.ModelId == "groq-gone");
        _context.Set<LlmTaskModel>().Add(new LlmTaskModel { TaskKey = "writing", ModelSettingId = gone.Id, UpdatedUtc = Now });
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("stays");

        await SyncAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmModelSetting>().SingleAsync(model => model.ModelId == "groq-gone")).IsEnabled.ShouldBeFalse();
        (await check.Set<LlmTaskModel>().SingleAsync()).ModelSettingId.ShouldBe(gone.Id);
    }

    [Test]
    public async Task The_log_is_listed_newest_first_with_its_test_results()
    {
        var repository = new LlmModelSyncLogRepository<TestDbContext>(_context);
        await repository.AddAsync([Log(Now), Log(Now.AddMinutes(1))], LlmModelSyncLimits.LogRetentionRows, CancellationToken.None);

        var entries = await Service(_meter).ListLogAsync(LlmModelSyncLimits.DefaultLogLimit, CancellationToken.None);

        entries.Select(entry => entry.SyncedAt).ShouldBe([Now.AddMinutes(1), Now]);
        entries[0].ModelTestResults.ShouldBe([new LlmModelTestResultEntry("n", "n", true, null, 0)]);
    }

    [Test]
    public async Task A_model_whose_id_names_a_non_chat_kind_is_neither_tested_nor_stored()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("text-embedding-3-small", "whisper-large-v3", "llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.TestedModels.ShouldBe(["llama"]);
        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, null)]);
        (await ModelsAsync()).Select(model => model.ApiModelId).ShouldBe(["llama"]);
    }

    [Test]
    public async Task At_most_twenty_test_calls_are_made_per_provider_and_the_rest_waits_for_the_next_update()
    {
        var ids = Enumerable.Range(1, LlmModelSyncLimits.MaxTestCallsPerProvider + 5).Select(number => $"m{number}").ToArray();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed(ids);

        var first = (await SyncAsync()).ShouldNotBeNull();
        var second = (await SyncAsync()).ShouldNotBeNull();

        first.Providers.ShouldBe([new ProviderSyncSummary(Groq, LlmModelSyncLimits.MaxTestCallsPerProvider, 0, 0, ProviderSyncSkip.TestLimitReached)]);
        second.Providers.ShouldBe([new ProviderSyncSummary(Groq, 5, 0, 0, null)]);
        (await ModelsAsync()).Count.ShouldBe(ids.Length);
    }

    [Test]
    public async Task New_models_are_tested_before_disabled_ones_so_failing_retests_never_crowd_them_out()
    {
        var disabled = Enumerable.Range(1, LlmModelSyncLimits.MaxTestCallsPerProvider).Select(number => $"old{number}").ToArray();
        foreach (var apiModelId in disabled)
        {
            await AddModelAsync($"groq-{apiModelId}", apiModelId, Groq, enabled: false, addedBySync: true);
            _endpoints.Results[apiModelId] = FakeModelEndpointClient.Failed(ModelTestErrorKind.RateLimited);
        }

        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed([.. disabled, "fresh"]);

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.TestedModels[0].ShouldBe("fresh");
        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, ProviderSyncSkip.TestLimitReached)]);
        (await ModelsAsync()).Single(model => model.ApiModelId == "fresh").IsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_model_with_an_id_that_is_not_clean_is_ignored_and_a_name_is_cleaned_and_capped()
    {
        _endpoints.Lists[Groq] = new ModelList(
            ModelListOutcome.Listed,
            [
                new DiscoveredModel("bad‮id", "Bad"),
                new DiscoveredModel(new string('x', 101), "Too long"),
                new DiscoveredModel("good", "Go\u0007od​ " + new string('n', 300)),
                new DiscoveredModel("good", "Duplicate"),
            ]);

        await SyncAsync();

        _endpoints.TestedModels.ShouldBe(["good"]);
        var stored = (await ModelsAsync()).Single();
        stored.ModelName.ShouldStartWith("Good ");
        stored.ModelName.Length.ShouldBe(SyncedModelRules.ModelNameMaxLength);
    }

    [Test]
    public async Task A_second_update_while_one_runs_is_refused()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed();
        using var running = _gate.TryEnter();

        (await SyncAsync()).ShouldBeNull();
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [TestCase("delete")]
    [TestCase("clearKey")]
    [TestCase("baseUrl")]
    [TestCase("requiresApiKey")]
    [TestCase("disable")]
    public async Task A_provider_changed_or_deleted_during_the_update_gets_no_further_call_and_no_model_without_provider(string change)
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("first", "second");
        _endpoints.DuringTest = () => ChangeProviderAsync(Groq, change);

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.TestedModels.ShouldBe(["first"]);
        result.Providers.Single().Skipped.ShouldBe(ProviderSyncSkip.ChangedDuringSync);
        var models = await ModelsAsync();
        models.ShouldAllBe(model => model.ApiModelId == "first");
        if (change == "delete")
        {
            models.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task A_provider_changed_during_its_last_test_call_disables_nothing()
    {
        await AddModelAsync("groq-gone", "gone", Groq, enabled: true, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("fresh");
        _endpoints.DuringTest = () => ChangeProviderAsync(Groq, "clearKey");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.Single().Skipped.ShouldBe(ProviderSyncSkip.ChangedDuringSync);
        (await ModelsAsync()).Single(model => model.ModelId == "groq-gone").IsEnabled.ShouldBeTrue();
    }

    [Test]
    public async Task A_provider_changed_while_an_earlier_one_is_updated_is_not_even_listed()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 5, requiresApiKey: false, protectedKey: null));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Local] = FakeModelEndpointClient.Listed("llama");
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("mixtral");
        _endpoints.DuringTest = () => ChangeProviderAsync(Groq, "clearKey");

        var result = (await SyncAsync()).ShouldNotBeNull();

        _endpoints.ListedProviders.ShouldBe([Local]);
        result.Providers.Single(provider => provider.ProviderId == Groq).Skipped.ShouldBe(ProviderSyncSkip.ChangedDuringSync);
    }

    [Test]
    public async Task A_model_of_a_provider_that_no_longer_exists_is_never_stored()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new LlmSettingsRepository<TestDbContext>(context);
        await repository.RemoveProviderAsync(Groq, CancellationToken.None);

        var added = await repository.TryAddModelAsync(
            new LlmModelSetting { Id = Guid.NewGuid(), ModelId = "groq-orphan", ModelName = "orphan", ApiModelId = "orphan", ProviderId = Groq },
            CancellationToken.None);
        await new LlmModelSyncLogRepository<TestDbContext>(context).AddAsync([Log(Now)], LlmModelSyncLimits.LogRetentionRows, CancellationToken.None);

        added.ShouldBeFalse();
        (await ModelsAsync()).ShouldBeEmpty();
        (await LogsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task The_log_keeps_the_newest_200_rows()
    {
        var repository = new LlmModelSyncLogRepository<TestDbContext>(_context);
        var oldest = Enumerable.Range(0, LlmModelSyncLimits.LogRetentionRows)
            .Select(minute => Log(Now.AddMinutes(minute)))
            .ToList();
        await repository.AddAsync(oldest, LlmModelSyncLimits.LogRetentionRows, CancellationToken.None);

        await repository.AddAsync([Log(Now.AddDays(1)), Log(Now.AddDays(2))], LlmModelSyncLimits.LogRetentionRows, CancellationToken.None);

        var kept = await repository.ListNewestAsync(LlmModelSyncLimits.MaxLogLimit, CancellationToken.None);
        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmModelSyncLog>().CountAsync()).ShouldBe(LlmModelSyncLimits.LogRetentionRows);
        (await check.Set<LlmModelSyncLog>().MinAsync(log => log.SyncedUtc)).ShouldBe(Now.AddMinutes(2));
        kept.Count.ShouldBe(LlmModelSyncLimits.MaxLogLimit);
        kept[0].SyncedUtc.ShouldBe(Now.AddDays(2));
    }

    [Test]
    public async Task A_test_call_cancelled_with_the_update_still_counts_a_conservative_estimate()
    {
        using var cancellation = new CancellationTokenSource();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("slow");
        _endpoints.DuringTest = () =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        };

        await Should.ThrowAsync<OperationCanceledException>(() => SyncAsync(cancellationToken: cancellation.Token));

        (await UsedTokensAsync()).ShouldBe(LlmModelSyncLimits.TestPrompt.Length + LlmModelSyncLimits.TestMaxOutputTokens);
    }

    [Test]
    public async Task An_update_of_one_provider_asks_only_that_provider()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 10, requiresApiKey: false, protectedKey: null));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");
        _endpoints.Lists[Local] = FakeModelEndpointClient.Listed("qwen");

        var result = (await SyncAsync(providerId: Groq)).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 1, 0, 0, null)]);
        _endpoints.ListedProviders.ShouldBe([Groq]);
        (await ModelsAsync()).Select(model => model.ApiModelId).ShouldBe(["llama"]);
    }

    [Test]
    public async Task An_update_of_one_provider_that_is_switched_off_asks_nobody()
    {
        _context.Set<LlmProviderSetting>().Add(Provider(Local, priority: 10, requiresApiKey: false, protectedKey: null, enabled: false));
        await _context.SaveChangesAsync();

        var result = (await SyncAsync(providerId: Local)).ShouldNotBeNull();

        result.Providers.ShouldBeEmpty();
        _endpoints.ListedProviders.ShouldBeEmpty();
    }

    [Test]
    public async Task A_key_the_provider_refuses_is_reported_as_refused_and_changes_nothing()
    {
        _endpoints.Lists[Groq] = new ModelList(ModelListOutcome.KeyRejected, []);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, ProviderSyncSkip.KeyRejected)]);
        result.DefaultModelName.ShouldBeNull();
        (await ModelsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_address_the_outbound_guard_refuses_is_reported_as_not_allowed_and_changes_nothing()
    {
        _endpoints.Lists[Groq] = new ModelList(ModelListOutcome.AddressNotAllowed, []);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.Providers.ShouldBe([new ProviderSyncSummary(Groq, 0, 0, 0, ProviderSyncSkip.AddressNotAllowed)]);
        (await ModelsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_default_model_the_first_newly_enabled_model_in_list_order_becomes_the_default()
    {
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("broken", "llama", "mixtral");
        _endpoints.Results["broken"] = FakeModelEndpointClient.Failed(ModelTestErrorKind.Other);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.DefaultModelName.ShouldBe("Name llama");
        (await ModelsAsync()).Single(model => model.IsDefault).ApiModelId.ShouldBe("llama");
    }

    [Test]
    public async Task Without_a_default_model_the_recommended_model_of_the_provider_wins_when_it_passed()
    {
        _context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek", BaseUrl = "https://api.deepseek.com/v1/",
            ProtectedApiKey = "protected", RequiresApiKey = true, IsEnabled = true, Priority = 5,
        });
        await _context.SaveChangesAsync();
        _endpoints.Lists[LlmProviderIds.DeepSeek] = FakeModelEndpointClient.Listed("deepseek-reasoner", "deepseek-flash");
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.DefaultModelName.ShouldBe("Name deepseek-flash");
        (await ModelsAsync()).Single(model => model.IsDefault).ApiModelId.ShouldBe("deepseek-flash");
    }

    [Test]
    public async Task Without_a_default_model_a_model_that_was_already_enabled_becomes_the_default_when_the_update_enabled_none()
    {
        await AddModelAsync("groq-known", "known", Groq, enabled: true, addedBySync: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("known");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.DefaultModelName.ShouldBe("groq-known");
        (await ModelsAsync()).Single().IsDefault.ShouldBeTrue();
        _endpoints.TestedModels.ShouldBeEmpty();
    }

    [Test]
    public async Task A_model_of_a_provider_whose_list_could_not_be_read_never_becomes_the_default()
    {
        await AddModelAsync("groq-known", "known", Groq, enabled: true, addedBySync: true);

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.DefaultModelName.ShouldBeNull();
        (await ModelsAsync()).Single().IsDefault.ShouldBeFalse();
    }

    [Test]
    public async Task An_update_of_one_provider_does_not_name_other_providers_that_are_switched_off()
    {
        _context.Set<LlmProviderSetting>().Add(Provider("mistral", priority: 30, requiresApiKey: true, protectedKey: "protected", enabled: false));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync(providerId: Groq)).ShouldNotBeNull();

        result.SwitchedOffProvidersWithKey.ShouldBeEmpty();
    }

    [Test]
    public async Task A_default_model_the_owner_chose_is_never_changed()
    {
        await AddModelAsync("groq-chosen", "chosen", Groq, enabled: true, isDefault: true);
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("chosen", "llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.DefaultModelName.ShouldBeNull();
        (await ModelsAsync()).Single(model => model.IsDefault).ModelId.ShouldBe("groq-chosen");
    }

    [Test]
    public async Task Providers_that_hold_a_key_but_are_switched_off_are_named_in_the_answer()
    {
        _context.Set<LlmProviderSetting>().Add(Provider("mistral", priority: 30, requiresApiKey: true, protectedKey: "protected", enabled: false));
        _context.Set<LlmProviderSetting>().Add(Provider("openai", priority: 40, requiresApiKey: true, protectedKey: null, enabled: false));
        await _context.SaveChangesAsync();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var result = (await SyncAsync()).ShouldNotBeNull();

        result.SwitchedOffProvidersWithKey.ShouldBe(["mistral"]);
    }

    [Test]
    public async Task A_provider_managed_at_a_linked_source_is_neither_asked_nor_named_as_switched_off()
    {
        await _context.Set<LlmProviderSetting>().ExecuteUpdateAsync(row => row.SetProperty(provider => provider.IsShared, true));
        var off = Provider("mistral", priority: 30, requiresApiKey: true, protectedKey: "protected", enabled: false);
        off.IsShared = true;
        _context.Set<LlmProviderSetting>().Add(off);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        _endpoints.Lists[Groq] = FakeModelEndpointClient.Listed("llama");

        var all = (await SyncAsync()).ShouldNotBeNull();
        var named = (await SyncAsync(providerId: Groq)).ShouldNotBeNull();

        all.Providers.ShouldBeEmpty();
        all.SwitchedOffProvidersWithKey.ShouldBeEmpty();
        named.Providers.ShouldBeEmpty();
        _endpoints.TestedModels.ShouldBeEmpty();
        (await ModelsAsync()).ShouldBeEmpty();
    }

    private async Task<LlmModelSyncResult?> SyncAsync(
        int? budget = null, CancellationToken cancellationToken = default, string? providerId = null, ILlmUsageMeter? meter = null)
    {
        if (budget is { } limit)
        {
            _meter = new BudgetUsageMeter(limit);
        }

        await using var context = TestDatabase.CreateContext();
        return await Service(meter ?? _meter, context).SyncAsync(providerId, cancellationToken);
    }

    private LlmModelSyncService Service(ILlmUsageMeter meter, TestDbContext? context = null)
    {
        context ??= _context;
        return new LlmModelSyncService(
            new LlmSettingsRepository<TestDbContext>(context),
            new LlmModelSyncLogRepository<TestDbContext>(context),
            _endpoints,
            meter,
            new LlmEndpointPolicy(Options.Create(LlmFactoryBuilder.Options())),
            new FixedTimeProvider(Now),
            _gate,
            NullLogger<LlmModelSyncService>.Instance);
    }

    private async Task AddModelAsync(
        string modelId, string apiModelId, string providerId, bool enabled, bool isDefault = false, bool addedBySync = false)
    {
        _context.Set<LlmModelSetting>().Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = apiModelId, ProviderId = providerId,
            IsEnabled = enabled, IsDefault = isDefault, AddedBySync = addedBySync,
        });
        await _context.SaveChangesAsync();
    }

    private static async Task ChangeProviderAsync(string providerId, string change)
    {
        await using var other = TestDatabase.CreateContext();
        var row = other.Set<LlmProviderSetting>().Where(provider => provider.ProviderId == providerId);
        _ = change switch
        {
            "delete" => await new LlmSettingsRepository<TestDbContext>(other).RemoveProviderAsync(providerId, CancellationToken.None) == DeleteLlmProviderResult.Deleted ? 1 : 0,
            "clearKey" => await row.ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.ProtectedApiKey, (string?)null)),
            "baseUrl" => await row.ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.BaseUrl, "https://elsewhere.test/v1/")),
            "requiresApiKey" => await row.ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.RequiresApiKey, false)),
            _ => await row.ExecuteUpdateAsync(setters => setters.SetProperty(provider => provider.IsEnabled, false)),
        };
    }

    private static LlmProviderSetting Provider(string providerId, int priority, bool requiresApiKey, string? protectedKey, bool enabled = true) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId == Groq ? "Groq" : providerId,
        BaseUrl = requiresApiKey ? "https://api.groq.com/openai/v1/" : "http://localhost:11434/v1/", ProtectedApiKey = protectedKey,
        RequiresApiKey = requiresApiKey, IsEnabled = enabled, Priority = priority,
    };

    private static LlmModelSyncLog Log(DateTime syncedUtc) => new()
    {
        Id = Guid.NewGuid(), ProviderId = Groq, ProviderName = "Groq", SyncedUtc = syncedUtc, NewModelsCount = 1,
        NewModelNames = ["n"], ModelTestResults = [new LlmModelSyncTestResult { ApiModelId = "n", ModelName = "n", Passed = true }],
    };

    private static async Task<List<LlmModelSetting>> ModelsAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.Set<LlmModelSetting>().AsNoTracking().ToListAsync();
    }

    private static async Task<List<LlmModelSyncLog>> LogsAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return await check.Set<LlmModelSyncLog>().AsNoTracking().ToListAsync();
    }

    private Task<int> UsedTokensAsync() => Task.FromResult(_meter.Used);

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow);
    }
}
