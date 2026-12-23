// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// An app without a local speech service (<see cref="KcSpeechOptions.LocalSttAvailable"/> off): the settings offer no local model and
/// answer the first usable cloud model in place of a local or missing choice, a local model cannot be stored, the status and the
/// transcription use that cloud model and never ask the local service, and the voice is not available (no call, no "unreachable").
/// With the option at its default everything stays as before.
/// </summary>
[TestFixture]
public class WithoutLocalSttTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _sttClient = null!;
    private ILocalSpeechModelsClient _modelsClient = null!;
    private ILocalTtsClient _ttsClient = null!;
    private ICloudSttClient _cloudClient = null!;
    private SpeechModelInstallStatus _models = null!;
    private LocalSpeechTarget _target = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _sttClient = Substitute.For<ILocalSttClient>();
        _modelsClient = Substitute.For<ILocalSpeechModelsClient>();
        _ttsClient = Substitute.For<ILocalTtsClient>();
        _cloudClient = Substitute.For<ICloudSttClient>();
        _cloudClient.TranscribeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed("Hallo"));
        _models = new SpeechModelInstallStatus();
        _target = TestSpeechTarget.WithoutLocalStt();
    }

    [Test]
    public void The_option_is_on_by_default()
    {
        new KcSpeechOptions().LocalSttAvailable.ShouldBeTrue();
        TestSpeechTarget.Create().LocalAvailable.ShouldBeTrue();
        _target.LocalAvailable.ShouldBeFalse();
    }

    [Test]
    public async Task The_settings_name_no_local_models_and_answer_the_first_usable_cloud_model_when_nothing_is_stored()
    {
        var summary = await SettingsService(CloudSpeechModels.MistralProviderId, CloudSpeechModels.GroqProviderId).GetAsync(CancellationToken.None);

        summary.LocalModelsAvailable.ShouldBeFalse();
        summary.RecognitionModel.ShouldBe(SpeechModelIds.CloudMistral);
        summary.UsableCloudModels.ShouldBe([SpeechModelIds.CloudMistral, SpeechModelIds.CloudGroq]);
        summary.SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task A_stored_local_model_is_answered_as_the_first_usable_cloud_model_and_a_stored_cloud_model_is_kept()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        (await SettingsService(CloudSpeechModels.GroqProviderId).GetAsync(CancellationToken.None)).RecognitionModel
            .ShouldBe(SpeechModelIds.CloudGroq);

        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudOpenAi };
        (await SettingsService(CloudSpeechModels.GroqProviderId).GetAsync(CancellationToken.None)).RecognitionModel
            .ShouldBe(SpeechModelIds.CloudOpenAi);
    }

    [Test]
    public async Task Without_a_usable_provider_the_first_cloud_model_applies_and_the_status_says_its_key_is_missing()
    {
        (await SettingsService().GetAsync(CancellationToken.None)).RecognitionModel.ShouldBe(CloudSpeechModels.All[0].Id);

        var status = await StatusService().GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.CloudKeyMissing);
        status.ChosenModel.ShouldBe(SpeechModelInstallState.NotNeeded);
        await _sttClient.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
        await _modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
    }

    [Test]
    public async Task With_a_usable_provider_the_status_is_ready_without_asking_the_local_service()
    {
        var status = await StatusService(CloudSpeechModels.GroqProviderId).GetAsync(CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        await _sttClient.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [TestCase(SpeechModelIds.Recognition)]
    [TestCase(SpeechModelIds.Ribbon)]
    public async Task A_local_model_is_refused_and_nothing_is_stored(string model)
    {
        var result = await SettingsService(CloudSpeechModels.GroqProviderId)
            .UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, RecognitionModel = model }, CancellationToken.None);

        result.ShouldBe(UpdateSpeechSettingsResult.RecognitionModelNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task A_stored_local_model_transcribes_with_the_first_usable_cloud_model_and_never_locally()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Recognition };

        var result = await TranscriptionService(CloudSpeechModels.GroqProviderId)
            .TranscribeAsync(TestWav.Pcm16Mono(), "de", false, CancellationToken.None);

        result.Text.ShouldBe("Hallo");
        await _cloudClient.Received(1).TranscribeAsync(
            CloudSpeechModels.GroqProviderId, CloudSpeechModels.Find(SpeechModelIds.CloudGroq)!, Arg.Any<byte[]>(), "de", Arg.Any<CancellationToken>());
        await _sttClient.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task The_voice_is_not_available_and_its_service_is_not_asked()
    {
        var status = await new VoiceStatusService(
                _repository, _target, _ttsClient, _models,
                new SpeechModelInventory(_modelsClient, _target, _models, new SpeechModelInstallTrigger(), new ManualTimeProvider(Now)))
            .GetAsync(CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NoLocalService);
        status.SpokenReplies.ShouldBeFalse();
        status.Models.ShouldBe(SpeechModelInstallState.NotNeeded);
        await _ttsClient.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default);
        await _modelsClient.DidNotReceiveWithAnyArgs().ListInstalledAsync(default!, default);
    }

    [Test]
    public async Task A_synthesis_is_refused_as_no_local_service_and_nothing_is_sent()
    {
        var result = await new SpeechSynthesisService(
                _repository, _target, _ttsClient, _models, new SpokenTextPreparer(new NoSpokenTextFilter()),
                new CapturingLogger<SpeechSynthesisService>(new LogCapture()), new ManualTimeProvider(Now))
            .SynthesizeAsync("Hallo Welt.", "de", CancellationToken.None);

        result.Failure.ShouldBe(SpeechFailureKind.NoLocalService);
        await _ttsClient.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task With_the_default_option_the_local_models_are_offered_and_parakeet_applies()
    {
        var summary = await SettingsService(TestSpeechTarget.Create(), CloudSpeechModels.GroqProviderId).GetAsync(CancellationToken.None);

        summary.LocalModelsAvailable.ShouldBeTrue();
        summary.RecognitionModel.ShouldBe(SpeechModelIds.Recognition);
        summary.SpokenReplies.ShouldBeTrue();
    }

    private SpeechSettingsService SettingsService(params string[] usable) => SettingsService(_target, usable);

    private SpeechSettingsService SettingsService(LocalSpeechTarget target, params string[] usable) =>
        new(
            _repository,
            target,
            TestSpeechTarget.Options(new KcSpeechOptions()),
            Substitute.For<ILocalCleanupClient>(),
            new SpeechCleanupSlownessTally(),
            new CloudSpeechProviders(new FakeCloudSpeechProviderSource(usable)),
            new SpeechModelInstallTrigger(),
            new ManualTimeProvider(Now),
            new SharedSpeechReader(new NoAppLinkSharedContent(), target));

    private SpeechStatusService StatusService(params string[] usable) =>
        new(
            _repository,
            _target,
            _sttClient,
            new CloudSpeechProviders(new FakeCloudSpeechProviderSource(usable)),
            _models,
            new SpeechModelInventory(_modelsClient, _target, _models, new SpeechModelInstallTrigger(), new ManualTimeProvider(Now)),
            new SharedSpeechReader(new NoAppLinkSharedContent(), _target));

    private SpeechTranscriptionService TranscriptionService(params string[] usable)
    {
        var refiner = Substitute.For<ISpeechTranscriptRefiner>();
        refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(call => Task.FromResult(new RefinedTranscript(call.ArgAt<string>(0), null, SpeechCorrectionOutcomes.Skipped)));
        return new SpeechTranscriptionService(
            _repository, _target, _sttClient, new CloudSpeechProviders(new FakeCloudSpeechProviderSource(usable)), _cloudClient, _models,
            refiner, new CapturingLogger<SpeechTranscriptionService>(new LogCapture()), new ManualTimeProvider(Now));
    }
}
