// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.AppLink.Protocol;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The speech settings. Reading: without a stored row the defaults apply (local engine on, spoken replies on for a service on this
/// machine, the default voice, the cleanup off); the cleanup service is not configured without an address and never asked then, and
/// is ready or unreachable by its health check; the hint about slowness follows the tally. Changing: engine, switches, voice and model
/// form a partial update; an unknown voice or model, or a cloud model whose provider is not usable, is refused and nothing is stored;
/// a saved change wakes the installation of the speech models, a refused one does not.
/// </summary>
[TestFixture]
public class SpeechSettingsServiceTests
{
    private const string CleanupAddress = "http://127.0.0.1:8090";

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private FakeSharedContent _shared = null!;
    private ILocalCleanupClient _cleanupClient = null!;
    private SpeechCleanupSlownessTally _slowness = null!;
    private ICloudSpeechProviderSource _cloud = null!;
    private string? _cleanupUrl;
    private SpeechPostProcessingMode _postProcessing;
    private string _address = TestSpeechTarget.LocalAddress;
    private SpeechModelInstallTrigger _trigger = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _shared = new FakeSharedContent();
        _cleanupClient = Substitute.For<ILocalCleanupClient>();
        _slowness = new SpeechCleanupSlownessTally();
        _cloud = new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId);
        _cleanupUrl = null;
        _postProcessing = SpeechPostProcessingMode.Separate;
        _address = TestSpeechTarget.LocalAddress;
        _trigger = new SpeechModelInstallTrigger();
    }

    [TearDown]
    public void TearDown() => _trigger.Dispose();

    [Test]
    public async Task A_saved_change_wakes_the_installation_of_the_speech_models()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon });

        (await WokenAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task A_refused_change_wakes_nothing()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = "whisper-1" });

        (await WokenAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task A_chosen_recognition_model_is_stored()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });
        TestSpeechTarget.Create().Resolve(_repository.Stored).RecognitionModel.ShouldBe(SpeechModelIds.Recognition);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        TestSpeechTarget.Create().Resolve(_repository.Stored).RecognitionModel.ShouldBe(SpeechModelIds.Ribbon);
    }

    [Test]
    public async Task A_cloud_model_whose_provider_has_its_key_is_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.RecognitionModel.ShouldBe(SpeechModelIds.CloudGroq);
    }

    [Test]
    public async Task A_cloud_model_without_a_provider_source_is_refused()
    {
        _cloud = new NoCloudSpeechProviders();

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq });

        result.ShouldBe(UpdateSpeechSettingsResult.RecognitionModelNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    [TestCase(SpeechModelIds.CloudOpenAi)]
    [TestCase(SpeechModelIds.Voice)]
    [TestCase("whisper-1")]
    [TestCase("")]
    public async Task A_model_outside_the_list_is_refused_and_nothing_is_stored(string model)
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = model });

        result.ShouldBe(UpdateSpeechSettingsResult.RecognitionModelNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task The_cleanup_switch_is_stored_only_when_named_and_is_off_by_default()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.Cleanup.ShouldBeNull();
        TestSpeechTarget.Create().Resolve(_repository.Stored).Cleanup.ShouldBeFalse();

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, Cleanup = true });
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, AiCorrection = false });

        _repository.Stored.Cleanup.ShouldBe(true);
        TestSpeechTarget.Create().Resolve(_repository.Stored).Cleanup.ShouldBeTrue();
    }

    [Test]
    public async Task Switching_the_engine_off_stores_none_and_the_time()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored.ShouldNotBeNull();
        _repository.Stored.Engine.ShouldBe(SpeechEngine.None);
        _repository.Stored.UpdatedUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task Choosing_the_local_engine_is_stored_without_any_address()
    {
        Store(SpeechEngine.None);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task An_engine_only_request_without_a_stored_row_leaves_the_switch_and_the_voice_unset_so_the_default_applies()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        _repository.Stored!.SpokenReplies.ShouldBeNull();
        _repository.Stored.ReplyVoice.ShouldBeNull();
    }

    [Test]
    public async Task An_engine_only_request_never_freezes_the_default_of_the_switch_for_a_service_on_another_machine()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        var effective = TestSpeechTarget.Create(TestSpeechTarget.RemoteAddress).Resolve(_repository.Stored);

        effective.SpokenReplies.ShouldBe(false);
        effective.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task The_switch_and_a_known_voice_are_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M3" });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.SpokenReplies.ShouldBe(false);
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:M3");
    }

    [Test]
    public async Task A_null_switch_or_voice_keeps_the_stored_value()
    {
        Store(SpeechEngine.LocalStt);
        _repository.Stored!.SpokenReplies = false;
        _repository.Stored.ReplyVoice = "supertonic:F4";

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.SpokenReplies.ShouldBe(false);
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:F4");
    }

    [TestCase("")]
    [TestCase("supertonic:Z9")]
    [TestCase("SUPERTONIC:F1")]
    [TestCase("supertonic:F1 ")]
    public async Task An_unknown_voice_is_refused_and_nothing_is_stored(string voice)
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, ReplyVoice = voice });

        result.ShouldBe(UpdateSpeechSettingsResult.ReplyVoiceNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task Without_a_stored_row_the_local_engine_and_spoken_replies_are_on_with_the_default_voice()
    {
        var summary = await GetAsync();

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeTrue();
        summary.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
        summary.RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
        summary.UsableCloudModels.ShouldBe([SpeechModelIds.CloudGroq]);
    }

    [Test]
    public async Task Without_a_provider_source_no_cloud_model_is_offered()
    {
        _cloud = new NoCloudSpeechProviders();

        (await GetAsync()).UsableCloudModels.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_stored_row_and_a_service_on_another_machine_spoken_replies_are_off()
    {
        _address = TestSpeechTarget.RemoteAddress;

        var summary = await GetAsync();

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task A_stored_row_carries_the_engine_the_switch_and_the_voice()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M2" };

        var summary = await GetAsync();

        summary.Engine.ShouldBe(SpeechEngine.None);
        summary.SpokenReplies.ShouldBeFalse();
        summary.ReplyVoice.ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task Without_a_cleanup_address_the_cleanup_is_off_and_not_configured_and_nothing_is_asked()
    {
        var summary = await GetAsync();

        summary.Cleanup.ShouldBeFalse();
        summary.CleanupService.ShouldBe(SpeechCleanupServiceState.NotConfigured);
        summary.CleanupOftenSlow.ShouldBeFalse();
        await _cleanupClient.DidNotReceiveWithAnyArgs().IsReadyAsync(default!, default);
    }

    [TestCase(true, SpeechCleanupServiceState.Ready)]
    [TestCase(false, SpeechCleanupServiceState.Unreachable)]
    public async Task A_configured_cleanup_service_is_ready_or_unreachable_by_its_health_check(bool healthy, SpeechCleanupServiceState expected)
    {
        _cleanupUrl = CleanupAddress;
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, Cleanup = true };
        _cleanupClient.IsReadyAsync(CleanupAddress + "/", Arg.Any<CancellationToken>()).Returns(healthy);

        var summary = await GetAsync();

        summary.Cleanup.ShouldBeTrue();
        summary.CleanupService.ShouldBe(expected);
    }

    [TestCase("http://user:pass@127.0.0.1:8090/")]
    [TestCase("ftp://127.0.0.1:8090/")]
    [TestCase("not an address")]
    public async Task A_malformed_cleanup_address_counts_as_not_configured(string address)
    {
        _cleanupUrl = address;

        (await GetAsync()).CleanupService.ShouldBe(SpeechCleanupServiceState.NotConfigured);

        await _cleanupClient.DidNotReceiveWithAnyArgs().IsReadyAsync(default!, default);
    }

    [Test]
    public async Task Half_of_the_last_ten_cleanups_over_the_time_limit_show_the_hint()
    {
        for (var index = 0; index < 10; index++)
        {
            _slowness.Record(index >= 6);
        }

        (await GetAsync()).CleanupOftenSlow.ShouldBeFalse();

        _slowness.Record(true);

        (await GetAsync()).CleanupOftenSlow.ShouldBeTrue();
    }

    [TestCase(SpeechPostProcessingMode.Separate, false)]
    [TestCase(SpeechPostProcessingMode.Merged, true)]
    public async Task The_summary_says_whether_the_app_uses_the_merged_post_processing(SpeechPostProcessingMode mode, bool merged)
    {
        _postProcessing = mode;

        (await GetAsync()).PostProcessMerged.ShouldBe(merged);
    }

    [Test]
    public async Task Shared_settings_are_reported_as_managed_and_cannot_be_saved()
    {
        _shared.Sections[AppLinkProtocol.SpeechSection] = JsonSerializer.SerializeToUtf8Bytes(
            new SharedSpeechSettings(SpeechEngine.LocalStt, false, "supertonic:F1", true, false, SpeechModelIds.Recognition, 900),
            AppLinkJson.Options);

        var summary = await Service().GetAsync(CancellationToken.None);
        var result = await Service().UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None }, CancellationToken.None);

        (summary.Managed, summary.LocalServiceMissing).ShouldBe((true, false));
        result.ShouldBe(UpdateSpeechSettingsResult.ManagedElsewhere);
        _repository.SaveCount.ShouldBe(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Without_a_store_for_agreements_choosing_a_cloud_model_is_always_new(bool hasConsentService)
    {
        var target = TestSpeechTarget.Create(_address);
        var consent = hasConsentService
            ? new SharedSpeechConsentService(_repository, new SharedSpeechReader(_shared, target), new SharedSpeechGate(
                target, new SpeechCloudConsents(_shared), new NoSpeechCorrectionModel(), new NoSpeechPostProcessModel(),
                Options.Create(new CogiArtCommonOptions()), _cloud))
            : null;
        var cloud = new SpeechSettingsInput
        {
            Engine = SpeechEngine.LocalStt,
            RecognitionModel = CloudSpeechModels.All.First(model => model.ProviderId == CloudSpeechModels.GroqProviderId).Id,
        };
        Task<UpdateSpeechSettingsResult> SaveAsync(SpeechSettingsInput input, bool proven) =>
            Service(consent).UpdateAsync(input, true, proven, CancellationToken.None);

        (await SaveAsync(cloud, false)).ShouldBe(UpdateSpeechSettingsResult.ProofNeeded);
        _repository.SaveCount.ShouldBe(0);
        (await SaveAsync(cloud, true)).ShouldBe(UpdateSpeechSettingsResult.Updated);
        (await SaveAsync(cloud, false)).ShouldBe(UpdateSpeechSettingsResult.Updated, "the model in use is no new choice");

        (await SaveAsync(new SpeechSettingsInput { Engine = SpeechEngine.None }, false)).ShouldBe(UpdateSpeechSettingsResult.Updated);
        (await SaveAsync(cloud, false)).ShouldBe(UpdateSpeechSettingsResult.ProofNeeded);
    }

    private SpeechSettingsService Service(SharedSpeechConsentService? consent = null) =>
        new(
            _repository,
            TestSpeechTarget.Create(_address),
            TestSpeechTarget.Options(new KcSpeechOptions { CleanupUrl = _cleanupUrl, PostProcessing = _postProcessing }),
            _cleanupClient,
            _slowness,
            new CloudSpeechProviders(_cloud),
            _trigger,
            new ManualTimeProvider(Now),
            new SharedSpeechReader(_shared, TestSpeechTarget.Create(_address)),
            consent);

    private async Task<bool> WokenAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        try
        {
            await _trigger.WaitAsync(limit.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private Task<SpeechSettingsSummary> GetAsync() => Service().GetAsync(CancellationToken.None);

    private Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input) => Service().UpdateAsync(input, CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = SpeechFieldLimits.SingleRowId, Engine = engine, SpokenReplies = true, ReplyVoice = SpeechVoiceIds.Default };
}
